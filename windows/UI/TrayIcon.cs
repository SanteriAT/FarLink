using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Etayhteys.Core;

namespace Etayhteys.UI;

/// <summary>
/// Kuvake tehtäväpalkin ilmoitusalueella (Shell_NotifyIcon). Toimii omalla piilotetulla ikkunallaan,
/// joten pääikkunan voi piilottaa. Kuvake lisätään uudelleen, jos Resurssienhallinta käynnistyy uudelleen.
/// </summary>
public sealed class TrayIcon : IDisposable
{
    private const int CallbackMessage = 0x8000 + 1; // WM_APP + 1
    private const uint NimAdd = 0, NimModify = 1, NimDelete = 2, NimSetVersion = 4;
    private const uint NifMessage = 0x1, NifIcon = 0x2, NifTip = 0x4, NifInfo = 0x10, NifShowTip = 0x80;
    private const int NinSelect = 0x400, NinKeySelect = 0x401, WmContextMenu = 0x7B, WmLButtonDblClk = 0x203;

    private readonly HwndSource window;
    private readonly uint taskbarCreated;
    private readonly IntPtr icon;
    private string tooltip;
    private bool added;

    /// <summary>Vasen napsautus tai Enter.</summary>
    public event Action? Activated;
    /// <summary>Oikea napsautus; parametrina osoittimen kohta fyysisinä pikseleinä.</summary>
    public event Action<int, int>? MenuRequested;

    public TrayIcon(string tooltip)
    {
        this.tooltip = tooltip;
        // tavallinen (näkymätön) ylätason ikkuna: vain sellainen saa TaskbarCreated-viestin
        window = new HwndSource(new HwndSourceParameters("EtayhteysTray") { Width = 0, Height = 0, WindowStyle = 0 });
        window.AddHook(WndProc);
        taskbarCreated = RegisterWindowMessageW("TaskbarCreated");
        icon = LoadAppIcon();
        Add();
    }

    public void SetTooltip(string text)
    {
        tooltip = text.Length > 127 ? text[..127] : text;
        if (!added) return;
        var d = Data(NifTip | NifShowTip);
        Shell_NotifyIconW(NimModify, ref d);
    }

    /// <summary>Näyttää Windowsin ilmoituksen kuvakkeen kohdalta.</summary>
    public void Notify(string title, string text)
    {
        var d = Data(NifInfo);
        d.szInfoTitle = title;
        d.szInfo = text;
        d.dwInfoFlags = 0x4 | 0x20; // NIIF_USER | NIIF_LARGE_ICON: sovelluksen oma kuvake
        Shell_NotifyIconW(NimModify, ref d);
    }

    private void Add()
    {
        var d = Data(NifMessage | NifIcon | NifTip | NifShowTip);
        added = Shell_NotifyIconW(NimAdd, ref d);
        d.uVersion = 4; // NOTIFYICON_VERSION_4
        Shell_NotifyIconW(NimSetVersion, ref d);
    }

    private NOTIFYICONDATAW Data(uint flags) => new()
    {
        cbSize = Marshal.SizeOf<NOTIFYICONDATAW>(),
        hWnd = window.Handle,
        uID = 1,
        uFlags = flags,
        uCallbackMessage = CallbackMessage,
        hIcon = icon,
        szTip = tooltip,
        szInfo = "",
        szInfoTitle = "",
    };

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == CallbackMessage)
        {
            int ev = (int)(lParam.ToInt64() & 0xFFFF);
            switch (ev)
            {
                case NinSelect or NinKeySelect or WmLButtonDblClk:
                    Activated?.Invoke();
                    break;
                case WmContextMenu:
                    long w = wParam.ToInt64();
                    MenuRequested?.Invoke((short)(w & 0xFFFF), (short)((w >> 16) & 0xFFFF));
                    break;
            }
            handled = true;
        }
        else if (msg == (int)taskbarCreated)
        {
            Add(); // Resurssienhallinta käynnistyi uudelleen
        }
        return IntPtr.Zero;
    }

    /// <summary>Lataa sovelluskuvakkeen ilmoitusalueen koossa (järjestelmän DPI:n mukaan).</summary>
    private static IntPtr LoadAppIcon()
    {
        var path = Path.Combine(Store.DataDir, "app.ico");
        try
        {
            var res = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/app.ico"));
            if (res != null)
            {
                using var ms = new MemoryStream();
                res.Stream.CopyTo(ms);
                if (!File.Exists(path) || new FileInfo(path).Length != ms.Length)
                {
                    Directory.CreateDirectory(Store.DataDir);
                    File.WriteAllBytes(path, ms.ToArray());
                }
            }
        }
        catch { /* käytetään oletuskuvaketta */ }
        uint dpi = GetDpiForSystem();
        int size = GetSystemMetricsForDpi(49, dpi); // SM_CXSMICON
        var h = LoadImageW(IntPtr.Zero, path, 1, size, size, 0x10); // IMAGE_ICON, LR_LOADFROMFILE
        return h != IntPtr.Zero ? h : LoadIconW(IntPtr.Zero, new IntPtr(32512));
    }

    public void Dispose()
    {
        if (added)
        {
            var d = Data(0);
            Shell_NotifyIconW(NimDelete, ref d);
            added = false;
        }
        window.RemoveHook(WndProc);
        window.Dispose();
        if (icon != IntPtr.Zero) DestroyIcon(icon);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NOTIFYICONDATAW
    {
        public int cbSize;
        public IntPtr hWnd;
        public uint uID;
        public uint uFlags;
        public int uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
        public uint dwState;
        public uint dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
        public uint uVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
        public uint dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern bool Shell_NotifyIconW(uint msg, ref NOTIFYICONDATAW data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterWindowMessageW(string name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr LoadImageW(IntPtr inst, string name, uint type, int cx, int cy, uint flags);
    [DllImport("user32.dll")] private static extern IntPtr LoadIconW(IntPtr inst, IntPtr name);
    [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr h);
    [DllImport("user32.dll")] private static extern uint GetDpiForSystem();
    [DllImport("user32.dll")] private static extern int GetSystemMetricsForDpi(int index, uint dpi);
}
