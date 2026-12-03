using System.Runtime.InteropServices;

namespace Etayhteys.UI;

/// <summary>
/// Matalan tason näppäinkoukku: välittää Windows-näppäimet ja Alt+Tab / Alt+Esc / Ctrl+Esc etäkoneelle,
/// kun etäikkuna on aktiivinen. Muut näppäimet kulkevat normaalisti. Koukku toimii vain, kun etäikkuna on
/// edustalla, joten se ei häiritse muita sovelluksia.
/// Ctrl+Alt+Del ei ole mahdollinen näin: Windows käsittelee sen turvallisuussyistä ennen sovelluksia.
/// </summary>
internal sealed class KeyHook : IDisposable
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x100, WM_SYSKEYDOWN = 0x104;
    private const int VK_TAB = 0x09, VK_ESCAPE = 0x1B, VK_CONTROL = 0x11, VK_LWIN = 0x5B, VK_RWIN = 0x5C;
    private const uint LLKHF_ALTDOWN = 0x20;

    private delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);

    private readonly IntPtr window;
    private readonly Action<int, bool> forward;
    private readonly HookProc proc;
    private IntPtr hook;

    /// <param name="window">Etäikkunan HWND: koukku aktivoituu vain, kun se on edustalla.</param>
    /// <param name="forward">Lähettää näppäimen (virtuaalinäppäinkoodi, alas/ylös) etäkoneelle.</param>
    public KeyHook(IntPtr window, Action<int, bool> forward)
    {
        this.window = window;
        this.forward = forward;
        proc = Callback;
    }

    public void Install()
    {
        if (hook == IntPtr.Zero) hook = SetWindowsHookEx(WH_KEYBOARD_LL, proc, GetModuleHandle(null), 0);
    }

    public void Uninstall()
    {
        if (hook == IntPtr.Zero) return;
        UnhookWindowsHookEx(hook);
        hook = IntPtr.Zero;
    }

    public void Dispose() => Uninstall();

    private IntPtr Callback(int code, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            if (code >= 0 && GetForegroundWindow() == window)
            {
                var k = Marshal.PtrToStructure<KbdLlHookStruct>(lParam);
                int msg = wParam.ToInt32();
                bool down = msg is WM_KEYDOWN or WM_SYSKEYDOWN;
                bool alt = (k.flags & LLKHF_ALTDOWN) != 0;
                bool ctrl = (GetAsyncKeyState(VK_CONTROL) & 0x8000) != 0;
                bool intercept = k.vkCode is VK_LWIN or VK_RWIN
                    || (k.vkCode == VK_TAB && alt)
                    || (k.vkCode == VK_ESCAPE && (alt || ctrl));
                if (intercept)
                {
                    forward((int)k.vkCode, down);
                    return (IntPtr)1; // ei anneta Windowsin käsitellä näppäintä paikallisesti
                }
            }
        }
        catch
        {
            // koukun virhe ei saa estää näppäimistöä
        }
        return CallNextHookEx(hook, code, wParam, lParam);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KbdLlHookStruct
    {
        public uint vkCode, scanCode, flags, time;
        public IntPtr extraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, HookProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);
}
