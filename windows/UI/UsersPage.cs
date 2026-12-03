using System.Windows;
using System.Windows.Controls;
using Etayhteys.Core;

namespace Etayhteys.UI;

/// <summary>Käyttäjät-välilehti: lisätunnukset, niiden salasanat ja oikeudet.</summary>
public sealed partial class MainWindow
{
    private const int UsersTab = 3;

    private UIElement UsersPage()
    {
        var page = new StackPanel();

        // --- oletuskäyttäjä: oikeudet tulevat Palvelin-välilehden asetuksista ---
        page.Children.Add(Ui.Card(Ui.Col(
            Ui.Title(Loc.T("Oletuskäyttäjä"), Loc.T("Yhteissalasana. Oikeudet määräytyvät Palvelin-välilehden asetuksista."), 16))));

        // --- lisätunnukset ja niiden oikeudet ---
        foreach (var u in server.Users)
        {
            var user = u;
            var rights = Ui.Chips();
            rights.Add(Ui.Chip(Loc.T("Kohdekoneen näyttö"), () => ToggleRight(user, r => r.AllowPhysical = !r.AllowPhysical), user.AllowPhysical));
            rights.Add(Ui.Chip(Loc.T("Virtuaalinäyttö"), () => ToggleRight(user, r => r.AllowVirtual = !r.AllowVirtual), user.AllowVirtual));
            rights.Add(Ui.Chip(Loc.T("Ääni ja leikepöytä"), () => ToggleRight(user, r => r.AllowAudio = !r.AllowAudio), user.AllowAudio));
            rights.Add(Ui.Chip(Loc.T("Tiedostot"), () => ToggleRight(user, r => r.AllowFiles = !r.AllowFiles), user.AllowFiles));
            page.Children.Add(Ui.Card(Ui.Col(
                Ui.Split(Ui.Text(user.Name, 16, Glass.Text, true),
                    Ui.Small(Loc.T("Poista"), () => RemoveUser(user.Name), danger: true)),
                Ui.Caption(Loc.T("Oikeudet")).M(2, 14, 0, 6),
                rights)));
        }
        if (server.Users.Count == 0) page.Children.Add(Ui.Card(Ui.Hint(Loc.T("Käyttäjiä ei ole vielä lisätty."))));

        var addRow = Ui.Chips();
        addRow.Add(Ui.Small(Loc.T("Lisää käyttäjä…"), () => _ = AddUser()));
        page.Children.Add(addRow.M(0, 4, 0, 0));
        return page;
    }

    private void ToggleRight(UserEntry user, Action<UserEntry> change)
    {
        change(user);
        server.Save();
        ShowTab(UsersTab, false);
    }

    private void RemoveUser(string name)
    {
        server.Users.RemoveAll(u => u.Name == name);
        server.Save();
        ShowTab(UsersTab, false);
    }

    /// <summary>Lisää käyttäjän: tunnus ja salasana. Salasanasta tallennetaan vain tiiviste.</summary>
    private async Task AddUser()
    {
        var nameField = new Field(Loc.T("Käyttäjätunnus"), "");
        var pwField = new Field(Loc.T("Salasana"), "", password: true);
        var content = new StackPanel { Children = { nameField, pwField.M(0, 10, 0, 0) } };
        var r = await dialogs.Show(Loc.T("Lisää käyttäjä"), null, content, Loc.T("Peruuta"), Loc.T("Tallenna"));
        if (r != 1) return;
        var name = nameField.Text.Trim();
        var pw = pwField.Text;
        if (name.Length == 0) { await Error(Loc.T("Käyttäjätunnus puuttuu"), Loc.T("Anna käyttäjätunnus.")); return; }
        if (server.Users.Any(u => string.Equals(u.Name, name, StringComparison.OrdinalIgnoreCase)))
        { await Error(Loc.T("Käyttäjätunnus puuttuu"), Loc.T("Tunnus on jo käytössä.")); return; }
        if (pw.Length < 4) { await Error(Loc.T("Liian lyhyt"), Loc.T("Salasanan pitää olla vähintään 4 merkkiä.")); return; }
        var rec = await Task.Run(() => Security.NewPasswordRecord(pw));
        server.Users.Add(new UserEntry { Name = name, Password = rec });
        server.Save();
        ShowTab(UsersTab, false);
    }
}
