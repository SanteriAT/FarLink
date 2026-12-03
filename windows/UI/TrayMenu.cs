using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace Etayhteys.UI;

/// <summary>Ilmoitusalueen valikko lasityylillä. Avautuu osoittimen kohdalle ja sulkeutuu, kun se menettää kohdistuksen.</summary>
public sealed class TrayMenu : Window
{
    private readonly int anchorX, anchorY;
    private bool closing;

    public TrayMenu(int x, int y, string status, Color statusColor, bool serverOn,
                    Action open, Action<bool> toggleServer, Action exit)
    {
        anchorX = x; anchorY = y;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        Topmost = true;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = -10000; Top = -10000; // sijoitetaan oikein, kun koko tiedetään
        UseLayoutRounding = true;

        void Run(Action a) { CloseMenu(); a(); }

        var title = new TextBlock { Text = Program.AppName, FontFamily = Ui.Font, FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = Ui.TitleBrush() };
        var ver = Ui.Text(Program.Version, 11.5, Glass.TextFaint);
        ver.Margin = new Thickness(8, 1, 0, 0);
        ver.VerticalAlignment = VerticalAlignment.Center;
        var head = new StackPanel { Orientation = Orientation.Horizontal, Children = { title, ver } };
        var stat = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 10) };
        stat.Children.Add(Ui.Dot(statusColor).M(1, 0, 8, 0));
        stat.Children.Add(Ui.Text(status, 12.5, Glass.TextDim));

        var toggle = new Toggle(serverOn) { Width = 46, Height = 28 };
        toggle.Toggled += on => Run(() => toggleServer(on));
        var serverRow = Row("", "Jaa tämä kone", null, toggle);
        serverRow.MouseLeftButtonUp += (_, e) => { if (!toggle.IsMouseOver) Run(() => toggleServer(!serverOn)); e.Handled = true; };

        var list = new StackPanel { Width = 260 };
        list.Children.Add(head);
        list.Children.Add(stat);
        list.Children.Add(Row("", "Avaa ikkuna", () => Run(open)));
        list.Children.Add(serverRow);
        list.Children.Add(new Border { Height = 1, Background = Glass.B(Color.FromArgb(0x26, 255, 255, 255)), Margin = new Thickness(4, 8, 4, 8) });
        var exitChip = Ui.Small("Sulje ohjelma", () => Run(exit), danger: true);
        exitChip.Padding = new Thickness(12, 8, 12, 8);
        list.Children.Add(exitChip);

        Content = new Border
        {
            Margin = new Thickness(18), // tilaa varjolle
            CornerRadius = new CornerRadius(22),
            Padding = new Thickness(16, 14, 16, 14),
            BorderThickness = new Thickness(1),
            BorderBrush = Glass.B(Color.FromArgb(0x4D, 255, 255, 255)),
            Background = new LinearGradientBrush(Glass.A(Glass.C(Glass.Theme.DialogTop), 0xF5), Glass.A(Glass.C(Glass.Theme.DialogBottom), 0xF5), new Point(0, 0), new Point(1, 1)),
            Effect = new DropShadowEffect { BlurRadius = 24, ShadowDepth = 6, Direction = 270, Opacity = 0.45, Color = Colors.Black },
            Child = list,
        };

        Deactivated += (_, _) => CloseMenu();
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) CloseMenu(); };
        ContentRendered += (_, _) => PlaceAtAnchor();
    }

    /// <summary>Valikkorivi: kuvake, teksti ja valinnainen oikea osa; korostus hiiren alla.</summary>
    private static Border Row(string glyph, string text, Action? click, UIElement? right = null)
    {
        var icon = new TextBlock { Text = glyph, FontFamily = Ui.Icons, FontSize = 16, Foreground = Glass.B(Glass.Accent), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
        var label = Ui.Text(text, 14, Glass.Text, true);
        label.VerticalAlignment = VerticalAlignment.Center;
        var left = new StackPanel { Orientation = Orientation.Horizontal, Children = { icon, label } };
        var content = right != null ? Ui.Split(left, right) : new Grid { Children = { left } };
        var row = new Border { CornerRadius = new CornerRadius(14), Padding = new Thickness(10, 9, 10, 9), Child = content, Background = Brushes.Transparent, Cursor = Cursors.Hand };
        row.MouseEnter += (_, _) => row.Background = Ui.Panel(0x2A, 0x10);
        row.MouseLeave += (_, _) => row.Background = Brushes.Transparent;
        if (click != null) row.MouseLeftButtonUp += (_, e) => { click(); e.Handled = true; };
        return row;
    }

    /// <summary>Sijoittaa valikon osoittimen ylä-/vasemmalle puolelle ja pitää sen näytön työalueella.</summary>
    private void PlaceAtAnchor()
    {
        var h = new WindowInteropHelper(this).Handle;
        GetWindowRect(h, out var r);
        int w = r.Right - r.Left, ht = r.Bottom - r.Top;
        var m = WindowFit.ForRect(new WindowFit.RECT { Left = anchorX, Top = anchorY, Right = anchorX + 1, Bottom = anchorY + 1 }) ?? WindowFit.AtCursor();
        int x = Math.Clamp(anchorX - w + (int)(18 * m.Scale), m.Work.Left, Math.Max(m.Work.Left, m.Work.Right - w));
        int y = Math.Clamp(anchorY - ht + (int)(18 * m.Scale), m.Work.Top, Math.Max(m.Work.Top, m.Work.Bottom - ht));
        SetWindowPos(h, IntPtr.Zero, x, y, 0, 0, 0x0001 | 0x0004); // NOSIZE | NOZORDER
        SetForegroundWindow(h);
        Activate();
    }

    private void CloseMenu()
    {
        if (closing) return;
        closing = true;
        Dispatcher.BeginInvoke(Close);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr h);
}
