using System.Security.Principal;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Etayhteys.Core;

namespace Etayhteys.UI;

/// <summary>Pääikkuna: otsikkorivi, sivut ja kelluva välilehtipalkki (GlassScaffold).</summary>
public sealed partial class MainWindow : Window
{
    private static readonly (string Glyph, string Name)[] TabItems =
    [
        ("", "Yhdistä"),
        ("", "Säännöt"),
        ("", "Palvelin"),
        ("", "Käyttäjät"),
        ("", "Asetukset"),
    ];

    private readonly ClientSettings client = ClientSettings.Load();
    private readonly ServerSettings server = ServerSettings.Load();
    private readonly UiSettings uiSettings = UiSettings.Load();
    private readonly HostServer host;
    private readonly List<string> log = new();
    private readonly bool isAdmin = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);

    private int tab;
    private DialogHost dialogs = null!;
    private StatusChip status = null!;
    private Border pageHost = null!;
    private Action? refreshServerPage;
    /// <summary>Auki olevat etäikkunat: yksi per jaettu näyttö.</summary>
    private readonly List<ViewerWindow> viewers = new();
    private bool connecting;

    public MainWindow(bool startServer, bool testDisplay)
    {
        Loc.Lang = Loc.IsSupported(uiSettings.Language) ? uiSettings.Language! : Loc.Default();
        Title = $"{Program.AppName} {Program.Version}";
        AllowsTransparency = true; // pyöristetyt kulmat: kehys piirretään itse
        // oma yläpalkki (FolderLink-tyyli): ei Windowsin otsikkopalkkia, ikkunan kokoa ja sulkemista hallitaan omilla napeilla
        WindowStyle = WindowStyle.None;
        System.Windows.Shell.WindowChrome.SetWindowChrome(this, new System.Windows.Shell.WindowChrome
        {
            CaptionHeight = 70, ResizeBorderThickness = new Thickness(6), GlassFrameThickness = new Thickness(0), UseAeroCaptionButtons = false,
        });
        // Mitoitettu Full HD -näytölle (100 %: työalue n. 1920 × 1032). Suuremmilla skaalauksilla
        // WindowFit pienentää ikkunan näytön työalueeseen; sisältö vierii.
        Width = DefaultWidth; Height = DefaultHeight;
        MinWidth = 420; MinHeight = 480;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Background = Brushes.Transparent;
        try { Icon = BitmapFrame.Create(new Uri("pack://application:,,,/Assets/app.ico")); } catch { /* ei kuvaketta */ }
        UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);

        host = new HostServer { UseExistingDisplay = testDisplay };
        host.Log += line => Dispatcher.BeginInvoke(() =>
        {
            log.Add(line);
            if (log.Count > 300) log.RemoveRange(0, log.Count - 300);
            if (tab == 2) refreshServerPage?.Invoke();
        });
        host.StateChanged += () => Dispatcher.BeginInvoke(() => { UpdateStatus(); if (tab == 2) refreshServerPage?.Invoke(); });

        SourceInitialized += (_, _) => ApplyPlacement();
        // toinen kierros, kun ikkuna on jo oikealla näytöllä ja sen DPI on käytössä
        Loaded += (_, _) => { ApplyPlacement(); if (uiSettings.Window?.Maximized == true) WindowState = WindowState.Maximized; };
        // Jos ikkuna siirtyy sijoittelussa toisen skaalauksen näytölle, Windows skaalaa sen koon jälkikäteen:
        // ensimmäiseen piirtoon asti sijoittelu tehdään uudelleen, sen jälkeen vain varmistetaan näkyvyys.
        DpiChanged += (_, _) => Dispatcher.BeginInvoke(() =>
        {
            if (!placed) ApplyPlacement(); else WindowFit.EnsureVisible(this);
        }, System.Windows.Threading.DispatcherPriority.Background);
        ContentRendered += (_, _) => Dispatcher.BeginInvoke(() => placed = true, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        LocationChanged += (_, _) => RememberNormalRect();
        SizeChanged += (_, _) => RememberNormalRect();
        Closing += OnClosing;
        if (int.TryParse(Environment.GetEnvironmentVariable("ETAYHTEYS_TAB"), out var t0)) tab = Math.Clamp(t0, 0, TabItems.Length - 1);
        Build();

        // tilarivi päivittyy sekunnin välein: kuvanopeus ja viive näkyvät, kun etäikkuna on auki
        var statusTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        statusTimer.Tick += (_, _) => { if (viewers.Count > 0) UpdateStatus(); };
        statusTimer.Start();
        if (uiSettings.CloseToTray) EnableTray(true);
        if (startServer || server.AutoStart)
        {
            if (startServer) tab = 2;
            // ei Loaded-tapahtumaa: ikkuna voi käynnistyä piilotettuna ilmoitusalueelle
            Dispatcher.BeginInvoke(() => { StartServer(quiet: true); ShowTab(tab, false); }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }
        Application.Current.SessionEnding += (_, _) => { closingConfirmed = true; host.Stop(); };
        StartUpdateChecks();
    }

    // ------------------------------------------------------------ ilmoitusalue
    private TrayIcon? tray;

    private void EnableTray(bool on)
    {
        if (on && tray == null)
        {
            tray = new TrayIcon(TrayTooltip());
            tray.Activated += ShowFromTray;
            tray.MenuRequested += (x, y) =>
            {
                var (color, text) = StatusText();
                new TrayMenu(x, y, text, color, host.Running, ShowFromTray,
                    on => { if (on) StartServer(); else host.Stop(); }, ExitApp).Show();
            };
        }
        else if (!on && tray != null)
        {
            tray.Dispose();
            tray = null;
        }
    }

    private string TrayTooltip() => $"{Program.AppName} {Program.Version} – {StatusText().Text}";

    /// <summary>Palauttaa ikkunan ilmoitusalueelta (myös toisen käynnistyksen pyynnöstä).</summary>
    public void ShowFromTray()
    {
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        Topmost = true; Topmost = false; // tuo varmasti eteen
        Focus();
    }

    private void HideToTray()
    {
        EnableTray(true);
        SavePlacement();
        Hide();
        if (!uiSettings.TrayHintShown)
        {
            uiSettings.TrayHintShown = true;
            try { uiSettings.Save(); } catch { }
            tray?.Notify(Program.AppName, Loc.T("Ohjelma jatkaa toimintaansa ilmoitusalueella. Sulje se kokonaan kuvakkeen valikosta tai vaihda toimintaa Asetuksista."));
        }
    }

    /// <summary>Sulkee ohjelman kokonaan (ilmoitusalueen valikko, Asetukset-sivun painike).</summary>
    private void ExitApp()
    {
        exiting = true;
        if (host.Running && !IsVisible) ShowFromTray(); // vahvistusikkuna näkyy pääikkunassa
        Close();
    }

    private bool exiting;

    // ------------------------------------------------------------------ runko
    private void Build()
    {
        var root = new Grid();
        root.Children.Add(new GlassBackground());

        var shell = new Grid { Margin = new Thickness(30, 16, 20, 16), MaxWidth = 900 };
        shell.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        shell.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        shell.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var title = new TextBlock
        {
            Text = Loc.T("Etäyhteys"), FontFamily = Ui.Display, FontSize = 30, FontWeight = FontWeights.SemiBold, Foreground = Ui.TitleBrush(),
        };
        var subtitle = Ui.Text("Virtuaalinäyttö · IP-rajattu · salattu", 13, Glass.TextDim);
        status = new StatusChip(() => ShowTab(2));
        System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(status, true);
        var header = Ui.Split(Ui.Col(title.M(0, 6, 0, 0), subtitle), Ui.Col(CaptionBar(), status.M(0, 10, 0, 0)));
        shell.Children.Add(header);

        pageHost = new Border { Margin = new Thickness(0, 20, 0, 14) };
        Grid.SetRow(pageHost, 1);
        shell.Children.Add(pageHost);

        var tabs = new TabBar(TabItems, tab);
        tabs.Selected += i => ShowTab(i);
        Grid.SetRow(tabs, 2);
        shell.Children.Add(tabs);

        root.Children.Add(shell);
        dialogs = new DialogHost();
        root.Children.Add(dialogs);
        frame.Child = root;
        Content = frame;
        tabsBar = tabs;
        ShowTab(tab, false);
        UpdateStatus();
    }

    private TabBar? tabsBar;
    private Border frame = new() { ClipToBounds = true, CornerRadius = new CornerRadius(64) };

    private void ShowTab(int i, bool animate = true)
    {
        tab = i;
        tabsBar?.Select(i);
        refreshServerPage = null;
        UIElement page = i switch
        {
            0 => ConnectPage(),
            1 => RulesPage(),
            2 => ServerPage(),
            3 => UsersPage(),
            _ => SettingsPage(),
        };
        var sv = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = new Border { Margin = new Thickness(0, 0, 12, 0), Child = page }, Focusable = false, PanningMode = PanningMode.VerticalOnly,
        };
        SlimScroll.Apply(sv);
        pageHost.Child = sv;
        if (animate) Ui.FadeIn(sv);
    }

    private (Color Color, string Text) StatusText() =>
        viewers.Count > 0 ? (viewers[0].IsReconnecting ? Glass.Warn : Glass.Ok, viewers.Count == 1 ? Loc.F("Yhdistetty · {0}", viewers[0].StatusLine) : Loc.F("Yhdistetty · {0} näyttöä", viewers.Count))
        : host.SessionInfo != null ? (Glass.Warn, Loc.T("Istunto käynnissä"))
        : host.Running ? (Glass.Ok, Loc.T("Palvelin päällä"))
        : serviceActive ? (Glass.Ok, Loc.T("Palvelu jakaa tämän koneen"))
        : (Glass.Stopped, Loc.T("Valmis"));

    private void UpdateStatus()
    {
        var (c, t) = StatusText();
        status.Set(c, t);
        tray?.SetTooltip(TrayTooltip());
    }

    private void Rebuild()
    {
        Background = Brushes.Transparent;
        Program.StyleTitleBar(this, roundCorners: false);
        Build();
    }

    public const double DefaultWidth = 600, DefaultHeight = 880;
    private WindowFit.RECT? normalRect;
    private bool placed;

    /// <summary>Palauttaa tallennetun paikan, jos se on yhä jollakin näytöllä; muuten keskittää hiiren näytölle.</summary>
    private void ApplyPlacement()
    {
        if (uiSettings.Window is { } s && s.Right > s.Left && s.Bottom > s.Top)
        {
            var r = new WindowFit.RECT { Left = s.Left, Top = s.Top, Right = s.Right, Bottom = s.Bottom };
            if (WindowFit.ForRect(r) is { } m)
            {
                WindowFit.Place(this, m, (s.Right - s.Left) / m.Scale, (s.Bottom - s.Top) / m.Scale, r);
                return;
            }
        }
        WindowFit.Place(this, WindowFit.AtCursor(), DefaultWidth, DefaultHeight);
    }

    private void RememberNormalRect()
    {
        if (WindowState == WindowState.Normal && IsLoaded) normalRect = WindowFit.WindowRect(this);
    }

    private void SavePlacement()
    {
        if (normalRect is not { } r) return;
        uiSettings.Window = new WindowPlacement
        {
            Left = r.Left, Top = r.Top, Right = r.Right, Bottom = r.Bottom, Maximized = WindowState == WindowState.Maximized,
        };
        try { uiSettings.Save(); } catch { /* ei kriittinen */ }
    }

    private async void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (closingConfirmed || (!host.Running && (exiting || !uiSettings.CloseToTray)))
        {
            SavePlacement();
            tray?.Dispose();
            tray = null;
            return;
        }
        if (!exiting && uiSettings.CloseToTray)
        {
            e.Cancel = true; // rasti pienentää ilmoitusalueelle
            HideToTray();
            return;
        }
        e.Cancel = true;
        exiting = false;
        var r = await dialogs.Show("Suljetaanko ohjelma?",
            host.SessionInfo != null ? "Palvelimella on käynnissä istunto. Sulkeminen katkaisee sen ja poistaa virtuaalinäytön."
                                     : "Palvelin pysähtyy, eikä tähän koneeseen voi enää yhdistää.",
            null, "Peruuta", "Sulje");
        if (r == 1)
        {
            closingConfirmed = true;
            host.Stop();
            Close();
        }
    }

    private bool closingConfirmed;

    // ------------------------------------------------------------- apurit
    private static Grid Labeled(string caption, FrameworkElement field)
    {
        var g = new Grid();
        g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        g.Children.Add(Ui.Caption(caption));
        Grid.SetRow(field, 1);
        g.Children.Add(field);
        return g;
    }

    private Task Error(string title, string msg) => dialogs.Message(title, msg);
}
