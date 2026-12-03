namespace Etayhteys.Core;

/// <summary>
/// Piirtää kohdekoneen hiiriosoittimen suoraan kaapatun kuvan puskuriin.
/// DXGI Desktop Duplication ei sisällytä osoitinta kuvaan, joten se piirretään tässä.
/// Osoittimen alta talletetaan puhdas kuva, jotta osoitin voidaan siirtää ja poistaa siististi.
/// </summary>
public sealed unsafe class CursorOverlay
{
    // DXGI_OUTDUPL_POINTER_SHAPE_TYPE
    public const int ShapeMonochrome = 1, ShapeColor = 2, ShapeMaskedColor = 4;

    private byte[]? shape;     // BGRA, sw × sh
    private bool[]? xorMask;   // true = pikseli yhdistetään taustaan XOR:lla (MASKED_COLOR / MONOCHROME)
    private int sw, sh, hotX, hotY;

    private byte[] patch = [];  // talletettu taustakuva osoittimen alta, pw × ph × 4
    private int px, py, pw, ph;
    private bool drawn;

    /// <summary>Asettaa osoittimen kuvan DXGI:n osoitinpuskurista.</summary>
    public void SetShape(int type, byte[] data, int width, int height, int pitch, int hx, int hy)
    {
        hotX = hx; hotY = hy;
        if (width <= 0 || height <= 0) { shape = null; xorMask = null; return; }
        var bgra = new byte[width * height * 4];
        var xor = new bool[width * height];
        sw = width; sh = height;

        if (type == ShapeColor)
        {
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    Array.Copy(data, y * pitch + x * 4, bgra, (y * width + x) * 4, 4);
        }
        else if (type == ShapeMaskedColor)
        {
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    int s = y * pitch + x * 4, d = y * width + x;
                    byte a = data[s + 3];
                    bgra[d * 4] = data[s]; bgra[d * 4 + 1] = data[s + 1]; bgra[d * 4 + 2] = data[s + 2];
                    if (a == 0xFF) { xor[d] = true; bgra[d * 4 + 3] = 0xFF; }   // XOR-pikseli
                    else bgra[d * 4 + 3] = a;                                  // korvaa tai sekoita
                }
        }
        else if (type == ShapeMonochrome)
        {
            // Korkeus on kaksinkertainen: ylempi puolisko on AND-maski, alempi XOR-maski. 1 bitti / pikseli.
            int half = height / 2;
            sh = half;
            bgra = new byte[width * half * 4];
            xor = new bool[width * half];
            for (int y = 0; y < half; y++)
                for (int x = 0; x < width; x++)
                {
                    int byteIdx = y * pitch + x / 8, bit = 7 - (x % 8);
                    bool andBit = ((data[byteIdx] >> bit) & 1) != 0;
                    bool xorBit = ((data[(y + half) * pitch + x / 8] >> bit) & 1) != 0;
                    int d = y * width + x;
                    if (!andBit && !xorBit) { bgra[d * 4 + 3] = 0xFF; }                  // musta
                    else if (!andBit && xorBit) { bgra[d * 4] = bgra[d * 4 + 1] = bgra[d * 4 + 2] = 0xFF; bgra[d * 4 + 3] = 0xFF; } // valkoinen
                    else if (andBit && xorBit) { xor[d] = true; bgra[d * 4] = bgra[d * 4 + 1] = bgra[d * 4 + 2] = 0xFF; bgra[d * 4 + 3] = 0xFF; } // käänteinen
                    // andBit && !xorBit: läpinäkyvä
                }
        }
        else { shape = null; xorMask = null; return; }

        shape = bgra; xorMask = xor;
    }

    /// <summary>
    /// Päivittää osoittimen. dirty = alueet, jotka kuvapäivitys kirjoitti juuri (ne ovat jo puhtaita).
    /// Palauttaa true, jos jotain muuttui ja palat on merkitty.
    /// </summary>
    public bool Update(byte* pix, int stride, int fw, int fh, TileGrid grid,
                       List<(int L, int T, int R, int B)> dirty, bool visible, int x, int y)
    {
        bool changed = false;

        // 1) Palauta vanhan osoittimen alta, mitä kuvapäivitys ei ole jo korvannut.
        if (drawn)
        {
            for (int yy = 0; yy < ph; yy++)
                for (int xx = 0; xx < pw; xx++)
                {
                    int ax = px + xx, ay = py + yy;
                    if (InsideAny(dirty, ax, ay)) continue;
                    int s = (yy * pw + xx) * 4;
                    byte* d = pix + (long)ay * stride + ax * 4;
                    d[0] = patch[s]; d[1] = patch[s + 1]; d[2] = patch[s + 2]; d[3] = patch[s + 3];
                }
            grid.Mark(px, py, px + pw, py + ph);
            drawn = false;
            changed = true;
        }

        // 2) Piirrä osoitin uuteen paikkaan.
        if (visible && shape != null)
        {
            int left = x - hotX, top = y - hotY;
            int cl = Math.Max(0, left), ct = Math.Max(0, top);
            int cr = Math.Min(fw, left + sw), cb = Math.Min(fh, top + sh);
            if (cr > cl && cb > ct)
            {
                px = cl; py = ct; pw = cr - cl; ph = cb - ct;
                patch = new byte[pw * ph * 4];
                for (int yy = 0; yy < ph; yy++)
                    for (int xx = 0; xx < pw; xx++)
                    {
                        byte* s = pix + (long)(py + yy) * stride + (px + xx) * 4;
                        int d = (yy * pw + xx) * 4;
                        patch[d] = s[0]; patch[d + 1] = s[1]; patch[d + 2] = s[2]; patch[d + 3] = s[3];
                    }
                for (int yy = 0; yy < ph; yy++)
                    for (int xx = 0; xx < pw; xx++)
                    {
                        int si = (yy + (py - top)) * sw + (xx + (px - left));
                        int sIdx = si * 4;
                        byte sa = shape[sIdx + 3];
                        if (sa == 0 && !xorMask![si]) continue;
                        byte* d = pix + (long)(py + yy) * stride + (px + xx) * 4;
                        if (xorMask![si])
                        {
                            d[0] ^= shape[sIdx]; d[1] ^= shape[sIdx + 1]; d[2] ^= shape[sIdx + 2];
                        }
                        else if (sa == 0xFF)
                        {
                            d[0] = shape[sIdx]; d[1] = shape[sIdx + 1]; d[2] = shape[sIdx + 2];
                        }
                        else
                        {
                            int a = sa, ia = 255 - a;
                            d[0] = (byte)((shape[sIdx] * a + d[0] * ia) / 255);
                            d[1] = (byte)((shape[sIdx + 1] * a + d[1] * ia) / 255);
                            d[2] = (byte)((shape[sIdx + 2] * a + d[2] * ia) / 255);
                        }
                    }
                drawn = true;
                grid.Mark(px, py, px + pw, py + ph);
                changed = true;
            }
        }
        return changed;
    }

    private static bool InsideAny(List<(int L, int T, int R, int B)> rects, int x, int y)
    {
        foreach (var r in rects)
            if (x >= r.L && x < r.R && y >= r.T && y < r.B) return true;
        return false;
    }
}
