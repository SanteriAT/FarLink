using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Etayhteys.Core;
using Etayhteys.UI;

namespace Etayhteys;

public static class Program
{
    public const string AppName = "FarLink";
    public static readonly string Version = typeof(Program).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";

    [STAThread]
    public static int Main(string[] args)
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        app.DispatcherUnhandledException += (_, e) =>
        {
            try { File.AppendAllText(Path.Combine(Store.DataDir, "virheet.log"), $"{DateTime.Now:s} {e.Exception}\n"); } catch { }
            MessageBox.Show(e.Exception.Message, AppName, MessageBoxButton.OK, MessageBoxImage.Error);
            e.Handled = true;
        };
        Directory.CreateDirectory(Store.DataDir);

        // Yksi käynnissä oleva ohjelma versiota kohden: uusi käynnistys tuo olemassa olevan ikkunan esiin.
        // Eri versiot voivat olla käynnissä rinnakkain vertailua varten.
        if (!AcquireInstance(out var showRequest)) return 0;

        var ui = UiSettings.Load();
        Glass.Apply(Themes.ById(ui.Theme));
        var window = new MainWindow(startServer: args.Contains("--palvelin"), testDisplay: args.Contains("--testinaytto"));
        app.MainWindow = window;
        new Thread(() =>
        {
            while (showRequest.WaitOne()) app.Dispatcher.BeginInvoke(window.ShowFromTray);
        }) { IsBackground = true, Name = "instanssi" }.Start();

        // --pienennetty (automaattinen käynnistys): suoraan ilmoitusalueelle, jos se on käytössä
        if (!(args.Contains("--pienennetty") && ui.CloseToTray)) window.Show();
        return app.Run();
    }

    private static Mutex? instanceMutex;

    private static string InstanceName()
    {
        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Store.DataDir.ToLowerInvariant())))[..12];
        return $"FarLink-{Version}-{hash}";
    }

    private static bool AcquireInstance(out EventWaitHandle showRequest)
    {
        var name = InstanceName();
        showRequest = null!;
        try
        {
            instanceMutex = new Mutex(true, name + "-instanssi", out bool first);
            if (first)
            {
                showRequest = new EventWaitHandle(false, EventResetMode.AutoReset, name + "-nayta");
                return true;
            }
            instanceMutex.Dispose();
            instanceMutex = null;
        }
        catch (UnauthorizedAccessException) { /* käynnissä järjestelmänvalvojana */ }

        try
        {
            AllowSetForegroundWindow(-1); // ASFW_ANY: käynnissä oleva ohjelma saa tuoda ikkunansa eteen
            using var ev = EventWaitHandle.OpenExisting(name + "-nayta");
            ev.Set();
        }
        catch
        {
            MessageBox.Show(Loc.F("{0} {1} on jo käynnissä järjestelmänvalvojana. Avaa se tehtäväpalkin ilmoitusalueelta.", AppName, Version),
                            AppName, MessageBoxButton.OK, MessageBoxImage.Information);
        }
        return false;
    }

    /// <summary>Vapauttaa instanssilukon (esim. ennen uudelleenkäynnistystä järjestelmänvalvojana).</summary>
    public static void ReleaseInstance()
    {
        try { instanceMutex?.ReleaseMutex(); } catch { }
        instanceMutex?.Dispose();
        instanceMutex = null;
    }

    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(int processId);

    /// <summary>Tumma otsikkopalkki teeman taustavärillä (Windows 11).</summary>
    public static void StyleTitleBar(Window w, bool roundCorners = true)
    {
        var hwnd = new WindowInteropHelper(w).Handle;
        if (hwnd == IntPtr.Zero) return;
        int dark = 1;
        DwmSetWindowAttribute(hwnd, 20, ref dark, 4);
        var c = Glass.C(Glass.Theme.BgTop);
        int colorRef = c.R | (c.G << 8) | (c.B << 16);
        DwmSetWindowAttribute(hwnd, 35, ref colorRef, 4); // otsikkopalkin väri
        int noBorder = unchecked((int)0xFFFFFFFE);
        DwmSetWindowAttribute(hwnd, 34, ref noBorder, 4); // reunan väri: ei väriä (Ikkunaohje)
        int round = roundCorners ? 2 : 1; // 1 = ei pyöristystä
        DwmSetWindowAttribute(hwnd, 33, ref round, 4);    // kulmat: pyöreä (Windows 11), vain jos ikkunalla ei ole omaa kulmaa
        int white = 0x00FFFFFF;
        DwmSetWindowAttribute(hwnd, 36, ref white, 4);    // otsikon tekstin väri
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
}
