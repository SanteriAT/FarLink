using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using Etayhteys.Core;

namespace Etayhteys.UI;

/// <summary>Päivitysten tarkistus GitHubista: käynnistyksessä ja kerran päivässä, sekä Asetukset-välilehdeltä.</summary>
public sealed partial class MainWindow
{
    private UpdateInfo? availableUpdate;
    private bool updateBusy;
    private string? updateProgress;
    private System.Windows.Threading.DispatcherTimer? updateTimer;
    private static readonly TimeSpan UpdateInterval = TimeSpan.FromHours(20);

    /// <summary>Käynnistää automaattisen tarkistuksen: hetki käynnistyksen jälkeen ja sitten tunnin välein, jos edellisestä on yli 20 h.</summary>
    private void StartUpdateChecks()
    {
        updateTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromHours(1) };
        updateTimer.Tick += (_, _) => _ = AutoCheck();
        updateTimer.Start();
        var first = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(8) };
        first.Tick += (_, _) => { first.Stop(); _ = AutoCheck(startup: true); };
        first.Start();
    }

    private Task AutoCheck(bool startup = false)
    {
        if (!uiSettings.CheckUpdates || updateBusy) return Task.CompletedTask;
        // käynnistyksessä tarkistetaan aina (kevyt pyyntö), muuten enintään kerran 20 tunnissa
        if (!startup && uiSettings.LastUpdateCheck is { } t && DateTime.UtcNow - t < UpdateInterval) return Task.CompletedTask;
        return CheckForUpdates(manual: false);
    }

    private async Task CheckForUpdates(bool manual)
    {
        if (updateBusy) return;
        updateBusy = true;
        try
        {
            var u = await UpdateChecker.CheckAsync();
            uiSettings.LastUpdateCheck = DateTime.UtcNow;
            try { uiSettings.Save(); } catch { /* ei kriittinen */ }
            availableUpdate = u;
            if (tab == 4) ShowTab(4, false);
            if (u == null)
            {
                if (manual) await dialogs.Message(Loc.T("Ei päivityksiä"), Loc.F("Käytössä on uusin versio ({0}).", Program.Version));
                return;
            }
            if (!manual && uiSettings.SkippedVersion == u.Version.ToString()) return;
            if (!IsVisible)
            {
                // käynnistetty piilotettuna ilmoitusalueelle: ilmoitus, ja tarjous näytetään Asetuksissa
                tray?.Notify(Loc.F("{0} {1} on saatavilla", Program.AppName, u.Version),
                             Loc.T("Avaa FarLink ja asenna päivitys Asetukset-välilehdeltä."));
                return;
            }
            updateBusy = false;
            await OfferUpdate(u, manual);
        }
        catch (Exception e)
        {
            if (manual) await Error(Loc.T("Päivitysten tarkistus epäonnistui"), e.Message);
        }
        finally
        {
            updateBusy = false;
            if (tab == 4) ShowTab(4, false);
        }
    }

    private async Task OfferUpdate(UpdateInfo u, bool manual)
    {
        var notes = u.Notes.Trim();
        if (notes.Length > 1200) notes = notes[..1200].TrimEnd() + "…";
        var content = notes.Length == 0 ? null : Ui.Text(notes, 12.5, Glass.TextDim);
        var text = Loc.F("Käytössä on versio {0}. Uusi versio {1} on julkaistu GitHubissa.", Program.Version, u.Version);
        bool canInstall = u.InstallerUrl != null && WinService.InProtectedFolder();
        var buttons = new List<string> { Loc.T("Myöhemmin") };
        if (!manual) buttons.Add(Loc.T("Ohita tämä versio"));
        buttons.Add(Loc.T("Näytä julkaisu"));
        if (canInstall) buttons.Add(Loc.T("Asenna päivitys"));
        int r = await dialogs.Show(Loc.F("{0} {1} on saatavilla", Program.AppName, u.Version), text, content, buttons.ToArray());
        if (r < 0 || r >= buttons.Count) return;
        var choice = buttons[r];
        if (choice == Loc.T("Ohita tämä versio"))
        {
            uiSettings.SkippedVersion = u.Version.ToString();
            try { uiSettings.Save(); } catch { /* ei kriittinen */ }
        }
        else if (choice == Loc.T("Näytä julkaisu")) OpenUrl(u.PageUrl);
        else if (choice == Loc.T("Asenna päivitys")) await InstallUpdate(u);
    }

    /// <summary>Lataa asennusohjelman, tarkistaa sen ja käynnistää sen. Ohjelma sulkeutuu, jotta tiedostot voidaan korvata.</summary>
    private async Task InstallUpdate(UpdateInfo u)
    {
        if (updateBusy) return;
        if (host.SessionInfo != null &&
            await dialogs.Show(Loc.T("Asenna päivitys"), Loc.T("Palvelimella on käynnissä istunto. Päivitys katkaisee sen."), null,
                               Loc.T("Peruuta"), Loc.T("Asenna päivitys")) != 1)
            return;
        updateBusy = true;
        string path;
        try
        {
            var progress = new Progress<double>(p =>
            {
                updateProgress = Loc.F("Ladataan päivitystä… {0} %", (int)(p * 100));
                status.Set(Glass.Warn, updateProgress);
            });
            updateProgress = Loc.T("Ladataan päivitystä…");
            if (tab == 4) ShowTab(4, false);
            path = await UpdateChecker.DownloadAsync(u, progress);
        }
        catch (Exception e)
        {
            updateBusy = false;
            updateProgress = null;
            UpdateStatus();
            if (tab == 4) ShowTab(4, false);
            await Error(Loc.T("Päivityksen lataus epäonnistui"), e.Message);
            return;
        }
        updateProgress = null;
        try
        {
            UpdateChecker.RunInstaller(path);
        }
        catch (Win32Exception e) when (e.NativeErrorCode == 1223) // UAC peruttiin
        {
            updateBusy = false;
            UpdateStatus();
            if (tab == 4) ShowTab(4, false);
            return;
        }
        catch (Exception e)
        {
            updateBusy = false;
            UpdateStatus();
            await Error(Loc.T("Asennusohjelmaa ei voitu käynnistää"), e.Message);
            return;
        }
        // asennusohjelma korvaa tiedostot ja voi käynnistää uuden version: tämä ohjelma sulkeutuu
        closingConfirmed = true;
        host.Stop();
        Close();
    }

    /// <summary>Asetukset-välilehden Päivitykset-kortti.</summary>
    private UIElement UpdatesCard()
    {
        var auto = new Toggle(uiSettings.CheckUpdates);
        auto.Toggled += on =>
        {
            uiSettings.CheckUpdates = on;
            try { uiSettings.Save(); } catch { /* ei kriittinen */ }
            if (on) _ = AutoCheck(startup: true);
        };
        var col = Ui.Col(
            Ui.Title("Päivitykset", Loc.F("Käytössä: {0} {1}", Program.AppName, Program.Version), 16),
            Ui.Split(Ui.Col(Ui.Text("Tarkista päivitykset automaattisesti", 14, Glass.Text, true),
                            Ui.Text(Loc.F("Ohjelma tarkistaa käynnistyessään ja kerran päivässä, onko GitHubissa ({0}) julkaistu uudempi versio. " +
                                          "Päivitys asennetaan vain, kun hyväksyt sen.", UpdateChecker.Repository), 12.5, Glass.TextDim)),
                     auto).M(0, 12, 0, 0));

        if (updateProgress != null)
            col.Children.Add(Ui.StatusRow(Glass.Warn, updateProgress, Loc.T("Asennusohjelma käynnistyy, kun lataus on valmis")).M(0, 14, 0, 0));
        else if (availableUpdate is { } u)
        {
            var actions = new StackPanel { Orientation = Orientation.Horizontal };
            actions.Children.Add(Ui.Small("Näytä julkaisu", () => OpenUrl(u.PageUrl)).M(0, 0, 6, 0));
            if (u.InstallerUrl != null && WinService.InProtectedFolder())
                actions.Children.Add(Ui.Small("Asenna päivitys", () => _ = InstallUpdate(u)));
            col.Children.Add(Ui.StatusRow(Glass.Warn, Loc.F("Versio {0} on saatavilla", u.Version), u.Name, actions).M(0, 14, 0, 0));
            if (!WinService.InProtectedFolder())
                col.Children.Add(Ui.Hint("Tämä on kannettava versio: lataa uusi versio julkaisusivulta tai asenna se asennusohjelmalla."));
        }
        else
        {
            var when = uiSettings.LastUpdateCheck is { } t
                ? Loc.F("Tarkistettu {0:d.M.yyyy HH:mm}", t.ToLocalTime())
                : Loc.T("Ei vielä tarkistettu");
            col.Children.Add(Ui.StatusRow(updateBusy ? Glass.Warn : Glass.Ok,
                updateBusy ? Loc.T("Tarkistetaan…") : Loc.T("Käytössä on uusin versio"), when).M(0, 14, 0, 0));
        }
        var chips = Ui.Chips();
        chips.Add(Ui.Small("Tarkista nyt", () => _ = CheckForUpdates(manual: true)));
        chips.Add(Ui.Small("Kaikki julkaisut", () => OpenUrl(UpdateChecker.ReleasesPage)));
        col.Children.Add(chips.M(0, 14, 0, 0));
        return Ui.Card(col);
    }

    private static void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { /* ei selainta */ }
    }
}
