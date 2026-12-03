using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace Etayhteys.Core;

/// <summary>
/// FarLink Windows-palveluna (kuten Parsec):
/// • Palvelu ajetaan LocalSystem-tilissä istunnossa 0. Se ei itse näe työpöytää, vaan käynnistää
///   palvelinprosessin ("agentti", <c>FarLink.exe --agentti</c>) konsoli-istuntoon SYSTEM-oikeuksin.
/// • Agentti jakaa näytön kuten tavallinen palvelin, mutta seuraa syötetyöpöytää (<see cref="InputDesktop"/>):
///   kirjautumisruutu, lukitusnäyttö ja UAC-kehotteet näkyvät ja niitä voi ohjata. Ctrl+Alt+Del toimii.
/// • Kun käyttäjä kirjautuu ulos, vaihtaa käyttäjää tai kone käynnistyy, palvelu käynnistää agentin
///   uuteen konsoli-istuntoon. Yhteyden voi siis ottaa jo ennen kirjautumista.
/// • Asetukset (salasana, säännöt, varmenne) luetaan sen käyttäjän asetuskansiosta, joka asensi palvelun,
///   joten ohjelman Palvelin- ja Säännöt-välilehdet ohjaavat myös palvelua.
/// </summary>
public static class WinService
{
    public const string Name = "FarLink";
    public const string DisplayName = "FarLink-etäyhteyspalvelu";
    private const string Description =
        "Jakaa tämän koneen FarLink-asiakkaille myös kirjautumisruudussa, lukitusnäytössä ja UAC-kehotteissa. " +
        "Sallitut IP-osoitteet ja salasana asetetaan FarLink-ohjelmassa.";
    internal const string StopEventName = @"Global\FarLink-agentti-lopeta";
    internal const string AgentMutexName = @"Global\FarLink-agentti";

    public enum State { NotInstalled, Stopped, Starting, Stopping, Running, Unknown }

    // ================================================================ tila (ei vaadi järjestelmänvalvojaa)

    public static State Query()
    {
        var scm = OpenSCManagerW(null, null, ScManagerConnect);
        if (scm == IntPtr.Zero) return State.Unknown;
        try
        {
            var svc = OpenServiceW(scm, Name, ServiceQueryStatus);
            if (svc == IntPtr.Zero)
                return Marshal.GetLastWin32Error() == ErrorServiceDoesNotExist ? State.NotInstalled : State.Unknown;
            try
            {
                if (!QueryServiceStatus(svc, out var st)) return State.Unknown;
                return st.dwCurrentState switch
                {
                    StateStopped => State.Stopped,
                    StateStartPending => State.Starting,
                    StateStopPending => State.Stopping,
                    StateRunning => State.Running,
                    _ => State.Unknown,
                };
            }
            finally { CloseServiceHandle(svc); }
        }
        finally { CloseServiceHandle(scm); }
    }

    /// <summary>Palvelu on asennettu ja käynnissä (tai käynnistymässä): ohjelman oma palvelin ei silloin käynnisty.</summary>
    public static bool IsActive() => Query() is State.Running or State.Starting;

    /// <summary>Palvelun ohjelmatiedosto rekisteristä, tai null, jos palvelua ei ole.</summary>
    public static string? InstalledExe()
    {
        using var key = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Services\{Name}");
        if (key?.GetValue("ImagePath") is not string image) return null;
        image = image.Trim();
        if (image.StartsWith('"'))
        {
            int end = image.IndexOf('"', 1);
            return end > 1 ? image[1..end] : null;
        }
        int space = image.IndexOf(' ');
        return space > 0 ? image[..space] : image;
    }

    /// <summary>Kuuluuko asennettu palvelu tähän ohjelmatiedostoon (versioita voi olla rinnakkain).</summary>
    public static bool IsThisExe(string? exe) =>
        exe != null && string.Equals(Path.GetFullPath(exe), Path.GetFullPath(Environment.ProcessPath!), StringComparison.OrdinalIgnoreCase);

