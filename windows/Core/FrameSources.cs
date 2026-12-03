using System.Runtime.InteropServices;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace Etayhteys.Core;

/// <summary>Ruutupalaruudukko: merkitsee, mitkä 128 × 128 -palat ovat muuttuneet.</summary>
public sealed class TileGrid(int width, int height)
{
    public const int Size = 128;
    public readonly int Width = width, Height = height;
    public readonly int Cols = (width + Size - 1) / Size, Rows = (height + Size - 1) / Size;
    public readonly bool[] Dirty = new bool[((width + Size - 1) / Size) * ((height + Size - 1) / Size)];

    public void MarkAll() => Array.Fill(Dirty, true);

    public void Mark(int left, int top, int right, int bottom)
    {
        left = Math.Clamp(left, 0, Width); right = Math.Clamp(right, 0, Width);
        top = Math.Clamp(top, 0, Height); bottom = Math.Clamp(bottom, 0, Height);
        if (right <= left || bottom <= top) return;
        for (int ty = top / Size; ty <= (bottom - 1) / Size; ty++)
            for (int tx = left / Size; tx <= (right - 1) / Size; tx++)
                Dirty[ty * Cols + tx] = true;
    }

    public bool Any() => Array.IndexOf(Dirty, true) >= 0;
}

/// <summary>Kuvalähde: pitää yllä koko näytön BGRA-kuvaa ja kertoo muuttuneet alueet.</summary>
public unsafe interface IFrameSource : IDisposable
{
    int Width { get; }
    int Height { get; }
    int Stride { get; }
    byte* Pixels { get; }
    string Name { get; }
    /// <summary>Odottaa enintään timeoutMs uutta kuvaa ja merkitsee muuttuneet palat. True, jos kuva muuttui.</summary>
    bool Next(int timeoutMs, TileGrid grid);
}

public sealed class CaptureLostException(string message) : Exception(message);

public sealed class HdrOutputException() : Exception("Näytöllä on HDR käytössä");

/// <summary>
/// DXGI Desktop Duplication: näytönohjain antaa valmiin kuvan ja listan muuttuneista alueista.
/// Odottaa uutta kuvaa ilman suorittimen kuormaa, kun näytöllä ei tapahdu mitään.
/// </summary>
public sealed unsafe class DxgiSource : IFrameSource
{
    private readonly ID3D11Device device;
    private readonly ID3D11DeviceContext context;
    private readonly IDXGIOutputDuplication dup;
    private ID3D11Texture2D? staging;
    private readonly byte* pixels;
    private bool first = true;
    private Vortice.RawRect[] dirtyBuf = new Vortice.RawRect[64];
    private OutduplMoveRect[] moveBuf = new OutduplMoveRect[16];
    private byte[] shapeBuf = new byte[256 * 256 * 4 * 2];
    private readonly CursorOverlay cursor = new();

    public int Width { get; }
    public int Height { get; }
    public int Stride => Width * 4;
    public byte* Pixels => pixels;
    public string Name => "DXGI";

    private DxgiSource(IDXGIAdapter1 adapter, IDXGIOutput1 output, int w, int h)
    {
        D3D11.D3D11CreateDevice(adapter, DriverType.Unknown, DeviceCreationFlags.BgraSupport,
            [FeatureLevel.Level_11_1, FeatureLevel.Level_11_0, FeatureLevel.Level_10_1, FeatureLevel.Level_10_0],
            out device!, out context!).CheckError();
        dup = output.DuplicateOutput(device);
        Width = w; Height = h;
        pixels = (byte*)NativeMemory.AllocZeroed((nuint)(w * h * 4));
    }

    /// <summary>Luo kaappauksen näytölle, jonka työpöytäkoordinaatit vastaavat aluetta.</summary>
    /// <exception cref="HdrOutputException">Näytöllä on HDR käytössä (8-bittinen kaappaus vääristäisi värit).</exception>
    public static DxgiSource Create(ScreenRect rect)
    {
        using var factory = DXGI.CreateDXGIFactory1<IDXGIFactory1>();
        for (uint a = 0; factory.EnumAdapters1(a, out var adapter).Success; a++)
        {
            using (adapter)
            {
                for (uint o = 0; adapter.EnumOutputs(o, out var output).Success; o++)
                {
                    using (output)
                    {
                        var d = output.Description;
                        var c = d.DesktopCoordinates;
                        if (c.Left != rect.X || c.Top != rect.Y || c.Right - c.Left != rect.W || c.Bottom - c.Top != rect.H) continue;
                        using (var output6 = output.QueryInterfaceOrNull<IDXGIOutput6>())
                            if (output6 != null && output6.Description1.ColorSpace == ColorSpaceType.RgbFullG2084NoneP2020)
                                throw new HdrOutputException();
                        using var output1 = output.QueryInterface<IDXGIOutput1>();
                        return new DxgiSource(adapter, output1, rect.W, rect.H);
                    }
                }
            }
        }
        throw new CaptureLostException(Loc.F("DXGI-näyttöä ei löytynyt alueelle {0}", rect));
    }

