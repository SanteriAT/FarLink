using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace Etayhteys.Core;

/// <summary>
/// Wake-on-LAN: herätyspaketti (magic packet) lähetetään lähiverkon yleislähetykseen (UDP 9).
/// Paketti ei ole salattu eikä tunnistautuvaa, joten se ei kulje IP-sääntöjen kautta.
/// Kohdekoneen täytyy tukea herätystä (BIOS/UEFI ja verkkokortin asetukset).
/// </summary>
public static class WakeOnLan
{
    private static readonly Regex MacPattern = new(@"^[0-9A-Fa-f]{2}([:\-]?[0-9A-Fa-f]{2}){5}$");

    /// <summary>Lukee MAC-osoitteen muodoista AA:BB:CC:DD:EE:FF, AA-BB-CC-DD-EE-FF tai AABBCCDDEEFF.</summary>
    public static byte[] ParseMac(string? text)
    {
        var t = (text ?? "").Trim();
        if (!MacPattern.IsMatch(t)) throw new FormatException(Loc.T("Anna MAC-osoite muodossa AA:BB:CC:DD:EE:FF."));
        var hex = t.Replace(":", "").Replace("-", "");
        return Convert.FromHexString(hex);
    }

    /// <summary>Muodostaa herätyspaketin: 6 kertaa 0xFF, sen jälkeen MAC-osoite 16 kertaa.</summary>
    public static byte[] MagicPacket(byte[] mac)
    {
        if (mac.Length != 6) throw new ArgumentException("MAC-osoitteen pitää olla 6 tavua.", nameof(mac));
        var packet = new byte[6 + 16 * 6];
        Array.Fill(packet, (byte)0xFF, 0, 6);
        for (int i = 0; i < 16; i++) mac.CopyTo(packet, 6 + i * 6);
        return packet;
    }

    /// <summary>Lähettää herätyspaketin yleislähetykseen. Lähetetään useita kertoja, koska UDP ei takaa perille menoa.</summary>
    public static void Send(byte[] mac, int repeats = 3)
    {
        var packet = MagicPacket(mac);
        using var udp = new UdpClient { EnableBroadcast = true };
        for (int i = 0; i < repeats; i++)
        {
            udp.Send(packet, packet.Length, new IPEndPoint(IPAddress.Broadcast, 9));
            if (i < repeats - 1) Thread.Sleep(150);
        }
    }

    /// <summary>Tämän koneen käytössä olevat verkkokorttien MAC-osoitteet (AA:BB:CC:DD:EE:FF).</summary>
    public static List<string> LocalMacs()
    {
        var list = new List<string>();
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != OperationalStatus.Up) continue;
            if (nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
            var bytes = nic.GetPhysicalAddress().GetAddressBytes();
            if (bytes.Length != 6 || bytes.All(b => b == 0)) continue;
            list.Add(Convert.ToHexString(bytes).Insert(10, ":").Insert(8, ":").Insert(6, ":").Insert(4, ":").Insert(2, ":"));
        }
        return list;
    }
}
