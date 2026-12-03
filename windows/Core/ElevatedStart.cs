using System.ComponentModel;
using System.Diagnostics;

namespace Etayhteys.Core;

/// <summary>
/// Korotettu käynnistys kirjautuessa: ajastettu tehtävä, jonka oikeudet ovat korkeimmat (/RL HIGHEST).
/// Tehtävän luominen ja poistaminen vaatii järjestelmänvalvojan oikeudet, joten ne tehdään kerran
/// Windowsin omalla UAC-kehotteella käyttäjän omalla työpöydällä. Sen jälkeen ohjelma käynnistyy
/// kirjautumisen yhteydessä korotettuna eikä kehotteita tule.
/// </summary>
public static class ElevatedStart
{
    public const string TaskName = "FarLink Palvelin";

    /// <summary>Onko tehtävä luotu.</summary>
    public static bool Exists()
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo("schtasks.exe", $"/Query /TN \"{TaskName}\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            })!;
            p.StandardOutput.ReadToEnd();
            p.StandardError.ReadToEnd();
            p.WaitForExit();
            return p.ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Luo tai poistaa tehtävän. Palauttaa virheen tekstin, jos toiminto ei onnistunut.</summary>
    public static Task<(bool Ok, string Error)> SetAsync(bool enabled)
    {
        // Polku lainausmerkeissä, koska se voi sisältää välilehtiä
        string args = enabled
            ? $"/Create /TN \"{TaskName}\" /TR \"\\\"{Environment.ProcessPath}\\\" --pienennetty\" /SC ONLOGON /RL HIGHEST /F"
            : $"/Delete /TN \"{TaskName}\" /F";
        return Task.Run(() => RunElevated(args));
    }

    private static (bool Ok, string Error) RunElevated(string args)
    {
        try
        {
            var psi = new ProcessStartInfo("schtasks.exe", args)
            {
                UseShellExecute = true,
                Verb = "runas", // pyytää järjestelmänvalvojan oikeudet kerran
                WindowStyle = ProcessWindowStyle.Hidden,
            };
            using var p = Process.Start(psi)!;
            p.WaitForExit();
            return p.ExitCode == 0 ? (true, "") : (false, Loc.F("Tehtävän muuttaminen epäonnistui (koodi {0}).", p.ExitCode));
        }
        catch (Win32Exception e) when (e.NativeErrorCode == 1223) // ERROR_CANCELLED: UAC peruttiin
        {
            return (false, Loc.T("Järjestelmänvalvojan kehote peruttiin."));
        }
        catch (Exception e)
        {
            return (false, e.Message);
        }
    }
}
