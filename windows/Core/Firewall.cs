using System.Diagnostics;
using System.Net;

namespace Etayhteys.Core;

/// <summary>
/// FarLink-palvelun palomuurisääntö. Palvelu ajetaan SYSTEM-tilissä, joten Windows ei kysy palomuurin
/// sallimista, ja ohjelman versiokohtainen sääntö koskee vain sen version ohjelmatiedostoa. Ilman omaa
/// sääntöä palomuuri estäisi yhteydet hiljaa (asiakkaalle kohdekone ei vastaa). Agentti päivittää säännön
/// aina, kun asetukset (portti tai IP-säännöt) muuttuvat.
/// </summary>
public static class Firewall
{
    public const string ServiceRule = "FarLink-palvelu";
    private static string? applied;

    /// <summary>Luo tai päivittää palvelun säännön: vain sääntöjen lähdeosoitteista sääntöjen kohdeosoitteisiin tähän porttiin.</summary>
    public static void SyncServiceRule(ServerSettings settings, Action<string> log)
    {
        List<IpRule> rules;
        try { rules = IpRules.Parse(settings.Rules); }
        catch (FormatException) { return; }
        if (rules.Count == 0) return;
        string remote = Addresses(rules.Select(r => r.Src));
        string local = Addresses(rules.Select(r => r.Dst));
        string add = $"advfirewall firewall add rule name=\"{ServiceRule}\" dir=in action=allow protocol=TCP localport={settings.Port} " +
                     $"remoteip={remote} localip={local} profile=any program=\"{Environment.ProcessPath}\" enable=yes";
        if (add == applied) return;
        Netsh($"advfirewall firewall delete rule name=\"{ServiceRule}\"");
        int code = Netsh(add);
        if (code == 0)
        {
            applied = add;
            log(Loc.F("Palomuurisääntö \"{0}\" päivitetty: TCP {1}, etäosoitteet {2}", ServiceRule, settings.Port, remote));
        }
        else log(Loc.F("Palomuurisäännön päivitys epäonnistui (netsh {0})", code));
    }

    public static void DeleteServiceRule() => Netsh($"advfirewall firewall delete rule name=\"{ServiceRule}\"");

    private static string Addresses(IEnumerable<IPNetwork> nets)
    {
        var list = nets.Select(n => n.PrefixLength == 0 ? "any" : n.ToString()).Distinct().ToList();
        return list.Contains("any") ? "any" : string.Join(",", list);
    }

    private static int Netsh(string args)
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "netsh.exe"), args)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            })!;
            p.StandardOutput.ReadToEnd();
            p.StandardError.ReadToEnd();
            p.WaitForExit(15000);
            return p.ExitCode;
        }
        catch { return -1; }
    }
}
