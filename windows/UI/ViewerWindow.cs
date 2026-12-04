using System.Buffers;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Etayhteys.Core;

namespace Etayhteys.UI;

/// <summary>Etänäkymä: näyttää kohdekoneen virtuaalinäytön ja välittää hiiren ja näppäimistön.</summary>
public sealed class ViewerWindow : Window
{
    private RemoteSession session;
    private readonly Func<RemoteSession>? reconnect;
    private readonly int fpsSetting, qualitySetting;
    private bool reconnecting;
    private readonly Image image = new() { Stretch = Stretch.Uniform };
    private readonly Border toolbar;
    /// <summary>Pieni kahva ikkunan reunassa: napsautus avaa yhteyspalkin, vetäminen siirtää sitä.</summary>
    private readonly Border handle;
    private readonly Grid rootGrid;
    private readonly ViewerSettings barPos = ViewerSettings.Load();
    private Point dragStart;
    private bool dragging;
    /// <summary>Hiiri kahvan päällä tai piilotetun kahvan alueella: palkki avautuu pienen viiveen jälkeen.</summary>
    private readonly System.Windows.Threading.DispatcherTimer hoverTimer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private Chip? handleToggle;
    private const double HandleIdleOpacity = 0.3;
    /// <summary>Piilotetun kahvan alue yläreunan keskellä (leveys ja korkeus DIP-yksikköinä).</summary>
    private const double HotZoneWidth = 160, HotZoneHeight = 6;
    private readonly TextBlock info;
    private WriteableBitmap? bitmap;
    private volatile bool closed;
    private readonly HashSet<int> downKeys = new();
    private readonly object pendingLock = new();
    private (byte[] Buf, int W, int H)? pending;
    private bool scheduled;
    private DateTime lastMove;
    private int frames;
    private DateTime fpsStart = DateTime.UtcNow;
    private double fps;
    private bool fullscreen;
    private WindowState prevState;
    private TileCanvas canvas = new();
    private readonly List<uint> pendingAcks = new();
    private bool tilesScheduled;
    private string remoteStats = "";
    private JsonObject? pendingMove;
    private readonly System.Windows.Threading.DispatcherTimer moveTimer;
    private FileTransfers files;
    private readonly TextBlock note = new() { Visibility = Visibility.Collapsed, MaxWidth = 460, TextTrimming = TextTrimming.CharacterEllipsis, FontSize = 12.5, Foreground = Glass.B(Glass.Ok), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
    private readonly System.Windows.Threading.DispatcherTimer noteTimer = new() { Interval = TimeSpan.FromSeconds(8) };
    private readonly AudioPlayer? audio;
    private ClipboardSync? clip;
    private KeyHook? winKeys;
    private readonly WindowFit.Monitor? target;
    private readonly string? startupNote;

    /// <param name="reconnect">Yhdistää uudelleen samoilla asetuksilla, kun yhteys katkeaa. Null = ei palautusta.</param>
    public ViewerWindow(RemoteSession s, int targetFps, int quality, int index, Func<RemoteSession>? reconnect = null)
    {
        session = s;
        this.reconnect = reconnect;
        fpsSetting = targetFps;
        qualitySetting = quality;
        // useita näyttöjä: jokainen etäikkuna omalle näytölleen (vasemmalta oikealle); ensimmäinen seuraa pääikkunaa
        var monitors = WindowFit.All();
        target = index > 0 && monitors.Count > 1 ? monitors[index % monitors.Count] : null;
        files = new FileTransfers(s.Sender, s.Files, msg => Dispatcher.BeginInvoke(() => ShowNote(msg)));
        files.Received += p => clip?.FileReceived(p);
        if (s.Audio)
        {
            try { audio = new AudioPlayer(); }
            catch (Exception e) { startupNote = Loc.F("Äänen toisto ei onnistu: {0}", e.Message); }
        }
        if (s.Clipboard) clip = new ClipboardSync((t, b) => session.Sender.Send(t, b), s.ClipImages, s.Files ? SendClipFiles : null);
        Title = $"{(s.Label.Length > 0 ? s.Label + " · " : "")}{Loc.T("Etäyhteys")} {s.Route}  ({Program.Version})";
        Background = Brushes.Black;
        UseLayoutRounding = true;
        try { Icon = BitmapFrame.Create(new Uri("pack://application:,,,/Assets/app.ico")); } catch { }
        MinWidth = 320; MinHeight = 240;
        WindowStartupLocation = WindowStartupLocation.Manual;
        // koko lasketaan sen näytön mukaan, jolla pääikkuna on (näyttökohtainen skaalaus huomioiden)
        SourceInitialized += (_, _) => FitToScreen();
        Loaded += (_, _) => FitToScreen();
        DpiChanged += (_, _) => Dispatcher.BeginInvoke(() =>
        {
            if (!fitted) FitToScreen(); else WindowFit.EnsureVisible(this);
        }, System.Windows.Threading.DispatcherPriority.Background);
        ContentRendered += (_, _) => Dispatcher.BeginInvoke(() => fitted = true, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.Linear);

        info = Ui.Text("", 12, Glass.TextDim);
        info.VerticalAlignment = VerticalAlignment.Center;
        info.TextWrapping = TextWrapping.NoWrap;
        info.TextTrimming = TextTrimming.CharacterEllipsis;
        info.MaxWidth = 240;
        var bar = new StackPanel { Orientation = Orientation.Horizontal };
        bar.Children.Add(Ui.Dot(Glass.Ok).M(2, 0, 10, 0));
        bar.Children.Add(info.M(0, 0, 14, 0));
        bar.Children.Add(note);
        bar.Children.Add(Ui.Small("Ctrl+Alt+Del", SendCtrlAltDel).M(0, 0, 6, 0));
        bar.Children.Add(Ui.Small("Tiedosto…", PickAndSend).M(0, 0, 6, 0));
        bar.Children.Add(Ui.Small("Koko näyttö", ToggleFullscreen).M(0, 0, 6, 0));
        handleToggle = Ui.Small(barPos.HideHandle ? "Näytä kahva" : "Piilota kahva", ToggleHandle);
        bar.Children.Add(handleToggle.M(0, 0, 6, 0));
        bar.Children.Add(Ui.Small("Katkaise", Close, danger: true));
        noteTimer.Tick += (_, _) =>
        {
            noteTimer.Stop();
            note.Visibility = Visibility.Collapsed;
            if (toolbar?.IsMouseOver != true && handle?.IsMouseOver != true) ShowToolbar(false);
        };
        // tiedostot voi pudottaa etäikkunaan
        AllowDrop = true;
        DragOver += (_, e) => { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; };
        Drop += (_, e) => { if (e.Data.GetData(DataFormats.FileDrop) is string[] paths) SendPaths(paths); e.Handled = true; };
        // Yhteyspalkki avautuu vain kahvasta, ei hiiren viemisestä yläreunaan: etäkoneen yläreunan painikkeet
        // (esim. selaimen välilehdet) jäävät käytettäviksi. Kahvan voi vetää mihin kohtaan tahansa ylä- tai alareunassa.
        toolbar = new Border
        {
            Child = bar, CornerRadius = new CornerRadius(18), Padding = new Thickness(10, 5, 5, 5),
            Background = new LinearGradientBrush(Glass.A(Glass.C(Glass.Theme.DialogTop), 0xE6), Glass.A(Glass.C(Glass.Theme.DialogBottom), 0xE6), 0),
            BorderBrush = Glass.B(Color.FromArgb(0x40, 255, 255, 255)), BorderThickness = new Thickness(1),
            Opacity = 0, IsHitTestVisible = false,
        };
        handle = new Border
        {
            Width = 44, Height = 14, CornerRadius = new CornerRadius(7),
            Background = new SolidColorBrush(Color.FromArgb(0xC0, 0x1C, 0x1C, 0x24)),
            BorderBrush = Glass.B(Color.FromArgb(0x50, 255, 255, 255)), BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand, Opacity = HandleIdleOpacity,
            ToolTip = Loc.T("Yhteyspalkki: avautuu, kun hiiri on kahvan päällä. Vedä siirtääksesi."),
            Child = new TextBlock
            {
                Text = "• • •", FontSize = 8, Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            },
        };
        if (barPos.HideHandle) { handle.Opacity = 0; handle.IsHitTestVisible = false; }
        var overlay = new Canvas { ClipToBounds = true }; // ei taustaa: vain kahva ja palkki ottavat hiiren
        overlay.Children.Add(toolbar);
        overlay.Children.Add(handle);
        rootGrid = new Grid { Background = Brushes.Black };
        rootGrid.Children.Add(image);
        rootGrid.Children.Add(overlay);
        Content = rootGrid;

        rootGrid.SizeChanged += (_, _) => PlaceBar();
        toolbar.SizeChanged += (_, _) => PlaceBar();
        // hiiri kahvan päällä avaa palkin (pieni viive, ettei ohi kulkeva hiiri avaa sitä)
        hoverTimer.Tick += (_, _) =>
        {
            hoverTimer.Stop();
            if (handle.IsMouseOver || InHotZone(Mouse.GetPosition(rootGrid))) { ShowToolbar(true); openedByHover = true; }
        };
        handle.MouseEnter += (_, _) => { handle.Opacity = 1; if (!dragging) hoverTimer.Start(); };
        handle.MouseLeave += (_, _) =>
        {
            handle.Opacity = barPos.HideHandle ? 0 : HandleIdleOpacity;
            hoverTimer.Stop();
            if (toolbarShown) _ = CollapseSoon();
        };
        // piilotettu kahva: hiiren pysähtyminen yläreunan keskelle avaa palkin (napsautukset menevät silti etäkoneelle)
        image.MouseMove += (_, e) =>
        {
            // hiirellä avattu palkki sulkeutuu, kun hiiri siirtyy siitä selvästi poispäin
            if (toolbarShown && openedByHover) { _ = CollapseSoon(); return; }
            if (!barPos.HideHandle || toolbarShown) return;
            if (InHotZone(e.GetPosition(rootGrid))) { if (!hoverTimer.IsEnabled) hoverTimer.Start(); }
            else hoverTimer.Stop();
        };
        toolbar.MouseLeave += (_, _) => _ = CollapseSoon();
        handle.MouseLeftButtonDown += (_, e) =>
        {
            hoverTimer.Stop();
            dragStart = e.GetPosition(rootGrid);
            dragging = false;
            handle.CaptureMouse();
            e.Handled = true;
        };
        handle.MouseMove += (_, e) =>
        {
            if (!handle.IsMouseCaptured) return;
            var p = e.GetPosition(rootGrid);
            if (!dragging && (p - dragStart).Length < 5) return;
            dragging = true;
            if (rootGrid.ActualWidth > 0) barPos.BarX = Math.Clamp(p.X / rootGrid.ActualWidth, 0, 1);
            barPos.BarBottom = p.Y > rootGrid.ActualHeight / 2;
            PlaceBar();
        };
        handle.MouseLeftButtonUp += (_, e) =>
        {
            handle.ReleaseMouseCapture();
            if (dragging)
            {
                dragging = false;
                try { barPos.Save(); } catch { /* ei kriittinen */ }
            }
            else
            {
                // napsautus kiinnittää palkin auki (tai sulkee sen); hiirellä avattu palkki kiinnittyy
                bool show = !toolbarShown || openedByHover;
                ShowToolbar(show);
                openedByHover = false;
            }
            e.Handled = true;
        };
        image.PreviewMouseDown += (_, _) => ShowToolbar(false); // napsautus etänäkymään sulkee palkin
        image.MouseMove += OnMouseMove;
        image.MouseDown += OnMouseDown;
        image.MouseUp += OnMouseUp;
        image.MouseWheel += OnWheel;
        PreviewKeyDown += OnKey;
        PreviewKeyUp += OnKey;
        SourceInitialized += (_, _) => winKeys = new KeyHook(new System.Windows.Interop.WindowInteropHelper(this).Handle, ForwardSystemKey);
        Activated += (_, _) => winKeys?.Install();
        Deactivated += (_, _) => { winKeys?.Uninstall(); ReleaseKeys(); };
        SourceInitialized += (_, _) => Program.StyleTitleBar(this);
        Closed += (_, _) => Shutdown();
        Loaded += (_, _) =>
        {
            ShowToolbar(true);
            _ = HideLater();
            if (startupNote != null) ShowNote(startupNote);
        };

        // hiiren liike lähetetään enintään 250 kertaa sekunnissa, mutta viimeinen sijainti lähetetään aina
        moveTimer = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(4) };
        moveTimer.Tick += (_, _) =>
        {
            moveTimer.Stop();
            if (pendingMove is { } m) { pendingMove = null; lastMove = DateTime.UtcNow; Send(m); }
        };

        Send(new JsonObject { ["type"] = "settings", ["fps"] = targetFps, ["quality"] = quality });
        StartReceiving(session);
    }

