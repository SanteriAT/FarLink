using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using Etayhteys.Core;

namespace Etayhteys.UI;

public sealed partial class MainWindow
{
    private int? driverVersion;
    private bool driverProbed;
    /// <summary>FarLink-palvelu on käynnissä: se jakaa koneen, eikä ohjelman omaa palvelinta käynnistetä.</summary>
    private bool serviceActive = WinService.IsActive();

    // ================================================================ Palvelin
    private UIElement ServerPage()
    {
        if (!driverProbed) { driverVersion = ParsecVdd.Probe(); driverProbed = true; }
        var svcState = WinService.Query();
        serviceActive = svcState is WinService.State.Running or WinService.State.Starting;
        var page = new StackPanel();

        // --- pääkytkin ---
        var mainCard = new StackPanel();
        var toggle = new Toggle(host.Running || serviceActive) { IsEnabled = !serviceActive };
        toggle.Toggled += on => { if (on) StartServer(); else host.Stop(); };
        var title = Ui.Title("Jaa tämä kone",
            serviceActive ? Loc.F("Päällä · FarLink-palvelu kuuntelee porttia {0}", server.Port)
            : host.Running ? Loc.F("Päällä · kuunnellaan {0}", host.Endpoint) : "Pois päältä · tähän koneeseen ei voi yhdistää");
        mainCard.Children.Add(Ui.Split(title, toggle));
        if (host.SessionInfo is { } info)
            mainCard.Children.Add(Ui.StatusRow(Glass.Warn, "Istunto käynnissä", info, Ui.Small("Katkaise", host.Disconnect, danger: true)));
        page.Children.Add(Ui.Card(mainCard));

        // --- Windows-palvelu ---
        page.Children.Add(ServiceCard(svcState));

        // --- tila ---
        var state = new StackPanel();
        state.Children.Add(Ui.Title("Tila", null, 16));
        state.Children.Add(driverVersion is { } v
            ? Ui.StatusRow(Glass.Ok, "Virtuaalinäyttöajuri", Loc.F("Parsec VDD 0.{0}", v))
            : Ui.StatusRow(Glass.Error, "Virtuaalinäyttöajuri puuttuu", "Asenna Parsec Virtual Display Driver",
                Ui.Small("Asenna ajuri", () => _ = DriverGuide())));
        state.Children.Add(isAdmin
            ? Ui.StatusRow(Glass.Ok, "Järjestelmänvalvoja", "Kaikki resoluutiot ja ikkunat käytettävissä")
            : Ui.StatusRow(Glass.Warn, "Tavallinen käyttäjä", "Vain ajurin valmiit resoluutiot", Ui.Small("Käynnistä valvojana", RelaunchAsAdmin)));
        state.Children.Add(server.Password != null
            ? Ui.StatusRow(Glass.Ok, "Salasana", "Asetettu", Ui.Small("Vaihda", () => _ = SetPassword()))
            : Ui.StatusRow(Glass.Error, "Salasana", "Ei asetettu", Ui.Small("Aseta", () => _ = SetPassword())));
        int n = server.Rules.Count;
        state.Children.Add(n > 0
            ? Ui.StatusRow(Glass.Ok, "Saapuvat säännöt", n == 1 ? "1 sääntö" : Loc.F("{0} sääntöä", n), Ui.Small("Muokkaa", () => ShowTab(1)))
            : Ui.StatusRow(Glass.Error, "Saapuvat säännöt", "Ei sääntöjä – kaikki estetään", Ui.Small("Lisää", () => ShowTab(1))));
        var pretty = Security.Pretty(host.Fingerprint);
        var fp = Ui.Text(pretty[..47] + "\n" + pretty[48..], 11.5, Glass.TextDim);
        fp.FontFamily = Ui.Mono;
        state.Children.Add(Ui.Caption("Varmenteen sormenjälki (vertaa asiakkaalla)").M(2, 16, 0, 4));
        state.Children.Add(Ui.Split(fp, Ui.Small("Kopioi", () => Clipboard.SetText(Security.Pretty(host.Fingerprint)))));
        page.Children.Add(Ui.Card(state));

        // --- asetukset ---
        var portField = new Field("47900", server.Port.ToString());
        var listenField = new Field("0.0.0.0", server.ListenAddress, mono: true);
        portField.Changed += () => { if (int.TryParse(portField.Text, out var p) && p is > 0 and < 65536) { server.Port = p; server.Save(); } };
        listenField.Changed += () => { if (System.Net.IPAddress.TryParse(listenField.Text.Trim(), out _)) { server.ListenAddress = listenField.Text.Trim(); server.Save(); } };
        portField.IsEnabled = listenField.IsEnabled = !host.Running;
        var fieldRow = new Grid { Margin = new Thickness(0, 14, 0, 0) };
        fieldRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        fieldRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
        fieldRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
        var pl = Labeled("Portti", portField);
        Grid.SetColumn(pl, 2);
        fieldRow.Children.Add(Labeled("Kuunteluosoite", listenField));
        fieldRow.Children.Add(pl);

        var auto = new Toggle(server.AutoStart);
        auto.Toggled += on => { server.AutoStart = on; server.Save(); };
        var elevated = new Toggle(ElevatedStart.Exists());
        elevated.Toggled += on => _ = ApplyElevated(elevated, on);
        var physical = new Toggle(server.AllowPhysicalDisplay);
        physical.Toggled += on => { server.AllowPhysicalDisplay = on; server.Save(); };
        var audioClip = new Toggle(server.AllowAudioClipboard);
        audioClip.Toggled += on => { server.AllowAudioClipboard = on; server.Save(); };
        var fw = Ui.Chips();
        fw.Add(Ui.Small("Luo palomuurisääntö", () => _ = CreateFirewallRule()));
        page.Children.Add(Ui.Card(Ui.Col(
            Ui.Title("Asetukset", host.Running ? "Pysäytä palvelin muuttaaksesi porttia tai osoitetta" : null, 16),
            fieldRow,
            Ui.Split(Ui.Col(Ui.Text("Käynnistä automaattisesti", 14, Glass.Text, true),
                            Ui.Text("Palvelin käynnistyy, kun ohjelma avataan", 12.5, Glass.TextDim)), auto).M(0, 16, 0, 0),
            Ui.Split(Ui.Col(Ui.Text("Käynnistä korotettuna kirjautuessa", 14, Glass.Text, true),
                            Ui.Text("Palvelin käynnistyy järjestelmänvalvojana ilman UAC-kehotteita. Asennus vaatii kerran hyväksynnän.", 12.5, Glass.TextDim)),
                     elevated).M(0, 16, 0, 0),
            Ui.Split(Ui.Col(Ui.Text("Salli kohdekoneen oman näytön jakaminen", 14, Glass.Text, true),
                            Ui.Text("Asiakas voi valita virtuaalinäytön sijaan tämän koneen näytön", 12.5, Glass.TextDim)), physical).M(0, 16, 0, 0),
            Ui.Split(Ui.Col(Ui.Text("Salli äänen ja leikepöydän siirto", 14, Glass.Text, true),
                            Ui.Text("Asiakas voi kuunnella tämän koneen äänen ja synkronoida leikepöydän", 12.5, Glass.TextDim)), audioClip).M(0, 16, 0, 0),
            fw,
            Ui.Hint("Palomuurisääntö sallii saapuvat yhteydet vain sääntöjen lähdeosoitteista sääntöjen kohdeosoitteisiin " +
                    "tähän porttiin. Tarkka lähde→kohde-parien tarkistus tehdään lisäksi ohjelmassa."))));

        // --- Wake-on-LAN: tämän koneen MAC-osoite asiakkaalle ---
        var macs = WakeOnLan.LocalMacs();
        page.Children.Add(Ui.Card(Ui.Col(
            Ui.Title(Loc.T("Herätys (Wake-on-LAN)"), Loc.T("Kirjoita tämä osoite asiakkaan MAC-kenttään"), 16),
            macs.Count == 0 ? Ui.Text(Loc.T("Ei verkkokortteja."), 13, Glass.TextDim) : Ui.Text(string.Join("\n", macs), 13, Glass.Text),
            Ui.Hint(Loc.T("Herätys täytyy sallia tämän koneen BIOS/UEFI- ja verkkokorttiasetuksissa.")))));

        // --- tiedostot ---
        var fileChips = Ui.Chips();
        if (host.SessionInfo != null) fileChips.Add(Ui.Small("Lähetä tiedosto asiakkaalle…", SendFileToClient));
        fileChips.Add(Ui.Small("Avaa vastaanotetut tiedostot", OpenInbox));
        page.Children.Add(Ui.Card(Ui.Col(
            Ui.Title("Tiedostot", "Siirrä tiedostoja koneiden välillä salatussa yhteydessä", 16),
            Ui.Hint(host.SessionInfo != null
                ? "Asiakas voi lähettää tiedostoja tähän koneeseen. Tämän koneen lähettämät tiedostot tallentuvat asiakkaalle."
                : "Tiedostoja voi lähettää, kun asiakas on yhdistetty. Asiakkaan lähettämät tiedostot tallentuvat tähän kansioon."),
            fileChips)));

        // --- loki ---
        var logText = Ui.Text("", 11.5, Glass.TextDim);
        logText.FontFamily = Ui.Mono;
        logText.LineHeight = 17;
        var logCard = Ui.Card(Ui.Col(
            Ui.Split(Ui.Title("Tapahtumat", null, 16), Ui.Small("Tyhjennä", () => { log.Clear(); refreshServerPage?.Invoke(); })),
            logText.M(0, 12, 0, 0)));
        page.Children.Add(logCard);

        void RefreshLog()
        {
            var lines = serviceActive ? ServiceLog.Tail(60) : log.TakeLast(60).Reverse().ToList();
            logText.Text = lines.Count == 0 ? Loc.T("Ei tapahtumia.") : string.Join("\n", lines);
        }
        RefreshLog();
        if (serviceActive)
        {
            // palvelun loki on tiedostossa: luetaan se uudelleen, kun sivu on auki
            var logTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            logTimer.Tick += (_, _) => RefreshLog();
            page.Loaded += (_, _) => logTimer.Start();
            page.Unloaded += (_, _) => logTimer.Stop();
        }
        refreshServerPage = () =>
        {
            // tila voi muuttua toisesta säikeestä: rakennetaan sivu uudelleen vain, jos tila muuttui
            if (toggle.On != host.Running || (host.SessionInfo != null) != (mainCard.Children.Count > 1)) ShowTab(2, false);
            else RefreshLog();
        };
        return page;
    }

