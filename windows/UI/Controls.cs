using Etayhteys.Core;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace Etayhteys.UI;

/// <summary>Lasityylin rakennuspalat (EQ16: GlassKit / Controls.cs).</summary>
public static class Ui
{
    public static readonly FontFamily Font = new("Segoe UI Variable Text, Segoe UI");
    public static readonly FontFamily Display = new("Segoe UI Variable Display, Segoe UI");
    public static readonly FontFamily Mono = new("Cascadia Mono, Consolas");
    public static readonly FontFamily Icons = new("Segoe Fluent Icons, Segoe MDL2 Assets");

    public static Brush Panel(byte hi = 0x2E, byte lo = 0x0D) =>
        new LinearGradientBrush(Color.FromArgb(hi, 255, 255, 255), Color.FromArgb(lo, 255, 255, 255), new Point(0, 0), new Point(1, 1));

    public static Brush AccentBrush(byte alpha = 0xFF) =>
        new LinearGradientBrush(Glass.A(Glass.Accent, alpha), Glass.A(Glass.Accent2, alpha), new Point(0, 0), new Point(1, 0));

    public static Brush TitleBrush() => new LinearGradientBrush(
        new GradientStopCollection { new(Glass.Accent, 0), new(Glass.Accent2, 0.55), new(Glass.Accent3, 1) }, new Point(0, 0), new Point(1, 0));

    /// <summary>Kortti: lasipaneeli, säde 26, sisennys 20 × 18, väli 12.</summary>
    public static Border Card(UIElement? child = null) => new()
    {
        Background = Panel(),
        BorderBrush = Glass.B(Color.FromArgb(0x33, 255, 255, 255)),
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(26),
        Padding = new Thickness(22, 18, 22, 18),
        Margin = new Thickness(0, 0, 0, 12),
        Child = child,
    };

    public static TextBlock Text(string s, double size = 13, Color? color = null, bool medium = false) => new()
    {
        Text = Loc.T(s),
        FontSize = size,
        FontFamily = Font,
        FontWeight = medium ? FontWeights.SemiBold : FontWeights.Normal,
        Foreground = Glass.B(color ?? Glass.Text),
        TextWrapping = TextWrapping.Wrap,
    };

    public static TextBlock Hint(string s) { var t = Text(s, 12.5, Glass.TextDim); t.LineHeight = 17; t.Margin = new Thickness(0, 10, 0, 0); return t; }

    public static TextBlock Caption(string s) { var t = Text(s, 12, Glass.TextDim); t.Margin = new Thickness(2, 0, 0, 5); return t; }

    /// <summary>Kortin otsikko (17) ja himmeä alaotsikko (12.5).</summary>
    public static StackPanel Title(string title, string? sub, double size = 17)
    {
        var p = new StackPanel();
        p.Children.Add(Text(title, size, Glass.Text, true));
        if (!string.IsNullOrEmpty(sub)) { var t = Text(sub, 12.5, Glass.TextDim); t.Margin = new Thickness(0, 2, 0, 0); p.Children.Add(t); }
        return p;
    }

    public static Chip Chip(string label, Action onClick, bool selected = false) => new(label, onClick) { Selected = selected };

    public static Chip Primary(string label, Action onClick)
    {
        var c = new Chip(label, onClick) { Selected = true, Padding = new Thickness(16, 12, 16, 12), Margin = new Thickness(0, 14, 0, 0) };
        c.FontSize = 14;
        return c;
    }

    public static Chip Small(string label, Action onClick, bool danger = false)
    {
        var c = new Chip(label, onClick) { Danger = danger, Padding = new Thickness(12, 6, 12, 6) };
        c.FontSize = 12.5;
        return c;
    }

    /// <summary>Vaarapainike: kolmannen korostuksen läpikuultava lasi koko leveydeltä.</summary>
    public static Chip DangerButton(string label, Action onClick)
    {
        var c = new Chip(label, onClick) { Danger = true, Padding = new Thickness(16), CornerRadius = new CornerRadius(26) };
        c.FontSize = 15;
        return c;
    }

