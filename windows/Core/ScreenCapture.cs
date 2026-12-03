using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Etayhteys.Core;

/// <summary>Kaappaa virtuaalityöpöydän alueen GDI:llä ja pakkaa sen JPEG-kuvaksi.</summary>
public sealed unsafe class ScreenCapture : IDisposable
{
    private readonly IntPtr screenDc, memDc;
    private IntPtr bitmap, oldBitmap;
    private byte* bits;
    private int w, h;

    public ScreenCapture()
    {
        screenDc = GetDC(IntPtr.Zero);
        memDc = CreateCompatibleDC(screenDc);
    }

    public int Width => w;
    public int Height => h;

    private void Ensure(int width, int height)
    {
        if (width == w && height == h && bitmap != IntPtr.Zero) return;
        FreeBitmap();
        var bi = new BITMAPINFOHEADER { biSize = 40, biWidth = width, biHeight = -height, biPlanes = 1, biBitCount = 32 };
        bitmap = CreateDIBSection(screenDc, ref bi, 0, out var p, IntPtr.Zero, 0);
        if (bitmap == IntPtr.Zero) throw new InvalidOperationException(Loc.T("CreateDIBSection epäonnistui"));
        bits = (byte*)p;
        oldBitmap = SelectObject(memDc, bitmap);
        w = width; h = height;
    }

    /// <summary>Kaappaa alueen. Palautettu muisti on voimassa seuraavaan kutsuun asti.</summary>
    public ReadOnlySpan<byte> Grab(ScreenRect r)
    {
        Ensure(r.W, r.H);
        BitBlt(memDc, 0, 0, r.W, r.H, screenDc, r.X, r.Y, 0x00CC0020 | 0x40000000); // SRCCOPY | CAPTUREBLT
        DrawCursor(r);
        GdiFlush();
        return new ReadOnlySpan<byte>(bits, w * h * 4);
    }

    /// <summary>Piirtää hiiriosoittimen kaapattuun kuvaan (BitBlt ei sisällytä sitä).</summary>
    private void DrawCursor(ScreenRect r)
    {
        var ci = new CURSORINFO { cbSize = Marshal.SizeOf<CURSORINFO>() };
        if (!GetCursorInfo(ref ci) || (ci.flags & 1) == 0 || ci.hCursor == IntPtr.Zero) return; // CURSOR_SHOWING
        int hx = 0, hy = 0;
        if (GetIconInfo(ci.hCursor, out var ii))
        {
            hx = (int)ii.xHotspot; hy = (int)ii.yHotspot;
            if (ii.hbmMask != IntPtr.Zero) DeleteObject(ii.hbmMask);
            if (ii.hbmColor != IntPtr.Zero) DeleteObject(ii.hbmColor);
        }
        int x = ci.ptScreenPos.x - r.X - hx, y = ci.ptScreenPos.y - r.Y - hy;
        DrawIconEx(memDc, x, y, ci.hCursor, 0, 0, 0, IntPtr.Zero, 0x0003); // DI_NORMAL
    }

    public byte[] EncodeJpeg(int quality)
    {
        var src = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, (IntPtr)bits, w * h * 4, w * 4);
        var enc = new JpegBitmapEncoder { QualityLevel = Math.Clamp(quality, 10, 100) };
        enc.Frames.Add(BitmapFrame.Create(src));
        using var ms = new MemoryStream();
        enc.Save(ms);
        return ms.ToArray();
    }

    private void FreeBitmap()
    {
        if (bitmap == IntPtr.Zero) return;
        SelectObject(memDc, oldBitmap);
        DeleteObject(bitmap);
        bitmap = IntPtr.Zero;
        bits = null;
    }

    public void Dispose()
    {
        FreeBitmap();
        DeleteDC(memDc);
        ReleaseDC(IntPtr.Zero, screenDc);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFOHEADER
    {
        public int biSize, biWidth, biHeight;
        public short biPlanes, biBitCount;
        public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NPoint { public int x, y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct CURSORINFO { public int cbSize; public int flags; public IntPtr hCursor; public NPoint ptScreenPos; }

    [StructLayout(LayoutKind.Sequential)]
    private struct ICONINFO { public int fIcon; public uint xHotspot, yHotspot; public IntPtr hbmMask, hbmColor; }

    [DllImport("user32.dll")] private static extern bool GetCursorInfo(ref CURSORINFO pci);
    [DllImport("user32.dll")] private static extern bool GetIconInfo(IntPtr hIcon, out ICONINFO piconinfo);
    [DllImport("user32.dll")]
    private static extern bool DrawIconEx(IntPtr hdc, int xLeft, int yTop, IntPtr hIcon, int cxWidth, int cyWidth, uint istepIfAniCur, IntPtr hbrFlickerFreeDraw, uint diFlags);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool GdiFlush();
    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateDIBSection(IntPtr dc, ref BITMAPINFOHEADER bi, uint usage, out IntPtr bits, IntPtr section, uint offset);
    [DllImport("gdi32.dll")]
    private static extern bool BitBlt(IntPtr dst, int x, int y, int w, int h, IntPtr src, int sx, int sy, uint rop);
}
