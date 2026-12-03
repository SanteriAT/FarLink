using System.Windows;

namespace Etayhteys.Core;

/// <summary>
/// Palvelun käynnistämä palvelinprosessi (--agentti): ajaa <see cref="HostServer"/>in ilman ikkunoita
/// konsoli-istunnossa SYSTEM-oikeuksin ja seuraa syötetyöpöytää, jolloin myös kirjautumisruutu,
/// lukitusnäyttö ja UAC-kehotteet välittyvät. Asetusten muutokset (salasana, säännöt, portti) otetaan
/// käyttöön heti, kun ohjelma tallentaa ne.
/// </summary>
public static class ServiceAgent
{
    public static int Run(Application app)
    {
        InputDesktop.Follow = true;
        ServiceLog.Source = "agentti";
        using var alive = new Mutex(false, WinService.AgentMutexName);
        var ui = UiSettings.Load();
        Loc.Lang = Loc.IsSupported(ui.Language) ? ui.Language! : Loc.Default();

        EventWaitHandle? stop = null;
        try { stop = EventWaitHandle.OpenExisting(WinService.StopEventName); }
        catch (Exception e) { ServiceLog.Write(Loc.F("Pysäytystapahtumaa ei löytynyt ({0}); agentti pysähtyy vain palvelun mukana", e.Message)); }

        var host = new HostServer();
        host.Log += ServiceLog.Write;
        ServiceLog.Write(Loc.F("Palvelin käynnistyy istunnossa {0}, syötetyöpöytä: {1}",
                               System.Diagnostics.Process.GetCurrentProcess().SessionId, InputDesktop.CurrentInputName() ?? "?"));
        Apply(host);

        // asetustiedoston muutokset: ohjelma tallentaa tiedoston korvaamalla sen, joten seurataan nimeämisiä ja muutoksia
        using var watcher = new FileSystemWatcher(Store.DataDir, ServerSettings.File)
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.CreationTime | NotifyFilters.Size,
        };
        var debounce = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        debounce.Tick += (_, _) => { debounce.Stop(); Apply(host); };
        void Changed(object? s, FileSystemEventArgs e) => app.Dispatcher.BeginInvoke(() => { debounce.Stop(); debounce.Start(); });
        watcher.Changed += Changed;
        watcher.Created += Changed;
        watcher.Renamed += (s, e) => Changed(s, e);
        watcher.EnableRaisingEvents = true;

        if (stop != null)
            new Thread(() =>
            {
                stop.WaitOne();
                app.Dispatcher.BeginInvoke(() => app.Shutdown());
            }) { IsBackground = true, Name = "pysaytys" }.Start();

        app.Run();
        ServiceLog.Write(Loc.T("Palvelin pysähtyy"));
        host.Stop();
        // istuntosäikeet poistavat virtuaalinäytön: odotetaan ne loppuun ennen prosessin päättymistä
        for (int i = 0; i < 50 && host.SessionInfo != null; i++) Thread.Sleep(100);
        stop?.Dispose();
        return 0;
    }

    /// <summary>Lataa asetukset ja käynnistää palvelimen tai päivittää sen asetukset.</summary>
    private static void Apply(HostServer host)
    {
        var settings = ServerSettings.Load();
        try { host.Reconfigure(settings); }
        catch (Exception e) { ServiceLog.Write(Loc.F("Palvelin ei ole käytössä: {0}", e.Message)); return; }
        // palvelun oma palomuurisääntö: versiokohtainen sääntö ei koske tätä ohjelmatiedostoa
        Firewall.SyncServiceRule(settings, ServiceLog.Write);
    }
}
