using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json.Nodes;

namespace Etayhteys.Core;

public sealed class ConnectException(string message) : Exception(message);

/// <param name="Physical">Jaa kohdekoneen oma näyttö virtuaalinäytön sijaan (Width/Height/Hz eivät silloin päde).</param>
/// <param name="Audio">Toista kohdekoneen ääni tässä koneessa.</param>
/// <param name="Clipboard">Synkronoi leikepöytä.</param>
/// <param name="Display">Kohdekoneen fyysisen näytön laitenimi (kun Physical = true).</param>
/// <param name="ListOnly">Hae vain kohdekoneen näyttöluettelo; yhteys suljetaan sen jälkeen.</param>
public sealed record ConnectRequest(int Width, int Height, int Hz, int Fps, int Quality, bool Physical = false,
                                    bool Audio = false, bool Clipboard = false, string? Display = null, bool ListOnly = false,
                                    string? User = null);

/// <summary>Avoin etäyhteys palvelimeen.</summary>
public sealed class RemoteSession : IDisposable
{
    public required Socket Socket { get; init; }
    public required SslStream Stream { get; init; }
    public required Sender Sender { get; init; }
    public required int Width { get; set; }
    public required int Height { get; set; }
    public required string Route { get; init; }
    /// <summary>Palvelin lähettää muuttuneita ruutupaloja ja odottaa kuittauksia.</summary>
    public bool Tiles { get; init; }
    /// <summary>Palvelin tukee tiedostonsiirtoa.</summary>
    public bool Files { get; init; }
    /// <summary>Palvelin lähettää kohdekoneen äänen (Proto.Audio).</summary>
    public bool Audio { get; init; }
    /// <summary>Leikepöydän synkronointi on käytössä (Proto.Clip).</summary>
    public bool Clipboard { get; init; }
    /// <summary>Palvelin ymmärtää kuvat leikepöydällä (Proto.Image).</summary>
    public bool ClipImages { get; init; }
    /// <summary>Yhteyden nimi käyttöliittymässä, esim. "Näyttö 2" tai "Virtuaalinäyttö".</summary>
    public string Label { get; set; } = "";
    /// <summary>Vain näyttöluettelon haussa: kohdekoneen fyysiset näytöt.</summary>
    public List<PhysicalDisplay>? Displays { get; init; }

    public void Dispose()
    {
        try { Stream.Dispose(); } catch { /* ohitetaan */ }
        try { Socket.Dispose(); } catch { /* ohitetaan */ }
    }
}

public static class ClientConnection
{
    public const string KnownHostsFile = "known_hosts.json";

    public static IPAddress PickSource(IPAddress dst, int port)
    {
        using var u = new Socket(dst.AddressFamily, SocketType.Dgram, ProtocolType.Udp);
        u.Connect(dst, port);
        return ((IPEndPoint)u.LocalEndPoint!).Address;
    }

    public static IPAddress Resolve(string host)
    {
        if (IPAddress.TryParse(host, out var ip)) return IpRules.Normalize(ip);
        var all = Dns.GetHostAddresses(host);
        var pick = all.OrderBy(a => a.AddressFamily == AddressFamily.InterNetwork ? 0 : 1).FirstOrDefault()
                   ?? throw new ConnectException(Loc.F("Osoitetta {0} ei löytynyt", host));
        return IpRules.Normalize(pick);
    }

