using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using EQ16.Core;

namespace EQ16.UI;

/// <summary>Lasityylin rakennuspalat (vastaavat Android-version Glass-apufunktioita).</summary>
public static class Ui
{
    public static readonly FontFamily Font = new("Segoe UI Variable Text, Segoe UI");
    public static readonly FontFamily Icons = new("Segoe Fluent Icons, Segoe MDL2 Assets");

    public static Brush Panel(byte hi = 0x2E, byte lo = 0x0D) =>
        new LinearGradientBrush(Color.FromArgb(hi, 255, 255, 255), Color.FromArgb(lo, 255, 255, 255), new Point(0, 0), new Point(1, 1));

    public static Brush AccentBrush() => new LinearGradientBrush(Glass.A(Glass.Accent, 0xE6), Glass.A(Glass.Accent2, 0xE6), new Point(0, 0), new Point(1, 0));

    public static Border Card(UIElement? child = null, double pad = 16) => new()
    {
        Background = Panel(),
        BorderBrush = Glass.B(Color.FromArgb(0x33, 255, 255, 255)),
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(22),
        Padding = new Thickness(pad),
        Margin = new Thickness(0, 0, 0, 12),
        Child = child,
    };

    public static TextBlock Text(string s, double size = 13, Color? color = null, bool medium = false) => new()
    {
        Text = s,
        FontSize = size,
        FontFamily = Font,
        FontWeight = medium ? FontWeights.SemiBold : FontWeights.Normal,
        Foreground = Glass.B(color ?? Glass.Text),
        TextWrapping = TextWrapping.Wrap,
    };

    public static StackPanel Title(string title, string? sub)
    {
        var p = new StackPanel();
        p.Children.Add(Text(title, 16, Glass.Text, true));
        if (!string.IsNullOrEmpty(sub)) { var t = Text(sub, 12, Glass.TextDim); t.Margin = new Thickness(0, 3, 0, 0); p.Children.Add(t); }
        return p;
    }

    /// <summary>Pyöristetty painike / valintapilleri.</summary>
    public static Chip Chip(string label, Action onClick, bool selected = false) => new(label, onClick) { Selected = selected };

    public static StackPanel Col(params UIElement[] items)
    {
        var p = new StackPanel();
        foreach (var i in items) p.Children.Add(i);
        return p;
    }

    /// <summary>Rivi, jossa elementit jaetaan tasaisesti (kuten Androidin painonjako).</summary>
    public static Grid Row(double gap, params UIElement[] items)
    {
        var g = new Grid();
        for (int i = 0; i < items.Length; i++)
        {
            if (i > 0) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(gap) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetColumn(items[i], i * 2);
            g.Children.Add(items[i]);
        }
        return g;
    }

    public static T M<T>(this T e, double l, double t, double r, double b) where T : FrameworkElement { e.Margin = new Thickness(l, t, r, b); return e; }
}

/// <summary>Pilleri: valittuna korostusvärin liukuväri ja tumma teksti.</summary>
public class Chip : Border
{
    private readonly TextBlock label;
    private bool selected;
    private bool danger;

    public Chip(string text, Action onClick)
    {
        label = Ui.Text(text, 13, Glass.Text, true);
        label.TextWrapping = TextWrapping.NoWrap;
        label.TextTrimming = TextTrimming.CharacterEllipsis;
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.VerticalAlignment = VerticalAlignment.Center;
        Child = label;
        CornerRadius = new CornerRadius(18);
        Padding = new Thickness(14, 8, 14, 8);
        BorderThickness = new Thickness(1);
        Cursor = Cursors.Hand;
        Focusable = true;
        Update();
        MouseEnter += (_, _) => Update(true);
        MouseLeave += (_, _) => Update();
        MouseLeftButtonUp += (_, e) => { if (IsEnabled) { onClick(); e.Handled = true; } };
        KeyDown += (_, e) => { if (IsEnabled && (e.Key == Key.Enter || e.Key == Key.Space)) { onClick(); e.Handled = true; } };
        IsEnabledChanged += (_, _) => Opacity = IsEnabled ? 1 : 0.45;
    }

    public string Label { get => label.Text; set => label.Text = value; }
    public double FontSize { set => label.FontSize = value; }
    public bool Selected { get => selected; set { selected = value; Update(); } }
    public bool Danger { get => danger; set { danger = value; Update(); } }

