"""Luo sovelluskuvakkeen (Assets/app.ico) EQ16-kuvakkeiden tyyliin (Revontuli-teema).

Tumma liukuväritausta ja värivalot, lasinen näyttö ja korostusliukuvärinen ruutu.
Käyttö: python tools/make_icon.py
"""
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageFilter

S = 1024  # piirretään isona ja pienennetään
OUT = Path(__file__).resolve().parent.parent / "Assets" / "app.ico"

BG_TOP, BG_BOTTOM = (0x07, 0x0B, 0x1C), (0x16, 0x0A, 0x2E)
ACCENTS = [(0x5E, 0xE7, 0xFF), (0xA7, 0x7B, 0xFF), (0xFF, 0x4F, 0xA0)]
BLOBS = [((0.24, 0.22), 0.55, (0x22, 0xC3, 0xFF), 0.70), ((0.82, 0.80), 0.58, (0x8A, 0x4D, 0xFF), 0.65),
         ((0.80, 0.18), 0.38, (0xFF, 0x4F, 0xA0), 0.35)]


def lerp(a, b, t):
    return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(len(a)))


def gradient(size, stops, diagonal=True):
    w, h = size
    img = Image.new("RGB", size)
    px = img.load()
    for y in range(h):
        for x in range(w):
            t = ((x / w + y / h) / 2) if diagonal else x / w
            for i in range(len(stops) - 1):
                if t <= (i + 1) / (len(stops) - 1) or i == len(stops) - 2:
                    k = (t - i / (len(stops) - 1)) * (len(stops) - 1)
                    px[x, y] = lerp(stops[i], stops[i + 1], max(0.0, min(1.0, k)))
                    break
    return img


def rounded_mask(size, box, radius):
    m = Image.new("L", size, 0)
    ImageDraw.Draw(m).rounded_rectangle(box, radius, fill=255)
    return m


def main():
    small = 256
    # tausta: liukuväri + värivalot
    bg = gradient((small, small), [BG_TOP, BG_BOTTOM]).resize((S, S), Image.BICUBIC).convert("RGBA")
    for (cx, cy), r, color, alpha in BLOBS:
        layer = Image.new("RGBA", (S, S), (0, 0, 0, 0))
        d = ImageDraw.Draw(layer)
        R = int(r * S)
        d.ellipse((cx * S - R, cy * S - R, cx * S + R, cy * S + R), fill=color + (int(255 * alpha),))
        layer = layer.filter(ImageFilter.GaussianBlur(S * 0.16))
        bg = Image.alpha_composite(bg, layer)

    art = bg.copy()
    d = ImageDraw.Draw(art)

    # lasinen näyttö
    mon = (int(S * 0.17), int(S * 0.22), int(S * 0.83), int(S * 0.70))
    glass = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    gl = Image.new("L", (S, S))
    gld = gl.load()
    for y in range(0, S, 4):
        for x in range(0, S, 4):
            v = int(0x40 + (0x0F - 0x40) * ((x + y) / (2 * S)))
            for yy in range(y, min(y + 4, S)):
                for xx in range(x, min(x + 4, S)):
                    gld[xx, yy] = v
    gl = ImageChops.multiply(gl, rounded_mask((S, S), mon, int(S * 0.07)))
    glass.paste((255, 255, 255, 255), (0, 0), gl)
    art = Image.alpha_composite(art, glass)
    d = ImageDraw.Draw(art)
    d.rounded_rectangle(mon, int(S * 0.07), outline=(255, 255, 255, 0x66), width=int(S * 0.012))

    # ruutu: korostusliukuväri ja hehku
    scr = (mon[0] + int(S * 0.045), mon[1] + int(S * 0.045), mon[2] - int(S * 0.045), mon[3] - int(S * 0.045))
    grad = gradient((128, 128), ACCENTS).resize((S, S), Image.BICUBIC).convert("RGBA")
    m = rounded_mask((S, S), scr, int(S * 0.04))
    glow = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    glow.paste(grad, (0, 0), m)
    glow = glow.filter(ImageFilter.GaussianBlur(S * 0.035))
    art = Image.alpha_composite(art, Image.blend(Image.new("RGBA", (S, S), (0, 0, 0, 0)), glow, 0.8))
    screen = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    screen.paste(grad, (0, 0), m)
    art = Image.alpha_composite(art, screen)
    d = ImageDraw.Draw(art)
    # virtuaalinäytön "kerros": pieni ikkuna ruudun päällä
    win = (int(S * 0.36), int(S * 0.36), int(S * 0.64), int(S * 0.56))
    d.rounded_rectangle(win, int(S * 0.025), fill=(10, 14, 31, 0xB0), outline=(255, 255, 255, 0xCC), width=int(S * 0.008))
    d.ellipse((win[0] + S * 0.03, win[1] + S * 0.03, win[0] + S * 0.055, win[1] + S * 0.055), fill=(255, 255, 255, 230))

    # jalusta
    d.rounded_rectangle((int(S * 0.46), mon[3], int(S * 0.54), int(S * 0.79)), int(S * 0.01), fill=(255, 255, 255, 0x40))
    d.rounded_rectangle((int(S * 0.34), int(S * 0.78), int(S * 0.66), int(S * 0.815)), int(S * 0.018), fill=(255, 255, 255, 0x80))

    # pyöristetty ulkomuoto
    out = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    out.paste(art, (0, 0), rounded_mask((S, S), (0, 0, S - 1, S - 1), int(S * 0.22)))

    OUT.parent.mkdir(parents=True, exist_ok=True)
    sizes = [(16, 16), (20, 20), (24, 24), (32, 32), (40, 40), (48, 48), (64, 64), (128, 128), (256, 256)]
    out.resize((256, 256), Image.LANCZOS).save(OUT, sizes=sizes)
    out.resize((512, 512), Image.LANCZOS).save(OUT.with_name("app.png"))
    print("Luotu", OUT)


if __name__ == "__main__":
    main()
