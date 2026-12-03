using System.Runtime.InteropServices;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace Etayhteys.Core;

public readonly record struct ScreenRect(int X, int Y, int W, int H);

/// <summary>Kohdekoneen fyysinen näyttö: laitenimi (esim. \\.\DISPLAY2), sijainti työpöydällä ja onko ensisijainen.</summary>
public readonly record struct PhysicalDisplay(string Device, ScreenRect Rect, bool Primary);

public sealed class VddException(string message) : Exception(message);

/// <summary>
/// Parsec Virtual Display Driverin (IddCx) IOCTL-rajapinta, ks. github.com/nomi-san/parsec-vdd (MIT).
/// Ajuri irrottaa lisätyt näytöt noin sekunnissa, jos sitä ei pingata alle 100 ms välein.
/// </summary>
public sealed unsafe class ParsecVdd : IDisposable
{
    public const string AdapterName = "Parsec Virtual Display Adapter";
    private const uint IoctlAdd = 0x0022E004, IoctlRemove = 0x0022A008, IoctlUpdate = 0x0022A00C, IoctlVersion = 0x0022E010;
    private static Guid adapterGuid = new(0x00B41627, 0x04C4, 0x429E, 0xA2, 0x6E, 0x02, 0x65, 0xCF, 0x50, 0xC8, 0xFA);

    private readonly SafeFileHandle handle;
    private readonly object sync = new();

    public ParsecVdd() => handle = Open();

    private static SafeFileHandle Open()
    {
        var devinfo = SetupDiGetClassDevsW(ref adapterGuid, IntPtr.Zero, IntPtr.Zero, 0x2 | 0x10);
        if (devinfo == IntPtr.Zero || devinfo == new IntPtr(-1)) throw new VddException(Loc.T("Parsec VDD -ajuria ei löytynyt."));
        try
        {
            for (uint i = 0; ; i++)
            {
                var ifdata = new SP_DEVICE_INTERFACE_DATA { cbSize = Marshal.SizeOf<SP_DEVICE_INTERFACE_DATA>() };
                if (!SetupDiEnumDeviceInterfaces(devinfo, IntPtr.Zero, ref adapterGuid, i, ref ifdata)) break;
                SetupDiGetDeviceInterfaceDetailW(devinfo, ref ifdata, IntPtr.Zero, 0, out uint size, IntPtr.Zero);
                if (size == 0) continue;
                var buf = Marshal.AllocHGlobal((int)size);
                try
                {
                    Marshal.WriteInt32(buf, IntPtr.Size == 8 ? 8 : 6);
                    if (!SetupDiGetDeviceInterfaceDetailW(devinfo, ref ifdata, buf, size, out _, IntPtr.Zero)) continue;
                    var path = Marshal.PtrToStringUni(buf + 4)!;
                    var h = CreateFileW(path, 0xC0000000, 3, IntPtr.Zero, 3, 0x80 | 0x20000000 | 0x40000000 | 0x80000000, IntPtr.Zero);
                    if (!h.IsInvalid) return h;
                    h.Dispose();
                }
                finally { Marshal.FreeHGlobal(buf); }
            }
            throw new VddException(Loc.T("Parsec VDD -laitetta ei voitu avata."));
        }
        finally { SetupDiDestroyDeviceInfoList(devinfo); }
    }

    private uint Ioctl(uint code, ReadOnlySpan<byte> data = default)
    {
        byte* inBuf = stackalloc byte[32];
        var span = new Span<byte>(inBuf, 32);
        span.Clear();
        data[..Math.Min(32, data.Length)].CopyTo(span);
        uint outVal = 0, transferred = 0;
        var ov = new NativeOverlapped { EventHandle = CreateEventW(IntPtr.Zero, true, false, null) };
        try
        {
            lock (sync)
            {
                if (!DeviceIoControl(handle, code, inBuf, 32, &outVal, 4, null, &ov) && Marshal.GetLastWin32Error() != 997)
                    throw new VddException(Loc.F("DeviceIoControl 0x{0} epäonnistui ({1})", code.ToString("X8"), Marshal.GetLastWin32Error()));
                if (!GetOverlappedResultEx(handle, &ov, &transferred, 5000, false))
                    throw new VddException(Loc.F("IOCTL 0x{0}: aikakatkaisu tai virhe ({1})", code.ToString("X8"), Marshal.GetLastWin32Error()));
            }
            return outVal;
        }
        finally { CloseHandle(ov.EventHandle); }
    }