    private bool fitted;

    /// <summary>
    /// Avaa ikkunan mahdollisimman suurena (enintään 90 % × 85 % työalueesta) kuvasuhteen säilyttäen,
    /// mutta ei suurempana kuin etänäytön pikselikoko DIP-yksikköinä.
    /// </summary>
    private void FitToScreen()
    {
        if (fitted) return;
        var owner = target ?? (Application.Current.MainWindow is { } mw && mw != this && new System.Windows.Interop.WindowInteropHelper(mw).Handle != IntPtr.Zero
            ? WindowFit.Of(mw) : WindowFit.AtCursor());
        double caption = SystemParameters.WindowCaptionHeight + SystemParameters.ResizeFrameHorizontalBorderHeight * 2 + 8;
        double scale = Math.Min(1.0, Math.Min(owner.WorkWidthDip * 0.9 / session.Width, (owner.WorkHeightDip * 0.85 - caption) / session.Height));
        WindowFit.Place(this, owner, session.Width * scale + 16, session.Height * scale + caption);
    }

    private bool toolbarShown;

    private void ShowToolbar(bool show)
    {
        if (show == toolbarShown) return;
        toolbarShown = show;
        if (!show) openedByHover = false;
        toolbar.IsHitTestVisible = show;
        if (show) PlaceBar();
        toolbar.BeginAnimation(OpacityProperty, new DoubleAnimation(show ? 1 : 0, TimeSpan.FromMilliseconds(150)));
    }

