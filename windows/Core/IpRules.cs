using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Etayhteys.Core;

/// <summary>
/// Yhteys sallitaan vain, jos jokin sääntö kattaa parin (lähde-IP, kohde-IP).
/// Kumpikin puoli on osoite tai CIDR-verkko. Ilman sääntöjä kaikki estetään.
/// </summary>
public sealed record IpRule(IPNetwork Src, IPNetwork Dst)
{
    public bool Matches(IPAddress src, IPAddress dst) => Src.Contains(src) && Dst.Contains(dst);
    public override string ToString() => $"{IpRules.Format(Src)}  →  {IpRules.Format(Dst)}";
}

public static class IpRules
{
    public static IPAddress Normalize(IPAddress a)
    {
        if (a.IsIPv4MappedToIPv6) return a.MapToIPv4();
        if (a.AddressFamily == AddressFamily.InterNetworkV6 && a.ScopeId != 0) return new IPAddress(a.GetAddressBytes());
        return a;
    }

    public static IPNetwork ParseNetwork(string text)
    {
        text = (text ?? "").Trim();
        string ipPart = text;
        int? len = null;
        int slash = text.IndexOf('/');
        if (slash >= 0)
        {
            ipPart = text[..slash];
            if (!int.TryParse(text[(slash + 1)..], out var l)) throw new FormatException($"Virheellinen verkon pituus: {text}");
            len = l;
        }
        if (!IPAddress.TryParse(ipPart, out var ip)) throw new FormatException($"\"{text}\" ei ole IP-osoite tai verkko");
        ip = Normalize(ip);
        int max = ip.AddressFamily == AddressFamily.InterNetwork ? 32 : 128;
        int prefix = len ?? max;
        if (prefix < 0 || prefix > max) throw new FormatException($"Virheellinen verkon pituus: /{prefix}");
        var b = ip.GetAddressBytes();
        for (int bit = prefix; bit < max; bit++) b[bit / 8] &= (byte)~(0x80 >> (bit % 8));
        return new IPNetwork(new IPAddress(b), prefix);
    }

    public static string Format(IPNetwork n)
    {
        int max = n.BaseAddress.AddressFamily == AddressFamily.InterNetwork ? 32 : 128;
        return n.PrefixLength == max ? n.BaseAddress.ToString() : n.ToString();
    }

    /// <summary>
    /// Jäsentää yhden puolen säännöstä: osoitteen, CIDR-verkon (10.0.0.0/24) tai IPv4-osoitevälin (10.0.0.0-10.0.0.128).
    /// Väli muutetaan pienimmiksi vastaaviksi verkoiksi.
    /// </summary>
    public static List<IPNetwork> ParseSpec(string text)
    {
        text = (text ?? "").Trim();
        int dash = text.IndexOf('-');
        if (dash < 0 || text.IndexOf('/') >= 0) return [ParseNetwork(text)];
        if (!IPAddress.TryParse(text[..dash].Trim(), out var a) || !IPAddress.TryParse(text[(dash + 1)..].Trim(), out var b)
            || a.AddressFamily != AddressFamily.InterNetwork || b.AddressFamily != AddressFamily.InterNetwork)
            throw new FormatException($"\"{text}\" ei ole IPv4-osoitteiden väli (esim. 10.0.0.0-10.0.0.128)");
        uint lo = ToUInt(a), hi = ToUInt(b);
        if (lo > hi) throw new FormatException($"Välin alku on suurempi kuin loppu: {text}");
        return CoverRange(lo, hi);
    }

    /// <summary>Tallennettava muoto: väli sellaisenaan, muuten normalisoitu osoite tai verkko.</summary>
    public static string NormalizeSpec(string text)
    {
        text = text.Trim();
        return text.Contains('-') && !text.Contains('/') ? text.Replace(" ", "") : Format(ParseNetwork(text));
    }

    /// <summary>Peittää välin pienimmillä alignatuilla CIDR-lohkoilla (enintään 62 kpl IPv4:llä).</summary>
    private static List<IPNetwork> CoverRange(uint lo, uint hi)
    {
        var res = new List<IPNetwork>();
        ulong s = lo, e = hi;
        while (s <= e)
        {
            int bits = 0;
            while (bits < 32)
            {
                ulong size = 1UL << (bits + 1);
                if (s % size != 0 || s + size - 1 > e) break;
                bits++;
            }
            res.Add(new IPNetwork(FromUInt((uint)s), 32 - bits));
            s += 1UL << bits;
        }
        return res;
    }

    private static uint ToUInt(IPAddress a)
    {
        var b = a.GetAddressBytes();
        return ((uint)b[0] << 24) | ((uint)b[1] << 16) | ((uint)b[2] << 8) | b[3];
    }

    private static IPAddress FromUInt(uint v) =>
        new IPAddress(new byte[] { (byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v });

    public static List<IpRule> Parse(IEnumerable<RuleEntry> entries)
    {
        var list = new List<IpRule>();
        int i = 0;
        foreach (var e in entries)
        {
            i++;
            try
            {
                var srcs = ParseSpec(e.From);
                var dsts = ParseSpec(e.To);
                foreach (var s in srcs)
                    foreach (var d in dsts)
                        list.Add(new IpRule(s, d));
            }
            catch (FormatException ex) { throw new FormatException($"Sääntö #{i}: {ex.Message}"); }
        }
        return list;
    }

    public static bool IsAllowed(IReadOnlyList<IpRule> rules, IPAddress src, IPAddress dst)
    {
        src = Normalize(src);
        dst = Normalize(dst);
        foreach (var r in rules)
            if (r.Matches(src, dst)) return true;
        return false;
    }

    /// <summary>Tämän koneen käytössä olevat IP-osoitteet (sääntöjen täyttämiseen).</summary>
    public static List<string> LocalAddresses()
    {
        var res = new List<string>();
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                {
                    var a = ua.Address;
                    if (a.AddressFamily == AddressFamily.InterNetwork && !a.ToString().StartsWith("169.254."))
                        res.Add(a.ToString());
                }
            }
        }
        catch { /* ei verkkotietoja */ }
        return res.Distinct().ToList();
    }
}