    private void Update(bool hover = false)
    {
        if (selected)
        {
            Background = Ui.AccentBrush();
            BorderBrush = Brushes.Transparent;
            label.Foreground = Glass.B(Glass.OnAccent);
        }
        else if (danger)
        {
            Background = new LinearGradientBrush(Glass.A(Glass.Accent3, (byte)(hover ? 0x55 : 0x40)), Glass.A(Glass.Accent3, 0x1A), 0);
            BorderBrush = Glass.B(Glass.A(Glass.Accent3, 0x66));
            label.Foreground = Glass.B(Glass.Text);
        }
        else
        {
            Background = Ui.Panel((byte)(hover ? 0x3A : 0x26), (byte)(hover ? 0x1F : 0x12));
            BorderBrush = Glass.B(Color.FromArgb(0x33, 255, 255, 255));
            label.Foreground = Glass.B(Glass.Text);
        }
    }
}

/// <summary>Liukukytkin (Androidin GlassToggle).</summary>
public class Toggle : FrameworkElement
{
    private bool on;
    private double pos;
    public event Action<bool>? Toggled;

    public Toggle(bool value)
    {
        on = value; pos = value ? 1 : 0;
        Width = 52; Height = 30;
        Cursor = Cursors.Hand;
        MouseLeftButtonUp += (_, e) => { Set(!on, true); Toggled?.Invoke(on); e.Handled = true; };
    }

    public bool On { get => on; set => Set(value, false); }

    private void Set(bool v, bool animate)
    {
        on = v;
        if (!animate) { pos = v ? 1 : 0; InvalidateVisual(); return; }
        var start = pos; var target = v ? 1.0 : 0.0; var t0 = DateTime.Now;
        EventHandler? h = null;
        h = (_, _) =>
        {
            var k = Math.Min(1, (DateTime.Now - t0).TotalMilliseconds / 160);
            pos = start + (target - start) * (1 - Math.Pow(1 - k, 3));
            InvalidateVisual();
            if (k >= 1) CompositionTarget.Rendering -= h;
        };
        CompositionTarget.Rendering += h;
    }

    protected override void OnRender(DrawingContext dc)
    {
        var r = new Rect(0, 0, ActualWidth, ActualHeight);
        var off = Color.FromArgb(0x33, 255, 255, 255);
        Brush track = pos > 0.01
            ? new LinearGradientBrush(Glass.A(Glass.Accent, (byte)(255 * pos)), Glass.A(Glass.Accent2, (byte)(255 * pos)), 0)
            : Glass.B(off);
        dc.DrawRoundedRectangle(Glass.B(off), null, r, r.Height / 2, r.Height / 2);
        dc.DrawRoundedRectangle(track, null, r, r.Height / 2, r.Height / 2);
        var d = r.Height - 8;
        var x = 4 + (r.Width - 8 - d) * pos;
        dc.DrawEllipse(Brushes.White, null, new Point(x + d / 2, r.Height / 2), d / 2, d / 2);
    }
}

/// <summary>Vaakaliukusäädin lasityylillä. Hiiren rulla ja nuolinäppäimet säätävät askelittain.</summary>
public class HSlider : FrameworkElement
{
    public double Min { get; init; }
    public double Max { get; init; } = 1;
    public double Step { get; init; } = 1;
    /// <summary>Keskikohdasta piirretty täyttö (esim. tasapaino, basso ±).</summary>
    public bool Centered { get; init; }
    private double value;
    private bool dragging;
    public event Action<double>? ValueChanged;

    public HSlider() { Height = 30; Focusable = true; Cursor = Cursors.Hand; }

    public double Value { get => value; set { this.value = Math.Clamp(value, Min, Max); InvalidateVisual(); } }

    private void SetFromUser(double v)
    {
        v = Math.Round(Math.Clamp(v, Min, Max) / Step) * Step;
        if (Math.Abs(v - value) < 1e-9) return;
        value = v;
        InvalidateVisual();
        ValueChanged?.Invoke(v);
    }