    public int Version() => (int)Ioctl(IoctlVersion);
    public void Update() => Ioctl(IoctlUpdate);

    public int Add()
    {
        var index = (int)Ioctl(IoctlAdd);
        Update();
        return index;
    }

    public void Remove(int index)
    {
        Span<byte> be = stackalloc byte[2];
        be[0] = (byte)(index >> 8);
        be[1] = (byte)index; // 16-bittinen BE-indeksi
        Ioctl(IoctlRemove, be);
        Update();
    }

    public void Dispose() => handle.Dispose();

    /// <summary>Palauttaa ajurin version (esim. 45) tai null, jos ajuria ei ole.</summary>
    public static int? Probe()
    {
        try { using var v = new ParsecVdd(); return v.Version(); }
        catch { return null; }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SP_DEVICE_INTERFACE_DATA { public int cbSize; public Guid InterfaceClassGuid; public int Flags; public IntPtr Reserved; }

    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr SetupDiGetClassDevsW(ref Guid g, IntPtr enumerator, IntPtr hwnd, uint flags);
    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiEnumDeviceInterfaces(IntPtr devinfo, IntPtr devData, ref Guid g, uint index, ref SP_DEVICE_INTERFACE_DATA data);
    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool SetupDiGetDeviceInterfaceDetailW(IntPtr devinfo, ref SP_DEVICE_INTERFACE_DATA data, IntPtr detail, uint size, out uint required, IntPtr devInfoData);
    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiDestroyDeviceInfoList(IntPtr devinfo);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr sa, uint disposition, uint flags, IntPtr template);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateEventW(IntPtr sa, bool manualReset, bool initial, string? name);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(SafeFileHandle h, uint code, void* inBuf, uint inSize, void* outBuf, uint outSize, uint* returned, NativeOverlapped* ov);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetOverlappedResultEx(SafeFileHandle h, NativeOverlapped* ov, uint* transferred, uint ms, bool alertable);
}

/// <summary>Näyttöjen luettelointi ja tilan asetus.</summary>
public static class Displays
{
    private const int AttachedToDesktop = 0x1;
    private const uint EnumCurrentSettings = 0xFFFFFFFF;
    private const uint DmPosition = 0x20, DmBitsPerPel = 0x40000, DmPelsWidth = 0x80000, DmPelsHeight = 0x100000, DmDisplayFrequency = 0x400000;
    private const uint CdsUpdateRegistry = 0x1, CdsNoReset = 0x10000000;

    /// <summary>Parsec-näytöt, joilla on monitori: laitenimi → kiinnitetty työpöytään.</summary>
    public static Dictionary<string, bool> ParsecDisplays()
    {
        var res = new Dictionary<string, bool>();
        foreach (var dd in Adapters())
        {
            if (dd.DeviceString != ParsecVdd.AdapterName) continue;
            var mon = new DISPLAY_DEVICE { cb = Marshal.SizeOf<DISPLAY_DEVICE>() };
            if (EnumDisplayDevicesW(dd.DeviceName, 0, ref mon, 0))
                res[dd.DeviceName] = (dd.StateFlags & AttachedToDesktop) != 0;
        }
        return res;
    }

    private static IEnumerable<DISPLAY_DEVICE> Adapters()
    {
        for (uint i = 0; ; i++)
        {
            var dd = new DISPLAY_DEVICE { cb = Marshal.SizeOf<DISPLAY_DEVICE>() };
            if (!EnumDisplayDevicesW(null, i, ref dd, 0)) yield break;
            yield return dd;
        }
    }

    public static ScreenRect? Rect(string device)
    {
        var dm = new DEVMODE { dmSize = (ushort)Marshal.SizeOf<DEVMODE>() };
        if (!EnumDisplaySettingsW(device, EnumCurrentSettings, ref dm) || dm.dmPelsWidth == 0) return null;
        return new ScreenRect(dm.dmPositionX, dm.dmPositionY, (int)dm.dmPelsWidth, (int)dm.dmPelsHeight);
    }

