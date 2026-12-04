using System.Runtime.InteropServices;
using System.Text.Json.Nodes;

namespace Etayhteys.Core;

/// <summary>Syöttää asiakkaan hiiri- ja näppäimistötapahtumat virtuaalinäytön alueelle (SendInput).</summary>
public sealed class InputInjector(Func<ScreenRect> rect, Action<string>? log = null)
{
    // Kukin virhekoodi kirjataan vain kerran, ettei loki täyty samasta viasta
    private static readonly HashSet<int> reportedErrors = new();
    private static readonly object reportLock = new();

    private const uint InputMouse = 0, InputKeyboard = 1;
    private const uint Move = 0x1, LeftDown = 0x2, LeftUp = 0x4, RightDown = 0x8, RightUp = 0x10, MiddleDown = 0x20, MiddleUp = 0x40;
    private const uint Wheel = 0x800, HWheel = 0x1000, VirtualDesk = 0x4000, Absolute = 0x8000;
    private const uint KeyExtended = 0x1, KeyUp = 0x2, KeyUnicode = 0x4;

    /// <summary>Näppäimet, jotka tarvitsevat "extended"-lipun.</summary>
    public static readonly HashSet<int> ExtendedVk = [0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x28, 0x2C, 0x2D, 0x2E, 0x5B, 0x5C, 0x5D, 0x6F, 0x90, 0xA3, 0xA5];

    private static readonly Dictionary<string, (uint Down, uint Up)> Buttons = new()
    {
        ["left"] = (LeftDown, LeftUp), ["right"] = (RightDown, RightUp), ["middle"] = (MiddleDown, MiddleUp),
    };

    private readonly HashSet<int> keys = new();
    private readonly HashSet<string> buttons = new();

    private (int, int) Abs(double nx, double ny)
    {
        var r = rect();
        double px = r.X + Math.Clamp(nx, 0, 1) * (r.W - 1);
        double py = r.Y + Math.Clamp(ny, 0, 1) * (r.H - 1);
        int vx = GetSystemMetrics(76), vy = GetSystemMetrics(77), vw = GetSystemMetrics(78), vh = GetSystemMetrics(79);
        return ((int)Math.Round((px - vx) * 65535 / Math.Max(vw - 1, 1)), (int)Math.Round((py - vy) * 65535 / Math.Max(vh - 1, 1)));
    }

    private void SendMouse(int dx, int dy, uint data, uint flags)
    {
        var inp = new INPUT { type = InputMouse };
        inp.u.mi = new MOUSEINPUT { dx = dx, dy = dy, mouseData = data, dwFlags = flags };
        Inject(ref inp);
    }

    /// <summary>Lähettää syötteen. Jos Windows hylkää sen (esim. UIPI: etualalla on korotettu ikkuna), kirjataan syy lokiin.</summary>
    private void Inject(ref INPUT inp)
    {
        // palvelutila: syöte menee sille työpöydälle, joka on näkyvissä (myös kirjautumisruutu ja UAC-kehote)
        InputDesktop.SyncThrottled();
        if (SendInput(1, ref inp, Marshal.SizeOf<INPUT>()) == 1) return;
        // työpöytä on voinut vaihtua juuri: yritetään kerran uudelleen oikealla työpöydällä
        if (InputDesktop.Sync() && SendInput(1, ref inp, Marshal.SizeOf<INPUT>()) == 1) return;
        int err = Marshal.GetLastWin32Error();
        if (InputDesktop.SwitchError is not 0 and var switchErr)
        {
            bool first;
            lock (reportLock) first = reportedErrors.Add(-switchErr);
            if (first) log?.Invoke(Loc.F("Syötettä ei voitu siirtää näkyvälle työpöydälle (Windows-virhe {0})", switchErr));
        }
        bool report;
        lock (reportLock) report = reportedErrors.Add(err);
        if (report && log != null)
        {
            string hint = err == 5
                ? " (todennäköisesti etualalla on ikkuna, jonka oikeustaso on korkeampi – esim. ylläpitäjän oikeuksilla ajettu ohjelma tai UAC-kysely)"
                : "";
            log($"Syötteen välitys epäonnistui: Windows-virhe {err}{hint}");
        }
    }

    public void MoveTo(double nx, double ny, uint extra = 0)
    {
        var (dx, dy) = Abs(nx, ny);
        SendMouse(dx, dy, 0, Move | Absolute | VirtualDesk | extra);
    }

    public void Button(string name, bool down, double nx, double ny)
    {
        if (!Buttons.TryGetValue(name, out var b)) return;
        MoveTo(nx, ny, down ? b.Down : b.Up);
        if (down) buttons.Add(name); else buttons.Remove(name);
    }

    public void Scroll(int delta, bool horizontal) => SendMouse(0, 0, unchecked((uint)delta), horizontal ? HWheel : Wheel);

    public void Key(int vk, bool down) => Key(vk, down, IntPtr.Zero);

    /// <param name="layout">Näppäimistöasettelu, jonka mukaan näppäimen paikkakoodi lasketaan (0 = tämän säikeen asettelu).</param>
    private void Key(int vk, bool down, IntPtr layout)
    {
        if (vk is <= 0 or >= 256) return;
        // Ctrl+Alt+Del (tai Ctrl+Alt+End kuten etätyöpöydässä): Windows ei hyväksy sitä SendInputilla,
        // joten palvelutilassa lähetetään Secure Attention Sequence
        if (down && (vk is 0x2E or 0x23) && InputDesktop.Follow && Held(0x11, 0xA2, 0xA3) && Held(0x12, 0xA4, 0xA5))
        {
            if (!InputDesktop.SendSecureAttention()) log?.Invoke(Loc.T("Ctrl+Alt+Del ei onnistunut"));
            return;
        }
        uint flags = down ? 0 : KeyUp;
        if (ExtendedVk.Contains(vk)) flags |= KeyExtended;
        var inp = new INPUT { type = InputKeyboard };
        uint scanCode = layout != IntPtr.Zero ? MapVirtualKeyExW((uint)vk, 0, layout) : MapVirtualKeyW((uint)vk, 0);
        inp.u.ki = new KEYBDINPUT { wVk = (ushort)vk, wScan = (ushort)scanCode, dwFlags = flags };
        Inject(ref inp);
        if (down) keys.Add(vk); else keys.Remove(vk);
    }