    /// <summary>Sulkee palkin hetken päästä, jos hiiri ei palaa palkin tai kahvan päälle.</summary>
    /// <summary>Piilottaa kahvan tai tuo sen takaisin. Piilotettuna palkki avautuu yläreunan keskeltä.</summary>
    private void ToggleHandle()
    {
        barPos.HideHandle = !barPos.HideHandle;
        try { barPos.Save(); } catch { /* ei kriittinen */ }
        if (handleToggle != null) handleToggle.Label = barPos.HideHandle ? Loc.T("Näytä kahva") : Loc.T("Piilota kahva");
        handle.Opacity = barPos.HideHandle ? 0 : HandleIdleOpacity;
        handle.IsHitTestVisible = !barPos.HideHandle;
        PlaceBar();
        if (barPos.HideHandle) ShowNote(Loc.T("Kahva piilotettu: vie hiiri ikkunan yläreunan keskelle avataksesi palkin."));
    }

    private bool InHotZone(Point p)
    {
        double w = rootGrid.ActualWidth;
        return barPos.HideHandle && p.Y >= 0 && p.Y < HotZoneHeight && Math.Abs(p.X - w / 2) < HotZoneWidth / 2;
    }

    private bool openedByHover, collapsePending;

    private async Task CollapseSoon()
    {
        if (collapsePending) return;
        collapsePending = true;
        await Task.Delay(700);
        collapsePending = false;
        if (!toolbar.IsMouseOver && !handle.IsMouseOver && !InHotZone(Mouse.GetPosition(rootGrid)) && note.Visibility != Visibility.Visible)
            ShowToolbar(false);
    }