    public static void SetMode(string device, int width, int height, int hz)
    {
        int x = 0;
        foreach (var dd in Adapters())
        {
            if (dd.DeviceName == device || (dd.StateFlags & AttachedToDesktop) == 0) continue;
            if (Rect(dd.DeviceName) is { } r) x = Math.Max(x, r.X + r.W); // muiden näyttöjen oikealle puolelle
        }
        var dm = new DEVMODE
        {
            dmSize = (ushort)Marshal.SizeOf<DEVMODE>(),
            dmFields = DmPelsWidth | DmPelsHeight | DmDisplayFrequency | DmPosition | DmBitsPerPel,
            dmPelsWidth = (uint)width, dmPelsHeight = (uint)height, dmDisplayFrequency = (uint)hz,
            dmBitsPerPel = 32, dmPositionX = x, dmPositionY = 0,
        };
        int rc = ChangeDisplaySettingsExW(device, ref dm, IntPtr.Zero, CdsUpdateRegistry | CdsNoReset, IntPtr.Zero);
        if (rc != 0) throw new VddException(Loc.F("Näyttötilan {0}×{1} @ {2} Hz asetus epäonnistui (koodi {3}).", width, height, hz, rc));
        ChangeDisplaySettingsExW(null, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero);
    }

    public static ScreenRect Primary() => new(0, 0, GetSystemMetrics(0), GetSystemMetrics(1));

    private const int PrimaryDevice = 0x4;

