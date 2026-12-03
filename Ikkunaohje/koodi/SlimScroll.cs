using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Lasi.UI;

/// <summary>Ohut, läpikuultava vierityspalkki (Windowsin oletuspalkki on lasiteemassa liian raskas).</summary>
public static class SlimScroll
{
    private static Style? style;

    public static void Apply(ScrollViewer sv) => sv.Resources[typeof(ScrollBar)] = style ??= Build();

    private static Style Build()
    {
        const string xaml =
            "<ControlTemplate TargetType='ScrollBar' xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'>" +
            "  <Track Name='PART_Track' IsDirectionReversed='True'>" +
            "    <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'>" +
            "      <Border CornerRadius='3' Background='#40FFFFFF' Margin='1,0,1,0'/>" +
            "    </ControlTemplate></Thumb.Template></Thumb></Track.Thumb>" +
            "  </Track>" +
            "</ControlTemplate>";
        var s = new Style(typeof(ScrollBar));
        s.Setters.Add(new Setter(Control.TemplateProperty, (ControlTemplate)System.Windows.Markup.XamlReader.Parse(xaml)));
        s.Setters.Add(new Setter(FrameworkElement.WidthProperty, 6.0));
        s.Setters.Add(new Setter(FrameworkElement.MinWidthProperty, 6.0));
        s.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
        return s;
    }
}