    private async Task HideLater()
    {
        await Task.Delay(2500);
        if (!toolbar.IsMouseOver && !handle.IsMouseOver) ShowToolbar(false);
    }

    /// <summary>Kahva tallennettuun kohtaan ylä- tai alareunassa ja palkki sen viereen ikkunan sisälle.</summary>
    private void PlaceBar()
    {
        double w = rootGrid.ActualWidth, h = rootGrid.ActualHeight;
        if (w <= 0 || h <= 0) return;
        // piilotettu kahva on aina yläreunan keskellä, ettei sitä voi kadottaa
        bool hidden = barPos.HideHandle;
        double hx = hidden ? (w - handle.Width) / 2 : Math.Clamp(barPos.BarX * w - handle.Width / 2, 2, Math.Max(2, w - handle.Width - 2));
        bool bottom = !hidden && barPos.BarBottom;
        double hy = bottom ? h - handle.Height - 2 : 2;
        Canvas.SetLeft(handle, hx);
        Canvas.SetTop(handle, hy);
        toolbar.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double tw = toolbar.DesiredSize.Width, th = toolbar.DesiredSize.Height;
        double tx = Math.Clamp(hx + handle.Width / 2 - tw / 2, 6, Math.Max(6, w - tw - 6));
        double ty = bottom ? Math.Max(0, hy - th - 6) : hy + handle.Height + 6;
        Canvas.SetLeft(toolbar, tx);
        Canvas.SetTop(toolbar, ty);
    }

