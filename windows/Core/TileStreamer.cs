using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json.Nodes;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Etayhteys.Core;

/// <summary>
/// Matalan viiveen kuvavirta:
/// • DXGI-kaappaus herää vain, kun näyttö muuttuu, ja kertoo muuttuneet alueet.
/// • Vain muuttuneet 128 × 128 -palat pakataan JPEG-kuviksi, rinnakkain kaikilla ytimillä.
/// • Vuonhallinta: matkalla on enintään kaksi kuittaamatonta kuvaa, joten viive ei kasva jonoon.
///   Kun asiakas kuittaa, sille lähetetään heti uusin tila (välikuvat jätetään väliin).
/// • Laatu laskee automaattisesti, jos yhteys ei vedä, ja nousee takaisin, kun se vetää.
/// </summary>
internal sealed unsafe class TileStreamer(
    HostServer server, Sender sender, Func<ScreenRect> rect, Func<ScreenRect?> refreshRect,
    Func<int> targetFps, Func<int> targetQuality, Func<bool> stopped)
{
    private const int MaxInFlight = 2;
    private int inFlight;
    private readonly ConcurrentDictionary<uint, double> sentAt = new();
    private readonly Stopwatch sw = Stopwatch.StartNew();
    private double rttMs = -1;

    public void OnAck(JsonObject ev)
    {
        double now = sw.Elapsed.TotalMilliseconds;
        if (ev["ids"] is not JsonArray ids) return;
        foreach (var n in ids)
        {
            if (n is not JsonValue v || !v.TryGetValue<long>(out var id)) continue;
            if (!sentAt.TryRemove((uint)id, out var t)) continue;
            Interlocked.Decrement(ref inFlight);
            double sample = now - t;
            rttMs = rttMs < 0 ? sample : rttMs * 0.8 + sample * 0.2;
        }
    }

    /// <summary>Pienin väli kahden kuvan välillä pienille muutoksille (~120 Hz).</summary>
    private const double MinGap = 1.0 / 120;

    /// <summary>Alle tämän määrän muuttuneita palaa pidetään pienenä muutoksena (esim. hiiren osoitin).</summary>
    private const int SmallTileLimit = 6;

    private static bool SmallChange(TileGrid g)
    {
        int n = 0;
        foreach (var d in g.Dirty)
            if (d && ++n > SmallTileLimit) return false;
        return true;
    }

    public void Run()
    {
        IFrameSource? src = null;
        TileGrid? grid = null;
        byte* prev = null;
        uint frameId = 0;
        double lastSend = -1, lastRectCheck = 0, statsStart = 0;
        long bytes = 0;
        int frames = 0, attempts = 0, blocked = 0, failures = 0;
        double encodeMs = 0, gdiSince = 0;
        int reportedSwitchError = 0;
        int quality = targetQuality();
        try
        {
            while (!stopped())
            {
                double now = sw.Elapsed.TotalSeconds;
                if (now - lastRectCheck > 2)
                {
                    lastRectCheck = now;
                    if (refreshRect() is { } nr && src != null) // palauttaa arvon vain, jos alue muuttui
                    {
                        src.Dispose(); src = null; // näytön koko tai paikka muuttui
                        sender.SendJson(new JsonObject { ["type"] = "resize", ["width"] = nr.W, ["height"] = nr.H });
                    }
                }
                // palvelutila: kirjautumisruutu, lukitusnäyttö ja UAC-kehote ovat omalla työpöydällään
                if (InputDesktop.SyncThrottled())
                {
                    server.L(Loc.F("Työpöytä vaihtui: {0}", InputDesktop.CurrentInputName() ?? "?"));
                    src?.Dispose(); src = null;
                    if (failures < HdrFailures) failures = 0;
                }
                ReportSwitchError(ref reportedSwitchError);
                // palvelutila: GDI-varatapa (esim. DXGI ei ollut valmis kirjautumisen aikana) – kokeillaan DXGI:tä välillä uudelleen
                if (src is GdiSource && InputDesktop.Follow && failures < HdrFailures && now - gdiSince > 30)
                {
                    src.Dispose(); src = null;
                    failures = 4; // yksi DXGI-yritys, sitten takaisin GDI:hin
                }
                if (src == null)
                {
                    if (InputDesktop.Sync() && failures < HdrFailures) failures = 0;
                    ReportSwitchError(ref reportedSwitchError);
                    src = Open(rect(), ref failures);
                    if (src == null) { Thread.Sleep(200); continue; }
                    if (src is GdiSource) gdiSince = now;
                    grid = new TileGrid(src.Width, src.Height);
                    grid.MarkAll();
                    if (prev != null) System.Runtime.InteropServices.NativeMemory.Free(prev);
                    prev = (byte*)System.Runtime.InteropServices.NativeMemory.AllocZeroed((nuint)(src.Stride * src.Height + src.Stride));
                }

                double interval = 1.0 / Math.Max(1, targetFps());
                bool full = Volatile.Read(ref inFlight) >= MaxInFlight;
                double gap = SmallChange(grid!) ? MinGap : interval * 0.8;
                int wait = full ? 5
                    : src is DxgiSource && !grid!.Any() ? 50
                    : (int)Math.Clamp((lastSend + gap - now) * 1000, 1, 50);
                try { src.Next(wait, grid!); }
                catch (Exception e) when (e is CaptureLostException or SharpGen.Runtime.SharpGenException)
                {
                    server.L(Loc.F("Kaappaus aloitetaan uudelleen: {0}", e.Message));
                    src.Dispose(); src = null;
                    continue;
                }
                now = sw.Elapsed.TotalSeconds;

                if (now - statsStart >= 1)
                {
                    quality = Adapt(quality, attempts == 0 ? 0 : (double)blocked / attempts);
                    sender.SendJson(new JsonObject
                    {
                        ["type"] = "stats", ["rtt"] = rttMs < 0 ? null : Math.Round(rttMs, 1), ["fps"] = frames,
                        ["kbps"] = (int)(bytes * 8 / 1000 / Math.Max(0.001, now - statsStart)), ["quality"] = quality,
                        ["capture"] = src.Name, ["encode_ms"] = frames == 0 ? 0 : Math.Round(encodeMs / frames, 1),
                    });
                    statsStart = now; bytes = 0; frames = 0; attempts = 0; blocked = 0; encodeMs = 0;
                    ReleaseStaleFrames();
                }

                // 20 % väljyys: näytön 60 Hz -kuvat eivät saavu täsmälleen kuvavälin välein
                // Pieni muutos (esim. hiiri) lähetetään heti, muuten odotetaan kuvanopeuden mukaan.
                double sendGap = SmallChange(grid!) ? MinGap : interval * 0.8;
                if (!grid!.Any() || now - lastSend < sendGap) continue;
                attempts++;
                if (Volatile.Read(ref inFlight) >= MaxInFlight) { blocked++; continue; }

                double t0 = sw.Elapsed.TotalMilliseconds;
                var payload = BuildFrame(src, grid, prev, ++frameId, quality);
                if (payload == null) { frameId--; continue; }
                encodeMs += sw.Elapsed.TotalMilliseconds - t0;
                sentAt[frameId] = sw.Elapsed.TotalMilliseconds;
                Interlocked.Increment(ref inFlight);
                sender.Send(Proto.Tiles, payload);
                lastSend = now;
                bytes += payload.Length;
                frames++;
            }
        }
        finally
        {
            src?.Dispose();
            if (prev != null) System.Runtime.InteropServices.NativeMemory.Free(prev);
        }
    }

    /// <summary>failures-arvo HDR-näytölle: DXGI:tä ei yritetä uudelleen.</summary>
    private const int HdrFailures = 1000;

    /// <summary>Kirjaa kerran, jos kaappaussäiettä ei saatu siirrettyä näkyvälle työpöydälle.</summary>
    private void ReportSwitchError(ref int reported)
    {
        int err = InputDesktop.SwitchError;
        if (err == reported) return;
        reported = err;
        if (err != 0) server.L(Loc.F("Kaappausta ei voitu siirtää näkyvälle työpöydälle (Windows-virhe {0})", err));
    }

    private IFrameSource? Open(ScreenRect r, ref int failures)
    {
        if (failures < 5)
        {
            try
            {
                var s = DxgiSource.Create(r);
                server.L(Loc.F("Kaappaus: DXGI Desktop Duplication, {0}×{1}", r.W, r.H));
                failures = 0;
                return s;
            }
            catch (HdrOutputException)
            {
                failures = HdrFailures; // ei yritetä uudelleen: HDR-näytöllä DXGI-kuvan värit vääristyisivät
                server.L(Loc.T("Näytöllä on HDR käytössä, joten DXGI-kaappausta ei käytetä"));
            }
            catch (Exception e)
            {
                failures++;
                server.L(Loc.F("DXGI-kaappaus ei käytettävissä ({0})", e.Message));
                if (failures < 5) return null;
            }
        }
        server.L(Loc.F("Kaappaus: GDI (varatapa), {0}×{1}", r.W, r.H));
        return new GdiSource(r);
    }

    /// <summary>Laskee laatua, jos kuvat jonoutuvat tai viive kasvaa; nostaa takaisin tavoitteeseen.</summary>
    private int Adapt(int q, double saturation)
    {
        int target = targetQuality();
        if (saturation > 0.25 || rttMs > 150) q = Math.Max(30, q - 10);
        else if (saturation < 0.05 && rttMs is >= 0 and < 60) q += 5;
        return Math.Min(q, target);
    }

    /// <summary>Jos kuittauksia ei kuulu (esim. kadonnut viesti), vapautetaan jono 2 s jälkeen.</summary>
    private void ReleaseStaleFrames()
    {
        double now = sw.Elapsed.TotalMilliseconds;
        foreach (var (id, t) in sentAt)
            if (now - t > 2000 && sentAt.TryRemove(id, out _)) Interlocked.Decrement(ref inFlight);
        if (sentAt.IsEmpty) Volatile.Write(ref inFlight, 0);
    }

    /// <summary>
    /// Pakkaa muuttuneet palat. Viestin muoto (BE):
    /// [kuvan id u32][leveys u16][korkeus u16][palojen määrä u16] ja jokaiselle palalle
    /// [x u16][y u16][w u16][h u16][pituus u32][JPEG].
    /// </summary>
    internal static byte[]? BuildFrame(IFrameSource src, TileGrid grid, byte* prev, uint id, int quality)
    {
        byte* pix = src.Pixels;
        int stride = src.Stride, W = src.Width, H = src.Height;
        // 1) mitkä merkityistä paloista oikeasti muuttuivat (verrataan asiakkaalla olevaan kuvaan)
        var really = new bool[grid.Dirty.Length];
        bool any = false;
        Parallel.For(0, grid.Dirty.Length, i =>
        {
            if (!grid.Dirty[i]) return;
            int x = i % grid.Cols * TileGrid.Size, y = i / grid.Cols * TileGrid.Size;
            int w = Math.Min(TileGrid.Size, W - x), h = Math.Min(TileGrid.Size, H - y);
            for (int row = y; row < y + h; row++)
            {
                long off = (long)row * stride + x * 4;
                if (!new ReadOnlySpan<byte>(pix + off, w * 4).SequenceEqual(new ReadOnlySpan<byte>(prev + off, w * 4)))
                {
                    really[i] = true;
                    any = true;
                    return;
                }
            }
        });
        Array.Clear(grid.Dirty);
        if (!any) return null;

        // 2) vierekkäiset muuttuneet palat yhdistetään kaistaleiksi (enintään 8 palaa = 1024 px):
        //    vähemmän JPEG-otsakkeita ja kooderin luonteja, silti tarpeeksi osia rinnakkaistamiseen
        //    ja samanlevyiset kaistaleet peräkkäisillä riveillä yhdistetään (enintään 4 riviä = 512 px)
        const int MaxRun = 8, MaxRows = 4;
        var changed = new List<(int X, int Y, int W, int H)>();
        var open = new Dictionary<(int X, int W), (int Index, int Rows)>();
        for (int ty = 0; ty < grid.Rows; ty++)
        {
            var nextOpen = new Dictionary<(int X, int W), (int Index, int Rows)>();
            int tx = 0;
            while (tx < grid.Cols)
            {
                if (!really[ty * grid.Cols + tx]) { tx++; continue; }
                int start = tx;
                while (tx < grid.Cols && really[ty * grid.Cols + tx] && tx - start < MaxRun) tx++;
                int x = start * TileGrid.Size, y = ty * TileGrid.Size;
                int w = Math.Min(tx * TileGrid.Size, W) - x, h = Math.Min(TileGrid.Size, H - y);
                if (open.TryGetValue((x, w), out var o) && o.Rows < MaxRows)
                {
                    var r = changed[o.Index];
                    changed[o.Index] = (r.X, r.Y, r.W, r.H + h);
                    nextOpen[(x, w)] = (o.Index, o.Rows + 1);
                }
                else
                {
                    changed.Add((x, y, w, h));
                    nextOpen[(x, w)] = (changed.Count - 1, 1);
                }
            }
            open = nextOpen;
        }

        var jpegs = new byte[changed.Count][];
        // JPEG-pakkaus (WPF) säikeistössä: kaappaussäikeeseen ei saa syntyä ikkunaa, jotta se voi vaihtaa työpöytää
        OffThread.For(changed.Count, i =>
        {
            var (x, y, w, h) = changed[i];
            var bmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null,
                (IntPtr)(pix + (long)y * stride + x * 4), stride * (h - 1) + w * 4, stride);
            var enc = new JpegBitmapEncoder { QualityLevel = quality };
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using var ms = new MemoryStream(16 * 1024);
            enc.Save(ms);
            jpegs[i] = ms.ToArray();
        });
        foreach (var (x, y, w, h) in changed)
            for (int row = y; row < y + h; row++)
            {
                long off = (long)row * stride + x * 4;
                Buffer.MemoryCopy(pix + off, prev + off, w * 4, w * 4);
            }

        int size = 10 + jpegs.Sum(j => 12 + j.Length);
        var buf = new byte[size];
        var s = buf.AsSpan();
        BinaryPrimitives.WriteUInt32BigEndian(s, id);
        BinaryPrimitives.WriteUInt16BigEndian(s[4..], (ushort)W);
        BinaryPrimitives.WriteUInt16BigEndian(s[6..], (ushort)H);
        BinaryPrimitives.WriteUInt16BigEndian(s[8..], (ushort)changed.Count);
        int p = 10;
        for (int i = 0; i < changed.Count; i++)
        {
            var (x, y, w, h) = changed[i];
            BinaryPrimitives.WriteUInt16BigEndian(s[p..], (ushort)x);
            BinaryPrimitives.WriteUInt16BigEndian(s[(p + 2)..], (ushort)y);
            BinaryPrimitives.WriteUInt16BigEndian(s[(p + 4)..], (ushort)w);
            BinaryPrimitives.WriteUInt16BigEndian(s[(p + 6)..], (ushort)h);
            BinaryPrimitives.WriteUInt32BigEndian(s[(p + 8)..], (uint)jpegs[i].Length);
            jpegs[i].CopyTo(s[(p + 12)..]);
            p += 12 + jpegs[i].Length;
        }
        return buf;
    }
}
