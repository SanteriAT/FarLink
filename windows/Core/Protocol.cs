using System.Buffers.Binary;
using System.Text;
using System.Text.Json.Nodes;

namespace Etayhteys.Core;

public sealed class ProtocolException(string message) : Exception(message);

/// <summary>Kehysprotokolla: [tyyppi:1][pituus:4 BE][data]. Yhteensopiva Python-version kanssa.</summary>
public static class Proto
{
    public const int Version = 1;
    public const byte Json = 1;
    public const byte Frame = 2;
    /// <summary>Muuttuneet ruutupalat (vain jos molemmat osapuolet tukevat "tiles"-ominaisuutta).</summary>
    public const byte Tiles = 3;
    /// <summary>Tiedoston osa: [id u32 BE][data]. Otsikot ja tarkistussumma kulkevat JSON-viesteinä (file_*).</summary>
    public const byte File = 4;
    /// <summary>Äänen PCM-data: 48 kHz, 16-bit, stereo (vain jos "audio" on neuvoteltu).</summary>
    public const byte Audio = 5;
    /// <summary>Leikepöydän teksti UTF-8-tavuina (vain jos "clipboard" on neuvoteltu).</summary>
    public const byte Clip = 6;
    /// <summary>Leikepöydän kuva PNG-muodossa (vain jos "clipimg" on neuvoteltu).</summary>
    public const byte Image = 7;
    /// <summary>Ominaisuudet, jotka tämä versio tukee (neuvotellaan hello/ready-viesteissä).</summary>
    public static readonly string[] Features = ["tiles", "ack", "files", "audio", "clipboard", "clipimg"];
    private const int MaxJson = 64 * 1024;
    private const int MaxFrame = 64 * 1024 * 1024;

    public static (byte Type, byte[] Data) Recv(Stream s)
    {
        Span<byte> h = stackalloc byte[5];
        s.ReadExactly(h);
        byte type = h[0];
        uint len = BinaryPrimitives.ReadUInt32BigEndian(h[1..]);
        if (type is not (Json or Frame or Tiles or File or Audio or Clip or Image) || len > (type == Json ? MaxJson : MaxFrame))
            throw new ProtocolException(Loc.F("Virheellinen viesti (tyyppi {0}, pituus {1})", type, len));
        var data = new byte[len];
        s.ReadExactly(data);
        return (type, data);
    }

    public static JsonObject ParseJson(byte[] data) =>
        JsonNode.Parse(data) as JsonObject ?? throw new ProtocolException(Loc.T("JSON-viestin pitää olla objekti"));

    public static JsonObject RecvJson(Stream s)
    {
        var (t, d) = Recv(s);
        if (t != Json) throw new ProtocolException(Loc.T("Odotettiin JSON-viestiä"));
        return ParseJson(d);
    }

    public static string? Str(this JsonObject o, string key) =>
        o[key] is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    public static double? Num(this JsonObject o, string key)
    {
        if (o[key] is not JsonValue v) return null;
        if (v.TryGetValue<double>(out var d)) return d;
        if (v.TryGetValue<long>(out var l)) return l;
        return null;
    }

    public static int Int(this JsonObject o, string key, int fallback) => o.Num(key) is { } d ? (int)Math.Round(d) : fallback;

    public static bool Bool(this JsonObject o, string key) =>
        o[key] is JsonValue v && v.TryGetValue<bool>(out var b) && b;

    public static bool HasFeature(this JsonObject o, string feature) =>
        o["features"] is JsonArray a && a.Any(n => n is JsonValue v && v.TryGetValue<string>(out var s) && s == feature);

    public static JsonArray FeatureArray() => new(Features.Select(f => (JsonNode?)JsonValue.Create(f)).ToArray());
}

/// <summary>Säieturvallinen lähettäjä.</summary>
public sealed class Sender(Stream stream)
{
    private readonly object sync = new();

    public void Send(byte type, ReadOnlySpan<byte> payload)
    {
        var buf = new byte[5 + payload.Length];
        buf[0] = type;
        BinaryPrimitives.WriteUInt32BigEndian(buf.AsSpan(1), (uint)payload.Length);
        payload.CopyTo(buf.AsSpan(5));
        lock (sync)
        {
            stream.Write(buf);
            stream.Flush();
        }
    }

    public void SendJson(JsonObject obj) => Send(Proto.Json, Encoding.UTF8.GetBytes(obj.ToJsonString()));
}