    /// <param name="confirmFingerprint">Kysyy käyttäjältä uuden palvelimen hyväksyntää (osoite, sormenjälki).</param>
    public static RemoteSession Connect(ClientSettings cfg, string host, int port, string password, ConnectRequest req,
                                        Func<string, string, bool> confirmFingerprint, bool advertiseFeatures = true)
    {
        var rules = IpRules.Parse(cfg.Rules);
        if (rules.Count == 0) throw new ConnectException(Loc.T("Lähteviä IP-sääntöjä ei ole, joten kaikki yhteydet estetään. Lisää sääntö Säännöt-välilehdellä."));
        IPAddress dst;
        try { dst = Resolve(host); }
        catch (SocketException) { throw new ConnectException(Loc.F("Osoitetta {0} ei löytynyt", host)); }
        var src = !string.IsNullOrWhiteSpace(cfg.SourceIp) ? IPAddress.Parse(cfg.SourceIp) : PickSource(dst, port);
        if (!IpRules.IsAllowed(rules, src, dst))
            throw new ConnectException(Loc.F("Yhteys {0} → {1} ei ole sallittu lähtevillä IP-säännöillä.", src, dst));

        var sock = new Socket(dst.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
        SslStream? ssl = null;
        try
        {
            sock.Bind(new IPEndPoint(src, 0)); // pakotetaan sallittu lähdeosoite
            using (var cts = new CancellationTokenSource(10000))
            {
                try { sock.ConnectAsync(new IPEndPoint(dst, port), cts.Token).AsTask().GetAwaiter().GetResult(); }
                catch (OperationCanceledException) { throw new ConnectException(Loc.F("Palvelin {0}:{1} ei vastaa.", dst, port)); }
                catch (SocketException e) { throw new ConnectException(Loc.F("Yhteys palvelimeen {0}:{1} epäonnistui: {2}", dst, port, e.Message)); }
            }
            var realSrc = ((IPEndPoint)sock.LocalEndPoint!).Address;
            var realDst = ((IPEndPoint)sock.RemoteEndPoint!).Address;
            if (!IpRules.IsAllowed(rules, realSrc, realDst))
                throw new ConnectException(Loc.F("Toteutunut yhteys {0} → {1} ei ole sallittu.", realSrc, realDst));
            sock.NoDelay = true;
            sock.ReceiveBufferSize = 4 << 20;
            sock.ReceiveTimeout = 15000;
            sock.SendTimeout = 15000;

            ssl = new SslStream(new NetworkStream(sock, false), false);
            try
            {
                ssl.AuthenticateAsClient(new SslClientAuthenticationOptions
                {
                    TargetHost = "etayhteys",
                    EnabledSslProtocols = SslProtocols.Tls13,
                    CertificateRevocationCheckMode = X509RevocationMode.NoCheck,
                    RemoteCertificateValidationCallback = (_, _, _, _) => true, // tarkistetaan sormenjäljellä alla
                });
            }
            catch (Exception e) when (e is AuthenticationException or IOException)
            {
                throw new ConnectException(Loc.F("Salattua yhteyttä ei saatu muodostettua: {0}", e.Message));
            }

            var fp = Security.Fingerprint(ssl.RemoteCertificate!.GetRawCertData());
            var hosts = Store.Load<Dictionary<string, string>>(KnownHostsFile);
            var key = $"{IpRules.Normalize(realDst)}:{port}";
            if (hosts.TryGetValue(key, out var known) && known != fp)
                throw new ConnectException(Loc.F("VAROITUS: palvelimen varmenne on muuttunut!\n\nTallennettu: {0}\nNyt: {1}\n\nJos muutos on odotettu, poista palvelin tunnetuista palvelimista Asetukset-välilehdellä.", Security.Pretty(known), Security.Pretty(fp)));
            if (known == null)
            {
                if (!confirmFingerprint(key, Security.Pretty(fp))) throw new ConnectException(Loc.T("Palvelimen varmennetta ei hyväksytty."));
                hosts[key] = fp;
                Store.Save(KnownHostsFile, hosts);
            }

            var sender = new Sender(ssl);
            var hello = new JsonObject { ["type"] = "hello", ["version"] = Proto.Version };
            if (!string.IsNullOrEmpty(req.User)) hello["user"] = req.User;
            if (advertiseFeatures) hello["features"] = Proto.FeatureArray();
            sender.SendJson(hello);
            var ch = Proto.RecvJson(ssl);
            if (ch.Str("type") == "error") throw new ConnectException(ch.Str("message") ?? "Palvelin hylkäsi yhteyden");
            var dk = Security.DeriveKey(password, Convert.FromHexString(ch.Str("salt") ?? ""), ch.Int("iterations", 0));
            var proof = Security.MakeProof(dk, Convert.FromHexString(ch.Str("nonce") ?? ""), fp);
            sender.SendJson(new JsonObject
            {
                ["type"] = "auth", ["proof"] = proof, ["width"] = req.Width, ["height"] = req.Height,
                ["hz"] = req.Hz, ["fps"] = req.Fps, ["quality"] = req.Quality, ["physical"] = req.Physical,
                ["audio"] = req.Audio, ["clipboard"] = req.Clipboard,
                ["display"] = req.Display, ["query"] = req.ListOnly ? "displays" : null,
            });
            sock.ReceiveTimeout = 30000; // virtuaalinäytön luonti voi kestää hetken
            if (req.ListOnly)
            {
                var reply = Proto.RecvJson(ssl);
                if (reply.Str("type") == "error") throw new ConnectException(reply.Str("message") ?? "Palvelin hylkäsi yhteyden");
                var displays = (reply["list"] as JsonArray ?? new JsonArray()).Select(n => (JsonObject)n!).Select(o => new PhysicalDisplay(
                    o.Str("device") ?? "", new ScreenRect(o.Int("x", 0), o.Int("y", 0), o.Int("w", 0), o.Int("h", 0)), o.Bool("primary"))).ToList();
                return new RemoteSession
                {
                    Socket = sock, Stream = ssl, Sender = sender, Width = 0, Height = 0,
                    Route = $"{realSrc} → {realDst}", Displays = displays,
                };
            }
            var ready = Proto.RecvJson(ssl);
            if (ready.Str("type") != "ready") throw new ConnectException(ready.Str("message") ?? "Palvelin hylkäsi yhteyden");
            sock.ReceiveTimeout = 0;
            sock.SendTimeout = 0;
            return new RemoteSession
            {
                Socket = sock, Stream = ssl, Sender = sender,
                Width = ready.Int("width", req.Width), Height = ready.Int("height", req.Height),
                Route = $"{realSrc} → {realDst}",
                Tiles = ready.HasFeature("tiles"),
                Files = ready.HasFeature("files"),
                Audio = ready.Bool("audio"),
                Clipboard = ready.Bool("clipboard"),
                ClipImages = ready.HasFeature("clipimg"),
            };
        }
        catch (IOException e)
        {
            ssl?.Dispose(); sock.Dispose();
            throw new ConnectException(Loc.F("Yhteys katkesi: {0}", e.Message));
        }
        catch
        {
            ssl?.Dispose(); sock.Dispose();
            throw;
        }
    }
}
