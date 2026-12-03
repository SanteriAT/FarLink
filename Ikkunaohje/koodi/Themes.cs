using System.Windows.Media;

namespace Lasi.UI;

/// <summary>EQ16-lasityylin väriteemat (EQ16-lasityyli/teemat/*.json).</summary>
public record ColorTheme(string Id, string Name, uint BgTop, uint BgBottom, uint Accent, uint Accent2, uint Accent3, uint[] Blobs, uint DialogTop, uint DialogBottom);

public static class Themes
{
    public static readonly ColorTheme[] All =
    {
        new("aurora", "Revontuli", 0xFF070B1C, 0xFF160A2E, 0xFF5EE7FF, 0xFFA77BFF, 0xFFFF6FB1, new uint[] { 0xFF22C3FF, 0xFF8A4DFF, 0xFFFF4FA0, 0xFF3D5BFF }, 0xFF271D47, 0xFF120E2A),
        new("sunset", "Auringonlasku", 0xFF170809, 0xFF2A0E1E, 0xFFFFB45E, 0xFFFF5E8A, 0xFFFF7A59, new uint[] { 0xFFFF8A3D, 0xFFFF3D6E, 0xFFB13DFF, 0xFFFF5A2E }, 0xFF3A1A24, 0xFF1E0B12),
        new("ocean", "Meri", 0xFF03121A, 0xFF061D33, 0xFF4DF0D0, 0xFF4D8BFF, 0xFFFF7A9C, new uint[] { 0xFF1FD1C1, 0xFF2A6BFF, 0xFF00A3FF, 0xFF3DFFB0 }, 0xFF102C3D, 0xFF07161F),
        new("forest", "Metsä", 0xFF05130C, 0xFF0E2016, 0xFF7CF29C, 0xFF3DD6C8, 0xFFFF8A6B, new uint[] { 0xFF2EE68A, 0xFF1F9F7A, 0xFFB8E62E, 0xFF2E8AE6 }, 0xFF16301F, 0xFF0A1710),
        new("amethyst", "Ametisti", 0xFF10061C, 0xFF22082C, 0xFFD08CFF, 0xFFFF7AD9, 0xFFFF6F8E, new uint[] { 0xFFA04DFF, 0xFFFF4DC4, 0xFF6A4DFF, 0xFFE04DFF }, 0xFF2E1640, 0xFF170A21),
        new("gold", "Kulta", 0xFF110C04, 0xFF1F1408, 0xFFFFD36E, 0xFFFF9E4D, 0xFFFF6F6F, new uint[] { 0xFFFFB800, 0xFFFF7A00, 0xFFFFD84D, 0xFFB86E00 }, 0xFF33260F, 0xFF1A1208),
        new("graphite", "Grafiitti", 0xFF0A0B0F, 0xFF17191F, 0xFFE4E8F0, 0xFF98A3B8, 0xFFFF7A85, new uint[] { 0xFF6B7488, 0xFF3A4255, 0xFF8A93A6, 0xFF4A5368 }, 0xFF262A33, 0xFF14161B),
    };
}

/// <summary>Teeman värit käyttöliittymälle (vaihtuvat Glass.Apply:lla, minkä jälkeen näkymät rakennetaan uudelleen).</summary>
public static class Glass
{
    public static ColorTheme Theme { get; private set; } = Themes.All[0];
    public static int ThemeIndex { get; private set; }
    public static Color Accent => C(Theme.Accent);
    public static Color Accent2 => C(Theme.Accent2);
    public static Color Accent3 => C(Theme.Accent3);

    public static readonly Color Text = Color.FromArgb(0xFF, 0xFF, 0xFF, 0xFF);
    public static readonly Color TextDim = Color.FromArgb(0xB3, 0xFF, 0xFF, 0xFF);
    public static readonly Color TextFaint = Color.FromArgb(0x66, 0xFF, 0xFF, 0xFF);
    public static readonly Color Stroke = Color.FromArgb(0x33, 0xFF, 0xFF, 0xFF);
    public static readonly Color OnAccent = Color.FromArgb(0xFF, 0x0A, 0x0E, 0x1F);
    public static readonly Color Ok = Color.FromArgb(0xFF, 0x4C, 0xE3, 0xA0);
    public static readonly Color Warn = Color.FromArgb(0xFF, 0xFF, 0xC8, 0x57);
    public static readonly Color Error = Color.FromArgb(0xFF, 0xFF, 0x6F, 0x7D);
    public static readonly Color Stopped = Color.FromArgb(0x80, 0xFF, 0xFF, 0xFF);

    public static void Apply(int index)
    {
        ThemeIndex = Math.Clamp(index, 0, Themes.All.Length - 1);
        Theme = Themes.All[ThemeIndex];
    }

    public static Color C(uint argb) => Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);
    public static Color A(Color c, byte alpha) => Color.FromArgb(alpha, c.R, c.G, c.B);
    public static SolidColorBrush B(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
}