    /// <summary>Palvelun ja agentin yhteinen loki käyttäjän asetuskansiossa.</summary>
    public static string LogPath => Path.Combine(Store.DataDir, "palvelu.log");

    /// <summary>Onko ohjelma kansiossa, johon vain järjestelmänvalvoja voi kirjoittaa (Program Files).</summary>
    public static bool InProtectedFolder()
    {
        var exe = Path.GetFullPath(Environment.ProcessPath!);
        return new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 }
            .Select(Environment.GetFolderPath)
            .Where(p => p.Length > 0)
            .Any(p => exe.StartsWith(Path.TrimEndingDirectorySeparator(p) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));
    }

    // ================================================================ asennus käyttöliittymästä

    /// <summary>
    /// Asentaa tai poistaa palvelun käynnistämällä tämän ohjelman järjestelmänvalvojana (yksi UAC-kehote).
    /// Palauttaa virheen tekstin, jos toiminto ei onnistunut.
    /// </summary>
    public static Task<(bool Ok, string Error)> SetAsync(bool enabled) => Task.Run(() =>
    {
        var result = Path.Combine(Path.GetTempPath(), $"farlink-palvelu-{Guid.NewGuid():N}.txt");
        string args = enabled
            ? $"--asenna-palvelu --data {Quote(Store.DataDir)} --saapuneet {Quote(FileTransfers.InboxDir)} --kieli {Loc.Lang} --tulos {Quote(result)}"
            : $"--poista-palvelu --pakota --kieli {Loc.Lang} --tulos {Quote(result)}";
        try
        {
            using var p = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, args)
            {
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden,
            })!;
            p.WaitForExit();
            string text = File.Exists(result) ? File.ReadAllText(result).Trim() : "";
            return p.ExitCode == 0 ? (true, "") : (false, text.Length > 0 ? text : Loc.F("Toiminto epäonnistui (koodi {0}).", p.ExitCode));
        }
        catch (Win32Exception e) when (e.NativeErrorCode == 1223) // ERROR_CANCELLED: UAC peruttiin
        {
            return (false, Loc.T("Järjestelmänvalvojan kehote peruttiin."));
        }
        catch (Exception e)
        {
            return (false, e.Message);
        }
        finally
        {
            try { File.Delete(result); } catch { /* ohitetaan */ }
        }
    });

    private static string Quote(string path) => "\"" + Path.TrimEndingDirectorySeparator(path) + "\"";

    /// <summary>
    /// Komentorivin --asenna-palvelu / --poista-palvelu (järjestelmänvalvojana; myös asennusohjelma käyttää näitä).
    /// Palauttaa prosessin paluukoodin; virheteksti kirjoitetaan --tulos-tiedostoon.
    /// </summary>
    public static int RunCommand(string[] args)
    {
        var resultFile = Program.Arg(args, "--tulos");
        try
        {
            if (args.Contains("--asenna-palvelu"))
            {
                var data = Program.Arg(args, "--data") ?? Store.DataDir;
                var inbox = Program.Arg(args, "--saapuneet") ?? FileTransfers.InboxDir;
                Install(data, inbox);
            }
            else
            {
                Uninstall(force: args.Contains("--pakota"));
            }
            return 0;
        }
        catch (Exception e)
        {
            if (resultFile != null) try { File.WriteAllText(resultFile, e.Message); } catch { /* ohitetaan */ }
            return 1;
        }
    }

    // ================================================================ asennus (järjestelmänvalvoja)

    public static void Install(string dataDir, string inboxDir)
    {
        dataDir = Path.TrimEndingDirectorySeparator(Path.GetFullPath(dataDir));
        inboxDir = Path.TrimEndingDirectorySeparator(Path.GetFullPath(inboxDir));
        Directory.CreateDirectory(dataDir);
        string bin = $"\"{Environment.ProcessPath}\" --palvelu --data \"{dataDir}\" --saapuneet \"{inboxDir}\"";

        var scm = OpenSCManagerW(null, null, ScManagerAllAccess);
        if (scm == IntPtr.Zero) throw Win32(Loc.T("Palvelunhallintaan ei saatu yhteyttä"));
        try
        {
            var svc = OpenServiceW(scm, Name, ServiceAllAccess);
            if (svc != IntPtr.Zero)
            {
                // päivitetään olemassa oleva (esim. toisen version) palvelu osoittamaan tähän ohjelmaan
                StopAndWait(svc);
                if (!ChangeServiceConfigW(svc, ServiceWin32OwnProcess, ServiceAutoStart, ServiceErrorNormal, bin,
                                          null, IntPtr.Zero, null, null, null, DisplayName))
                {
                    CloseServiceHandle(svc);
                    throw Win32(Loc.T("Palvelun asetuksia ei voitu muuttaa"));
                }
            }
            else
            {
                svc = CreateServiceW(scm, Name, DisplayName, ServiceAllAccess, ServiceWin32OwnProcess, ServiceAutoStart,
                                     ServiceErrorNormal, bin, null, IntPtr.Zero, null, null /* LocalSystem */, null);
                if (svc == IntPtr.Zero) throw Win32(Loc.T("Palvelua ei voitu luoda"));
            }
            try
            {
                var desc = new SERVICE_DESCRIPTION { lpDescription = Description };
                ChangeServiceConfig2W(svc, ServiceConfigDescription, ref desc);
                SetRestartOnFailure(svc);
                AllowSoftwareSas();
                if (!StartServiceW(svc, 0, IntPtr.Zero) && Marshal.GetLastWin32Error() != ErrorServiceAlreadyRunning)
                    throw Win32(Loc.T("Palvelu asennettiin, mutta sitä ei voitu käynnistää"));
            }
            finally { CloseServiceHandle(svc); }
        }
        finally { CloseServiceHandle(scm); }
    }

    /// <summary>Poistaa palvelun. Ilman force-lippua vain, jos palvelu kuuluu tähän ohjelmatiedostoon (asennuksen poisto).</summary>
    public static void Uninstall(bool force)
    {
        if (!force && !IsThisExe(InstalledExe())) return; // toisen version palvelu: ei kosketa
        var scm = OpenSCManagerW(null, null, ScManagerAllAccess);
        if (scm == IntPtr.Zero) throw Win32(Loc.T("Palvelunhallintaan ei saatu yhteyttä"));
        try
        {
            var svc = OpenServiceW(scm, Name, ServiceAllAccess);
            if (svc == IntPtr.Zero)
            {
                if (Marshal.GetLastWin32Error() == ErrorServiceDoesNotExist) return;
                throw Win32(Loc.T("Palvelua ei voitu avata"));
            }
            try
            {
                StopAndWait(svc);
                if (!DeleteService(svc) && Marshal.GetLastWin32Error() != ErrorServiceMarkedForDelete)
                    throw Win32(Loc.T("Palvelua ei voitu poistaa"));
                Firewall.DeleteServiceRule();
            }
            finally { CloseServiceHandle(svc); }
        }
        finally { CloseServiceHandle(scm); }
    }

    private static void StopAndWait(IntPtr svc)
    {
        if (!QueryServiceStatus(svc, out var st) || st.dwCurrentState == StateStopped) return;
        ControlService(svc, ControlStop, out st);
        var until = DateTime.UtcNow.AddSeconds(30);
        while (DateTime.UtcNow < until && QueryServiceStatus(svc, out st) && st.dwCurrentState != StateStopped)
            Thread.Sleep(250);
    }

    /// <summary>Palvelu käynnistyy uudelleen 5 s kuluttua, jos se kaatuu.</summary>
    private static void SetRestartOnFailure(IntPtr svc)
    {
        var actions = new SC_ACTION[] { new() { Type = 1, Delay = 5000 }, new() { Type = 1, Delay = 5000 }, new() { Type = 1, Delay = 30000 } };
        var h = GCHandle.Alloc(actions, GCHandleType.Pinned);
        try
        {
            var fa = new SERVICE_FAILURE_ACTIONS { dwResetPeriod = 86400, cActions = actions.Length, lpsaActions = h.AddrOfPinnedObject() };
            ChangeServiceConfig2W(svc, ServiceConfigFailureActions, ref fa);
        }
        finally { h.Free(); }
    }

    /// <summary>
    /// Ctrl+Alt+Del etänä: Windows sallii SendSAS-kutsun palveluille vain, jos käytäntö SoftwareSASGeneration
    /// sallii sen. Arvo asetetaan vain, jos sitä ei ole ennestään (ylläpitäjän omaa käytäntöä ei muuteta).
    /// </summary>
    private static void AllowSoftwareSas()
    {
        try
        {
            using var key = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System");
            if (key.GetValue("SoftwareSASGeneration") == null) key.SetValue("SoftwareSASGeneration", 1, RegistryValueKind.DWord); // 1 = palvelut
        }
        catch { /* ei estä asennusta */ }
    }

    private static Exception Win32(string what) => new InvalidOperationException($"{what}: {new Win32Exception(Marshal.GetLastWin32Error()).Message}");

    // ================================================================ palvelun suoritus (LocalSystem, istunto 0)

    private static IntPtr statusHandle;
    private static readonly ManualResetEvent stopping = new(false);
    private static readonly AutoResetEvent sessionChanged = new(false);
    private static ServiceMainProc? mainProc;   // pidetään elossa: Windows kutsuu näitä natiivikoodista
    private static HandlerExProc? handlerProc;
    private static uint checkPoint;

    /// <summary>Palvelun pääohjelma (--palvelu). Palaa, kun palvelu on pysäytetty.</summary>
    public static int RunService()
    {
        mainProc = ServiceMain;
        handlerProc = Handler;
        var table = new[]
        {
            new SERVICE_TABLE_ENTRY { lpServiceName = Marshal.StringToHGlobalUni(Name), lpServiceProc = Marshal.GetFunctionPointerForDelegate(mainProc) },
            new SERVICE_TABLE_ENTRY(),
        };
        if (!StartServiceCtrlDispatcherW(table))
        {
            // ei käynnistetty palvelunhallinnasta (esim. ajettu käsin)
            Console.Error.WriteLine("FarLink: --palvelu toimii vain Windows-palveluna. Asenna palvelu ohjelman Palvelin-välilehdeltä.");
            return 1;
        }
        return 0;
    }

    private static void ServiceMain(int argc, IntPtr argv)
    {
        statusHandle = RegisterServiceCtrlHandlerExW(Name, Marshal.GetFunctionPointerForDelegate(handlerProc!), IntPtr.Zero);
        if (statusHandle == IntPtr.Zero) return;
        Report(StateStartPending, 0, 3000);
        ServiceLog.Source = "palvelu";
        ServiceLog.Write(Loc.F("Palvelu käynnistyi ({0} {1})", Program.AppName, Program.Version));
        Report(StateRunning, AcceptStop | AcceptShutdown | AcceptSessionChange, 0);
        try { Supervise(); }
        catch (Exception e) { ServiceLog.Write(Loc.F("Palvelun virhe: {0}", e)); }
        ServiceLog.Write(Loc.T("Palvelu pysähtyi"));
        Report(StateStopped, 0, 0);
    }

    private static uint Handler(uint control, uint eventType, IntPtr eventData, IntPtr context)
    {
        switch (control)
        {
            case ControlStop or ControlShutdown:
                Report(StateStopPending, 0, 10000);
                stopping.Set();
                return 0;
            case ControlSessionChange:
                sessionChanged.Set();
                return 0;
            case ControlInterrogate:
                return 0;
            default:
                return 120; // ERROR_CALL_NOT_IMPLEMENTED
        }
    }

    private static void Report(uint state, uint accepted, uint waitHint)
    {
        var st = new SERVICE_STATUS
        {
            dwServiceType = ServiceWin32OwnProcess,
            dwCurrentState = state,
            dwControlsAccepted = accepted,
            dwWaitHint = waitHint,
            dwCheckPoint = state is StateRunning or StateStopped ? 0 : ++checkPoint,
        };
        SetServiceStatus(statusHandle, ref st);
    }

    /// <summary>Pitää agentin käynnissä aktiivisessa konsoli-istunnossa.</summary>
    private static void Supervise()
    {
        using var stopAgent = new EventWaitHandle(false, EventResetMode.ManualReset, StopEventName);
        StopStaleAgent(stopAgent);
        Process? agent = null;
        uint agentSession = NoSession;
        DateTime started = default, nextLaunch = default;
        int fastFailures = 0;
        while (!stopping.WaitOne(0))
        {
            uint session = WTSGetActiveConsoleSessionId();
            if (agent != null && (agent.HasExited || session != agentSession))
            {
                if (!agent.HasExited)
                {
                    ServiceLog.Write(Loc.F("Konsoli-istunto vaihtui ({0} → {1}): palvelin siirretään", agentSession, session));
                    StopAgent(agent, stopAgent);
                }
                else
                {
                    ServiceLog.Write(Loc.F("Palvelinprosessi päättyi (koodi {0})", SafeExitCode(agent)));
                    // nopeasti kaatuva agentti: odotetaan yhä pidempään, ettei kone kuormitu
                    fastFailures = DateTime.UtcNow - started < TimeSpan.FromSeconds(15) ? fastFailures + 1 : 0;
                    nextLaunch = DateTime.UtcNow.AddSeconds(Math.Min(60, fastFailures == 0 ? 1 : 1 << Math.Min(fastFailures, 6)));
                }
                agent.Dispose();
                agent = null;
            }
            if (agent == null && session != NoSession && DateTime.UtcNow >= nextLaunch)
            {
                try
                {
                    agent = LaunchAgent(session);
                    agentSession = session;
                    started = DateTime.UtcNow;
                    ServiceLog.Write(Loc.F("Palvelin käynnistettiin istuntoon {0} (prosessi {1})", session, agent.Id));
                }
                catch (Exception e)
                {
                    ServiceLog.Write(Loc.F("Palvelinta ei voitu käynnistää istuntoon {0}: {1}", session, e.Message));
                    nextLaunch = DateTime.UtcNow.AddSeconds(10);
                }
            }
            WaitHandle.WaitAny([stopping, sessionChanged], 1000);
        }
        if (agent != null)
        {
            StopAgent(agent, stopAgent);
            agent.Dispose();
        }
    }

    private static int SafeExitCode(Process p)
    {
        try { return p.ExitCode; } catch { return -1; }
    }

    /// <summary>Pyytää agenttia lopettamaan siististi (virtuaalinäyttö poistetaan) ja lopettaa sen tarvittaessa.</summary>
    private static void StopAgent(Process agent, EventWaitHandle stopAgent)
    {
        stopAgent.Set();
        try
        {
            if (!agent.WaitForExit(8000))
            {
                ServiceLog.Write(Loc.T("Palvelinprosessi ei sulkeutunut: lopetetaan se"));
                agent.Kill();
                agent.WaitForExit(3000);
            }
        }
        catch { /* jo päättynyt */ }
        stopAgent.Reset();
    }

    /// <summary>Aiemmasta (kaatuneesta) palvelusta jäänyt agentti varaisi portin: pyydetään sitä lopettamaan.</summary>
    private static void StopStaleAgent(EventWaitHandle stopAgent)
    {
        if (!Mutex.TryOpenExisting(AgentMutexName, out var m)) return;
        m.Dispose();
        ServiceLog.Write(Loc.T("Edellinen palvelinprosessi on yhä käynnissä: pyydetään sitä lopettamaan"));
        stopAgent.Set();
        var until = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < until && Mutex.TryOpenExisting(AgentMutexName, out m)) { m.Dispose(); Thread.Sleep(250); }
        stopAgent.Reset();
    }

    /// <summary>
    /// Käynnistää agentin konsoli-istuntoon palvelun omalla SYSTEM-tunnuksella (istuntotunnus vaihdettu).
    /// SYSTEM-oikeuksilla agentti voi avata Winlogon-työpöydän ja syöttää korotettuihin ikkunoihin.
    /// </summary>
    private static Process LaunchAgent(uint session)
    {
        if (!OpenProcessToken(GetCurrentProcess(), TokenAllAccess, out var token)) throw Win32("OpenProcessToken");
        IntPtr dup = IntPtr.Zero;
        try
        {
            if (!DuplicateTokenEx(token, MaximumAllowed, IntPtr.Zero, 2 /* SecurityImpersonation */, 1 /* TokenPrimary */, out dup))
                throw Win32("DuplicateTokenEx");
            if (!SetTokenInformation(dup, 12 /* TokenSessionId */, ref session, sizeof(uint)))
                throw Win32("SetTokenInformation");
            var si = new STARTUPINFO { cb = Marshal.SizeOf<STARTUPINFO>(), lpDesktop = @"winsta0\default" };
            var cmd = new StringBuilder($"\"{Environment.ProcessPath}\" --agentti");
            // ympäristö periytyy palvelulta: ETAYHTEYS_DATA ja ETAYHTEYS_INBOX osoittavat asentajan kansioihin
            if (!CreateProcessAsUserW(dup, null, cmd, IntPtr.Zero, IntPtr.Zero, false, CreateNoWindow, IntPtr.Zero,
                                      Path.GetDirectoryName(Environment.ProcessPath), ref si, out var pi))
                throw Win32("CreateProcessAsUser");
            CloseHandle(pi.hThread);
            try { return Process.GetProcessById(pi.dwProcessId); }
            finally { CloseHandle(pi.hProcess); }
        }
        finally
        {
            if (dup != IntPtr.Zero) CloseHandle(dup);
            CloseHandle(token);
        }
    }

    // ================================================================ Win32

    private const uint NoSession = 0xFFFFFFFF;
    private const uint ScManagerConnect = 0x0001, ScManagerAllAccess = 0xF003F;
    private const uint ServiceQueryStatus = 0x0004, ServiceAllAccess = 0xF01FF;
    private const uint ServiceWin32OwnProcess = 0x10, ServiceAutoStart = 2, ServiceErrorNormal = 1;
    private const uint StateStopped = 1, StateStartPending = 2, StateStopPending = 3, StateRunning = 4;
    private const uint AcceptStop = 0x1, AcceptShutdown = 0x4, AcceptSessionChange = 0x80;
    private const uint ControlStop = 1, ControlInterrogate = 4, ControlShutdown = 5, ControlSessionChange = 0xE;
    private const uint ServiceConfigDescription = 1, ServiceConfigFailureActions = 2;
    private const int ErrorServiceDoesNotExist = 1060, ErrorServiceAlreadyRunning = 1056, ErrorServiceMarkedForDelete = 1072;
    private const uint TokenAllAccess = 0xF01FF, MaximumAllowed = 0x02000000, CreateNoWindow = 0x08000000;

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate void ServiceMainProc(int argc, IntPtr argv);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate uint HandlerExProc(uint control, uint eventType, IntPtr eventData, IntPtr context);

    [StructLayout(LayoutKind.Sequential)]
    private struct SERVICE_TABLE_ENTRY { public IntPtr lpServiceName; public IntPtr lpServiceProc; }

    [StructLayout(LayoutKind.Sequential)]
    private struct SERVICE_STATUS
    {
        public uint dwServiceType, dwCurrentState, dwControlsAccepted, dwWin32ExitCode, dwServiceSpecificExitCode, dwCheckPoint, dwWaitHint;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SERVICE_DESCRIPTION { public string lpDescription; }

    [StructLayout(LayoutKind.Sequential)]
    private struct SC_ACTION { public int Type; public uint Delay; }

    [StructLayout(LayoutKind.Sequential)]
    private struct SERVICE_FAILURE_ACTIONS
    {
        public uint dwResetPeriod;
        public IntPtr lpRebootMsg, lpCommand;
        public int cActions;
        public IntPtr lpsaActions;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct STARTUPINFO
    {
        public int cb;
        public string? lpReserved, lpDesktop, lpTitle;
        public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
        public short wShowWindow, cbReserved2;
        public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PROCESS_INFORMATION { public IntPtr hProcess, hThread; public int dwProcessId, dwThreadId; }

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr OpenSCManagerW(string? machine, string? database, uint access);
    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr OpenServiceW(IntPtr scm, string name, uint access);
    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateServiceW(IntPtr scm, string name, string displayName, uint access, uint type, uint start,
                                                uint error, string binaryPath, string? loadOrderGroup, IntPtr tagId,
                                                string? dependencies, string? account, string? password);
    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool ChangeServiceConfigW(IntPtr svc, uint type, uint start, uint error, string? binaryPath,
                                                    string? loadOrderGroup, IntPtr tagId, string? dependencies,
                                                    string? account, string? password, string? displayName);
    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool ChangeServiceConfig2W(IntPtr svc, uint level, ref SERVICE_DESCRIPTION info);
    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool ChangeServiceConfig2W(IntPtr svc, uint level, ref SERVICE_FAILURE_ACTIONS info);
    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool StartServiceW(IntPtr svc, int argc, IntPtr argv);
    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool ControlService(IntPtr svc, uint control, out SERVICE_STATUS status);
    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool QueryServiceStatus(IntPtr svc, out SERVICE_STATUS status);
    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool DeleteService(IntPtr svc);
    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool CloseServiceHandle(IntPtr h);
    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool StartServiceCtrlDispatcherW([In] SERVICE_TABLE_ENTRY[] table);
    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr RegisterServiceCtrlHandlerExW(string name, IntPtr handler, IntPtr context);
    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool SetServiceStatus(IntPtr h, ref SERVICE_STATUS status);
    [DllImport("kernel32.dll")]
    private static extern uint WTSGetActiveConsoleSessionId();
    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr h);
    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool DuplicateTokenEx(IntPtr token, uint access, IntPtr attributes, int impersonation, int type, out IntPtr newToken);
    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool SetTokenInformation(IntPtr token, int infoClass, ref uint info, int length);
    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CreateProcessAsUserW(IntPtr token, string? app, StringBuilder cmdLine, IntPtr procAttr, IntPtr threadAttr,
                                                    bool inherit, uint flags, IntPtr env, string? dir, ref STARTUPINFO si,
                                                    out PROCESS_INFORMATION pi);
}

/// <summary>Palvelun ja agentin loki (palvelu.log asetuskansiossa). Molemmat prosessit kirjoittavat samaan tiedostoon.</summary>
public static class ServiceLog
{
    public static string Source { get; set; } = "";
    private static readonly object gate = new();
    private const long MaxBytes = 1 << 20;

    public static void Write(string line)
    {
        lock (gate)
        {
            try
            {
                var path = WinService.LogPath;
                if (File.Exists(path) && new FileInfo(path).Length > MaxBytes) File.Move(path, path + ".1", true);
                using var fs = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
                using var w = new StreamWriter(fs);
                // HostServer-lokin rivit alkavat jo kellonajalla
                w.WriteLine(line.Length > 8 && line[2] == ':' && line[5] == ':' ? $"{DateTime.Now:yyyy-MM-dd} {Source,-8} {line}" : $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {Source,-8} {line}");
            }
            catch { /* loki ei saa kaataa palvelua */ }
        }
    }

    /// <summary>Lokin viimeiset rivit uusin ensin (käyttöliittymään).</summary>
    public static IReadOnlyList<string> Tail(int count)
    {
        try
        {
            using var fs = new FileStream(WinService.LogPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (fs.Length > 256 * 1024) fs.Seek(-256 * 1024, SeekOrigin.End);
            using var r = new StreamReader(fs);
            var lines = r.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            return lines.TakeLast(count).Reverse().ToList();
        }
        catch { return []; }
    }
}
