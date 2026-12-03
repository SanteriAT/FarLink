using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Lasi.UI;

/// <summary>
/// Valmis pääikkunan runko FolderLinkin mitoilla: otsikkorivi, vieritettävä sivu ja kelluva
/// välilehtipalkki sekä dialogikerros. Peri tämä ja toteuta BuildPage(i).
/// Kaikki luvut ovat samat kuin FolderLinkissä; katso ohje ../OHJE.md ennen kuin muutat niitä.
/// </summary>
public abstract class GlassWindow : Window
{
    // ---- mitat (DIP). Muuta vain yhdessä paikassa. -------------------------------------
    public static readonly Thickness WindowPadding = new(30, 16, 20, 16); // vasen, ylä, oikea, ala
    public static readonly Thickness PageMargin = new(0, 20, 0, 14);      // otsikkorivin ja palkin välissä
    public static readonly Thickness PageInner = new(0, 0, 12, 8);        // tila vierityspalkille
    public const double PageMaxWidth = 900;
    public const double CaptionHeight = 70;

    private readonly (string glyph, string name)[] tabDefs;
    private readonly List<(Border item, TextBlock icon, TextBlock label)> tabs = new();
    private Border pageHost = null!;
    private Grid overlay = null!;
    protected StatusChip Status { get; private set; } = null!;
    protected int Tab { get; private set; }

