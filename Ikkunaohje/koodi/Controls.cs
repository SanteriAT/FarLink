using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Ellipse = System.Windows.Shapes.Ellipse;

namespace Lasi.UI;

/// <summary>Lasityylin rakennuspalat (vastaavat EQ16:n GlassKit-funktioita).</summary>
public static class Ui
{
    public static readonly FontFamily Font = new("Segoe UI Variable Text, Segoe UI");
    public static readonly FontFamily DisplayFont = new("Segoe UI Variable Display, Segoe UI");
    public static readonly FontFamily Icons = new("Segoe Fluent Icons, Segoe MDL2 Assets");

    // Segoe Fluent Icons -merkit
    public const string GSync = "", GHistory = "", GSettings = "", GAdd = "", GFolder = "",
        GDelete = "", GEdit = "", GStop = "", GArrow = "", GMin = "", GMax = "",
        GRestore = "", GClose = "", GCheck = "", GPower = "", GOpen = "", GInfo = "";

    /// <summary>Lasipinta: vino liukuväri 18 % → 5 % valkoista.</summary>
    public static Brush Panel(byte hi = 0x2E, byte lo = 0x0D) =>
        new LinearGradientBrush(Color.FromArgb(hi, 255, 255, 255), Color.FromArgb(lo, 255, 255, 255), new Point(0, 0), new Point(1, 1));

    public static Brush AccentBrush(byte alpha = 0xD9) =>
        new LinearGradientBrush(Glass.A(Glass.Accent, alpha), Glass.A(Glass.Accent2, alpha), new Point(0, 0), new Point(1, 0));

    public static Brush TitleBrush()
    {
        var b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
        b.GradientStops.Add(new GradientStop(Glass.Accent, 0));
        b.GradientStops.Add(new GradientStop(Glass.Accent2, 0.55));
        b.GradientStops.Add(new GradientStop(Glass.Accent3, 1));
        return b;
    }