    public static StackPanel Col(params UIElement[] items)
    {
        var p = new StackPanel();
        foreach (var i in items) p.Children.Add(i);
        return p;
    }

    /// <summary>Rivi, jossa elementit jaetaan tasaisesti.</summary>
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

    /// <summary>Rivi, jossa vasen osa venyy ja oikea on luonnollisen kokoinen.</summary>
    public static Grid Split(UIElement left, UIElement right, double gap = 12)
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(gap) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(right, 2);
        if (right is FrameworkElement fe) fe.VerticalAlignment = VerticalAlignment.Center;
        g.Children.Add(left);
        g.Children.Add(right);
        return g;
    }

    public static WrapPanel Chips(double gap = 8)
    {
        var w = new WrapPanel { Margin = new Thickness(0, 12, -gap, 0) };
        w.Resources["gap"] = gap;
        return w;
    }

    public static T Add<T>(this WrapPanel w, T chip) where T : FrameworkElement
    {
        var gap = w.Resources["gap"] is double g ? g : 8;
        chip.Margin = new Thickness(0, 0, gap, gap);
        w.Children.Add(chip);
        return chip;
    }

    public static System.Windows.Shapes.Ellipse Dot(Color c) => new() { Width = 8, Height = 8, Fill = Glass.B(c), VerticalAlignment = VerticalAlignment.Center };

    /// <summary>Tilarivi: värillinen piste ja teksti, valinnainen oikea osa.</summary>
    public static Grid StatusRow(Color dot, string title, string detail, UIElement? right = null)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal };
        sp.Children.Add(Dot(dot).M(0, 0, 10, 0));
        var col = new StackPanel();
        col.Children.Add(Text(title, 14, Glass.Text, true));
        col.Children.Add(Text(detail, 12.5, Glass.TextDim));
        sp.Children.Add(col);
        var g = right != null ? Split(sp, right) : new Grid { Children = { sp } };
        g.Margin = new Thickness(0, 12, 0, 0);
        return g;
    }

    public static T M<T>(this T e, double l, double t, double r, double b) where T : FrameworkElement { e.Margin = new Thickness(l, t, r, b); return e; }

    public static void FadeIn(FrameworkElement el)
    {
        var tt = new TranslateTransform(0, 20);
        el.RenderTransform = tt;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var d = TimeSpan.FromMilliseconds(260);
        el.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, d) { EasingFunction = ease });
        tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(20, 0, d) { EasingFunction = ease });
    }
}

/// <summary>Pilleri: valittuna korostusliukuväri ja tumma teksti.</summary>
public class Chip : Border
{
    private readonly TextBlock label;
    private bool selected, danger;

    public Chip(string text, Action onClick)
    {
        label = Ui.Text(text, 13, Glass.Text, true);
        label.TextWrapping = TextWrapping.NoWrap;
        label.TextTrimming = TextTrimming.CharacterEllipsis;
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.VerticalAlignment = VerticalAlignment.Center;
        Child = label;
        CornerRadius = new CornerRadius(20);
        Padding = new Thickness(16, 9, 16, 9);
        BorderThickness = new Thickness(1);
        Cursor = Cursors.Hand;
        Focusable = true;
        FocusVisualStyle = null;
        Update();
        MouseEnter += (_, _) => Update(true);
        MouseLeave += (_, _) => Update();
        MouseLeftButtonDown += (_, e) => { Opacity = 0.8; e.Handled = true; };
        MouseLeftButtonUp += (_, e) => { Opacity = IsEnabled ? 1 : 0.45; if (IsEnabled) { onClick(); e.Handled = true; } };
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
            Background = Ui.AccentBrush(hover ? (byte)0xF2 : (byte)0xD9);
            BorderBrush = Brushes.Transparent;
            label.Foreground = Glass.B(Glass.OnAccent);
        }
        else if (danger)
        {
            Background = new LinearGradientBrush(Glass.A(Glass.Accent3, hover ? (byte)0x55 : (byte)0x40), Glass.A(Glass.Accent3, 0x1A), 0);
            BorderBrush = Glass.B(Glass.A(Glass.Accent3, 0x66));
            label.Foreground = Glass.B(Glass.Text);
        }
        else
        {
            Background = Ui.Panel(hover ? (byte)0x3A : (byte)0x26, hover ? (byte)0x1F : (byte)0x12);
            BorderBrush = Glass.B(Color.FromArgb(0x33, 255, 255, 255));
            label.Foreground = Glass.B(Glass.Text);
        }
    }
}