    protected GlassWindow(string appName, string subtitle, params (string glyph, string name)[] tabs)
    {
        tabDefs = tabs;
        AppName = appName;
        Subtitle = subtitle;
        Width = 1040;
        Height = 780;
        MinWidth = 760;
        MinHeight = 580;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Shell.Prepare(this, CaptionHeight);
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape && overlay.Visibility == Visibility.Visible) { CloseDialog(); e.Handled = true; }
        };
        Loaded += (_, _) => Rebuild();
    }

    public string AppName { get; }
    public string Subtitle { get; }

    /// <summary>Sivun sisältö. Palauta Page() täytettynä korteilla.</summary>
    protected abstract UIElement BuildPage(int index);

    /// <summary>Sivun pohja: enintään 900 leveä, keskitetty, oikealla tilaa vierityspalkille.</summary>
    protected static StackPanel Page() => new() { MaxWidth = PageMaxWidth, Margin = PageInner };

    /// <summary>Kortin sisäinen erotinviiva: 1 px, 9 % valkoista, 14 px yllä ja alla.</summary>
    protected static Border Separator() => new() { Height = 1, Background = Glass.B(Color.FromArgb(0x17, 255, 255, 255)), Margin = new Thickness(0, 14, 0, 14) };

    /// <summary>Osion otsikko korttien välissä (esim. "Kansioparit"), valinnainen painike oikealla.</summary>
    protected static FrameworkElement SectionHeading(string text, FrameworkElement? right = null)
    {
        var t = Ui.Text(text, 14, Glass.TextDim, true);
        t.VerticalAlignment = VerticalAlignment.Center;
        var e = right == null ? (FrameworkElement)t : Ui.Split(t, right);
        e.Margin = new Thickness(8, 6, 0, 12);
        return e;
    }

    /// <summary>Rakentaa koko näkymän (myös teeman vaihdon jälkeen). Välilehti säilyy.</summary>
    public void Rebuild()
    {
        Background = Glass.B(Glass.C(Glass.Theme.BgTop));
        var main = new Grid { Margin = WindowPadding };
        main.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        main.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        main.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // otsikkorivi: nimi vasemmalla, tilasiru ja ikkunapainikkeet oikealla
        var header = new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var title = Shell.AppTitle(AppName, Subtitle).M(0, 6, 0, 0);
        Status = new StatusChip().Clickable();
        Status.Margin = new Thickness(0, 6, 14, 0);
        var caption = Shell.CaptionButtons(this, true, true, Close);
        caption.Margin = new Thickness(0, -6, -8, 0); // painikkeet 10 px ylä- ja 12 px oikeasta reunasta
        Grid.SetColumn(Status, 1);
        Grid.SetColumn(caption, 2);
        header.Children.Add(title);
        header.Children.Add(Status);
        header.Children.Add(caption);

        pageHost = new Border { Margin = PageMargin, ClipToBounds = true };
        var tabBar = BuildTabBar();
        Grid.SetRow(pageHost, 1);
        Grid.SetRow(tabBar, 2);
        main.Children.Add(header);
        main.Children.Add(pageHost);
        main.Children.Add(tabBar);

        overlay = new Grid { Visibility = Visibility.Collapsed };
        var layers = new Grid();
        layers.Children.Add(main);
        layers.Children.Add(overlay);
        Content = Shell.Root(this, new GlassBackground(), layers);
        ShowTab(Tab, false);
    }

    private Border BuildTabBar()
    {
        tabs.Clear();
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        for (int i = 0; i < tabDefs.Length; i++)
        {
            var icon = Ui.Icon(tabDefs[i].glyph, 15, Glass.TextDim);
            var label = Ui.Text(tabDefs[i].name, 13, Glass.TextDim, true);
            label.TextWrapping = TextWrapping.NoWrap;
            label.VerticalAlignment = VerticalAlignment.Center;
            var content = new StackPanel { Orientation = Orientation.Horizontal };
            content.Children.Add(icon);
            content.Children.Add(label.M(9, 0, 0, 0));
            var item = new Border
            {
                CornerRadius = new CornerRadius(24),
                Padding = new Thickness(22, 10, 22, 10),
                Background = Brushes.Transparent,
                Child = content,
                Cursor = Cursors.Hand,
                Margin = new Thickness(i > 0 ? 4 : 0, 0, 0, 0),
            };
            int idx = i;
            item.MouseLeftButtonUp += (_, _) => { if (Tab != idx) ShowTab(idx); };
            item.MouseEnter += (_, _) => { if (Tab != idx) item.Background = Glass.B(Color.FromArgb(0x14, 255, 255, 255)); };
            item.MouseLeave += (_, _) => { if (Tab != idx) item.Background = Brushes.Transparent; };
            tabs.Add((item, icon, label));
            row.Children.Add(item);
        }
        return new Border
        {
            CornerRadius = new CornerRadius(30),
            Background = Ui.Panel(),
            BorderBrush = Glass.B(Glass.Stroke),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(6),
            Child = row,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
    }

    public void ShowTab(int i, bool animate = true)
    {
        Tab = i;
        for (int k = 0; k < tabs.Count; k++)
        {
            var (item, icon, label) = tabs[k];
            bool sel = k == i;
            item.Background = sel ? Ui.Panel(0x40, 0x22) : Brushes.Transparent;
            item.BorderBrush = sel ? Glass.B(Color.FromArgb(0x26, 255, 255, 255)) : null;
            item.BorderThickness = new Thickness(sel ? 1 : 0);
            icon.Foreground = Glass.B(sel ? Glass.Accent : Glass.TextDim);
            label.Foreground = Glass.B(sel ? Glass.Text : Glass.TextDim);
        }
        var sv = Ui.Scroll(BuildPage(i));
        pageHost.Child = sv;
        if (animate) Ui.RiseIn(sv);
    }

    // ---- dialogi --------------------------------------------------------------------------

    /// <summary>Dialogi ikkunan sisällä: himmennys 60 %, paneeli säde 28, painikkeet oikealla.</summary>
    protected void OpenDialog(string title, FrameworkElement body, params Chip[] buttons)
    {
        overlay.Children.Clear();
        overlay.Background = Glass.B(Color.FromArgb(0x99, 0, 0, 0));
        var t = Glass.Theme;
        var panel = new StackPanel();
        panel.Children.Add(Ui.Text(title, 18, Glass.Text, true));
        body.Margin = new Thickness(0, 16, 0, 0);
        panel.Children.Add(body);
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 22, 0, 0) };
        foreach (var b in buttons) { b.Margin = new Thickness(8, 0, 0, 0); b.MinWidth = 96; row.Children.Add(b); }
        panel.Children.Add(row);
        var sv = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        SlimScroll.Apply(sv);
        var box = new Border
        {
            Background = new LinearGradientBrush(Glass.A(Glass.C(t.DialogTop), 0xF2), Glass.A(Glass.C(t.DialogBottom), 0xF2), 90),
            BorderBrush = Glass.B(Glass.Stroke),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(28),
            Padding = new Thickness(28, 24, 28, 22),
            MaxWidth = 620,
            Margin = new Thickness(40),
            VerticalAlignment = VerticalAlignment.Center,
            Child = sv,
        };
        overlay.Children.Add(box);
        overlay.Visibility = Visibility.Visible;
        overlay.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)));
        Ui.RiseIn(box, 14, 220);
    }

    protected void CloseDialog()
    {
        overlay.Visibility = Visibility.Collapsed;
        overlay.Children.Clear();
    }

    /// <summary>Kenttä otsikkoineen dialogissa: otsikko 12.5 / 70 %, 14 px edellisestä, 6 px kenttään.</summary>
    protected static TextBlock FieldLabel(string s, bool first = false) => Ui.Text(s, 12.5, Glass.TextDim, true).M(2, first ? 0 : 14, 0, 6);
}
