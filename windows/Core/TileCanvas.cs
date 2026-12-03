using System.Buffers;
using System.Buffers.Binary;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Etayhteys.Core;

/// <summary>
/// Asiakkaan kuvapuskuri: purkaa vastaanotetut ruutupalat rinnakkain ja kokoaa ne koko näytön kuvaksi.
/// Näyttö kopioi puskurista vain muuttuneen alueen (Dirty).
/// </summary>
public sealed class TileCanvas
{
    public readonly object Sync = new();
    public int Width { get; private set; }
    public int Height { get; private set; }
    public int Stride => Width * 4;
    /// <summary>BGRA-kuva (+ yksi ylimääräinen rivi, jotta WritePixels-tarkistukset menevät läpi).</summary>
    public byte[] Buffer { get; private set; } = [];
    /// <summary>Muuttunut alue edellisen näytön jälkeen (L, T, R, B) tai null.</summary>
    public (int L, int T, int R, int B)? Dirty { get; set; }
    public bool Resized { get; set; }

    /// <summary>Purkaa ruutupalaviestin ja palauttaa kuvan tunnisteen.</summary>
    public uint Apply(byte[] data)
    {
        var s = data.AsSpan();
        uint id = BinaryPrimitives.ReadUInt32BigEndian(s);
        int w = BinaryPrimitives.ReadUInt16BigEndian(s[4..]);
        int h = BinaryPrimitives.ReadUInt16BigEndian(s[6..]);
        int n = BinaryPrimitives.ReadUInt16BigEndian(s[8..]);
        var tiles = new (int X, int Y, int W, int H, int Off, int Len)[n];
        int p = 10;
        for (int i = 0; i < n; i++)
        {
            int len = (int)BinaryPrimitives.ReadUInt32BigEndian(s[(p + 8)..]);
            tiles[i] = (BinaryPrimitives.ReadUInt16BigEndian(s[p..]), BinaryPrimitives.ReadUInt16BigEndian(s[(p + 2)..]),
                        BinaryPrimitives.ReadUInt16BigEndian(s[(p + 4)..]), BinaryPrimitives.ReadUInt16BigEndian(s[(p + 6)..]), p + 12, len);
            p += 12 + len;
            if (p > data.Length) throw new ProtocolException(Loc.T("Katkennut ruutupalaviesti"));
        }

        // pura rinnakkain väliaikaisiin puskureihin (ei lukitusta)
        var decoded = new byte[n][];
        Parallel.For(0, n, i =>
        {
            var t = tiles[i];
            var dec = new JpegBitmapDecoder(new MemoryStream(data, t.Off, t.Len, false), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            BitmapSource f = dec.Frames[0];
            if (f.Format != PixelFormats.Bgr32) f = new FormatConvertedBitmap(f, PixelFormats.Bgr32, null, 0);
            var buf = ArrayPool<byte>.Shared.Rent(t.W * t.H * 4);
            f.CopyPixels(new Int32Rect(0, 0, t.W, t.H), buf, t.W * 4, 0);
            decoded[i] = buf;
        });

        lock (Sync)
        {
            if (w != Width || h != Height)
            {
                Width = w; Height = h;
                Buffer = new byte[w * h * 4 + w * 4];
                Resized = true;
                Dirty = (0, 0, w, h);
            }
            for (int i = 0; i < n; i++)
            {
                var t = tiles[i];
                int rowBytes = t.W * 4;
                for (int row = 0; row < t.H; row++)
                    System.Buffer.BlockCopy(decoded[i], row * rowBytes, Buffer, ((t.Y + row) * Width + t.X) * 4, rowBytes);
                ArrayPool<byte>.Shared.Return(decoded[i]);
                Dirty = Dirty is { } d
                    ? (Math.Min(d.L, t.X), Math.Min(d.T, t.Y), Math.Max(d.R, t.X + t.W), Math.Max(d.B, t.Y + t.H))
                    : (t.X, t.Y, t.X + t.W, t.Y + t.H);
            }
        }
        return id;
    }
}