    /// <summary>Kortti: lasipaneeli, säde 26, sisennys 20 × 18, väli 12.</summary>
    public static Border Card(UIElement? child = null) => new()
    {
        Background = Panel(),
        BorderBrush = Glass.B(Glass.Stroke),
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(26),
        Padding = new Thickness(22, 18, 22, 18),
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

    public static TextBlock Icon(string glyph, double size = 14, Color? color = null) => new()
    {
        Text = glyph,
        FontFamily = Icons,
        FontSize = size,
        Foreground = Glass.B(color ?? Glass.Text),
        VerticalAlignment = VerticalAlignment.Center,
    };

    /// <summary>Kortin otsikko (17) ja himmeä alaotsikko (12.5).</summary>
    public static StackPanel Title(string title, string? sub, double size = 17)
    {
        var p = new StackPanel();
        p.Children.Add(Text(title, size, Glass.Text, true));
        if (!string.IsNullOrEmpty(sub)) p.Children.Add(Text(sub, 12.5, Glass.TextDim).M(0, 3, 0, 0));
        return p;
    }

    public static TextBlock Hint(string s) { var t = Text(s, 12.5, Glass.TextDim); t.LineHeight = 18; return t; }

    public static Chip Chip(string label, Action onClick, string? glyph = null, bool selected = false) => new(label, onClick, glyph) { Selected = selected };

    /// <summary>Pääpainike: valittu siru koko leveydeltä.</summary>
    public static Chip Primary(string label, Action onClick, string? glyph = null)
    {
        var c = new Chip(label, onClick, glyph) { Selected = true, Padding = new Thickness(16, 12, 16, 12) };
        c.FontSize = 14;
        return c;
    }

    /// <summary>Vaarapainike: kolmannen korostuksen läpikuultava lasi, säde 26.</summary>
    public static Chip Danger(string label, Action onClick, string? glyph = null)
    {
        var c = new Chip(label, onClick, glyph) { Danger = true, CornerRadius = new CornerRadius(26), Padding = new Thickness(16, 15, 16, 15) };
        c.FontSize = 14.5;
        return c;
    }

    public static StackPanel Col(params UIElement[] items)
    {
        var p = new StackPanel();
        foreach (var i in items) p.Children.Add(i);
        return p;
    }

    public static StackPanel HRow(double gap, params FrameworkElement[] items)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal };
        for (int i = 0; i < items.Length; i++)
        {
            if (i > 0) items[i].Margin = new Thickness(gap, items[i].Margin.Top, items[i].Margin.Right, items[i].Margin.Bottom);
            p.Children.Add(items[i]);
        }
        return p;
    }

    /// <summary>Kaksi saraketta: vasen venyy, oikea omaa kokoaan.</summary>
    public static Grid Split(UIElement left, UIElement right, double gap = 16)
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(gap) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(left, 0);
        Grid.SetColumn(right, 2);
        if (right is FrameworkElement fe && fe.VerticalAlignment == VerticalAlignment.Stretch) fe.VerticalAlignment = VerticalAlignment.Center;
        g.Children.Add(left);
        g.Children.Add(right);
        return g;
    }

    /// <summary>Kytkinrivi: otsikko ja kuvaus vasemmalla, kytkin oikealla.</summary>
    public static Grid ToggleRow(string title, string? sub, bool on, Action<bool> changed, out Toggle toggle)
    {
        toggle = new Toggle(on);
        toggle.Toggled += changed;
        var text = new StackPanel();
        text.Children.Add(Text(title, 14.5, Glass.Text, true));
        if (!string.IsNullOrEmpty(sub)) text.Children.Add(Text(sub, 12.5, Glass.TextDim).M(0, 3, 0, 0));
        var t = toggle;
        text.Cursor = Cursors.Hand;
        text.MouseLeftButtonUp += (_, _) => t.Flip();
        return Split(text, toggle);
    }

    public static Ellipse Dot(Color c, double size = 8) => new() { Width = size, Height = size, Fill = Glass.B(c), VerticalAlignment = VerticalAlignment.Center };

    private static ControlTemplate? fieldTemplate;

    /// <summary>Tekstikenttä: tummempi lasi, 40 % korostusvärinen reuna, säde 14.</summary>
    public static TextBox Field(string text = "")
    {
        fieldTemplate ??= (ControlTemplate)System.Windows.Markup.XamlReader.Parse(
            "<ControlTemplate TargetType='TextBox' xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'>" +
            "  <Border CornerRadius='14' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' Padding='12,9,12,9'>" +
            "    <ScrollViewer Name='PART_ContentHost' VerticalAlignment='Center' HorizontalScrollBarVisibility='Hidden' VerticalScrollBarVisibility='Disabled'/>" +
            "  </Border>" +
            "</ControlTemplate>");
        var tb = new TextBox
        {
            Text = text,
            Template = fieldTemplate,
            Background = Glass.B(Color.FromArgb(0x40, 0, 0, 0)),
            BorderBrush = Glass.B(Glass.A(Glass.Accent, 0x66)),
            Foreground = Glass.B(Glass.Text),
            CaretBrush = Glass.B(Glass.Text),
            SelectionBrush = Glass.B(Glass.Accent),
            FontFamily = Font,
            FontSize = 13.5,
        };
        tb.GotKeyboardFocus += (_, _) => tb.BorderBrush = Glass.B(Glass.A(Glass.Accent, 0xCC));
        tb.LostKeyboardFocus += (_, _) => tb.BorderBrush = Glass.B(Glass.A(Glass.Accent, 0x66));
        return tb;
    }

    public static ScrollViewer Scroll(UIElement content)
    {
        var sv = new ScrollViewer
        {
            Content = content,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Focusable = false,
            PanningMode = PanningMode.VerticalOnly,
        };
        SlimScroll.Apply(sv);
        return sv;
    }

    /// <summary>Sivu nousee 20 px ja häivyttyy esiin (260 ms).</summary>
    public static void RiseIn(UIElement e, double from = 20, int ms = 260)
    {
        var tt = new TranslateTransform(0, from);
        e.RenderTransform = tt;
        e.Opacity = 0;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var d = TimeSpan.FromMilliseconds(ms);
        tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(from, 0, d) { EasingFunction = ease });
        e.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, d) { EasingFunction = ease });
    }

    public static T M<T>(this T e, double l, double t, double r, double b) where T : FrameworkElement { e.Margin = new Thickness(l, t, r, b); return e; }
}

/// <summary>Pilleri: valittuna korostusvärin liukuväri ja tumma teksti, vaarana kolmas korostus.</summary>
public class Chip : Border
{
    private readonly TextBlock label;
    private readonly TextBlock? icon;
    private readonly Action onClick;
    private bool selected, danger, hover, pressed;

    public Chip(string text, Action onClick, string? glyph = null)
    {
        this.onClick = onClick;
        label = Ui.Text(text, 13, Glass.Text, true);
        label.TextWrapping = TextWrapping.NoWrap;
        label.TextTrimming = TextTrimming.CharacterEllipsis;
        label.VerticalAlignment = VerticalAlignment.Center;
        var sp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        if (glyph != null)
        {
            icon = Ui.Icon(glyph, 13);
            icon.Margin = new Thickness(0, 1, 8, 0);
            sp.Children.Add(icon);
        }
        sp.Children.Add(label);
        Child = sp;
        CornerRadius = new CornerRadius(20);
        Padding = new Thickness(16, 9, 16, 9);
        BorderThickness = new Thickness(1);
        Cursor = Cursors.Hand;
        Focusable = true;
        FocusVisualStyle = null;
        Update();
        MouseEnter += (_, _) => { hover = true; Update(); };
        MouseLeave += (_, _) => { hover = false; pressed = false; Update(); };
        MouseLeftButtonDown += (_, e) => { pressed = true; Update(); e.Handled = true; };
        MouseLeftButtonUp += (_, e) =>
        {
            bool was = pressed;
            pressed = false; Update();
            if (was && IsEnabled) { onClick(); e.Handled = true; }
        };
        KeyDown += (_, e) => { if (IsEnabled && (e.Key == Key.Enter || e.Key == Key.Space)) { onClick(); e.Handled = true; } };
        GotKeyboardFocus += (_, _) => Update();
        LostKeyboardFocus += (_, _) => Update();
        IsEnabledChanged += (_, _) => Opacity = IsEnabled ? 1 : 0.45;
    }