    /// <summary>Tila päänäkymälle: kuvanopeus ja viive tai yhteyden palautuminen.</summary>
    public string StatusLine => reconnecting
        ? Loc.T("Yhteys katkesi. Yritetään yhdistää uudelleen…")
        : Loc.F("{0} fps", $"{fps:0}") + (remoteStats.Length > 0 ? "  ·  " + remoteStats : "");
    public bool IsReconnecting => reconnecting;

    // ------------------------------------------------------------ kuvavirta
    private void ReceiveLoop(RemoteSession s, FileTransfers f)
    {
        try
        {
            while (!closed)
            {
                var (type, data) = Proto.Recv(s.Stream);
                if (type == Proto.Tiles)
                {
                    var id = canvas.Apply(data);
                    lock (pendingLock)
                    {
                        pendingAcks.Add(id);
                        if (tilesScheduled) continue;
                        tilesScheduled = true;
                    }
                    Dispatcher.BeginInvoke(PresentTiles, System.Windows.Threading.DispatcherPriority.Render);
                }
                else if (type == Proto.Frame) Decode(data);
                else if (type == Proto.Audio) audio?.Play(data);
                else if (type is Proto.Clip or Proto.Image) clip?.Apply(type, data);
                else if (f.Handle(type, data)) { /* tiedostonsiirron viesti */ }
                else
                {
                    var msg = Proto.ParseJson(data);
                    switch (msg.Str("type"))
                    {
                        case "stats":
                            var rtt = msg.Num("rtt");
                            remoteStats = Loc.F("viive {0}  ·  {1} Mbit/s  ·  laatu {2} %  ·  {3}", (rtt is { } r ? $"{r:0} ms" : "–"), (msg.Int("kbps", 0) / 1000.0).ToString("0.0"), msg.Int("quality", 0), msg.Str("capture"));
                            break;
                        case "clip_files":
                            clip?.ExpectFiles(msg.Int("count", 0));
                            break;
                        case "resize":
                            session.Width = msg.Int("width", session.Width);
                            session.Height = msg.Int("height", session.Height);
                            break;
                        case "error":
                            var m = msg.Str("message") ?? "Tuntematon virhe";
                            Dispatcher.BeginInvoke(() => MessageBox.Show(this, m, Program.AppName, MessageBoxButton.OK, MessageBoxImage.Warning));
                            break;
                    }
                }
            }
        }
        catch (Exception e)
        {
            if (closed) return;
            Dispatcher.BeginInvoke(() =>
            {
                if (closed) return;
                // vain nykyisen yhteyden katkeaminen käynnistää palautuksen; vanhan säikeen virhe ei
                if (reconnect != null && s == session) { StartReconnect(); return; }
                Close();
                MessageBox.Show(Owner ?? Application.Current.MainWindow, Loc.F("Yhteys katkesi: {0}", e.Message), Program.AppName, MessageBoxButton.OK, MessageBoxImage.Information);
            });
        }
        finally
        {
            f.Close(); // vain tämä säie käsittelee vastaanottoa, joten sulkeminen on turvallista täällä
        }
    }

    // ------------------------------------------------------------ yhteyden palautus
    private void StartReceiving(RemoteSession s)
    {
        var f = files;
        new Thread(() => ReceiveLoop(s, f)) { IsBackground = true, Name = "receive" }.Start();
    }