    private bool Held(params int[] vks) => vks.Any(keys.Contains);

    /// <summary>Kirjoitetun tekstin enimmäispituus yhdessä viestissä.</summary>
    public const int MaxText = 1000;

    private bool loggedText;

    /// <summary>
    /// Kirjoittaa tekstin (esim. Androidin näppäimistöltä). Merkki lähetetään näppäimenä sen ikkunan
    /// näppäimistöasettelulla, joka on edustalla (toimii myös kirjautumisruudussa ja UAC-kehotteessa), muuten
    /// Unicode-merkkinä. Asettelu luetaan edustan ikkunasta, koska palvelun oma asettelu voi olla eri (esim. englanti),
    /// jolloin ä, ö ja å eivät löytyisi tai menisivät väärälle näppäimelle. Rivinvaihto on Enter ja sarkain Tab.
    /// </summary>
    public void Text(string text)
    {
        if (text.Length > MaxText) text = text[..MaxText];
        InputDesktop.SyncThrottled();
        var layout = TargetLayout();
        foreach (char c in text)
        {
            if (c == '\r') continue;
            if (c == '\n') { Tap(0x0D, layout); continue; }
            if (c == '\t') { Tap(0x09, layout); continue; }
            short scan = VkKeyScanExW(c, layout);
            int vk = scan & 0xFF, shift = (scan >> 8) & 0xFF;
            bool asKey = scan != -1 && vk != 0xFF && shift is 0 or 1 or 6;
            if (!loggedText && c > 0x7F)
            {
                loggedText = true; // yksi diagnostiikkarivi istuntoa kohden
                log?.Invoke(asKey
                    ? Loc.F("Teksti: merkki {0} näppäimenä 0x{1:X2} (asettelu {2:X8})", c, vk, (long)layout & 0xFFFFFFFF)
                    : Loc.F("Teksti: merkki {0} Unicode-merkkinä (asettelu {1:X8})", c, (long)layout & 0xFFFFFFFF));
            }
            if (asKey)
            {
                // 1 = vaihto, 6 = AltGr (Ctrl+Alt), esim. @ ja € suomalaisella näppäimistöllä
                if ((shift & 2) != 0) Key(0x11, true, layout);
                if ((shift & 4) != 0) Key(0x12, true, layout);
                if ((shift & 1) != 0) Key(0x10, true, layout);
                Tap(vk, layout);
                if ((shift & 1) != 0) Key(0x10, false, layout);
                if ((shift & 4) != 0) Key(0x12, false, layout);
                if ((shift & 2) != 0) Key(0x11, false, layout);
            }
            else Unicode(c);
        }
    }

    /// <summary>Edustalla olevan ikkunan näppäimistöasettelu (muuten tämän säikeen asettelu).</summary>
    private static IntPtr TargetLayout()
    {
        var fg = GetForegroundWindow();
        if (fg != IntPtr.Zero)
        {
            uint tid = GetWindowThreadProcessId(fg, out _);
            var hkl = GetKeyboardLayout(tid);
            if (hkl != IntPtr.Zero) return hkl;
        }
        return GetKeyboardLayout(0);
    }

    private void Tap(int vk, IntPtr layout) { Key(vk, true, layout); Key(vk, false, layout); }

    private void Unicode(char c)
    {
        foreach (bool down in new[] { true, false })
        {
            var inp = new INPUT { type = InputKeyboard };
            inp.u.ki = new KEYBDINPUT { wVk = 0, wScan = c, dwFlags = KeyUnicode | (down ? 0 : KeyUp) };
            Inject(ref inp);
        }
    }

    public void ReleaseAll()
    {
        foreach (var vk in keys.ToList()) Key(vk, false);
        foreach (var b in buttons.ToList()) SendMouse(0, 0, 0, Buttons[b].Up);
        buttons.Clear();
    }

    public void Handle(JsonObject ev)
    {
        switch (ev.Str("type"))
        {
            case "move": MoveTo(ev.Num("x") ?? 0, ev.Num("y") ?? 0); break;
            case "button": Button(ev.Str("button") ?? "", ev.Bool("down"), ev.Num("x") ?? 0, ev.Num("y") ?? 0); break;
            case "wheel": Scroll(ev.Int("delta", 0), ev.Bool("horizontal")); break;
            case "key": Key(ev.Int("vk", 0), ev.Bool("down")); break;
            case "text": Text(ev.Str("text") ?? ""); break;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; }

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT { public uint type; public InputUnion u; }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint n, ref INPUT inputs, int size);
    // SendInput palauttaa lähetettyjen syötteiden määrän; 0 = hylätty (tarkista GetLastError)
    [DllImport("user32.dll")]
    private static extern uint MapVirtualKeyW(uint code, uint mapType);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern short VkKeyScanExW(char ch, IntPtr layout);
    [DllImport("user32.dll")]
    private static extern uint MapVirtualKeyExW(uint code, uint mapType, IntPtr layout);
    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);
    [DllImport("user32.dll")]
    private static extern IntPtr GetKeyboardLayout(uint threadId);
    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);
}
