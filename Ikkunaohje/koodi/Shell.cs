using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;

namespace Lasi.UI;

/// <summary>Yhteinen ikkunarunko: oma otsikkorivi, tumma DWM-reuna, pyöristetyt kulmat ja animoitu tausta.</summary>
public static class Shell
{
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    /// <summary>Sovelluksen kuvake, esim. BitmapFrame.Create(new Uri("pack://application:,,,/Assets/App.ico")). Aseta ennen ikkunoiden luontia.</summary>
    public static ImageSource? AppIcon { get; set; }

    /// <summary>Valmistelee ikkunan: oma otsikkorivi (captionHeight = vedettävän alueen korkeus), tumma reuna ja pyöreät kulmat.</summary>
    public static void Prepare(Window w, double captionHeight = 70)
    {
        if (AppIcon != null) w.Icon = AppIcon;
        w.FontFamily = Ui.Font;
        w.Background = Glass.B(Glass.C(Glass.Theme.BgTop));
        w.UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(w, TextFormattingMode.Ideal);
        WindowChrome.SetWindowChrome(w, new WindowChrome
        {
            CaptionHeight = captionHeight,
            ResizeBorderThickness = new Thickness(6),
            GlassFrameThickness = new Thickness(0),
            CornerRadius = new CornerRadius(0),
            UseAeroCaptionButtons = false,
        });
        w.SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(w).Handle;
            int dark = 1, round = 2;
            DwmSetWindowAttribute(hwnd, 20, ref dark, 4);   // DWMWA_USE_IMMERSIVE_DARK_MODE
            DwmSetWindowAttribute(hwnd, 33, ref round, 4);  // DWMWA_WINDOW_CORNER_PREFERENCE = ROUND
            int border = unchecked((int)0xFFFFFFFE);        // DWMWA_COLOR_NONE: ei värillistä reunaa
            DwmSetWindowAttribute(hwnd, 34, ref border, 4);
        };
    }

    /// <summary>Taustan ja sisällön kerrokset; maksimoidessa reunus siirretään näytön sisään.</summary>
    public static Grid Root(Window w, GlassBackground bg, UIElement content)
    {
        var root = new Grid();
        root.Children.Add(bg);
        root.Children.Add(content);
        void Fit() => root.Margin = w.WindowState == WindowState.Maximized ? new Thickness(7) : new Thickness(0);
        w.StateChanged += (_, _) => { Fit(); bg.Paused = w.WindowState == WindowState.Minimized; };
        Fit();
        return root;
    }

    /// <summary>Otsikkorivin painikkeet (pienennä, suurenna, sulje).</summary>
    public static StackPanel CaptionButtons(Window w, bool minimize, bool maximize, Action? close = null)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
        if (minimize) p.Children.Add(CaptionButton(Ui.GMin, "Pienennä", () => w.WindowState = WindowState.Minimized, false));
        if (maximize)
        {
            var b = CaptionButton(Ui.GMax, "Suurenna", () => w.WindowState = w.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized, false);
            w.StateChanged += (_, _) => ((TextBlock)b.Child).Text = w.WindowState == WindowState.Maximized ? Ui.GRestore : Ui.GMax;
            p.Children.Add(b);
        }
        p.Children.Add(CaptionButton(Ui.GClose, "Sulje", close ?? w.Close, true));
        return p;
    }

    private static Border CaptionButton(string glyph, string tip, Action click, bool isClose)
    {
        var b = new Border
        {
            Width = 44,
            Height = 34,
            CornerRadius = new CornerRadius(12),
            Background = Brushes.Transparent,
            Child = new TextBlock
            {
                Text = glyph,
                FontFamily = Ui.Icons,
                FontSize = 10.5,
                Foreground = Glass.B(Glass.TextDim),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
            ToolTip = tip,
            Margin = new Thickness(2, 0, 0, 0),
        };
        WindowChrome.SetIsHitTestVisibleInChrome(b, true);
        b.MouseEnter += (_, _) =>
        {
            b.Background = Glass.B(isClose ? Glass.A(Glass.Accent3, 0x8C) : Color.FromArgb(0x1F, 255, 255, 255));
            ((TextBlock)b.Child).Foreground = Glass.B(Glass.Text);
        };
        b.MouseLeave += (_, _) =>
        {
            b.Background = Brushes.Transparent;
            ((TextBlock)b.Child).Foreground = Glass.B(Glass.TextDim);
        };
        b.MouseLeftButtonUp += (_, e) => { click(); e.Handled = true; };
        return b;
    }

    /// <summary>Sovelluksen nimi liukuvärillä ja alaotsikko.</summary>
    public static StackPanel AppTitle(string name, string sub)
    {
        var title = new TextBlock
        {
            Text = name,
            FontSize = 30,
            FontFamily = Ui.DisplayFont,
            FontWeight = FontWeights.SemiBold,
            Foreground = Ui.TitleBrush(),
        };
        var p = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        p.Children.Add(title);
        p.Children.Add(Ui.Text(sub, 13, Glass.TextDim).M(1, 0, 0, 0));
        return p;
    }

    /// <summary>Merkitsee elementin klikattavaksi otsikkorivin alueella.</summary>
    public static T Clickable<T>(this T e) where T : IInputElement
    {
        WindowChrome.SetIsHitTestVisibleInChrome(e, true);
        return e;
    }
}