    private async void StartServer(bool quiet = false)
    {
        if (WinService.IsActive())
        {
            // palvelu kuuntelee jo porttia: ohjelman oma palvelin ei voisi käynnistyä
            serviceActive = true;
            if (quiet) host.L(Loc.T("FarLink-palvelu jakaa tämän koneen, joten ohjelman oma palvelin ei käynnisty."));
            else
            {
                if (!IsVisible) ShowFromTray();
                await Error("Palvelu on käytössä",
                    "FarLink-palvelu jakaa jo tämän koneen, joten ohjelman omaa palvelinta ei tarvita. " +
                    "Jos haluat käyttää ohjelman omaa palvelinta, poista palvelu käytöstä Palvelin-välilehdeltä.");
            }
            if (tab == 2) ShowTab(2, false);
            UpdateStatus();
            return;
        }
        try
        {
            host.Start(server);
        }
        catch (Exception e)
        {
            if (!IsVisible) ShowFromTray(); // esim. käynnistys ilmoitusalueen valikosta
            await Error("Palvelinta ei voitu käynnistää", e.Message);
        }
        if (tab == 2) ShowTab(2, false);
        UpdateStatus();
    }

    /// <summary>Windows-palvelu: etäyhteys myös kirjautumisruudussa, lukitusnäytössä ja UAC-kehotteissa.</summary>
    private UIElement ServiceCard(WinService.State state)
    {
        bool installed = state is not (WinService.State.NotInstalled or WinService.State.Unknown);
        var exe = installed ? WinService.InstalledExe() : null;
        bool ours = WinService.IsThisExe(exe);
        var toggle = new Toggle(installed);
        toggle.Toggled += on => _ = ApplyService(toggle, on);

        var col = Ui.Col(Ui.Split(
            Ui.Title("Windows-palvelu", "Etäyhteys toimii myös ennen kirjautumista, lukitusnäytössä ja UAC-kehotteissa – kuten Parsecissa", 16),
            toggle));
        if (installed)
        {
            col.Children.Add((state switch
            {
                WinService.State.Running => Ui.StatusRow(Glass.Ok, "Palvelu käynnissä", "Käynnistyy koneen mukana ja jakaa aktiivisen istunnon"),
                WinService.State.Starting => Ui.StatusRow(Glass.Warn, "Palvelu käynnistyy", "Odota hetki"),
                WinService.State.Stopping => Ui.StatusRow(Glass.Warn, "Palvelu pysähtyy", "Odota hetki"),
                _ => Ui.StatusRow(Glass.Error, "Palvelu pysäytetty", "Käynnistä se uudelleen ottamalla palvelu käyttöön", Ui.Small("Käynnistä", () => _ = ApplyService(toggle, true))),
            }).M(0, 14, 0, 0));
            if (!ours)
                col.Children.Add(Ui.StatusRow(Glass.Warn, "Palvelu kuuluu toiseen versioon", exe ?? "?",
                    Ui.Small("Käytä tätä versiota", () => _ = ApplyService(toggle, true))));
        }
        if (!WinService.InProtectedFolder())
            col.Children.Add(Ui.Hint("Ohjelma ei ole Program Files -kansiossa. Palvelu ajaa ohjelmaa SYSTEM-oikeuksin, joten asenna FarLink " +
                                     "asennusohjelmalla, ettei kukaan muu voi vaihtaa ohjelmatiedostoa."));
        col.Children.Add(Ui.Hint("Palvelu käyttää tämän käyttäjän asetuksia (salasana, säännöt ja varmenne), joten muutokset tällä sivulla ja " +
                                 "Säännöt-välilehdellä tulevat voimaan heti. Ctrl+Alt+Del: paina etäikkunassa Ctrl+Alt+End tai käytä työkalupalkin painiketta."));
        if (installed)
        {
            var chips = Ui.Chips();
            chips.Add(Ui.Small("Avaa palvelun loki", () =>
            {
                if (File.Exists(WinService.LogPath)) Process.Start(new ProcessStartInfo("notepad.exe", $"\"{WinService.LogPath}\"") { UseShellExecute = true });
            }));
            col.Children.Add(chips);
        }
        return Ui.Card(col);
    }