    private double ValueAt(double x) => Min + (Max - Min) * Math.Clamp((x - 10) / Math.Max(1, ActualWidth - 20), 0, 1);

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { dragging = true; CaptureMouse(); Focus(); SetFromUser(ValueAt(e.GetPosition(this).X)); e.Handled = true; }
    protected override void OnMouseMove(MouseEventArgs e) { if (dragging) SetFromUser(ValueAt(e.GetPosition(this).X)); }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { dragging = false; ReleaseMouseCapture(); }
    protected override void OnMouseWheel(MouseWheelEventArgs e) { SetFromUser(value + Math.Sign(e.Delta) * Step); e.Handled = true; }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key is Key.Left or Key.Down) { SetFromUser(value - Step); e.Handled = true; }
        else if (e.Key is Key.Right or Key.Up) { SetFromUser(value + Step); e.Handled = true; }
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight, y = h / 2, x0 = 10, x1 = w - 10;
        var track = new Rect(x0, y - 3, Math.Max(0, x1 - x0), 6);
        dc.DrawRoundedRectangle(Glass.B(Color.FromArgb(0x26, 255, 255, 255)), null, track, 3, 3);
        double k = (value - Min) / (Max - Min);
        double xv = x0 + (x1 - x0) * k;
        double xs = Centered ? x0 + (x1 - x0) * ((0 - Min) / (Max - Min)) : x0;
        var fill = new Rect(Math.Min(xs, xv), y - 3, Math.Abs(xv - xs), 6);
        dc.DrawRoundedRectangle(new LinearGradientBrush(Glass.Accent, Glass.Accent2, 0), null, fill, 3, 3);
        if (Centered) dc.DrawRectangle(Glass.B(Color.FromArgb(0x66, 255, 255, 255)), null, new Rect(xs - 1, y - 7, 2, 14));
        dc.DrawEllipse(Brushes.White, new Pen(Glass.B(Glass.Accent), IsFocused ? 3 : 0), new Point(xv, y), 9, 9);
    }
}

/// <summary>
/// Taustan liukuväri ja leijuvat värivalot (Androidin GlassBackground). Valot liikkuvat hitaasti musiikin mukaan:
/// Advance kasvattaa vaihetta äänitason mukaan, joten hiljaisuudessa tausta pysähtyy.
/// </summary>
public class GlassBackground : FrameworkElement
{
    private double phase;
    private double glow;

    /// <summary>Etenee dt sekuntia äänitasolla level (0..1). Palauttaa true, jos tausta piirretään uudelleen.</summary>
    public bool Advance(double dt, double level)
    {
        if (level < 0.002 && glow < 0.002) return false;
        // neliöjuuri: hiljainenkin musiikki liikuttaa selvästi, kova ei ryntäile
        var drive = Math.Min(1, Math.Sqrt(Math.Max(0, level)) * 1.4);
        phase += dt * 1.1 * drive;
        glow += (drive - glow) * Math.Min(1, dt * 1.5);
        InvalidateVisual();
        return true;
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        var t = Glass.Theme;
        dc.DrawRectangle(new LinearGradientBrush(Glass.C(t.BgTop), Glass.C(t.BgBottom), 90), null, new Rect(0, 0, w, h));
        // lepoasento sekä kunkin valon oma hidas rata (eri nopeudet ja suunnat, jottei liike toistu)
        var spots = new (double x, double y, double r, double ax, double ay, double sx, double sy)[]
        {
            (0.15, 0.08, 0.75, 0.22, 0.14, 1.0, 0.7),
            (0.95, 0.35, 0.70, 0.18, 0.20, -0.8, 1.1),
            (0.10, 0.85, 0.80, 0.20, 0.15, 0.6, -0.9),
            (0.85, 0.95, 0.60, 0.24, 0.13, -1.2, -0.6),
        };
        for (int i = 0; i < spots.Length; i++)
        {
            var sp = spots[i];
            var c = Glass.C(t.Blobs[i]);
            byte alpha = (byte)Math.Clamp(0x55 + glow * 0x28, 0, 255);
            var b = new RadialGradientBrush(Glass.A(c, alpha), Glass.A(c, 0)) { GradientOrigin = new Point(0.5, 0.5) };
            var r = sp.r * Math.Max(w, h) * 0.55 * (1 + 0.08 * Math.Sin(phase * 0.9 + i));
            var x = (sp.x + sp.ax * Math.Sin(phase * sp.sx + i * 1.7)) * w;
            var y = (sp.y + sp.ay * Math.Cos(phase * sp.sy + i * 2.3)) * h;
            dc.DrawEllipse(b, null, new Point(x, y), r, r);
        }
    }
}