/// <summary>Liukukytkin 56 × 34 (GlassToggle).</summary>
public class Toggle : FrameworkElement
{
    private bool on;
    private double pos;
    public event Action<bool>? Toggled;

    public Toggle(bool value)
    {
        on = value; pos = value ? 1 : 0;
        Width = 56; Height = 34;
        Cursor = Cursors.Hand;
        MouseLeftButtonUp += (_, e) => { if (!IsEnabled) return; Set(!on, true); Toggled?.Invoke(on); e.Handled = true; };
        IsEnabledChanged += (_, _) => Opacity = IsEnabled ? 1 : 0.45;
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
            var k = Math.Min(1, (DateTime.Now - t0).TotalMilliseconds / 220);
            pos = start + (target - start) * (1 - Math.Pow(1 - k, 3));
            InvalidateVisual();
            if (k >= 1) CompositionTarget.Rendering -= h;
        };
        CompositionTarget.Rendering += h;
    }

    protected override void OnRender(DrawingContext dc)
    {
        var r = new Rect(2, 2, ActualWidth - 4, ActualHeight - 4);
        var off = Color.FromArgb(0x26, 255, 255, 255);
        dc.DrawRoundedRectangle(Glass.B(off), new Pen(Glass.B(Color.FromArgb(0x40, 255, 255, 255)), 1), r, 15, 15);
        if (pos > 0.01)
            dc.DrawRoundedRectangle(new LinearGradientBrush(Glass.A(Glass.Accent, (byte)(255 * pos)), Glass.A(Glass.Accent2, (byte)(255 * pos)), 0), null, r, 15, 15);
        double d = 23, x = r.X + 3.5 + 22 * pos;
        var c = new Point(x + d / 2, r.Y + r.Height / 2);
        dc.DrawEllipse(Glass.B(Color.FromArgb(0x55, 0, 0, 0)), null, new Point(c.X, c.Y + 1), d / 2 + 0.5, d / 2 + 0.5);
        dc.DrawEllipse(Brushes.White, null, c, d / 2, d / 2);
    }
}

/// <summary>Vaakaliukusäädin: ura 25 % valkoista, valkoinen nuppi.</summary>
public class HSlider : FrameworkElement
{
    public double Min { get; init; }
    public double Max { get; init; } = 1;
    public double Step { get; init; } = 1;
    /// <summary>Arvot, joihin hiiren vetäminen napsahtaa kiinni (esim. ajurin esiasetukset).</summary>
    public IReadOnlyList<double>? Snap { get; set; }
    /// <summary>Kuinka lähelle arvon pitää päästä, jotta napsahdus tapahtuu (yksiköissä).</summary>
    public double SnapRadius { get; set; }
    private double value;
    private bool dragging;
    public event Action<double>? ValueChanged;

    public HSlider() { Height = 28; Focusable = true; FocusVisualStyle = null; Cursor = Cursors.Hand; }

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

