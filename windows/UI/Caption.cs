using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Etayhteys.Core;

namespace Etayhteys.UI;

/// <summary>Oma yläpalkin napit: pienennys, koko näyttöön / palautus ja sulkeminen (FolderLink-tyyli).</summary>
public sealed partial class MainWindow
{
    private TextBlock? maxGlyph;

    private UIElement CaptionBar()
    {
        var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        bar.Children.Add(CaptionButton("\uE921", () => WindowState = WindowState.Minimized, close: false));
        bar.Children.Add(CaptionButton(MaxGlyph(), ToggleMaximize, close: false, isMax: true));
        bar.Children.Add(CaptionButton("\uE8BB", () => Close(), close: true));
        StateChanged += (_, _) =>
        {
            if (maxGlyph != null) maxGlyph.Text = MaxGlyph();
            frame.CornerRadius = new CornerRadius(WindowState == WindowState.Maximized ? 0 : 64); // suurennettu ikkuna on suorakulmio
        };
        return bar;
    }

    private string MaxGlyph() => WindowState == WindowState.Maximized ? "\uE923" : "\uE922";

    private void ToggleMaximize() => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private Border CaptionButton(string glyph, Action onClick, bool close, bool isMax = false)
    {
        var tb = new TextBlock
        {
            Text = glyph, FontFamily = Ui.Icons, FontSize = 10, Foreground = Glass.B(Glass.TextDim),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        if (isMax) maxGlyph = tb;
        var b = new Border
        {
            Width = 44, Height = 34, CornerRadius = new CornerRadius(12), Background = Brushes.Transparent,
            Cursor = Cursors.Hand, Child = tb, Margin = new Thickness(2, 0, 0, 0),
        };
        // napit toimivat, vaikka ne ovat otsikkoalueella (muuten ikkuna luulisi niitä raahattavaksi)
        System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(b, true);
        b.MouseEnter += (_, _) => { b.Background = close ? Glass.B(Color.FromArgb(0x8C, 0xFF, 0x6F, 0x7D)) : Ui.Panel(0x26, 0x12); tb.Foreground = Glass.B(Glass.Text); };
        b.MouseLeave += (_, _) => { b.Background = Brushes.Transparent; tb.Foreground = Glass.B(Glass.TextDim); };
        b.MouseLeftButtonUp += (_, e) => { onClick(); e.Handled = true; };
        return b;
    }
}