    /// <summary>Kohdekoneen fyysiset näytöt (ei Parsec-virtuaalinäyttöjä), vasemmalta oikealle.</summary>
    public static List<PhysicalDisplay> Physical()
    {
        var list = new List<PhysicalDisplay>();
        foreach (var dd in Adapters())
        {
            if ((dd.StateFlags & AttachedToDesktop) == 0 || dd.DeviceString == ParsecVdd.AdapterName) continue;
            if (Rect(dd.DeviceName) is { } r) list.Add(new PhysicalDisplay(dd.DeviceName, r, (dd.StateFlags & PrimaryDevice) != 0));
        }
        return list.OrderBy(d => d.Rect.X).ThenBy(d => d.Rect.Y).ToList();
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DISPLAY_DEVICE
    {
        public int cb;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
        public int StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
        public ushort dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
        public uint dmFields;
        public int dmPositionX, dmPositionY;
        public uint dmDisplayOrientation, dmDisplayFixedOutput;
        public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
        public ushort dmLogPixels;
        public uint dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
        public uint dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplayDevicesW(string? device, uint index, ref DISPLAY_DEVICE dd, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplaySettingsW(string device, uint mode, ref DEVMODE dm);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int ChangeDisplaySettingsExW(string device, ref DEVMODE dm, IntPtr hwnd, uint flags, IntPtr lParam);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int ChangeDisplaySettingsExW(string? device, IntPtr dm, IntPtr hwnd, uint flags, IntPtr lParam);
    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);
}

/// <summary>Luo virtuaalinäytön pyydetyllä resoluutiolla ja poistaa sen Stop()-kutsussa.</summary>
public sealed class VirtualDisplay(int width, int height, int hz, int customSlot, Action<string> log)
{
    private const string RegPath = @"SOFTWARE\Parsec\vdd";

    /// <summary>Ajurin valmiit tilat.</summary>
    public static readonly Dictionary<(int, int), int[]> Presets = new()
    {
        [(3840, 2160)] = [24, 30, 60, 144, 240],
        [(3440, 1440)] = [24, 30, 60, 144, 240],
        [(2560, 1440)] = [24, 30, 60, 144, 240],
        [(2560, 1080)] = [24, 30, 60, 144, 240],
        [(1920, 1080)] = [24, 30, 60, 144, 240],
        [(1600, 900)] = [60, 144, 240],
        [(1280, 720)] = [60, 144, 240],
    };

    public static bool IsPreset(int w, int h, int hz) => Presets.TryGetValue((w, h), out var r) && r.Contains(hz);

    /// <summary>Kaikki ajurin esiasetusten virkistystaajuudet: liukusäätimen napsahduskohdat.</summary>
    public static IReadOnlyList<double> PresetRates =>
        Presets.Values.SelectMany(v => v).Concat(new[] { 120, 160 }).Distinct().OrderBy(x => x).Select(x => (double)x).ToList();

    private ParsecVdd? vdd;
    private int? index;
    private Thread? pinger;
    private volatile bool stop;
    private int[]? slotBackup;
    private bool slotWritten;

    public string? Device { get; private set; }

    public ScreenRect Start()
    {
        if (!IsPreset(width, height, hz))
        {
            if (customSlot is < 0 or > 4) throw new VddException(Loc.T("custom_resolution_slot pitää olla 0–4."));
            try
            {
                slotBackup = ReadSlot();
                WriteSlot(width, height, hz);
                slotWritten = true;
                log(Loc.F("Mukautettu tila {0}×{1} @ {2} Hz kirjoitettu rekisteripaikkaan {3}", width, height, hz, customSlot));
            }
            catch (UnauthorizedAccessException)
            {
                throw new VddException(Loc.F("Tila {0}×{1} @ {2} Hz ei ole ajurin valmis tila, ja sen lisääminen vaatii, että palvelin on käynnissä järjestelmänvalvojana.", width, height, hz));
            }
        }

        var before = Displays.ParsecDisplays();
        vdd = new ParsecVdd();
        log(Loc.F("Parsec VDD -ajuri 0.{0}", vdd.Version()));
        index = vdd.Add();
        pinger = new Thread(PingLoop) { IsBackground = true, Name = "vdd-ping" };
        pinger.Start();

        // Ajuri voi näkyä useana \\.\DISPLAYn-laitteena. Ensisijaisesti valitaan laite, jonka
        // Windows juuri liitti työpöytään; jos sellaista ei tule, käytetään uutta laitetta.
        var t0 = DateTime.UtcNow;
        while (DateTime.UtcNow - t0 < TimeSpan.FromSeconds(10))
        {
            var now = Displays.ParsecDisplays();
            var attached = now.Where(kv => kv.Value && !(before.TryGetValue(kv.Key, out var was) && was))
                              .Select(kv => kv.Key).OrderBy(Num).FirstOrDefault();
            if (attached != null) { Device = attached; break; }
            if (DateTime.UtcNow - t0 > TimeSpan.FromSeconds(3))
            {
                var added = now.Keys.Where(k => !before.ContainsKey(k)).OrderBy(Num).FirstOrDefault();
                if (added != null) { Device = added; break; }
            }
            Thread.Sleep(100);
        }
        if (Device == null) { Stop(); throw new VddException(Loc.T("Virtuaalinäyttö ei ilmestynyt järjestelmään.")); }

        Exception? last = null;
        for (int i = 0; i < 20; i++) // näyttö ei välttämättä ole heti valmis tilanvaihtoon
        {
            try
            {
                Displays.SetMode(Device, width, height, hz);
                if (Displays.Rect(Device) is { } r && r.W == width && r.H == height)
                {
                    log(Loc.F("Virtuaalinäyttö {0}: {1}×{2} kohdassa ({3}, {4})", Device, r.W, r.H, r.X, r.Y));
                    return r;
                }
            }
            catch (VddException e) { last = e; }
            Thread.Sleep(250);
        }
        Stop();
        throw last ?? new VddException(Loc.T("Virtuaalinäytön resoluutiota ei saatu asetettua."));
    }

    private static int Num(string device) => int.TryParse(new string(device.Where(char.IsDigit).ToArray()), out var n) ? n : 0;

    public ScreenRect? CurrentRect() => Device != null ? Displays.Rect(Device) : null;

    private void PingLoop()
    {
        while (!stop)
        {
            try { vdd?.Update(); } catch (Exception e) { log(Loc.F("VDD-ping epäonnistui: {0}", e.Message)); }
            Thread.Sleep(50);
        }
    }

    public void Stop()
    {
        stop = true;
        pinger?.Join(1000);
        if (vdd != null)
        {
            try
            {
                if (index is { } i) { vdd.Remove(i); log(Loc.T("Virtuaalinäyttö poistettu")); }
            }
            catch (Exception e) { log(Loc.F("Näytön poisto epäonnistui: {0}", e.Message)); }
            vdd.Dispose();
            vdd = null;
        }
        if (slotWritten)
        {
            try
            {
                if (slotBackup is { } b) WriteSlot(b[0], b[1], b[2]);
                else Registry.LocalMachine.DeleteSubKey($@"{RegPath}\{customSlot}", false);
            }
            catch { /* ohitetaan */ }
            slotWritten = false;
        }
    }

    private int[]? ReadSlot()
    {
        using var k = Registry.LocalMachine.OpenSubKey($@"{RegPath}\{customSlot}");
        if (k?.GetValue("width") is int w && k.GetValue("height") is int h && k.GetValue("hz") is int z) return [w, h, z];
        return null;
    }

    private void WriteSlot(int w, int h, int z)
    {
        using var k = Registry.LocalMachine.CreateSubKey($@"{RegPath}\{customSlot}", true);
        k.SetValue("width", w, RegistryValueKind.DWord);
        k.SetValue("height", h, RegistryValueKind.DWord);
        k.SetValue("hz", z, RegistryValueKind.DWord);
    }
}