    public bool Next(int timeoutMs, TileGrid grid)
    {
        var r = dup.AcquireNextFrame((uint)Math.Max(0, timeoutMs), out var info, out var resource);
        if (r == Vortice.DXGI.ResultCode.WaitTimeout) return false;
        if (r == Vortice.DXGI.ResultCode.AccessLost) throw new CaptureLostException(Loc.T("Työpöydän kaappaus keskeytyi (näyttötila tai työpöytä vaihtui)"));
        r.CheckError();
        try
        {
            bool changed = false;
            var rects = new List<(int L, int T, int R, int B)>();

            // Muuttunut sisältö (LastPresentTime == 0 tarkoittaa, että vain hiiri liikkui).
            if (info.LastPresentTime != 0)
            {
                using var tex = resource.QueryInterface<ID3D11Texture2D>();
                if (staging == null)
                {
                    var desc = tex.Description;
                    desc.Usage = ResourceUsage.Staging;
                    desc.BindFlags = BindFlags.None;
                    desc.CPUAccessFlags = CpuAccessFlags.Read;
                    desc.MiscFlags = ResourceOptionFlags.None;
                    desc.MipLevels = 1;
                    desc.ArraySize = 1;
                    staging = device.CreateTexture2D(desc);
                }
                context.CopyResource(staging, tex);

                bool full = first;
                if (!full && info.TotalMetadataBufferSize > 0)
                {
                    uint need = info.TotalMetadataBufferSize;
                    if (moveBuf.Length * 24 < need) moveBuf = new OutduplMoveRect[need / 24 + 1];
                    if (dup.GetFrameMoveRects((uint)(moveBuf.Length * 24), moveBuf, out uint moveBytes).Success)
                        for (int i = 0; i < moveBytes / 24; i++)
                        {
                            var m = moveBuf[i].DestinationRect;
                            rects.Add((m.Left, m.Top, m.Right, m.Bottom));
                        }
                    else full = true;
                    if (dirtyBuf.Length * 16 < need) dirtyBuf = new Vortice.RawRect[need / 16 + 1];
                    if (dup.GetFrameDirtyRects((uint)(dirtyBuf.Length * 16), dirtyBuf, out uint dirtyBytes).Success)
                        for (int i = 0; i < dirtyBytes / 16; i++)
                            rects.Add((dirtyBuf[i].Left, dirtyBuf[i].Top, dirtyBuf[i].Right, dirtyBuf[i].Bottom));
                    else full = true;
                }
                if (full) { rects.Clear(); rects.Add((0, 0, Width, Height)); }
                first = false;

                if (rects.Count > 0)
                {
                    var map = context.Map(staging, 0, MapMode.Read, Vortice.Direct3D11.MapFlags.None);
                    try
                    {
                        byte* src = (byte*)map.DataPointer;
                        int pitch = (int)map.RowPitch;
                        foreach (var (l0, t0, r0, b0) in rects)
                        {
                            int l = Math.Clamp(l0, 0, Width), rr = Math.Clamp(r0, 0, Width);
                            int t = Math.Clamp(t0, 0, Height), b = Math.Clamp(b0, 0, Height);
                            int bytes = (rr - l) * 4;
                            if (bytes <= 0) continue;
                            for (int y = t; y < b; y++)
                                Buffer.MemoryCopy(src + (long)y * pitch + l * 4, pixels + (long)y * Stride + l * 4, bytes, bytes);
                            grid.Mark(l, t, rr, b);
                        }
                    }
                    finally { context.Unmap(staging, 0); }
                    changed = true;
                }
            }

            // Hiiriosoitin: muoto (kun se vaihtuu) ja sijainti piirretään kuvaan.
            if (info.PointerShapeBufferSize > 0) RefreshCursorShape(info.PointerShapeBufferSize);
            var pos = info.PointerPosition;
            if (cursor.Update(pixels, Stride, Width, Height, grid, rects, pos.Visible, pos.Position.X, pos.Position.Y))
                changed = true;

            return changed;
        }
        finally
        {
            resource?.Dispose();
            dup.ReleaseFrame();
        }
    }

    private void RefreshCursorShape(uint bufferSize)
    {
        if (shapeBuf.Length < bufferSize) shapeBuf = new byte[bufferSize];
        fixed (byte* p = shapeBuf)
        {
            var result = dup.GetFramePointerShape((uint)shapeBuf.Length, (nint)p, out _, out var si);
            if (result.Success)
                cursor.SetShape((int)si.Type, shapeBuf, (int)si.Width, (int)si.Height, (int)si.Pitch, si.HotSpot.X, si.HotSpot.Y);
        }
    }

    public void Dispose()
    {
        staging?.Dispose();
        dup.Dispose();
        context.Dispose();
        device.Dispose();
        NativeMemory.Free(pixels);
    }
}

/// <summary>Varakaappaus GDI:llä (esim. jos DXGI ei ole käytettävissä). Merkitsee aina kaikki palat.</summary>
public sealed unsafe class GdiSource(ScreenRect rect) : IFrameSource
{
    private readonly ScreenCapture cap = new();
    private byte* bits;

    public int Width => rect.W;
    public int Height => rect.H;
    public int Stride => rect.W * 4;
    public byte* Pixels => bits;
    public string Name => "GDI";

    public bool Next(int timeoutMs, TileGrid grid)
    {
        if (timeoutMs > 0) Thread.Sleep(timeoutMs);
        fixed (byte* p = cap.Grab(rect)) bits = p; // DIB-muisti pysyy paikallaan seuraavaan kutsuun asti
        grid.MarkAll();
        return true;
    }

    public void Dispose() => cap.Dispose();
}