    /// <summary>Hiiren vetäminen: napsahtaa lähimpään esiasetukseen, jos se on riittävän lähellä.</summary>
    private void SetFromMouse(double v)
    {
        if (Snap is { Count: > 0 } pts)
        {
            double best = pts.OrderBy(p => Math.Abs(p - v)).First();
            if (Math.Abs(best - v) <= SnapRadius) v = best;
        }
        SetFromUser(v);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { dragging = true; CaptureMouse(); Focus(); SetFromMouse(ValueAt(e.GetPosition(this).X)); e.Handled = true; }
    protected override void OnMouseMove(MouseEventArgs e) { if (dragging) SetFromMouse(ValueAt(e.GetPosition(this).X)); }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { dragging = false; ReleaseMouseCapture(); }
    protected override void OnMouseWheel(MouseWheelEventArgs e) { SetFromUser(value + Math.Sign(e.Delta) * Step); e.Handled = true; }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key is Key.Left or Key.Down) { SetFromUser(value - Step); e.Handled = true; }
        else if (e.Key is Key.Right or Key.Up) { SetFromUser(value + Step); e.Handled = true; }
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, y = ActualHeight / 2, x0 = 10, x1 = w - 10;
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, ActualHeight));
        dc.DrawRoundedRectangle(Glass.B(Color.FromArgb(0x40, 255, 255, 255)), null, new Rect(x0, y - 2, Math.Max(0, x1 - x0), 4), 2, 2);
        double xv = x0 + (x1 - x0) * ((value - Min) / (Max - Min));
        dc.DrawRoundedRectangle(new LinearGradientBrush(Glass.Accent, Glass.Accent2, 0), null, new Rect(x0, y - 2, Math.Max(0, xv - x0), 4), 2, 2);
        dc.DrawEllipse(Brushes.White, IsFocused ? new Pen(Glass.B(Glass.Accent), 2) : null, new Point(xv, y), 9, 9);
    }
}

/// <summary>Liukusäädinrivi: nimi, säädin ja arvo (korostusvärinen, kun poikkeaa oletuksesta).</summary>
public class SliderRow : Grid
{
    public readonly HSlider Slider;
    private readonly TextBlock valueText;
    private readonly double def;
    private readonly Func<double, string> fmt;

    public SliderRow(string name, double min, double max, double step, double value, double defaultValue, Func<double, string> format, Action<double> changed,
                     IReadOnlyList<double>? snap = null, double snapRadius = 0)
    {
        def = defaultValue; fmt = format;
        ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
        ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(64) });
        Margin = new Thickness(0, 12, 0, 0);
        var label = Ui.Text(name, 14, Glass.Text, true);
        label.VerticalAlignment = VerticalAlignment.Center;
        Slider = new HSlider { Min = min, Max = max, Step = step, Value = value, Snap = snap, SnapRadius = snapRadius };
        valueText = Ui.Text("", 13.5, Glass.TextDim);
        valueText.TextAlignment = TextAlignment.Right;
        valueText.VerticalAlignment = VerticalAlignment.Center;
        SetColumn(Slider, 1); SetColumn(valueText, 2);
        Children.Add(label); Children.Add(Slider); Children.Add(valueText);
        Show(value);
        Slider.ValueChanged += v => { Show(v); changed(v); };
    }

    private void Show(double v)
    {
        valueText.Text = fmt(v);
        valueText.Foreground = Glass.B(Math.Abs(v - def) > 1e-9 ? Glass.Accent : Glass.TextDim);
    }
}

/// <summary>Tekstikenttä: tummempi lasi, 40 % korostusvärinen reuna, säde 14.</summary>
public class Field : Border
{
    private readonly TextBox? box;
    private readonly PasswordBox? pw;
    private readonly TextBlock placeholder;
    public event Action? Changed;
    public event Action? Submitted;