    public string Label { get => label.Text; set => label.Text = value; }
    public string? Glyph { set { if (icon != null && value != null) icon.Text = value; } }
    public double FontSize { set { label.FontSize = value; if (icon != null) icon.FontSize = value; } }
    public bool Selected { get => selected; set { selected = value; Update(); } }
    public bool Danger { get => danger; set { danger = value; Update(); } }
    public void Click() => onClick();

    private void Update()
    {
        double boost = pressed ? 1.3 : hover ? 1.15 : 1;
        Color fg;
        if (selected)
        {
            byte a = (byte)Math.Min(255, 0xD9 * (pressed ? 1.15 : hover ? 1.08 : 1));
            Background = Ui.AccentBrush(a);
            BorderBrush = Brushes.Transparent;
            fg = Glass.OnAccent;
        }
        else if (danger)
        {
            Background = new LinearGradientBrush(Glass.A(Glass.Accent3, (byte)(0x40 * boost)), Glass.A(Glass.Accent3, (byte)(0x1A * boost)), new Point(0, 0), new Point(1, 1));
            BorderBrush = Glass.B(Glass.A(Glass.Accent3, 0x66));
            fg = Glass.Text;
        }
        else
        {
            Background = Ui.Panel((byte)(0x2E * boost), (byte)(0x0D * boost));
            BorderBrush = Glass.B(IsKeyboardFocused ? Glass.A(Glass.Accent, 0x99) : Glass.Stroke);
            fg = Glass.Text;
        }
        label.Foreground = Glass.B(fg);
        if (icon != null) icon.Foreground = Glass.B(fg);
    }
}

/// <summary>Kytkin (EQ16:n GlassToggle): 56 × 34, päällä liukuväri ja valkoinen nuppi, liuku 220 ms.</summary>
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
        Focusable = true;
        FocusVisualStyle = null;
        MouseLeftButtonUp += (_, e) => { Flip(); e.Handled = true; };
        KeyDown += (_, e) => { if (e.Key is Key.Space or Key.Enter) { Flip(); e.Handled = true; } };
    }

    public bool On { get => on; set => Set(value, false); }

    public void Flip()
    {
        if (!IsEnabled) return;
        Set(!on, true);
        Toggled?.Invoke(on);
    }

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
        var r = new Rect(0, 0, ActualWidth, ActualHeight);
        var off = Color.FromArgb(0x33, 255, 255, 255);
        dc.DrawRoundedRectangle(Glass.B(off), IsKeyboardFocused ? new Pen(Glass.B(Glass.A(Glass.Accent, 0x99)), 1) : null, r, r.Height / 2, r.Height / 2);
        if (pos > 0.01)
        {
            var track = new LinearGradientBrush(Glass.A(Glass.Accent, (byte)(255 * pos)), Glass.A(Glass.Accent2, (byte)(255 * pos)), 0);
            dc.DrawRoundedRectangle(track, null, r, r.Height / 2, r.Height / 2);
        }
        var d = r.Height - 8;
        var x = 4 + (r.Width - 8 - d) * pos;
        // pieni varjo nupin alla
        dc.DrawEllipse(Glass.B(Color.FromArgb(0x40, 0, 0, 0)), null, new Point(x + d / 2, r.Height / 2 + 1.2), d / 2, d / 2);
        dc.DrawEllipse(Brushes.White, null, new Point(x + d / 2, r.Height / 2), d / 2, d / 2);
    }
}

