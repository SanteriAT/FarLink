using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Etayhteys.Core;

namespace Etayhteys.UI;

public sealed partial class MainWindow
{
    private static readonly (int W, int H)[] Resolutions =
        [(1280, 720), (1600, 900), (1920, 1080), (2560, 1080), (2560, 1440), (3440, 1440), (3840, 2160)];
    private static readonly int[] RefreshRates = [30, 60, 144, 240];

    private string password = "";
    private TextBlock? connectHint;
    private Chip? connectButton;
    /// <summary>Kohdekoneen fyysiset näytöt näyttöluettelon haun jälkeen (null = ei haettu).</summary>
    private List<PhysicalDisplay>? targetDisplays;

    // ================================================================ Yhdistä
    private UIElement ConnectPage()
    {
        var last = client.Last;
        var page = new StackPanel();

        // --- profiilit: tallennetut yhteysasetukset (salasanaa ei tallenneta) ---
        var profileChips = Ui.Chips();
        foreach (var p in client.Profiles)
        {
            var name = p.Name;
            profileChips.Add(Ui.Chip(name, () => LoadProfile(name), activeProfile == name));
        }
        profileChips.Add(Ui.Small(Loc.T("Tallenna nykyiset asetukset…"), () => _ = SaveProfile()));
        if (activeProfile != null) profileChips.Add(Ui.Small(Loc.T("Poista profiili"), DeleteProfile, danger: true));
        page.Children.Add(Ui.Card(Ui.Col(
            Ui.Title(Loc.T("Profiilit"), Loc.T("Tallenna usein käytetyt yhteydet ja lataa ne yhdellä napsautuksella"), 16),
            profileChips)));

        // --- yhteys ---
        var hostField = new Field("Kohdekoneen IP-osoite tai nimi", last.Host);
        var portField = new Field("Portti", last.Port.ToString());
        var pwField = new Field("Salasana", password, password: true);
        hostField.Changed += () => last.Host = hostField.Text.Trim();
        portField.Changed += () => { if (int.TryParse(portField.Text, out var p)) last.Port = p; };
        pwField.Changed += () => password = pwField.Text;
        pwField.Submitted += Connect;
        hostField.Submitted += Connect;

        int refresh = ClientRefreshHz();
        var userField = new Field(Loc.T("Käyttäjätunnus (valinnainen)"), last.User);
        userField.Changed += () => last.User = userField.Text.Trim();
        var fields = new Grid { Margin = new Thickness(0, 14, 0, 0) };
        fields.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        fields.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
        fields.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
        var hostL = Labeled("Kohdekone", hostField);
        var portL = Labeled("Portti", portField);
        Grid.SetColumn(portL, 2);
        fields.Children.Add(hostL);
        fields.Children.Add(portL);

        connectButton = Ui.Primary(connecting ? "Yhdistetään…" : "Yhdistä", Connect);
        connectButton.IsEnabled = !connecting;
        connectHint = Ui.Hint(viewers.Count > 0 ? Loc.F("Etäikkunoita auki: {0}. Lisää näyttöjä voi yhdistää samaan aikaan.", viewers.Count) : "Yhteys muodostetaan vain, jos lähtevä IP-sääntö sallii sen.");

        page.Children.Add(Ui.Card(Ui.Col(
            Ui.Title("Etäyhteys", "Yhdistä toisen koneen virtuaalinäyttöön"),
            fields,
            Labeled(Loc.T("Käyttäjätunnus"), userField).M(0, 10, 0, 0),
            Labeled("Salasana", pwField).M(0, 10, 0, 0),
            connectButton,
            connectHint)));

        // --- virtuaalinäyttö ---
        var resChips = Ui.Chips();
        var customRow = new Grid { Margin = new Thickness(0, 4, 0, 0) };
        bool isCustom = !Resolutions.Contains((last.Width, last.Height));
        var wField = new Field("Leveys", last.Width.ToString());
        var hField = new Field("Korkeus", last.Height.ToString());
        wField.Changed += () => { if (int.TryParse(wField.Text, out var v)) last.Width = v; };
        hField.Changed += () => { if (int.TryParse(hField.Text, out var v)) last.Height = v; };
        customRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        customRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) });
        customRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var x = Ui.Text("×", 16, Glass.TextDim);
        x.HorizontalAlignment = HorizontalAlignment.Center; x.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(x, 1); Grid.SetColumn(hField, 2);
        customRow.Children.Add(wField); customRow.Children.Add(x); customRow.Children.Add(hField);
        customRow.Visibility = isCustom ? Visibility.Visible : Visibility.Collapsed;

        var chipList = new List<Chip>();
        void SelectRes(Chip sel) { foreach (var c in chipList) c.Selected = c == sel; }
        foreach (var (w, h) in Resolutions)
        {
            Chip? chip = null;
            chip = resChips.Add(Ui.Chip($"{w} × {h}", () =>
            {
                last.Width = w; last.Height = h;
                SelectRes(chip!);
                customRow.Visibility = Visibility.Collapsed;
            }, !isCustom && last.Width == w && last.Height == h));
            chipList.Add(chip);
        }
        Chip? own = null;
        own = resChips.Add(Ui.Chip("Oma…", () =>
        {
            SelectRes(own!);
            customRow.Visibility = Visibility.Visible;
            wField.Text = last.Width.ToString(); hField.Text = last.Height.ToString();
            wField.FocusInput();
        }, isCustom));
        chipList.Add(own);

        // virkistystaajuus liukusäätimellä: 24–240 Hz (valmiit tilat toimivat ilman lisäasetuksia, muut vaativat järjestelmänvalvojan)
        var hzSlider = new SliderRow(Loc.T("Virkistystaajuus"), 24, 240, 1, last.Hz, 60, v => $"{v:0} Hz", v => last.Hz = (int)v,
            VirtualDisplay.PresetRates, snapRadius: 5);

        // --- näyttötila: virtuaalinäyttö tai kohdekoneen oma näyttö ---
        var displayChips = Ui.Chips();
        var virtualBlock = Ui.Col(resChips, customRow, hzSlider.M(0, 12, 0, 0));
        virtualBlock.Visibility = last.Virtual ? Visibility.Visible : Visibility.Collapsed;
        Chip? virtChip = null;
        virtChip = displayChips.Add(Ui.Chip("Virtuaalinäyttö", () =>
        {
            last.Virtual = !last.Virtual;
            virtChip!.Selected = last.Virtual;
            virtualBlock.Visibility = last.Virtual ? Visibility.Visible : Visibility.Collapsed;
        }, last.Virtual));
        // kohdekoneen fyysiset näytöt: jokainen valittu näyttö avautuu omaan ikkunaansa
        int shown = 0;
        foreach (var (d, i) in (targetDisplays ?? new()).Select((d, i) => (d, i)))
        {
            Chip? c = null;
            c = displayChips.Add(Ui.Chip(DisplayName(d, i), () =>
            {
                if (last.Displays.Remove(d.Device)) { last.DisplayHints.Remove(d.Device); c!.Selected = false; }
                else { last.Displays.Add(d.Device); last.DisplayHints[d.Device] = Hint(d, i); c!.Selected = true; }
            }, last.Displays.Contains(d.Device)));
            shown++;
        }
        var fetchRow = Ui.Chips();
        fetchRow.Add(Ui.Small(targetDisplays == null ? "Hae kohdekoneen näytöt" : "Päivitä näyttöluettelo", () => _ = LoadDisplays()));
        var physicalHint = Ui.Hint(shown == 0
            ? "Hae kohdekoneen näytöt, jos haluat nähdä ne sellaisenaan. Kohdekoneen palvelimen pitää sallia oman näytön jakaminen."
            : "Valitse kohdekoneen näytöt, jotka haluat nähdä sellaisenaan. Jokainen avautuu omaan ikkunaansa.");

        page.Children.Add(Ui.Card(Ui.Col(
            Ui.Title("Näytöt", "Valitse, mitkä kohdekoneen näytöt ja virtuaalinäyttö avataan"),
            fetchRow,
            displayChips,
            physicalHint,
            virtualBlock,
            new SliderRow("Kuvanopeus", 5, refresh, 5, Math.Min(last.Fps, refresh), 60, v => $"{v:0} fps", v => last.Fps = (int)v),
            new SliderRow("Kuvanlaatu", 30, 100, 5, last.Quality, 70, v => $"{v:0} %", v => last.Quality = (int)v),
            Ui.Hint("Vain muuttuneet kohdat lähetetään, ja laatu laskee hetkellisesti, jos yhteys ei vedä. " +
                    "Valmiit tilat toimivat aina. Muut resoluutiot ja taajuudet vaativat, että kohdekoneen palvelin on käynnissä järjestelmänvalvojana."))));

        var audioToggle = new Toggle(client.Last.Audio);
        audioToggle.Toggled += on => client.Last.Audio = on;
        var clipToggle = new Toggle(client.Last.Clipboard);
        clipToggle.Toggled += on => client.Last.Clipboard = on;
        page.Children.Add(Ui.Card(Ui.Col(
            Ui.Title("Ääni ja leikepöytä", "Toimivat, kun etäyhteys on auki"),
            Ui.Split(Ui.Col(Ui.Text("Kuuntele kohdekoneen ääni", 14, Glass.Text, true),
                            Ui.Text("Ääni toistetaan tässä koneessa. Kohdekoneen omat kaiuttimet toistavat äänen edelleen.", 12.5, Glass.TextDim)), audioToggle).M(0, 4, 0, 0),
            Ui.Split(Ui.Col(Ui.Text("Synkronoi leikepöytä", 14, Glass.Text, true),
                            Ui.Text("Teksti kulkee koneiden välillä molempiin suuntiin", 12.5, Glass.TextDim)), clipToggle).M(0, 16, 0, 0))));

        // --- herätys (Wake-on-LAN): kohdekone voidaan herättää ennen yhdistämistä ---
        var macField = new Field(Loc.T("MAC-osoite, esim. AA:BB:CC:DD:EE:FF"), client.WakeMacs.GetValueOrDefault(last.Host) ?? "");
        var wakeHint = Ui.Hint(Loc.T("Jos kohdekone on sammutettu, se voidaan herättää lähiverkon kautta. Herätys täytyy sallia kohdekoneen BIOS/UEFI- ja verkkokorttiasetuksissa."));
        var wakeRow = Ui.Chips();
        wakeRow.Add(Ui.Small(Loc.T("Herätä kone"), () => WakeTarget(macField.Text, wakeHint)));
        page.Children.Add(Ui.Card(Ui.Col(
            Ui.Title(Loc.T("Herätys (Wake-on-LAN)"), Loc.T("Herätä kohdekone ennen yhdistämistä"), 16),
            Labeled(Loc.T("MAC-osoite"), macField).M(0, 10, 0, 0),
            wakeRow,
            wakeHint)));

        return page;
    }

    /// <summary>Tämän koneen näytön virkistystaajuus: kuvanopeuden enimmäismäärä (vähintään 60, enintään 240).</summary>
    private static int ClientRefreshHz()
    {
        IntPtr dc = GetDC(IntPtr.Zero);
        try { return Math.Clamp(GetDeviceCaps(dc, 116), 60, HostServer.MaxFpsLimit); } // 116 = VREFRESH
        finally { ReleaseDC(IntPtr.Zero, dc); }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hwnd);
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
    [System.Runtime.InteropServices.DllImport("gdi32.dll")] private static extern int GetDeviceCaps(IntPtr dc, int index);

    /// <summary>Profiili, jonka asetukset ovat tällä hetkellä käytössä (null = ei mikään).</summary>
    private string? activeProfile;

    private void LoadProfile(string name)
    {
        var p = client.Profiles.FirstOrDefault(x => x.Name == name);
        if (p == null) return;
        client.Last = CloneLast(p.Settings);
        activeProfile = name;
        client.Save();
        ShowTab(0, false);
    }

    private async Task SaveProfile()
    {
        var nameField = new Field(Loc.T("Profiilin nimi"), activeProfile ?? "");
        var r = await dialogs.Show(Loc.T("Tallenna profiili"), Loc.T("Salasanaa ei tallenneta profiiliin."), nameField, Loc.T("Peruuta"), Loc.T("Tallenna"));
        if (r != 1) return;
        var name = nameField.Text.Trim();
        if (name.Length == 0) { await Error(Loc.T("Profiilin nimi puuttuu"), Loc.T("Anna profiilille nimi.")); return; }
        client.Profiles.RemoveAll(p => p.Name == name);
        client.Profiles.Add(new ConnectionProfile { Name = name, Settings = CloneLast(client.Last) });
        activeProfile = name;
        client.Save();
        ShowTab(0, false);
    }

    private void DeleteProfile()
    {
        if (activeProfile == null) return;
        client.Profiles.RemoveAll(p => p.Name == activeProfile);
        activeProfile = null;
        client.Save();
        ShowTab(0, false);
    }

    private static LastConnection CloneLast(LastConnection s) => new()
    {
        Host = s.Host, Port = s.Port, Width = s.Width, Height = s.Height, Hz = s.Hz, Fps = s.Fps, Quality = s.Quality,
        Virtual = s.Virtual, Displays = s.Displays.ToList(), Audio = s.Audio, Clipboard = s.Clipboard, User = s.User,
    };

    /// <summary>Lähettää herätyspaketin kohdekoneelle ja muistaa sen MAC-osoitteen kohdekoneen osoitteen mukaan.</summary>
    private async void WakeTarget(string text, TextBlock hint)
    {
        var last = client.Last;
        if (string.IsNullOrWhiteSpace(last.Host)) { await Error(Loc.T("Kohdekone puuttuu"), Loc.T("Anna kohdekoneen IP-osoite tai nimi.")); return; }
        try
        {
            var mac = WakeOnLan.ParseMac(text);
            client.WakeMacs[last.Host] = text.Trim();
            client.Save();
            await Task.Run(() => WakeOnLan.Send(mac));
            hint.Text = Loc.T("Herätyspaketti lähetetty. Odota hetki ja yhdistä.");
            hint.Foreground = Glass.B(Glass.Ok);
        }
        catch (FormatException e)
        {
            await Error(Loc.T("Virheellinen MAC-osoite"), e.Message);
        }
        catch (Exception e)
        {
            await Error(Loc.T("Herätyspaketin lähetys epäonnistui"), e.Message);
        }
    }

    private async void Connect()
    {
        if (connecting) return;
        var last = client.Last;
        if (string.IsNullOrWhiteSpace(last.Host)) { await Error("Kohdekone puuttuu", "Anna kohdekoneen IP-osoite tai nimi."); return; }
        if (last.Port is < 1 or > 65535) { await Error("Virheellinen portti", "Portin pitää olla 1–65535."); return; }
        if (!last.Virtual && last.Displays.Count == 0) { await Error("Ei näyttöä valittuna", "Valitse vähintään yksi näyttö tai virtuaalinäyttö."); return; }
        if (last.Virtual && (last.Width is < 320 or > 7680 || last.Height is < 240 or > 4320))
        { await Error("Virheellinen resoluutio", "Leveys 320–7680 ja korkeus 240–4320."); return; }
        if (password.Length == 0) { await Error("Salasana puuttuu", "Anna palvelimelle asetettu yhteyssalasana."); return; }
        client.Save();

        connecting = true;
        connectButton!.Label = "Yhdistetään…";
        connectButton.IsEnabled = false;
        connectHint!.Text = Loc.F("Yhdistetään {0}:{1}…", last.Host, last.Port);
        connectHint.Foreground = Glass.B(Glass.TextDim);

        string pw = password, hostName = last.Host;
        int port = last.Port;
        try
        {
            // Kohdekoneen näytöt haetaan ennen yhdistämistä: Windows voi vaihtaa näyttöjen laitenimiä
            // (esim. \\.\DISPLAY1 → \\.\DISPLAY3), joten valitut näytöt tunnistetaan sijainnin ja koon perusteella.
            if (last.Displays.Count > 0)
            {
                List<PhysicalDisplay>? current = null;
                try
                {
                    var probe = await Task.Run(() => ClientConnection.Connect(client, hostName, port, pw,
                        new ConnectRequest(0, 0, 60, 30, 70, ListOnly: true, User: last.User), ConfirmFingerprint));
                    current = probe.Displays;
                    probe.Dispose();
                }
                catch { /* esim. vanha palvelin: yritetään tallennetuilla nimillä, palvelin kertoo virheen */ }
                if (current != null)
                {
                    targetDisplays = current;
                    var missing = ResolveDisplays(last, current);
                    client.Save();
                    if (missing.Count > 0)
                        await Error("Näyttöä ei löytynyt",
                            Loc.F("Kohdekoneella ei enää ole kaikkia valittuja näyttöjä ({0}). Valitse näytöt uudelleen Näytöt-kohdasta.", string.Join(", ", missing)));
                    if (last.Displays.Count == 0 && !last.Virtual) return;
                }
            }

            // Yksi yhteys per näyttö. Ääni ja leikepöytä vain ensimmäiseen yhteyteen.
            var plans = new List<(ConnectRequest Req, string Label)>();
            bool first = true;
            foreach (var dev in last.Displays.ToList())
            {
                int idx = targetDisplays?.FindIndex(d => d.Device == dev) ?? -1;
                string label = idx >= 0 ? DisplayName(targetDisplays![idx], idx) : dev;
                plans.Add((new ConnectRequest(0, 0, last.Hz, last.Fps, last.Quality, true, first && last.Audio, first && last.Clipboard, dev, User: last.User), label));
                first = false;
            }
            if (last.Virtual)
                plans.Add((new ConnectRequest(last.Width, last.Height, last.Hz, last.Fps, last.Quality, false, first && last.Audio, first && last.Clipboard, User: last.User), "Virtuaalinäyttö"));

            foreach (var (req, label) in plans)
            {
                try
                {
                    var session = await Task.Run(() => ClientConnection.Connect(client, hostName, port, pw, req, ConfirmFingerprint));
                    session.Label = label;
                    OpenViewer(session, () => ClientConnection.Connect(client, hostName, port, pw, req, ConfirmFingerprint));
                    if (connectHint != null) { connectHint.Text = Loc.F("Yhdistetty: {0} ({1}).", label, session.Route); }
                }
                catch (Exception e)
                {
                    if (connectHint != null) { connectHint.Text = e.Message; connectHint.Foreground = Glass.B(Glass.Error); }
                    await Error(Loc.F("Yhteys epäonnistui: {0}", label), e.Message);
                }
            }
        }
        finally
        {
            connecting = false;
            if (connectButton != null) { connectButton.Label = "Yhdistä"; connectButton.IsEnabled = true; }
            ShowTab(0, false);
        }
    }

    /// <summary>Kysyy käyttäjältä uuden palvelimen hyväksyntää. Kutsutaan taustasäikeestä.</summary>
    private bool ConfirmFingerprint(string key, string fp) =>
        Dispatcher.Invoke(() => dialogs.Show("Uusi palvelin",
            Loc.F("Ensimmäinen yhteys palvelimeen {0}. Vertaa sormenjälkeä palvelimen Palvelin-välilehdellä näkyvään:\n\n{1}\n{2}", key, fp[..47], fp[48..]),
            null, "Peruuta", "Luota palvelimeen")).GetAwaiter().GetResult() == 1;

    private static DisplayHint Hint(PhysicalDisplay d, int index) =>
        new() { X = d.Rect.X, Y = d.Rect.Y, W = d.Rect.W, H = d.Rect.H, Primary = d.Primary, Index = index };

    /// <summary>
    /// Vastaa tallennetut näyttövalinnat kohdekoneen nykyisiin näyttöihin. Laitenimi kelpaa sellaisenaan, jos se on yhä
    /// olemassa; muuten näyttö tunnistetaan sijainnin ja koon, ensisijaisuuden, koon tai järjestyksen perusteella.
    /// Päivittää valinnat ja tunnistetiedot. Palauttaa näytöt, joita ei löytynyt.
    /// </summary>
    internal static List<string> ResolveDisplays(LastConnection last, List<PhysicalDisplay> current)
    {
        var missing = new List<string>();
        var result = new List<string>();
        string? Find(Func<PhysicalDisplay, bool> pred)
        {
            var hits = current.Where(pred).Where(d => !result.Contains(d.Device)).ToList();
            return hits.Count == 1 ? hits[0].Device : null; // vain yksiselitteinen osuma
        }
        foreach (var dev in last.Displays)
        {
            string? match = current.Any(d => d.Device == dev) ? dev : null;
            if (match == null && last.DisplayHints.TryGetValue(dev, out var h))
            {
                var rect = new ScreenRect(h.X, h.Y, h.W, h.H);
                match = Find(d => d.Rect == rect)
                     ?? (h.Primary ? Find(d => d.Primary) : null)
                     ?? Find(d => d.Rect.W == h.W && d.Rect.H == h.H)
                     ?? (h.Index >= 0 && h.Index < current.Count && !result.Contains(current[h.Index].Device) ? current[h.Index].Device : null);
            }
            if (match == null && current.Count == 1) match = current[0].Device; // kohdekoneella on vain yksi näyttö
            if (match == null) { missing.Add(dev); continue; }
            if (!result.Contains(match)) result.Add(match);
        }
        last.Displays = result;
        last.DisplayHints = result.ToDictionary(dev => dev, dev =>
        {
            int i = current.FindIndex(d => d.Device == dev);
            return Hint(current[i], i);
        });
        return missing;
    }

    private static string DisplayName(PhysicalDisplay d, int i) =>
        Loc.F("Näyttö {0} · {1}×{2}{3}", i + 1, d.Rect.W, d.Rect.H, d.Primary ? Loc.T(" (ensisijainen)") : "");

    /// <summary>Hakee kohdekoneen fyysisten näyttöjen luettelon yhdellä lyhyellä yhteydellä.</summary>
    private async Task LoadDisplays()
    {
        var last = client.Last;
        if (string.IsNullOrWhiteSpace(last.Host)) { await Error("Kohdekone puuttuu", "Anna kohdekoneen IP-osoite tai nimi."); return; }
        if (password.Length == 0) { await Error("Salasana puuttuu", "Anna palvelimelle asetettu yhteyssalasana."); return; }
        string pw = password, hostName = last.Host;
        int port = last.Port;
        try
        {
            var probe = await Task.Run(() => ClientConnection.Connect(client, hostName, port, pw,
                new ConnectRequest(0, 0, 60, 30, 70, ListOnly: true, User: last.User), ConfirmFingerprint));
            targetDisplays = probe.Displays ?? new();
            probe.Dispose();
            ResolveDisplays(last, targetDisplays); // valinnat säilyvät, vaikka laitenimet olisivat vaihtuneet
            client.Save();
        }
        catch (Exception e)
        {
            await Error("Näyttöluettelo ei onnistunut", e.Message);
            return;
        }
        ShowTab(0, false);
    }

    private void OpenViewer(RemoteSession session, Func<RemoteSession>? reconnect = null)
    {
        var viewer = new ViewerWindow(session, client.Last.Fps, client.Last.Quality, viewers.Count, reconnect);
        viewers.Add(viewer);
        viewer.Closed += (_, _) =>
        {
            viewers.Remove(viewer);
            UpdateStatus();
            if (tab == 0) ShowTab(0, false);
            Activate();
        };
        viewer.Show();
        UpdateStatus();
    }
    // ================================================================ Säännöt
    private UIElement RulesPage()
    {
        var page = new StackPanel();
        page.Children.Add(RuleCard("Lähtevät yhteydet", "Tämä kone asiakkaana: mistä omasta osoitteesta mihin kohteeseen saa yhdistää",
            client.Rules, ownIsSource: true, () => client.Save()));
        page.Children.Add(RuleCard("Saapuvat yhteydet", "Tämä kone palvelimena: mistä osoitteista tämän koneen mihin osoitteisiin saa yhdistää",
            server.Rules, ownIsSource: false, () => { server.Save(); if (host.Running) host.UpdateRules(server.Rules); }));
        page.Children.Add(Ui.Card(Ui.Col(
            Ui.Title("Näin säännöt toimivat", null, 16),
            Ui.Hint("Jokainen yhteys tarkistetaan parina lähde-IP → kohde-IP. Kumpikin voi olla yksittäinen osoite (192.168.1.20), " +
                    "verkko (192.168.1.0/24) tai osoiteväli (10.0.0.0-10.0.0.128). Jos sääntöjä ei ole, kaikki yhteydet estetään.\n\n" +
                    "Asiakas sitoo yhteyden sallittuun lähdeosoitteeseen, ja palvelin katkaisee kielletyt yhteydet ennen salauksen avaamista."))));
        return page;
    }

    private Border RuleCard(string title, string sub, List<RuleEntry> rules, bool ownIsSource, Action save)
    {
        var list = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
        var srcField = new Field(ownIsSource ? "Oma IP, esim. 192.168.1.20" : "Asiakkaan IP tai verkko", mono: true);
        var dstField = new Field(ownIsSource ? "Kohdekoneen IP" : "Tämän koneen IP", mono: true);
        var error = Ui.Text("", 12.5, Glass.Error);
        error.Visibility = Visibility.Collapsed;
        error.Margin = new Thickness(2, 8, 0, 0);

        void Refresh()
        {
            list.Children.Clear();
            if (rules.Count == 0)
            {
                var empty = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
                empty.Children.Add(Ui.Dot(Glass.Warn).M(0, 0, 10, 0));
                empty.Children.Add(Ui.Text("Ei sääntöjä – kaikki yhteydet estetään", 13.5, Glass.TextDim));
                list.Children.Add(empty);
                return;
            }
            foreach (var r in rules.ToList())
            {
                string text;
                try { IpRules.Parse([r]); text = $"{r.From}  →  {r.To}"; } catch { text = Loc.F("{0} → {1} (virheellinen)", r.From, r.To); }
                var t = Ui.Text(text, 14, Glass.Text, true);
                t.FontFamily = Ui.Mono;
                t.VerticalAlignment = VerticalAlignment.Center;
                var row = Ui.Split(t, Ui.Small("Poista", () => { rules.Remove(r); save(); Refresh(); }, danger: true));
                row.Margin = new Thickness(0, 10, 0, 0);
                list.Children.Add(row);
            }
        }
        Refresh();

        void AddRule()
        {
            try
            {
                var entry = new RuleEntry { From = srcField.Text.Trim(), To = dstField.Text.Trim() };
                IpRules.Parse([entry]); // tarkistaa muodon ja heittää virheen, jos sääntö on virheellinen
                entry.From = IpRules.NormalizeSpec(entry.From);
                entry.To = IpRules.NormalizeSpec(entry.To);
                if (rules.Any(x => x.From == entry.From && x.To == entry.To)) throw new FormatException("Sääntö on jo listassa.");
                rules.Add(entry);
                save();
                srcField.Text = ""; dstField.Text = "";
                error.Visibility = Visibility.Collapsed;
                Refresh();
            }
            catch (FormatException e)
            {
                error.Text = e.Message.Replace("Sääntö #1: ", "");
                error.Visibility = Visibility.Visible;
            }
        }
        dstField.Submitted += AddRule;
        srcField.Submitted += () => dstField.FocusInput();

        var inputs = new Grid { Margin = new Thickness(0, 16, 0, 0) };
        inputs.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        inputs.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
        inputs.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var arrow = Ui.Text("→", 16, Glass.TextDim);
        arrow.HorizontalAlignment = HorizontalAlignment.Center;
        arrow.VerticalAlignment = VerticalAlignment.Bottom;
        arrow.Margin = new Thickness(0, 0, 0, 10);
        var srcL = Labeled("Lähde", srcField);
        var dstL = Labeled("Kohde", dstField);
        Grid.SetColumn(arrow, 1); Grid.SetColumn(dstL, 2);
        inputs.Children.Add(srcL); inputs.Children.Add(arrow); inputs.Children.Add(dstL);

        var own = Ui.Chips();
        var ownField = ownIsSource ? srcField : dstField;
        foreach (var ip in IpRules.LocalAddresses())
            own.Add(Ui.Small(ip, () => { ownField.Text = ip; }));
        var addRow = Ui.Split(Ui.Col(Ui.Caption("Tämän koneen osoitteet").M(2, 12, 0, -6), own),
                              Ui.Chip("Lisää sääntö", AddRule, true));

        return Ui.Card(Ui.Col(Ui.Title(title, sub), list, inputs, error, addRow));
    }

    // ================================================================ Asetukset
    private UIElement SettingsPage()
    {
        var page = new StackPanel();

        // --- kieli: vaihto on heti voimassa ---
        var langChips = Ui.Chips();
        for (int i = 0; i < Loc.Languages.Length; i++)
        {
            var code = Loc.Languages[i];
            langChips.Add(Ui.Chip(Loc.Names[i], () =>
            {
                if (Loc.Lang == code) return;
                Loc.Lang = code;
                uiSettings.Language = code;
                try { uiSettings.Save(); } catch { /* ei kriittinen */ }
                Rebuild();
            }, Loc.Lang == code));
        }
        page.Children.Add(Ui.Card(Ui.Col(
            Ui.Title("Kieli", "Kielen vaihto on heti voimassa.", 16),
            langChips)));

        page.Children.Add(Ui.Card(Ui.Col(
            Ui.Title("Väriteema", null, 16),
            ThemePicker.Build(Glass.Theme, t =>
            {
                uiSettings.Theme = t.Id;
                uiSettings.Save();
                Glass.Apply(t);
                Rebuild();
            }))));

        var trayToggle = new Toggle(uiSettings.CloseToTray);
        trayToggle.Toggled += on =>
        {
            uiSettings.CloseToTray = on;
            uiSettings.Save();
            EnableTray(on);
        };
        page.Children.Add(Ui.Card(Ui.Col(
            Ui.Title("Ikkunan sulkeminen", null, 16),
            Ui.Split(Ui.Col(Ui.Text("Pienennä ilmoitusalueelle", 14, Glass.Text, true),
                            Ui.Text("Rasti piilottaa ikkunan tehtäväpalkin ilmoitusalueelle, ja ohjelma sekä palvelin jatkavat taustalla. " +
                                    "Avaa ikkuna kuvaketta napsauttamalla ja sulje ohjelma kuvakkeen valikosta. " +
                                    "Pois päältä: rasti sulkee ohjelman.", 12.5, Glass.TextDim)), trayToggle).M(0, 12, 0, 0))));

        var known = Store.Load<Dictionary<string, string>>(ClientConnection.KnownHostsFile);
        var knownList = new StackPanel();
        if (known.Count == 0) knownList.Children.Add(Ui.Hint("Ei vielä tunnettuja palvelimia."));
        foreach (var (key, fp) in known)
        {
            var col = Ui.Col(Ui.Text(key, 14, Glass.Text, true), Ui.Text(Security.Pretty(fp)[..23] + "…", 11.5, Glass.TextFaint));
            ((TextBlock)col.Children[1]).FontFamily = Ui.Mono;
            var row = Ui.Split(col, Ui.Small("Unohda", () =>
            {
                known.Remove(key);
                Store.Save(ClientConnection.KnownHostsFile, known);
                ShowTab(4, false);
            }, danger: true));
            row.Margin = new Thickness(0, 12, 0, 0);
            knownList.Children.Add(row);
        }
        page.Children.Add(Ui.Card(Ui.Col(
            Ui.Title("Tunnetut palvelimet", "Varmenteet, jotka on hyväksytty ensimmäisellä yhteydellä", 16),
            knownList)));

        page.Children.Add(UpdatesCard());

        var folder = Ui.Small("Avaa asetuskansio", () => Process.Start(new ProcessStartInfo(Store.DataDir) { UseShellExecute = true }));
        page.Children.Add(Ui.Card(Ui.Col(
            Ui.Title("Tietoja", $"{Program.AppName} {Program.Version}", 16),
            Ui.Hint("Luo kohdekoneelle virtuaalinäytön valitulla resoluutiolla ja välittää sen kuvan salatusti. " +
                    "Yhteydet sallitaan vain määritellyistä IP-osoitteista määriteltyihin IP-osoitteisiin.\n\n" +
                    "Virtuaalinäyttö: Parsec Virtual Display Driver (github.com/nomi-san/parsec-vdd)."),
            new WrapPanel { Margin = new Thickness(0, 14, 0, 0), Children = { folder } })));

        page.Children.Add(Ui.DangerButton(host.Running ? "Pysäytä palvelin ja sulje" : "Sulje ohjelma", () =>
        {
            closingConfirmed = true;
            host.Stop();
            Close();
        }));
        return page;
    }
}

/// <summary>Segmenttivalinta: tasaleveät sirut 6 px välein.</summary>
public sealed class UniformGrid6 : Grid
{
    public void Add(UIElement e)
    {
        if (Children.Count > 0) ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
        ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        SetColumn(e, ColumnDefinitions.Count - 1);
        Children.Add(e);
    }
}