    /// <summary>Asentaa tai poistaa palvelun (yksi UAC-kehote). Epäonnistuessa kytkin palautuu.</summary>
    private async Task ApplyService(Toggle toggle, bool on)
    {
        if (on)
        {
            if (server.Password == null || server.Rules.Count == 0)
            {
                toggle.On = false;
                await Error("Windows-palvelu", "Aseta ensin yhteyssalasana ja vähintään yksi saapuva IP-sääntö.");
                return;
            }
            var r = await dialogs.Show("Ota palvelu käyttöön",
                "FarLink asennetaan Windows-palveluksi, joka käynnistyy koneen mukana. Palvelu jakaa aina aktiivisen istunnon: " +
                "kirjautumisruudun, lukitusnäytön, UAC-kehotteet ja kirjautuneen käyttäjän työpöydän. Yhteyden voi ottaa myös ennen kirjautumista.\n\n" +
                "Palvelu käyttää tämän ohjelman salasanaa, sääntöjä ja varmennetta. Ohjelman oma palvelin pysäytetään, koska palvelu käyttää samaa porttia.\n\n" +
                "Asennus vaatii järjestelmänvalvojan hyväksynnän.", null, "Peruuta", "Ota käyttöön");
            if (r != 1) { toggle.On = WinService.Query() is not (WinService.State.NotInstalled or WinService.State.Unknown); return; }
            host.Stop(); // portti vapaaksi palvelulle
        }
        var (ok, error) = await WinService.SetAsync(on);
        if (!ok) await Error("Windows-palvelu", error);
        serviceActive = WinService.IsActive();
        ShowTab(2, false);
        UpdateStatus();
    }