    public Field(string hint, string text = "", bool password = false, bool mono = false)
    {
        CornerRadius = new CornerRadius(14);
        BorderThickness = new Thickness(1);
        BorderBrush = Glass.B(Glass.A(Glass.Accent, 0x66));
        Background = new LinearGradientBrush(Color.FromArgb(0x33, 0, 0, 0), Color.FromArgb(0x1A, 0, 0, 0), new Point(0, 0), new Point(1, 1));
        Padding = new Thickness(12, 9, 12, 9);
        var grid = new Grid();
        placeholder = Ui.Text(hint, 14.5, Glass.TextFaint);
        placeholder.TextWrapping = TextWrapping.NoWrap;
        placeholder.TextTrimming = TextTrimming.CharacterEllipsis;
        placeholder.HorizontalAlignment = HorizontalAlignment.Stretch;
        placeholder.IsHitTestVisible = false;
        placeholder.Margin = new Thickness(2, 0, 2, 0);
        Control ctl;
        if (password)
        {
            pw = new PasswordBox { Password = text, PasswordChar = '●' };
            pw.PasswordChanged += (_, _) => { UpdateHint(); Changed?.Invoke(); };
            ctl = pw;
        }
        else
        {
            box = new TextBox { Text = text };
            box.TextChanged += (_, _) => { UpdateHint(); Changed?.Invoke(); };
            box.CaretBrush = Brushes.White;
            box.SelectionBrush = Glass.B(Glass.Accent);
            ctl = box;
        }
        ctl.Background = Brushes.Transparent;
        ctl.BorderThickness = new Thickness(0);
        ctl.Foreground = Brushes.White;
        ctl.FontSize = 14.5;
        ctl.FontFamily = mono ? Ui.Mono : Ui.Font;
        ctl.Padding = new Thickness(0);
        ctl.FocusVisualStyle = null;
        ctl.VerticalContentAlignment = VerticalAlignment.Center;
        ctl.KeyDown += (_, e) => { if (e.Key == Key.Enter) { Submitted?.Invoke(); e.Handled = true; } };
        ctl.GotKeyboardFocus += (_, _) => BorderBrush = Glass.B(Glass.A(Glass.Accent, 0xCC));
        ctl.LostKeyboardFocus += (_, _) => BorderBrush = Glass.B(Glass.A(Glass.Accent, 0x66));
        grid.Children.Add(placeholder);
        grid.Children.Add(ctl);
        Child = grid;
        Cursor = Cursors.IBeam;
        MouseLeftButtonDown += (_, _) => ctl.Focus();
        UpdateHint();
    }

    public string Text
    {
        get => box?.Text ?? pw!.Password;
        set { if (box != null) box.Text = value; else pw!.Password = value; }
    }

    public void FocusInput() { if (box != null) { box.Focus(); box.SelectAll(); } else pw!.Focus(); }

    private void UpdateHint() => placeholder.Visibility = string.IsNullOrEmpty(Text) ? Visibility.Visible : Visibility.Collapsed;
}

/// <summary>Tilasiru: pieni lasipilleri, jossa värillinen piste ja lyhyt tila.</summary>
public class StatusChip : Border
{
    private readonly System.Windows.Shapes.Ellipse dot;
    private readonly TextBlock text;

    public StatusChip(Action onClick)
    {
        CornerRadius = new CornerRadius(18);
        Padding = new Thickness(12, 7, 14, 7);
        Background = Ui.Panel();
        BorderBrush = Glass.B(Color.FromArgb(0x33, 255, 255, 255));
        BorderThickness = new Thickness(1);
        Cursor = Cursors.Hand;
        dot = Ui.Dot(Glass.Stopped);
        text = Ui.Text("", 12, Glass.Text, true);
        text.TextWrapping = TextWrapping.NoWrap;
        var sp = new StackPanel { Orientation = Orientation.Horizontal };
        sp.Children.Add(dot.M(0, 0, 8, 0));
        sp.Children.Add(text);
        Child = sp;
        VerticalAlignment = VerticalAlignment.Center;
        MouseLeftButtonUp += (_, _) => onClick();
    }

    public void Set(Color c, string t) { dot.Fill = Glass.B(c); text.Text = t; }
}

/// <summary>Kelluva välilehtipalkki alhaalla.</summary>
public class TabBar : Border
{
    private readonly List<(Border Tab, TextBlock Icon, TextBlock Label)> tabs = new();
    public event Action<int>? Selected;