    /// <summary>Yrittää yhdistää uudelleen taustalla: 8 yritystä, odotus kasvaa 2 s:stä 15 s:iin.</summary>
    private void StartReconnect()
    {
        if (closed || reconnecting || reconnect == null) return;
        reconnecting = true;
        ShowNote(Loc.T("Yhteys katkesi. Yritetään yhdistää uudelleen…"));
        var fn = reconnect;
        Task.Run(() =>
        {
            int[] waits = [2, 4, 8, 15, 15, 15, 15, 15];
            foreach (var wait in waits)
            {
                Thread.Sleep(wait * 1000);
                if (closed) return;
                try
                {
                    var fresh = fn();
                    Dispatcher.BeginInvoke(() => Adopt(fresh));
                    return;
                }
                catch (Exception) { /* yritetään seuraavalla kerralla */ }
            }
            Dispatcher.BeginInvoke(() =>
            {
                reconnecting = false;
                if (closed) return;
                Close();
                MessageBox.Show(Owner ?? Application.Current.MainWindow, Loc.T("Yhteyttä ei saatu takaisin."), Program.AppName, MessageBoxButton.OK, MessageBoxImage.Information);
            });
        });
    }

    /// <summary>Ottaa uuden yhteyden käyttöön: tiedostot, leikepöytä ja kuvapuskuri alustetaan uudelleen.</summary>
    private void Adopt(RemoteSession fresh)
    {
        if (closed) { fresh.Dispose(); return; }
        reconnecting = false;
        session.Dispose();
        session = fresh;
        files = new FileTransfers(fresh.Sender, fresh.Files, msg => Dispatcher.BeginInvoke(() => ShowNote(msg)));
        files.Received += p => clip?.FileReceived(p);
        canvas = new TileCanvas();
        lock (pendingLock) { pendingAcks.Clear(); tilesScheduled = false; }
        clip?.Dispose();
        clip = fresh.Clipboard ? new ClipboardSync((t, b) => session.Sender.Send(t, b), fresh.ClipImages, fresh.Files ? SendClipFiles : null) : null;
        Send(new JsonObject { ["type"] = "settings", ["fps"] = fpsSetting, ["quality"] = qualitySetting });
        ShowNote(Loc.T("Yhteys palautui."));
        StartReceiving(fresh);
    }

    /// <summary>Leikepöydän tiedostot lähetetään tiedostonsiirrolla: ensin kerrotaan määrä, sitten tiedostot.</summary>
    private void SendClipFiles(string[] paths)
    {
        var ok = paths.Where(p => new FileInfo(p).Length <= FileTransfers.MaxFileSize).ToArray();
        if (ok.Length == 0 || closed || reconnecting) return;
        session.Sender.SendJson(new JsonObject { ["type"] = "clip_files", ["count"] = ok.Length });
        foreach (var p in ok) files.Send(p);
    }