    private void SendFileToClient()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Title = "Lähetä tiedostot asiakkaalle", Multiselect = true };
        if (dlg.ShowDialog() != true) return;
        foreach (var f in dlg.FileNames)
            if (!host.SendFileToClient(f)) host.L(Loc.F("Tiedostoa {0} ei lähetetty: ei aktiivista istuntoa tai asiakas ei tue tiedostoja.", Path.GetFileName(f)));
    }

    private static void OpenInbox()
    {
        Directory.CreateDirectory(FileTransfers.InboxDir);
        Process.Start(new ProcessStartInfo(FileTransfers.InboxDir) { UseShellExecute = true });
    }

    private const string DriverPage = "https://github.com/nomi-san/parsec-vdd#-picking-a-driver";

    /// <summary>Ohjattu virtuaalinäyttöajurin asennus: ohjeet, latauslinkki ja uudelleentarkistus.</summary>
    private async Task DriverGuide()
    {
        var text = Ui.Text(
            "Virtuaalinäyttö tarvitsee Parsec Virtual Display Driver -ajurin tälle koneelle. Asennus vaatii järjestelmänvalvojan oikeudet.\n\n" +
            "1. Avaa lataussivu ja lataa ajurin asennusohjelma.\n" +
            "2. Suorita asennus ja hyväksy järjestelmänvalvojan kysely.\n" +
            "3. Palaa tänne ja paina Tarkista uudelleen.\n\n" +
            "Tämä ajuri on eri asia kuin Parsec-sovellus. Parsec-sovellusta ei tarvita.", 13, Glass.TextDim);
        var r = await dialogs.Show("Virtuaalinäyttöajuri", null, text, "Sulje", "Tarkista uudelleen", "Avaa lataussivu");
        if (r == 2) { Open(DriverPage); return; }
        if (r != 1) return;
        driverVersion = ParsecVdd.Probe();
        driverProbed = true;
        ShowTab(2, false);
        if (driverVersion is null)
            await Error("Ajuria ei vielä löytynyt", "Asenna ajuri ja yritä uudelleen. Tarvittaessa käynnistä kone uudelleen.");
    }

    private async Task SetPassword()
    {
        var a = new Field("Uusi salasana (vähintään 4 merkkiä, suositus 8)", password: true);
        var b = new Field("Salasana uudelleen", password: true);
        var content = new StackPanel { Children = { a, b.M(0, 10, 0, 0) } };
        b.Submitted += () => { };
        while (true)
        {
            var r = await dialogs.Show("Yhteyssalasana", "Asiakas tarvitsee tämän salasanan yhdistääkseen tähän koneeseen.", content, "Peruuta", "Tallenna");
            if (r != 1) return;
            if (a.Text.Length < 4) { await Error("Liian lyhyt", "Salasanan pitää olla vähintään 4 merkkiä."); continue; }
            if (a.Text != b.Text) { await Error("Salasanat eivät täsmää", "Kirjoita sama salasana molempiin kenttiin."); continue; }
            if (a.Text.Length < 8 && await dialogs.Show("Lyhyt salasana",
                    "Alle 8 merkin salasana on helpompi arvata. Sisäverkossakin kuka tahansa sallitusta osoitteesta voi yrittää arvata sitä. " +
                    "Käytä vähintään 8 merkkiä, jos mahdollista.", null, "Vaihda", "Käytä silti") != 1)
                continue;
            break;
        }
        var pw = a.Text;
        server.Password = await Task.Run(() => Security.NewPasswordRecord(pw));
        server.Save();
        if (host.Running) { host.Stop(); StartServer(); }
        ShowTab(2, false);
    }

    /// <summary>Luo tai poistaa korotetun käynnistyksen. Epäonnistuessa kytkin palautuu edelliseen tilaan.</summary>
    private async Task ApplyElevated(Toggle toggle, bool on)
    {
        var (ok, error) = await ElevatedStart.SetAsync(on);
        if (ok) return;
        toggle.On = !on;
        await Error(Loc.T("Korotettu käynnistys"), error);
    }

    private async Task CreateFirewallRule()
    {
        List<IpRule> rules;
        try { rules = IpRules.Parse(server.Rules); } catch (FormatException e) { await Error("Virheellinen sääntö", e.Message); return; }
        if (rules.Count == 0) { await Error("Ei sääntöjä", "Lisää ensin saapuva IP-sääntö."); return; }
        var remote = string.Join(",", rules.Select(r => r.Src.ToString()).Distinct());
        var local = string.Join(",", rules.Select(r => r.Dst.ToString()).Distinct());
        var name = $"FarLink {Program.Version} (palvelin)"; // versiokohtainen: eri versiot voivat olla rinnakkain
        var exe = Environment.ProcessPath!;
        var cmd = $"/c netsh advfirewall firewall delete rule name=\"{name}\" >nul & " +
                  $"netsh advfirewall firewall add rule name=\"{name}\" dir=in action=allow protocol=TCP localport={server.Port} " +
                  $"remoteip={remote} localip={local} profile=any program=\"{exe}\" enable=yes";
        var ok = await dialogs.Show("Luo palomuurisääntö",
            Loc.F("Windowsin palomuuriin lisätään saapuva sääntö:\n\nTCP-portti {0}\nEtäosoitteet: {1}\nPaikalliset osoitteet: {2}\n\n", server.Port, remote, local) +
            Loc.T("Toiminto vaatii järjestelmänvalvojan oikeudet."), null, "Peruuta", "Luo sääntö");
        if (ok != 1) return;
        try
        {
            var p = Process.Start(new ProcessStartInfo("cmd.exe", cmd) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden });
            await Task.Run(() => p?.WaitForExit());
            if (p?.ExitCode == 0) await dialogs.Message("Palomuurisääntö luotu", Loc.F("Sääntö \"{0}\" on nyt käytössä.", name));
            else await Error("Palomuurisääntöä ei luotu", Loc.F("netsh palautti koodin {0}.", p?.ExitCode));
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // käyttäjä perui UAC-kyselyn
        }
    }

    private void RelaunchAsAdmin()
    {
        try
        {
            // uusi (korotettu) ohjelma tarvitsee instanssilukon ja portin
            bool wasRunning = host.Running;
            host.Stop();
            Program.ReleaseInstance();
            try { Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--palvelin") { UseShellExecute = true, Verb = "runas" }); }
            catch (System.ComponentModel.Win32Exception)
            {
                if (wasRunning) StartServer(); // käyttäjä perui UAC-kyselyn
                return;
            }
            closingConfirmed = true;
            Close();
        }
        catch (System.ComponentModel.Win32Exception) { /* peruttu */ }
    }

    private static void Open(string url) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
}
