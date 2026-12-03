using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Etayhteys.UI;

/// <summary>
/// Sovittaa ikkunan sen näytön työalueeseen, jolla ikkuna on. Mitat annetaan DIP-yksikköinä
/// (Full HD 100 % = 1 DIP = 1 pikseli), ja ne muunnetaan näytön oman skaalauksen mukaan fyysisiksi
/// pikseleiksi. Näin ikkuna mahtuu myös esim. 2160p-näytölle 250 %:n skaalauksella.
/// </summary>
public static class WindowFit
{
    /// <summary>Ikkunan ja työalueen reunan väli DIP-yksikköinä.</summary>
    private const double Margin = 12;

    public readonly record struct Monitor(IntPtr Handle, RECT Work, double Scale)
    {
        public double WorkWidthDip => (Work.Right - Work.Left) / Scale;
        public double WorkHeightDip => (Work.Bottom - Work.Top) / Scale;
    }

    /// <summary>Näyttö, jolla hiiren osoitin on (uusi ikkuna avataan sinne, missä käyttäjä on).</summary>
    public static Monitor AtCursor()
    {
        GetCursorPos(out var p);
        return Info(MonitorFromPoint(p, 2));
    }

    public static Monitor Of(Window w) => Info(MonitorFromWindow(new WindowInteropHelper(w).Handle, 2));

    private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdc, IntPtr lprc, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc lpfnEnum, IntPtr data);

    /// <summary>Kaikki näytöt vasemmalta oikealle (etäikkunat voidaan avata eri näytöille).</summary>
    public static List<Monitor> All()
    {
        var handles = new List<IntPtr>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (h, _, _, _) => { handles.Add(h); return true; }, IntPtr.Zero);
        return handles.Select(Info).OrderBy(m => m.Work.Left).ThenBy(m => m.Work.Top).ToList();
    }

    /// <summary>Näyttö, jonka kanssa suorakulmio leikkaa; null, jos suorakulmio ei ole millään näytöllä.</summary>
    public static Monitor? ForRect(RECT r)
    {
        var h = MonitorFromRect(ref r, 0);
        return h == IntPtr.Zero ? null : Info(h);
    }

    private static Monitor Info(IntPtr h)
    {
        var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        GetMonitorInfoW(h, ref mi);
        double scale = GetDpiForMonitor(h, 0, out uint dpi, out _) == 0 && dpi > 0 ? dpi / 96.0 : 1.0;
        return new Monitor(h, mi.rcWork, scale);
    }

    /// <summary>
    /// Asettaa ikkunan koon (DIP) ja keskittää sen näytön työalueelle. Koko pienennetään tarvittaessa,
    /// jotta koko ikkuna otsikkopalkkeineen mahtuu näkyviin.
    /// </summary>
    public static void Place(Window w, Monitor m, double widthDip, double heightDip, RECT? position = null)
    {
        var (wPx, hPx) = Clamp(w, m, widthDip, heightDip);
        int x, y;
        if (position is { } p)
        {
            x = p.Left; y = p.Top;
        }
        else
        {
            x = m.Work.Left + (m.Work.Right - m.Work.Left - wPx) / 2;
            y = m.Work.Top + (m.Work.Bottom - m.Work.Top - hPx) / 2;
        }
        // pidä koko ikkuna (myös otsikkopalkki) työalueella
        x = Math.Clamp(x, m.Work.Left, Math.Max(m.Work.Left, m.Work.Right - wPx));
        y = Math.Clamp(y, m.Work.Top, Math.Max(m.Work.Top, m.Work.Bottom - hPx));
        SetWindowPos(new WindowInteropHelper(w).Handle, IntPtr.Zero, x, y, wPx, hPx, 0x0004 | 0x0010); // NOZORDER | NOACTIVATE
    }

    /// <summary>Pienentää ikkunan, jos se ei mahdu nykyisen näyttönsä työalueelle (esim. siirron jälkeen).</summary>
    public static void EnsureVisible(Window w)
    {
        if (w.WindowState != WindowState.Normal) return;
        var h = new WindowInteropHelper(w).Handle;
        if (h == IntPtr.Zero) return;
        var m = Of(w);
        GetWindowRect(h, out var r);
        int wPx = r.Right - r.Left, hPx = r.Bottom - r.Top;
        int ww = m.Work.Right - m.Work.Left, wh = m.Work.Bottom - m.Work.Top;
        bool tooBig = wPx > ww || hPx > wh;
        bool outside = r.Top < m.Work.Top || r.Bottom > m.Work.Bottom || r.Left < m.Work.Left - wPx / 2 || r.Right > m.Work.Right + wPx / 2;
        if (!tooBig && !outside) return;
        Place(w, m, Math.Min(wPx, ww) / m.Scale, Math.Min(hPx, wh) / m.Scale, r);
    }

    private static (int W, int H) Clamp(Window w, Monitor m, double widthDip, double heightDip)
    {
        double maxW = m.WorkWidthDip - 2 * Margin, maxH = m.WorkHeightDip - 2 * Margin;
        // pienimmät sallitut koot eivät saa estää mahtumista pienelle näytölle
        if (w.MinWidth > maxW) w.MinWidth = Math.Max(200, maxW);
        if (w.MinHeight > maxH) w.MinHeight = Math.Max(200, maxH);
        double dw = Math.Clamp(widthDip, w.MinWidth, Math.Max(w.MinWidth, maxW));
        double dh = Math.Clamp(heightDip, w.MinHeight, Math.Max(w.MinHeight, maxH));
        return ((int)Math.Round(dw * m.Scale), (int)Math.Round(dh * m.Scale));
    }

    public static RECT WindowRect(Window w)
    {
        GetWindowRect(new WindowInteropHelper(w).Handle, out var r);
        return r;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO { public int cbSize; public RECT rcMonitor; public RECT rcWork; public int dwFlags; }

    [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(POINT p, uint flags);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromRect(ref RECT r, uint flags);
    [DllImport("user32.dll")] private static extern bool GetMonitorInfoW(IntPtr h, ref MONITORINFO mi);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(IntPtr h, int type, out uint x, out uint y);
}