    // ------------------------------------------------------------ tiedostot
    private void PickAndSend()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Title = Loc.T("Lähetä tiedostot kohdekoneelle"), Multiselect = true };
        if (dlg.ShowDialog(this) == true) SendPaths(dlg.FileNames);
    }

    private void SendPaths(IEnumerable<string> paths)
    {
        if (closed) return;
        foreach (var p in paths) files.Send(p);
    }

    private void ShowNote(string msg)
    {
        if (closed) return;
        note.Text = msg;
        note.Visibility = Visibility.Visible;
        ShowToolbar(true); // ilmoitus näkyy palkissa
        noteTimer.Stop();
        noteTimer.Start();
    }

    private void Decode(byte[] jpeg)
    {
        var dec = new JpegBitmapDecoder(new MemoryStream(jpeg), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        BitmapSource f = dec.Frames[0];
        if (f.Format != PixelFormats.Bgr32) f = new FormatConvertedBitmap(f, PixelFormats.Bgr32, null, 0);
        int w = f.PixelWidth, h = f.PixelHeight;
        var buf = ArrayPool<byte>.Shared.Rent(w * h * 4);
        f.CopyPixels(new Int32Rect(0, 0, w, h), buf, w * 4, 0);
        lock (pendingLock)
        {
            if (pending is { } old) ArrayPool<byte>.Shared.Return(old.Buf); // pudotetaan näyttämätön kuva
            pending = (buf, w, h);
            if (scheduled) return;
            scheduled = true;
        }
        Dispatcher.BeginInvoke(Present, System.Windows.Threading.DispatcherPriority.Render);
    }

    private void Present()
    {
        (byte[] Buf, int W, int H)? item;
        lock (pendingLock) { item = pending; pending = null; scheduled = false; }
        if (item is not { } p || closed) { if (item is { } q) ArrayPool<byte>.Shared.Return(q.Buf); return; }
        if (bitmap == null || bitmap.PixelWidth != p.W || bitmap.PixelHeight != p.H)
        {
            bitmap = new WriteableBitmap(p.W, p.H, 96, 96, PixelFormats.Bgr32, null);
            image.Source = bitmap;
        }
        bitmap.WritePixels(new Int32Rect(0, 0, p.W, p.H), p.Buf, p.W * 4, 0);
        ArrayPool<byte>.Shared.Return(p.Buf);
        CountFrame();
    }

    /// <summary>Kopioi muuttuneen alueen näytölle ja kuittaa kuvat palvelimelle.</summary>
    private void PresentTiles()
    {
        uint[] acks;
        lock (pendingLock) { acks = pendingAcks.ToArray(); pendingAcks.Clear(); tilesScheduled = false; }
        if (closed) return;
        lock (canvas.Sync)
        {
            if (canvas.Width > 0 && (bitmap == null || canvas.Resized))
            {
                bitmap = new WriteableBitmap(canvas.Width, canvas.Height, 96, 96, PixelFormats.Bgr32, null);
                image.Source = bitmap;
                canvas.Resized = false;
                canvas.Dirty = (0, 0, canvas.Width, canvas.Height);
            }
            if (bitmap != null && canvas.Dirty is { } d)
            {
                var rect = new Int32Rect(d.L, d.T, d.R - d.L, d.B - d.T);
                bitmap.WritePixels(rect, canvas.Buffer, canvas.Stride, (d.T * canvas.Width + d.L) * 4);
                canvas.Dirty = null;
            }
        }
        if (acks.Length > 0)
            Send(new JsonObject { ["type"] = "ack", ["ids"] = new JsonArray(acks.Select(a => (JsonNode?)JsonValue.Create(a)).ToArray()) });
        CountFrame();
    }

    private void CountFrame()
    {
        frames++;
        var now = DateTime.UtcNow;
        if ((now - fpsStart).TotalSeconds >= 1)
        {
            fps = frames / (now - fpsStart).TotalSeconds;
            frames = 0; fpsStart = now;
            info.Text = $"{session.Width} × {session.Height}  ·  {fps:0} fps" + (remoteStats.Length > 0 ? $"  ·  {remoteStats}" : $"  ·  {session.Route}");
        }
    }

    // ------------------------------------------------------------- syöte
    private void Send(JsonObject o)
    {
        if (closed || reconnecting) return; // katkenneeseen yhteyteen ei lähetetä
        try { session.Sender.SendJson(o); }
        catch { if (!closed && reconnect == null) Dispatcher.BeginInvoke(Close); }
    }

    private (double, double) Norm(MouseEventArgs e)
    {
        var p = e.GetPosition(image);
        return (p.X / Math.Max(1, image.ActualWidth), p.Y / Math.Max(1, image.ActualHeight));
    }

    private void OnMouseMove(object s, MouseEventArgs e)
    {
        var (x, y) = Norm(e);
        var msg = new JsonObject { ["type"] = "move", ["x"] = x, ["y"] = y };
        var now = DateTime.UtcNow;
        if ((now - lastMove).TotalMilliseconds < 4)
        {
            pendingMove = msg; // lähetetään ajastimella, jottei viimeinen sijainti jää matkalle
            if (!moveTimer.IsEnabled) moveTimer.Start();
            return;
        }
        pendingMove = null;
        lastMove = now;
        Send(msg);
    }

    private static string? ButtonName(MouseButton b) => b switch
    {
        MouseButton.Left => "left", MouseButton.Right => "right", MouseButton.Middle => "middle", _ => null,
    };

    private void OnMouseDown(object s, MouseButtonEventArgs e)
    {
        if (ButtonName(e.ChangedButton) is not { } name) return;
        image.CaptureMouse();
        var (x, y) = Norm(e);
        Send(new JsonObject { ["type"] = "button", ["button"] = name, ["down"] = true, ["x"] = x, ["y"] = y });
        e.Handled = true;
    }

    private void OnMouseUp(object s, MouseButtonEventArgs e)
    {
        if (ButtonName(e.ChangedButton) is not { } name) return;
        var (x, y) = Norm(e);
        Send(new JsonObject { ["type"] = "button", ["button"] = name, ["down"] = false, ["x"] = x, ["y"] = y });
        if (e.LeftButton == MouseButtonState.Released && e.RightButton == MouseButtonState.Released && e.MiddleButton == MouseButtonState.Released)
            image.ReleaseMouseCapture();
        e.Handled = true;
    }

    private void OnWheel(object s, MouseWheelEventArgs e)
    {
        bool horizontal = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        Send(new JsonObject { ["type"] = "wheel", ["delta"] = e.Delta, ["horizontal"] = horizontal });
        e.Handled = true;
    }

    private void OnKey(object s, KeyEventArgs e)
    {
        var key = e.Key switch { Key.System => e.SystemKey, Key.ImeProcessed => e.ImeProcessedKey, Key.DeadCharProcessed => e.DeadCharProcessedKey, _ => e.Key };
        if (key == Key.F11)
        {
            if (e.IsDown && !e.IsRepeat) ToggleFullscreen();
            e.Handled = true;
            return;
        }
        int vk = KeyInterop.VirtualKeyFromKey(key);
        if (vk == 0) return;
        bool down = e.IsDown;
        if (down) downKeys.Add(vk); else downKeys.Remove(vk);
        Send(new JsonObject { ["type"] = "key", ["vk"] = vk, ["down"] = down });
        e.Handled = true; // esim. Alt ja Alt+F4 menevät etäkoneelle
    }

    /// <summary>Windows- ja Alt+Tab-näppäimet näppäinkoukusta: lähetetään etäkoneelle samalla tavalla kuin muut näppäimet.</summary>
    private void ForwardSystemKey(int vk, bool down)
    {
        if (closed || reconnecting) return;
        if (down) downKeys.Add(vk); else downKeys.Remove(vk);
        Send(new JsonObject { ["type"] = "key", ["vk"] = vk, ["down"] = down });
    }

    /// <summary>
    /// Ctrl+Alt+Del etäkoneelle (oma Ctrl+Alt+Del jää Windowsille). Toimii, kun kohdekone ajaa FarLink-palvelua:
    /// palvelu avaa kirjautumisruudun tai suojausvalikon. Myös Ctrl+Alt+End toimii samoin.
    /// </summary>
    private void SendCtrlAltDel()
    {
        if (closed || reconnecting) return;
        foreach (var (vk, down) in new[] { (0x11, true), (0x12, true), (0x2E, true), (0x2E, false), (0x12, false), (0x11, false) })
            Send(new JsonObject { ["type"] = "key", ["vk"] = vk, ["down"] = down });
    }

    private void ReleaseKeys()
    {
        foreach (var vk in downKeys.ToList()) Send(new JsonObject { ["type"] = "key", ["vk"] = vk, ["down"] = false });
        downKeys.Clear();
    }

    private void ToggleFullscreen()
    {
        fullscreen = !fullscreen;
        if (fullscreen)
        {
            prevState = WindowState;
            WindowState = WindowState.Normal;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowState = WindowState.Maximized;
        }
        else
        {
            WindowStyle = WindowStyle.SingleBorderWindow;
            ResizeMode = ResizeMode.CanResize;
            WindowState = prevState;
        }
    }

    private void Shutdown()
    {
        if (closed) return;
        ReleaseKeys();
        clip?.Dispose();
        audio?.Dispose();
        winKeys?.Dispose();
        try { session.Sender.SendJson(new JsonObject { ["type"] = "bye" }); } catch { }
        closed = true;
        session.Dispose();
    }
}