/// <summary>Ohut edistymispalkki. Arvo &lt; 0 = epämääräinen (liikkuva valo).</summary>
public class ProgressLine : FrameworkElement
{
    private double value = -1;
    private double phase;
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(33) };

    public ProgressLine()
    {
        Height = 5;
        timer.Tick += (_, _) => { phase = (phase + 0.025) % 1.4; InvalidateVisual(); };
        IsVisibleChanged += (_, _) => UpdateTimer();
        Unloaded += (_, _) => timer.Stop();
    }

    public double Value { get => value; set { this.value = value; UpdateTimer(); InvalidateVisual(); } }

    private void UpdateTimer()
    {
        if (IsVisible && value < 0) timer.Start(); else timer.Stop();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        dc.DrawRoundedRectangle(Glass.B(Color.FromArgb(0x1F, 255, 255, 255)), null, new Rect(0, 0, w, h), h / 2, h / 2);
        var fill = new LinearGradientBrush(Glass.Accent, Glass.Accent2, 0);
        if (value >= 0)
        {
            var fw = Math.Max(h, w * Math.Clamp(value, 0, 1));
            dc.DrawRoundedRectangle(fill, null, new Rect(0, 0, fw, h), h / 2, h / 2);
        }
        else
        {
            double seg = w * 0.3;
            double x = (phase - 0.3) * w;
            dc.PushClip(new RectangleGeometry(new Rect(0, 0, w, h), h / 2, h / 2));
            dc.DrawRoundedRectangle(fill, null, new Rect(x, 0, seg, h), h / 2, h / 2);
            dc.Pop();
        }
    }
}

/// <summary>
/// Taustan pystyliukuväri ja neljä hitaasti leijuvaa värivaloa (EQ16:n GlassBackground).
/// Piirretään 10 kertaa sekunnissa ja vain, kun ikkuna näkyy.
/// </summary>
public class GlassBackground : FrameworkElement
{
    private double phase;
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(100) };

    public GlassBackground()
    {
        IsHitTestVisible = false;
        phase = Environment.TickCount64 % 100000 / 1000.0 * 0.06;
        timer.Tick += (_, _) => { phase += 0.1 * 0.06; InvalidateVisual(); };
        IsVisibleChanged += (_, _) => { if (IsVisible) timer.Start(); else timer.Stop(); };
        Unloaded += (_, _) => timer.Stop();
    }

    public bool Paused { set { if (value) timer.Stop(); else if (IsVisible) timer.Start(); } }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w <= 0 || h <= 0) return;
        var t = Glass.Theme;
        dc.DrawRectangle(new LinearGradientBrush(Glass.C(t.BgTop), Glass.C(t.BgBottom), 90), null, new Rect(0, 0, w, h));
        dc.PushClip(new RectangleGeometry(new Rect(0, 0, w, h)));
        var spots = new (double x, double y, double r, double ax, double ay, double sx, double sy)[]
        {
            (0.12, 0.10, 0.80, 0.20, 0.14, 1.0, 0.7),
            (0.95, 0.38, 0.75, 0.16, 0.20, -0.8, 1.1),
            (0.20, 0.85, 0.70, 0.20, 0.15, 0.6, -0.9),
            (0.88, 0.98, 0.65, 0.22, 0.13, -1.2, -0.6),
        };
        for (int i = 0; i < spots.Length; i++)
        {
            var sp = spots[i];
            var c = Glass.C(t.Blobs[i]);
            // 55 % → 18 % → 0 (sama kuin muissa toteutuksissa)
            var b = new RadialGradientBrush { GradientOrigin = new Point(0.5, 0.5) };
            b.GradientStops.Add(new GradientStop(Glass.A(c, 0x8C), 0));
            b.GradientStops.Add(new GradientStop(Glass.A(c, 0x2E), 0.45));
            b.GradientStops.Add(new GradientStop(Glass.A(c, 0), 1));
            var r = sp.r * Math.Max(w, h) * 0.6 * (1 + 0.08 * Math.Sin(phase * 0.9 + i));
            var x = (sp.x + sp.ax * Math.Sin(phase * sp.sx + i * 1.7)) * w;
            var y = (sp.y + sp.ay * Math.Cos(phase * sp.sy + i * 2.3)) * h;
            dc.DrawEllipse(b, null, new Point(x, y), r, r);
        }
        dc.Pop();
    }
}

/// <summary>Tilasiru: pieni lasipilleri, jossa värillinen piste ja lyhyt tila.</summary>
public class StatusChip : Border
{
    private readonly Ellipse dot;
    private readonly TextBlock text;

    public StatusChip(Action? onClick = null)
    {
        dot = Ui.Dot(Glass.Stopped);
        text = Ui.Text("", 12.5, Glass.Text, true);
        text.TextWrapping = TextWrapping.NoWrap;
        var sp = new StackPanel { Orientation = Orientation.Horizontal };
        sp.Children.Add(dot);
        sp.Children.Add(text.M(8, 0, 0, 0));
        Child = sp;
        Background = Ui.Panel();
        BorderBrush = Glass.B(Glass.Stroke);
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(18);
        Padding = new Thickness(14, 7, 14, 7);
        VerticalAlignment = VerticalAlignment.Center;
        if (onClick != null)
        {
            Cursor = Cursors.Hand;
            MouseLeftButtonUp += (_, _) => onClick();
        }
    }

    public void Set(Color c, string s) { dot.Fill = Glass.B(c); text.Text = s; }
}
