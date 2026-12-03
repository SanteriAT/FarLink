using System.Windows;
using System.Windows.Controls;

namespace Lasi.UI;

/// <summary>
/// Esimerkki GlassWindow-pohjan käytöstä: kaikki FolderLinkin rakennuspalat oikeilla väleillä.
/// Käynnistys: new Application().Run(new EsimerkkiIkkuna());
/// </summary>
public sealed class EsimerkkiIkkuna : GlassWindow
{
    private bool option = true;

    public EsimerkkiIkkuna() : base("Sovellus", "Lyhyt alaotsikko",
        (Ui.GSync, "Etusivu"), (Ui.GHistory, "Historia"), (Ui.GSettings, "Asetukset"))
    {
        Title = "Sovellus";
        Loaded += (_, _) => Status.Set(Glass.Ok, "Valmis");
    }

    protected override UIElement BuildPage(int index) => index switch
    {
        0 => HomePage(),
        1 => ListPage(),
        _ => SettingsPage(),
    };

    private StackPanel HomePage()
    {
        var page = Page();

        // 1) tärkein toiminto omassa kortissaan: otsikko + kuvaus vasemmalla, kytkin oikealla, pääpainike alla
        var toggle = new Toggle(option);
        toggle.Toggled += on => option = on;
        var top = Ui.Split(Ui.Title("Päätoiminto", "Selitys yhdellä tai kahdella rivillä."), toggle);
        var primary = Ui.Primary("Suorita nyt", () => { }, Ui.GSync).M(0, 16, 0, 0);
        page.Children.Add(Ui.Card(Ui.Col(top, primary)));

        // 2) osion otsikko ja oikealle tasattu painike
        page.Children.Add(SectionHeading("Kohteet", Ui.Chip("Lisää", OpenEditor, Ui.GAdd)));

        // 3) sisältökortti: otsikkorivi, tietorivit, tilarivi ja painikerivi
        for (int i = 1; i <= 2; i++)
        {
            var info = new Grid { Margin = new Thickness(0, 16, 0, 0) };
            info.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(64) });
            info.ColumnDefinitions.Add(new ColumnDefinition());
            var l = Ui.Text("Polku", 12, Glass.TextFaint, true);
            var v = Ui.Text(@"C:\Esimerkki\Kansio " + i, 13, Glass.TextDim);
            Grid.SetColumn(v, 1);
            info.Children.Add(l);
            info.Children.Add(v);

            var state = Ui.HRow(9, Ui.Dot(Glass.Ok), Ui.Text("Tila: kaikki kunnossa", 12.5, Glass.TextDim)).M(0, 14, 0, 0);
            var del = Ui.Chip("Poista", () => { }, Ui.GDelete);
            del.Danger = true;
            var buttons = Ui.HRow(8, Ui.Chip("Avaa", () => { }, Ui.GOpen), Ui.Chip("Muokkaa", OpenEditor, Ui.GEdit), del).M(0, 16, 0, 0);

            page.Children.Add(Ui.Card(Ui.Col(Ui.Split(Ui.Title("Kohde " + i, "Kuvaus"), new Toggle(true)), info, state, buttons)));
        }
        return page;
    }

    private StackPanel ListPage()
    {
        var page = Page();
        page.Children.Add(Ui.Split(Ui.Title("Historia", "3 tapahtumaa"), Ui.Chip("Tyhjennä", () => { }, Ui.GDelete)).M(8, 0, 0, 14));
        var list = new StackPanel();
        for (int i = 0; i < 3; i++)
        {
            if (i > 0) list.Children.Add(Separator());
            var name = Ui.Text("Tapahtuma " + (i + 1), 14.5, Glass.Text, true);
            var when = Ui.Text("tänään klo 12.00", 12, Glass.TextFaint);
            when.VerticalAlignment = VerticalAlignment.Center;
            list.Children.Add(Ui.Col(Ui.Split(name, when, 12), Ui.Text("Yhteenveto tapahtumasta", 12.5, Glass.TextDim).M(0, 3, 0, 0)));
        }
        page.Children.Add(Ui.Card(list));
        return page;
    }

    private StackPanel SettingsPage()
    {
        var page = Page();
        var general = Ui.Col(
            Ui.ToggleRow("Asetus yksi", "Selitys, mitä asetus tekee.", true, _ => { }, out _),
            Separator(),
            Ui.ToggleRow("Asetus kaksi", "Toinen selitys.", false, _ => { }, out _));
        page.Children.Add(Ui.Card(Ui.Col(Ui.Title("Yleiset", null), general.M(0, 16, 0, 0))));
        page.Children.Add(Ui.Card(Ui.Col(Ui.Title("Tietoja", "Versio 1.0.0"), Ui.Hint("Lyhyt kuvaus sovelluksesta.").M(0, 12, 0, 0))));
        page.Children.Add(Ui.Danger("Lopeta", Close, Ui.GPower).M(0, 4, 0, 0)); // vaarapainike aina viimeisenä
        return page;
    }

    private void OpenEditor()
    {
        var name = Ui.Field("");
        var path = Ui.Field("");
        var body = Ui.Col(
            FieldLabel("Nimi", first: true), name,
            FieldLabel("Kansio"), Ui.Split(path, Ui.Chip("Selaa…", () => { }, Ui.GFolder), 8),
            Separator(),
            Ui.ToggleRow("Valinta", "Selitys valinnalle.", false, _ => { }, out _));
        OpenDialog("Muokkaa", body, Ui.Chip("Peruuta", CloseDialog), Ui.Chip("Tallenna", CloseDialog, Ui.GCheck, selected: true));
        name.Focus();
    }
}
