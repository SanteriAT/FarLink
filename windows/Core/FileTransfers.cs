using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.Json.Nodes;

namespace Etayhteys.Core;

/// <summary>
/// Tiedostonsiirto yhteyden yli (sama salattu kanava kuin kuvavirta ja syötteet).
/// Protokolla:
///   lähettäjä → vastaanottaja:  file_start {id, name, size}, sitten Proto.File-osat [id u32][data], lopuksi file_end {id, sha256}
///   vastaanottaja → lähettäjä:  file_done {id, ok, name, error}
/// Vastaanotetut tiedostot tallentuvat kansioon InboxDir. Ne kirjoitetaan ensin .part-tiedostoksi ja nimetään vasta,
/// kun koko koko ja tarkistussumma täsmäävät. Olemassa olevaa tiedostoa ei korvata.
/// </summary>
public sealed class FileTransfers
{
    public const long MaxFileSize = 20L * 1024 * 1024 * 1024;
    private const int ChunkSize = 256 * 1024;

    private readonly Sender sender;
    private readonly bool enabled;
    private readonly Action<string> notify;
    private readonly Dictionary<uint, Incoming> incoming = new(); // vain lukusäikeen käyttämä
    private readonly ConcurrentDictionary<uint, string> outgoing = new(); // id → nimi, odottaa file_done
    private int nextId;