    public TabBar((string Glyph, string Name)[] items, int selected)
    {
        CornerRadius = new CornerRadius(30);
        Padding = new Thickness(6);
        Background = Ui.Panel(0x33, 0x14);
        BorderBrush = Glass.B(Color.FromArgb(0x33, 255, 255, 255));
        BorderThickness = new Thickness(1);
        Effect = new DropShadowEffect { BlurRadius = 20, ShadowDepth = 6, Direction = 270, Opacity = 0.35, Color = Colors.Black };
        var grid = new UniformGrid { Rows = 1 };
        for (int i = 0; i < items.Length; i++)
        {
            int idx = i;
            var icon = new TextBlock { Text = items[i].Glyph, FontFamily = Ui.Icons, FontSize = 20, HorizontalAlignment = HorizontalAlignment.Center };
            var label = Ui.Text(items[i].Name, 11, Glass.TextDim, true);
            label.TextWrapping = TextWrapping.NoWrap;
            label.HorizontalAlignment = HorizontalAlignment.Center;
            label.Margin = new Thickness(0, 3, 0, 0);
            var sp = new StackPanel();
            sp.Children.Add(icon);
            sp.Children.Add(new Viewbox { Child = label, StretchDirection = StretchDirection.DownOnly });
            var tab = new Border
            {
                CornerRadius = new CornerRadius(24), Padding = new Thickness(22, 10, 22, 10), BorderThickness = new Thickness(1),
                Child = sp, Cursor = Cursors.Hand, Background = Brushes.Transparent,
            };
            tab.MouseLeftButtonUp += (_, _) => { Select(idx); Selected?.Invoke(idx); };
            tabs.Add((tab, icon, label));
            grid.Children.Add(tab);
        }
        Child = grid;
        Select(selected);
    }

    public void Select(int index)
    {
        for (int i = 0; i < tabs.Count; i++)
        {
            var (tab, icon, label) = tabs[i];
            bool s = i == index;
            tab.Background = s ? Ui.Panel(0x3D, 0x14) : Brushes.Transparent;
            tab.BorderBrush = s ? Glass.B(Color.FromArgb(0x26, 255, 255, 255)) : Brushes.Transparent;
            icon.Foreground = Glass.B(s ? Glass.Accent : Glass.TextDim);
            label.Foreground = Glass.B(s ? Glass.Text : Glass.TextDim);
        }
    }
}

/// <summary>Teemavalitsin: pyöreät värinäytteet neljä riviä kohden.</summary>
public static class ThemePicker
{
    public static UniformGrid Build(ColorTheme current, Action<ColorTheme> pick)
    {
        var grid = new UniformGrid { Columns = 4, Margin = new Thickness(0, 14, 0, 0) };
        foreach (var t in Themes.All)
        {
            bool sel = t.Id == current.Id;
            var outer = new System.Windows.Shapes.Ellipse
            {
                Width = 48, Height = 48,
                Fill = new LinearGradientBrush(Glass.C(t.BgTop), Glass.C(t.BgBottom), new Point(0, 0), new Point(1, 1)),
            };
            var inner = new System.Windows.Shapes.Ellipse
            {
                Width = sel ? 48 : 38, Height = sel ? 48 : 38,
                Fill = new LinearGradientBrush(new GradientStopCollection { new(Glass.C(t.Accent), 0), new(Glass.C(t.Accent2), 0.5), new(Glass.C(t.Blobs[2]), 1) }, new Point(0, 0), new Point(1, 1)),
                Stroke = sel ? Brushes.White : Glass.B(Color.FromArgb(0x40, 255, 255, 255)),
                StrokeThickness = sel ? 3 : 1,
            };
            var swatch = new Grid { Width = 48, Height = 48 };
            swatch.Children.Add(outer);
            swatch.Children.Add(inner);
            var name = Ui.Text(t.Name, 11.5, sel ? Glass.Text : Glass.TextDim, sel);
            name.TextWrapping = TextWrapping.NoWrap;
            name.HorizontalAlignment = HorizontalAlignment.Center;
            name.Margin = new Thickness(0, 6, 0, 12);
            var sp = new StackPanel { Cursor = Cursors.Hand, Background = Brushes.Transparent };
            sp.Children.Add(swatch);
            sp.Children.Add(new Viewbox { Child = name, StretchDirection = StretchDirection.DownOnly, MaxWidth = 100 });
            sp.MouseLeftButtonUp += (_, _) => pick(t);
            grid.Children.Add(sp);
        }
        return grid;
    }
}

/// <summary>Taustan liukuväri ja neljä hitaasti leijuvaa värivaloa (GlassBackground). Piirtää 10 kertaa sekunnissa.</summary>
public class GlassBackground : FrameworkElement
{
    private double phase;
    private readonly DispatcherTimer timer;

    public GlassBackground()
    {
        IsHitTestVisible = false;
        phase = Random.Shared.NextDouble() * 20;
        timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(100) };
        timer.Tick += (_, _) => { phase += 0.1 * 0.12; InvalidateVisual(); };
        Loaded += (_, _) => timer.Start();
        Unloaded += (_, _) => timer.Stop();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        var t = Glass.Theme;
        dc.DrawRectangle(new LinearGradientBrush(Glass.C(t.BgTop), Glass.C(t.BgBottom), 90), null, new Rect(0, 0, w, h));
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
            var b = new RadialGradientBrush(new GradientStopCollection { new(Glass.A(c, 0x5E), 0), new(Glass.A(c, 0x1E), 0.45), new(Glass.A(c, 0), 1) });
            var r = sp.r * Math.Max(w, h) * 0.6 * (1 + 0.08 * Math.Sin(phase * 0.9 + i));
            var x = (sp.x + sp.ax * Math.Sin(phase * sp.sx + i * 1.7)) * w;
            var y = (sp.y + sp.ay * Math.Cos(phase * sp.sy + i * 2.3)) * h;
            dc.DrawEllipse(b, null, new Point(x, y), r, r);
        }
    }
}

/// <summary>Ikkunat (glassDialog): teeman ikkunavärit, säde 28, himmennys 60 %.</summary>
public class DialogHost : Grid
{
    public DialogHost()
    {
        Visibility = Visibility.Collapsed;
        Background = Glass.B(Color.FromArgb(0x99, 0, 0, 0));
    }

    /// <summary>Näyttää ikkunan. Palauttaa painetun painikkeen indeksin (viimeinen = ensisijainen) tai -1.</summary>
    public Task<int> Show(string title, string? message, UIElement? content = null, params string[] buttons)
    {
        if (buttons.Length == 0) buttons = ["OK"];
        var tcs = new TaskCompletionSource<int>();
        var box = new StackPanel();
        box.Children.Add(Ui.Text(title, 18, Glass.Text, true));
        if (!string.IsNullOrEmpty(message)) box.Children.Add(Ui.Text(message, 13, Glass.TextDim).M(0, 6, 0, 0));
        if (content is FrameworkElement { Parent: Panel old } moved) old.Children.Remove(moved);
        if (content is FrameworkElement fe) { fe.Margin = new Thickness(0, 16, 0, 0); box.Children.Add(fe); }
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 20, 0, 0) };
        void Close(int i) { Children.Clear(); Visibility = Visibility.Collapsed; tcs.TrySetResult(i); }
        for (int i = 0; i < buttons.Length; i++)
        {
            int idx = i;
            var c = Ui.Chip(buttons[i], () => Close(idx), i == buttons.Length - 1);
            if (i > 0) c.Margin = new Thickness(8, 0, 0, 0);
            actions.Children.Add(c);
        }
        box.Children.Add(actions);
        var dialog = new Border
        {
            MaxWidth = 620, CornerRadius = new CornerRadius(28), Padding = new Thickness(28, 24, 28, 22),
            BorderThickness = new Thickness(1), BorderBrush = Glass.B(Color.FromArgb(0x4D, 255, 255, 255)),
            Background = new LinearGradientBrush(Glass.A(Glass.C(Glass.Theme.DialogTop), 0xF2), Glass.A(Glass.C(Glass.Theme.DialogBottom), 0xF2), new Point(0, 0), new Point(1, 1)),
            HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Center,
            Child = box, Margin = new Thickness(40),
            Effect = new DropShadowEffect { BlurRadius = 40, ShadowDepth = 10, Direction = 270, Opacity = 0.5, Color = Colors.Black },
        };
        dialog.PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { Close(-1); e.Handled = true; } };
        Children.Clear();
        Children.Add(dialog);
        Visibility = Visibility.Visible;
        Ui.FadeIn(dialog);
        dialog.Loaded += (_, _) =>
        {
            if (content is Field f) f.FocusInput();
            else if (content is Panel p && p.Children.OfType<Field>().FirstOrDefault() is { } ff) ff.FocusInput();
            else (actions.Children[^1] as Chip)?.Focus();
        };
        return tcs.Task;
    }

    public Task Message(string title, string message) => Show(title, message, null, "OK");
}