    /// <summary>Vastaanotettujen tiedostojen kansio. Palvelutilassa (SYSTEM) palvelun asentaneen käyttäjän kansio (ETAYHTEYS_INBOX).</summary>
    public static string InboxDir => Environment.GetEnvironmentVariable("ETAYHTEYS_INBOX") is { Length: > 0 } d
        ? d
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "FarLink Transfer");

    /// <param name="enabled">Vain jos vastapuoli tukee tiedostonsiirtoa.</param>
    /// <param name="notify">Ilmoitus käyttäjälle (esim. lokiin tai ilmoitusalueelle). Kutsutaan taustasäikeestä.</param>
    public FileTransfers(Sender sender, bool enabled, Action<string> notify)
    {
        this.sender = sender;
        this.enabled = enabled;
        this.notify = notify;
    }

    public bool Enabled => enabled;

    /// <summary>Tiedosto on vastaanotettu ja tallennettu (koko polku). Kutsutaan lukusäikeestä.</summary>
    public event Action<string>? Received;

    private sealed class Incoming
    {
        public required string Name { get; init; }
        public required string FinalPath { get; init; }
        public required string PartPath { get; init; }
        public required FileStream Stream { get; init; }
        public required IncrementalHash Hash { get; init; }
        public long Expected { get; init; }
        public long Received { get; set; }

        public void Discard()
        {
            try { Stream.Dispose(); } catch { }
            try { Hash.Dispose(); } catch { }
            try { File.Delete(PartPath); } catch { }
        }
    }

    /// <summary>Käsittelee tiedostonsiirron viestin. Palauttaa false, jos viesti ei kuulu tiedostonsiirtoon.</summary>
    public bool Handle(byte type, byte[] data)
    {
        if (type == Proto.File)
        {
            if (enabled) ReceiveChunk(data);
            return true;
        }
        if (type != Proto.Json) return false;
        var m = Proto.ParseJson(data);
        switch (m.Str("type"))
        {
            case "file_start": if (enabled) ReceiveStart(m); return true;
            case "file_end": if (enabled) ReceiveEnd(m); return true;
            case "file_done": if (enabled) SenderDone(m); return true;
            case var t when t?.StartsWith("file_", StringComparison.Ordinal) == true: return true;
            default: return false;
        }
    }

    /// <summary>Aloittaa tiedoston lähetyksen taustasäikeessä. Palauttaa false, jos lähetys ei ole mahdollinen.</summary>
    public bool Send(string path)
    {
        if (!enabled) { notify(Loc.T("Vastapuoli ei tue tiedostonsiirtoa.")); return false; }
        var info = new FileInfo(path);
        if (!info.Exists) { notify(Loc.F("Tiedostoa ei löydy: {0}", path)); return false; }
        if (info.Length > MaxFileSize) { notify(Loc.F("{0} on liian suuri (enintään 20 Gt).", info.Name)); return false; }
        uint id = (uint)Interlocked.Increment(ref nextId);
        var t = new Thread(() => SendWorker(id, info)) { IsBackground = true, Name = "file-send" };
        t.Start();
        return true;
    }

    private void SendWorker(uint id, FileInfo info)
    {
        outgoing[id] = info.Name;
        try
        {
            sender.SendJson(new JsonObject { ["type"] = "file_start", ["id"] = id, ["name"] = info.Name, ["size"] = info.Length });
            using var fs = info.OpenRead();
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buf = new byte[4 + ChunkSize];
            int n;
            while ((n = fs.Read(buf, 4, ChunkSize)) > 0)
            {
                BinaryPrimitives.WriteUInt32BigEndian(buf, id);
                hash.AppendData(buf, 4, n);
                sender.Send(Proto.File, buf.AsSpan(0, 4 + n));
            }
            sender.SendJson(new JsonObject
            {
                ["type"] = "file_end", ["id"] = id, ["sha256"] = Convert.ToHexStringLower(hash.GetHashAndReset()),
            });
        }
        catch (Exception e)
        {
            if (outgoing.TryRemove(id, out _)) notify(Loc.F("Tiedoston {0} lähetys keskeytyi: {1}", info.Name, e.Message));
        }
    }

    private void SenderDone(JsonObject m)
    {
        uint id = (uint)m.Int("id", 0);
        if (!outgoing.TryRemove(id, out var name)) return;
        bool ok = m.Bool("ok");
        notify(ok ? Loc.F("Tiedosto lähetetty: {0} → vastaanottaja tallensi nimellä {1}", name, m.Str("name") ?? name)
                  : Loc.F("Tiedoston {0} vastaanotto epäonnistui: {1}", name, m.Str("error") ?? Loc.T("tuntematon virhe")));
    }

    private void ReceiveStart(JsonObject m)
    {
        uint id = (uint)m.Int("id", 0);
        long size = (long)(m.Num("size") ?? -1);
        string name = SafeName(m.Str("name"));
        if (size < 0 || size > MaxFileSize)
        {
            Reply(id, false, name, "tiedosto on liian suuri");
            return;
        }
        try
        {
            if (incoming.Remove(id, out var old)) old.Discard();
            Directory.CreateDirectory(InboxDir);
            var final = UniquePath(InboxDir, name);
            var part = final + ".part";
            var fs = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16);
            incoming[id] = new Incoming
            {
                Name = name, FinalPath = final, PartPath = part, Stream = fs,
                Hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256), Expected = size,
            };
            notify(Loc.F("Vastaanotetaan tiedostoa {0} ({1})…", name, FormatSize(size)));
        }
        catch (Exception e)
        {
            Reply(id, false, name, e.Message);
        }
    }

    private void ReceiveChunk(byte[] data)
    {
        if (data.Length < 4) return;
        uint id = BinaryPrimitives.ReadUInt32BigEndian(data);
        if (!incoming.TryGetValue(id, out var inc)) return;
        int n = data.Length - 4;
        try
        {
            if (inc.Received + n > inc.Expected) throw new IOException(Loc.T("tiedosto on odotettua suurempi"));
            inc.Stream.Write(data, 4, n);
            inc.Hash.AppendData(data, 4, n);
            inc.Received += n;
        }
        catch (Exception e)
        {
            incoming.Remove(id);
            inc.Discard();
            Reply(id, false, inc.Name, e.Message);
        }
    }

    private void ReceiveEnd(JsonObject m)
    {
        uint id = (uint)m.Int("id", 0);
        if (!incoming.Remove(id, out var inc)) return;
        try
        {
            inc.Stream.Dispose();
            string actual = Convert.ToHexStringLower(inc.Hash.GetHashAndReset());
            inc.Hash.Dispose();
            if (inc.Received != inc.Expected || !string.Equals(actual, m.Str("sha256"), StringComparison.OrdinalIgnoreCase))
            {
                inc.Discard();
                Reply(id, false, inc.Name, "tiedosto vioittui siirrossa (tarkistussumma ei täsmää)");
                return;
            }
            File.Move(inc.PartPath, inc.FinalPath);
            var finalName = Path.GetFileName(inc.FinalPath);
            Reply(id, true, finalName, null);
            notify(Loc.F("Vastaanotettu: {0} ({1}) → {2}", finalName, FormatSize(inc.Expected), InboxDir));
            Received?.Invoke(inc.FinalPath);
        }
        catch (Exception e)
        {
            inc.Discard();
            Reply(id, false, inc.Name, e.Message);
        }
    }

    /// <summary>
    /// Vastaus lähetetään taustalla: lukusäie ei saa jäädä odottamaan lähetyslukkoa. Muuten kaksisuuntainen
    /// siirto voi jumittua, kun molemmat päät kirjoittavat isoa dataa eikä kumpikaan lue.
    /// </summary>
    private void Reply(uint id, bool ok, string name, string? error)
    {
        var o = new JsonObject { ["type"] = "file_done", ["id"] = id, ["ok"] = ok, ["name"] = name };
        if (error != null) o["error"] = error;
        ThreadPool.QueueUserWorkItem(_ => { try { sender.SendJson(o); } catch { /* yhteys on jo poikki */ } });
        if (!ok) notify(Loc.F("Tiedoston {0} vastaanotto epäonnistui: {1}", name, error));
    }

    /// <summary>Keskeyttää kesken olevat vastaanotot ja poistaa osittaiset tiedostot.</summary>
    public void Close()
    {
        foreach (var inc in incoming.Values) inc.Discard();
        incoming.Clear();
    }

    public static string SafeName(string? raw)
    {
        var name = Path.GetFileName(raw ?? "") ?? "";
        foreach (var c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        name = name.Trim().TrimEnd('.');
        return name.Length == 0 || name is "." or ".." ? "tiedosto" : name;
    }

    private static string UniquePath(string dir, string name)
    {
        var p = Path.Combine(dir, name);
        var stem = Path.GetFileNameWithoutExtension(name);
        var ext = Path.GetExtension(name);
        for (int i = 2; File.Exists(p) || File.Exists(p + ".part"); i++)
            p = Path.Combine(dir, $"{stem} ({i}){ext}");
        return p;
    }

    private static string FormatSize(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} t",
        < 1024 * 1024 => $"{bytes / 1024.0:0.#} kt",
        < 1024L * 1024 * 1024 => $"{bytes / 1048576.0:0.#} Mt",
        _ => $"{bytes / 1073741824.0:0.##} Gt",
    };
}
