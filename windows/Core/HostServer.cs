using System.Diagnostics;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json.Nodes;

namespace Etayhteys.Core;

/// <summary>Palvelin: jakaa tämän koneen virtuaalinäytön sallituille asiakkaille.</summary>
public sealed class HostServer
{
    public event Action<string>? Log;
    public event Action? StateChanged;

    public bool Running { get; private set; }
    public string? SessionInfo { get; private set; }
    public string Fingerprint { get; }
    public string Endpoint { get; private set; } = "";
    /// <summary>Testaukseen: käytä ensisijaista näyttöä virtuaalinäytön sijaan.</summary>
    public bool UseExistingDisplay { get; set; }

    private readonly X509Certificate2 cert;
    private ServerSettings cfg = new();
    private volatile IReadOnlyList<IpRule> rules = [];
    private TcpListener? listener;
    private readonly FailedLogins failed = new();
    private readonly object sessionsLock = new();
    private readonly List<HostSession> sessions = new(); // vain sessionsLock:n alla
    /// <summary>Samanaikaisten istuntojen enimmäismäärä (yksi per jaettu näyttö).</summary>
    public const int MaxSessions = 4;
    /// <summary>Kuvanopeuden yläraja: asiakas voi pyytää enintään tämän (virkistystaajuus rajoittaa käyttöliittymässä).</summary>
    public const int MaxFpsLimit = 240;

    public HostServer()
    {
        cert = Security.EnsureServerCert();
        Fingerprint = Security.Fingerprint(cert.RawData);
    }

    internal void L(string msg) => Log?.Invoke($"{DateTime.Now:HH:mm:ss}  {msg}");

    public void Start(ServerSettings settings)
    {
        if (Running) return;
        if (settings.Password is null) throw new InvalidOperationException(Loc.T("Aseta ensin yhteyssalasana."));
        var r = IpRules.Parse(settings.Rules);
        if (r.Count == 0) throw new InvalidOperationException(Loc.T("Saapuvia IP-sääntöjä ei ole, joten kaikki yhteydet estettäisiin. Lisää sääntö Säännöt-välilehdellä."));
        if (!IPAddress.TryParse(settings.ListenAddress, out var addr)) throw new InvalidOperationException(Loc.F("Virheellinen kuunteluosoite: {0}", settings.ListenAddress));
        cfg = settings;
        rules = r;
        var l = new TcpListener(addr, settings.Port) { ExclusiveAddressUse = true };
        try { l.Start(8); }
        catch (SocketException e) when (e.SocketErrorCode == SocketError.AddressAlreadyInUse)
        {
            throw new InvalidOperationException(Loc.F("Portti {0} on jo käytössä (onko palvelin jo käynnissä?).", settings.Port));
        }
        listener = l;
        Running = true;
        Endpoint = $"{addr}:{settings.Port}";
        new Thread(AcceptLoop) { IsBackground = true, Name = "accept" }.Start();
        L(Loc.F("Palvelin käynnistyi, kuunnellaan {0}", Endpoint));
        foreach (var rule in r) L(Loc.F("Sallittu: {0}", rule));
        StateChanged?.Invoke();
    }

    /// <summary>
    /// Ottaa uudet asetukset käyttöön (palvelutila: ohjelma tallensi asetukset). Käynnissä olevat istunnot
    /// jatkuvat, ellei kuunteluosoite tai portti muutu. Heittää poikkeuksen, jos palvelinta ei voi käyttää.
    /// </summary>
    public void Reconfigure(ServerSettings settings)
    {
        if (!Running) { Start(settings); return; }
        if (settings.ListenAddress != cfg.ListenAddress || settings.Port != cfg.Port || settings.Password is null)
        {
            Stop();
            Start(settings);
            return;
        }
        var r = IpRules.Parse(settings.Rules);
        if (r.Count == 0)
        {
            Stop();
            throw new InvalidOperationException(Loc.T("Saapuvia IP-sääntöjä ei ole, joten kaikki yhteydet estettäisiin. Lisää sääntö Säännöt-välilehdellä."));
        }
        cfg = settings;
        rules = r;
        L(Loc.T("Asetukset päivitetty"));
        foreach (var rule in r) L(Loc.F("Sallittu: {0}", rule));
    }

    public void UpdateRules(IEnumerable<RuleEntry> entries)
    {
        try { rules = IpRules.Parse(entries); L(Loc.T("Saapuvat säännöt päivitetty")); }
        catch (FormatException e) { L(e.Message); }
    }

    public void Stop()
    {
        if (!Running) return;
        Running = false;
        listener?.Stop();
        Disconnect();
        L(Loc.T("Palvelin pysäytetty"));
        StateChanged?.Invoke();
    }

    /// <summary>Katkaisee kaikki käynnissä olevat istunnot.</summary>
    public void Disconnect()
    {
        List<HostSession> all;
        lock (sessionsLock) all = sessions.ToList();
        foreach (var s in all) s.Stop();
    }

    /// <summary>Lähettää tiedoston ensimmäiselle istunnolle, joka tukee tiedostoja. False, jos sellaista ei ole.</summary>
    public bool SendFileToClient(string path)
    {
        lock (sessionsLock) return sessions.FirstOrDefault(s => s.Files.Enabled)?.Files.Send(path) ?? false;
    }

    private void UpdateSessionInfo()
    {
        lock (sessionsLock)
            SessionInfo = sessions.Count == 0 ? null : string.Join("\n", sessions.Select(s => s.Description));
    }

    private void AcceptLoop()
    {
        var l = listener!;
        while (Running)
        {
            TcpClient c;
            try { c = l.AcceptTcpClient(); }
            catch { break; }
            new Thread(() => Handle(c)) { IsBackground = true, Name = "client" }.Start();
        }
    }

    private void Handle(TcpClient client)
    {
        using var c = client;
        var src = IpRules.Normalize(((IPEndPoint)c.Client.RemoteEndPoint!).Address);
        var dst = IpRules.Normalize(((IPEndPoint)c.Client.LocalEndPoint!).Address);
        if (!IpRules.IsAllowed(rules, src, dst))
        {
            L(Loc.F("ESTETTY {0} → {1} (ei vastaavaa IP-sääntöä)", src, dst));
            return;
        }
        if (failed.Locked(src.ToString()))
        {
            L(Loc.F("ESTETTY {0}: liian monta väärää salasanaa", src));
            return;
        }
        c.NoDelay = true;
        c.SendBufferSize = 2 << 20;
        c.ReceiveTimeout = 15000;
        c.SendTimeout = 15000;
        using var ssl = new SslStream(c.GetStream(), false);
        try
        {
            ssl.AuthenticateAsServer(new SslServerAuthenticationOptions
            {
                ServerCertificate = cert,
                EnabledSslProtocols = SslProtocols.Tls13,
                ClientCertificateRequired = false,
                CertificateRevocationCheckMode = X509RevocationMode.NoCheck,
            });
        }
        catch (Exception e)
        {
            L(Loc.F("TLS-kättely epäonnistui ({0}): {1}", src, e.Message));
            return;
        }

        var sender = new Sender(ssl);
        try
        {
            var hello = Proto.RecvJson(ssl);
            if (hello.Str("type") != "hello" || hello.Int("version", 0) != Proto.Version)
            {
                sender.SendJson(Error(Loc.T("Yhteensopimaton asiakasversio")));
                return;
            }
            // käyttäjätunnus: tyhjä = oletussalasana; tuntematon tunnus saa näennäisen suolan, joka on sama joka kerta,
            // joten vastauksista ei voi päätellä, mitkä tunnukset ovat olemassa
            var userName = hello.Str("user")?.Trim() ?? "";
            var entry = userName.Length == 0
                ? null
                : cfg.Users.FirstOrDefault(u => string.Equals(u.Name, userName, StringComparison.OrdinalIgnoreCase));
            var rec = userName.Length == 0 ? cfg.Password : entry?.Password;
            var salt = rec != null
                ? Convert.FromHexString(rec.Salt)
                : HMACSHA256.HashData(Convert.FromHexString(Fingerprint), System.Text.Encoding.UTF8.GetBytes(userName)).AsSpan(0, 16).ToArray();
            var nonce = RandomNumberGenerator.GetBytes(32);
            sender.SendJson(new JsonObject
            {
                ["type"] = "challenge", ["salt"] = Convert.ToHexStringLower(salt), ["iterations"] = rec?.Iterations ?? Security.Pbkdf2Iterations,
                ["nonce"] = Convert.ToHexStringLower(nonce),
            });
            var auth = Proto.RecvJson(ssl);
            bool proofOk = rec != null && auth.Str("type") == "auth" && Security.VerifyProof(Convert.FromHexString(rec.Key), nonce, Fingerprint, auth.Str("proof"));
            if (!proofOk)
            {
                failed.Fail(src.ToString());
                L(Loc.F("Väärä salasana: {0}", src));
                Thread.Sleep(1500);
                sender.SendJson(Error(Loc.T("Tunnistautuminen epäonnistui")));
                return;
            }
            failed.Success(src.ToString());

            if (auth.Str("query") == "displays")
            {
                // näyttöluettelo: asiakas hakee sen ennen yhteyksien avaamista eikä jää istuntoon
                sender.SendJson(new JsonObject
                {
                    ["type"] = "displays",
                    ["list"] = new JsonArray(Displays.Physical().Select(d => (JsonNode?)new JsonObject
                    {
                        ["device"] = d.Device, ["x"] = d.Rect.X, ["y"] = d.Rect.Y, ["w"] = d.Rect.W, ["h"] = d.Rect.H, ["primary"] = d.Primary,
                    }).ToArray()),
                });
                return;
            }

            // käyttäjän oikeudet: oletuskäyttäjällä palvelimen yleisasetukset, nimetyillä omat asetukset
            var rights = userName.Length == 0
                ? (Physical: cfg.AllowPhysicalDisplay, Virtual: true, Audio: cfg.AllowAudioClipboard, Files: true)
                : (Physical: cfg.AllowPhysicalDisplay && entry!.AllowPhysical, Virtual: entry.AllowVirtual, Audio: cfg.AllowAudioClipboard && entry.AllowAudio, Files: entry.AllowFiles);

            bool physical = auth.Bool("physical");
            int w = auth.Int("width", 0), h = auth.Int("height", 0), hz = auth.Int("hz", 60);
            if (!physical && !rights.Virtual)
            {
                sender.SendJson(Error(Loc.T("Käyttäjällä ei ole oikeutta virtuaalinäyttöön.")));
                return;
            }
            string? device = auth.Str("display");
            ScreenRect? physRect = null;
            if (physical)
            {
                if (!rights.Physical)
                {
                    sender.SendJson(Error(Loc.T("Käyttäjällä ei ole oikeutta jakaa kohdekoneen näyttöä. Kysy ylläpitäjältä tai valitse virtuaalinäyttö.")));
                    return;
                }
                var all = Displays.Physical();
                var found = all.Cast<PhysicalDisplay?>()
                    .FirstOrDefault(d => device == null ? d!.Value.Primary : d!.Value.Device == device);
                if (found == null && all.Count == 1)
                {
                    // Windows voi vaihtaa näyttöjen laitenimiä: ainoa näyttö on yksiselitteinen
                    L(Loc.F("Näyttöä {0} ei löytynyt; jaetaan ainoa näyttö {1}", device, all[0].Device));
                    found = all[0];
                }
                if (found is not { } fd)
                {
                    sender.SendJson(Error(Loc.T("Kohdekoneen näyttöä ei löydy. Päivitä näyttöluettelo ja yritä uudelleen.")));
                    return;
                }
                physRect = fd.Rect;
                device = fd.Device;
            }
            else if (w < 320 || h < 240 || w > cfg.MaxWidth || h > cfg.MaxHeight || hz is < 1 or > 500)
            {
                sender.SendJson(Error(Loc.F("Resoluutio {0}×{1} @ {2} Hz ei ole sallittu", w, h, hz)));
                return;
            }
            string key = physical ? device! : "virtual";
            string who = userName.Length == 0 ? Loc.T("oletus") : userName;
            string description = physical ? $"{src} ({who}) – {device}" : $"{src} ({who}) – virtuaalinäyttö {w}×{h} @ {hz} Hz";
            var fps = Math.Clamp(auth.Int("fps", 30), 1, MaxFpsLimit);
            var quality = Math.Clamp(auth.Int("quality", 70), 10, 100);
            bool tiles = hello.HasFeature("tiles") && hello.HasFeature("ack");
            bool files = hello.HasFeature("files") && rights.Files;
            HostSession session;
            lock (sessionsLock)
            {
                if (sessions.Count >= MaxSessions)
                {
                    sender.SendJson(Error(Loc.F("Kohteessa on jo enimmäismäärä istuntoja ({0}).", MaxSessions)));
                    return;
                }
                if (sessions.Any(x => x.Key == key))
                {
                    sender.SendJson(Error(physical ? Loc.T("Tämä näyttö on jo jaettu toisessa yhteydessä.") : Loc.T("Virtuaalinäyttö on jo käytössä toisessa yhteydessä.")));
                    return;
                }
                // ääni ja leikepöytä vain yhdelle istunnolle, muuten ne kuuluisivat kahteen kertaan
                bool audio = auth.Bool("audio") && rights.Audio && hello.HasFeature("audio") && !sessions.Any(x => x.HasAudio);
                bool clip = auth.Bool("clipboard") && rights.Audio && hello.HasFeature("clipboard") && !sessions.Any(x => x.HasClip);
                session = new HostSession(this, ssl, sender, w, h, hz, fps, quality, cfg, tiles, physical, files, audio, clip, key, description, physRect, hello.HasFeature("clipimg"));
                sessions.Add(session);
            }
            try
            {
                L(Loc.F("Istunto alkaa: {0}", description));
                c.ReceiveTimeout = 0;
                c.SendTimeout = 20000;
                if (!tiles) L(Loc.T("Asiakas ei tue ruutupaloja: käytetään yhteensopivaa kuvavirtaa"));
                UpdateSessionInfo();
                StateChanged?.Invoke();
                session.Run();
            }
            catch (Exception e)
            {
                L(Loc.F("Istunnon virhe: {0}", e.Message));
                try { sender.SendJson(Error(e.Message)); } catch { /* yhteys jo poikki */ }
            }
            finally
            {
                lock (sessionsLock) sessions.Remove(session);
                UpdateSessionInfo();
                L(Loc.F("Istunto päättyi: {0}", src));
                StateChanged?.Invoke();
            }
        }
        catch (Exception e) when (e is IOException or ProtocolException or ObjectDisposedException or FormatException or System.Text.Json.JsonException)
        {
            L(Loc.F("Yhteys {0} katkesi: {1}", src, e.Message));
        }
    }

    internal static JsonObject Error(string msg) => new() { ["type"] = "error", ["message"] = msg };

    private sealed class FailedLogins
    {
        private readonly Dictionary<string, (int N, DateTime T)> data = new();
        private const int Limit = 5;
        private static readonly TimeSpan LockTime = TimeSpan.FromMinutes(2);

        public bool Locked(string ip)
        {
            lock (data) return data.TryGetValue(ip, out var v) && v.N >= Limit && DateTime.UtcNow - v.T < LockTime;
        }

        public void Fail(string ip)
        {
            lock (data)
            {
                var v = data.GetValueOrDefault(ip);
                if (DateTime.UtcNow - v.T > LockTime) v.N = 0;
                data[ip] = (v.N + 1, DateTime.UtcNow);
            }
        }

        public void Success(string ip) { lock (data) data.Remove(ip); }
    }
}

/// <summary>Yksi istunto: virtuaalinäyttö, kuvavirta ja syötteet.</summary>
internal sealed class HostSession(HostServer server, SslStream ssl, Sender sender, int width, int height, int hz,
                                  int fps, int quality, ServerSettings cfg, bool tiles, bool physical, bool files,
                                  bool audio, bool clip, string key, string description, ScreenRect? physRect, bool clipImg)
{
    /// <summary>Tiedostonsiirto tähän istuntoon (vastaanotto ja lähetys asiakkaalle).</summary>
    internal FileTransfers Files { get; } = new(sender, files, server.L);
    /// <summary>Jaettu näyttö: fyysisen näytön laitenimi tai "virtual".</summary>
    internal string Key { get; } = key;
    internal string Description { get; } = description;
    internal bool HasAudio => audio;
    internal bool HasClip => clip;
    private volatile bool stop;
    private VirtualDisplay? display;
    private ScreenRect rect;
    private readonly object rectLock = new();
    private volatile int fps = fps, quality = quality;
    private TileStreamer? streamer;

    private ScreenRect Rect { get { lock (rectLock) return rect; } set { lock (rectLock) rect = value; } }

    /// <summary>Päivittää näytön alueen; palauttaa uuden alueen vain, jos se muuttui.</summary>
    private ScreenRect? RefreshRect()
    {
        if (display?.CurrentRect() is not { } r || r == Rect) return null;
        Rect = r;
        return r;
    }

    public void Run()
    {
        InputDesktop.Sync(); // palvelutila: näyttötilan muutokset ja syöte näkyvälle työpöydälle
        if (physical)
        {
            Rect = physRect ?? Displays.Primary();
            server.L(Loc.F("Jaetaan kohdekoneen näyttö {0} ({1}×{2}); virtuaalinäyttöä ei luoda", Key, Rect.W, Rect.H));
        }
        else if (server.UseExistingDisplay)
        {
            Rect = Displays.Primary();
            server.L(Loc.T("TESTITILA: käytetään ensisijaista näyttöä"));
        }
        else
        {
            display = new VirtualDisplay(width, height, hz, cfg.CustomResolutionSlot, server.L);
            Rect = display.Start();
        }
        var injector = new InputInjector(() => Rect, server.L);
        Thread? capture = null;
        AudioCapture? audioCap = null;
        ClipboardSync? clipSync = null;
        try
        {
            var r = Rect;
            // "text": palvelin hyväksyy kirjoitetun tekstin (Unicode), esim. Androidin näppäimistöltä
            var ready = new JsonObject { ["type"] = "ready", ["width"] = r.W, ["height"] = r.H, ["text"] = true };
            if (tiles)
            {
                ready["features"] = Proto.FeatureArray();
                streamer = new TileStreamer(server, sender, () => Rect, RefreshRect, () => fps, () => quality, () => stop);
            }
            if (audio) ready["audio"] = true;
            if (clip) ready["clipboard"] = true;
            sender.SendJson(ready);
            if (audio)
            {
                try { audioCap = new AudioCapture(sender, server.L); audioCap.Start(); }
                catch (Exception e) { server.L(Loc.F("Äänen välitys ei onnistu: {0}", e.Message)); audioCap?.Dispose(); audioCap = null; }
            }
            if (clip) clipSync = new ClipboardSync((t, b) => sender.Send(t, b), clipImg, Files.Enabled ? SendClipFiles : null);
            Files.Received += p => clipSync?.FileReceived(p);
            capture = new Thread(tiles ? StreamLoop : CaptureLoop) { IsBackground = true, Name = "capture", Priority = ThreadPriority.AboveNormal };
            capture.Start();
            while (!stop)
            {
                var (type, data) = Proto.Recv(ssl);
                if (Files.Handle(type, data)) continue;
                if (type is Proto.Clip or Proto.Image) { clipSync?.Apply(type, data); continue; }
                if (type != Proto.Json) throw new ProtocolException(Loc.T("Odotettiin JSON-viestiä"));
                var ev = Proto.ParseJson(data);
                switch (ev.Str("type"))
                {
                    case "settings":
                        fps = Math.Clamp(ev.Int("fps", fps), 1, HostServer.MaxFpsLimit);
                        quality = Math.Clamp(ev.Int("quality", quality), 10, 100);
                        break;
                    case "bye":
                        stop = true;
                        break;
                    case "ack":
                        streamer?.OnAck(ev);
                        break;
                    case "clip_files":
                        clipSync?.ExpectFiles(ev.Int("count", 0));
                        break;
                    case "move" or "button" or "wheel" or "key" or "text":
                        injector.Handle(ev);
                        break;
                }
            }
        }
        catch (Exception e) when (e is IOException or ProtocolException or ObjectDisposedException or System.Text.Json.JsonException)
        {
            if (!stop) server.L(Loc.F("Yhteys katkesi: {0}", e.Message));
        }
        finally
        {
            stop = true;
            injector.ReleaseAll();
            capture?.Join(2000);
            Files.Close();
            audioCap?.Dispose();
            clipSync?.Dispose();
            display?.Stop();
        }
    }

    public void Stop()
    {
        stop = true;
        try { ssl.Close(); } catch { /* ohitetaan */ }
    }

    /// <summary>Lähettää leikepöydän tiedostot asiakkaalle: ensin kertoo määrän, sitten tiedostot.</summary>
    private void SendClipFiles(string[] paths)
    {
        var ok = paths.Where(p => new FileInfo(p).Length <= FileTransfers.MaxFileSize).ToArray();
        if (ok.Length == 0) return;
        sender.SendJson(new JsonObject { ["type"] = "clip_files", ["count"] = ok.Length });
        foreach (var p in ok) Files.Send(p);
    }

    private void StreamLoop()
    {
        try { streamer!.Run(); }
        catch (Exception e) { if (!stop) server.L(Loc.F("Kuvavirta päättyi: {0}", e.Message)); }
        finally { Stop(); }
    }

    /// <summary>Yhteensopiva kuvavirta (Python-asiakas): koko kuva JPEG-muodossa aina, kun se muuttuu.</summary>
    private void CaptureLoop()
    {
        ScreenCapture? cap = null;
        try
        {
            InputDesktop.Sync();
            cap = new ScreenCapture();
            byte[] prev = [];
            var sw = Stopwatch.StartNew();
            double lastSent = -10, lastRectCheck = 0;
            while (!stop)
            {
                double t0 = sw.Elapsed.TotalSeconds;
                if (InputDesktop.SyncThrottled())
                {
                    cap.Dispose(); // näyttölaite kuuluu edelliselle työpöydälle
                    cap = new ScreenCapture();
                }
                if (display != null && t0 - lastRectCheck > 2)
                {
                    lastRectCheck = t0;
                    if (display.CurrentRect() is { } nr && nr != Rect)
                    {
                        Rect = nr;
                        sender.SendJson(new JsonObject { ["type"] = "resize", ["width"] = nr.W, ["height"] = nr.H });
                    }
                }
                var pixels = cap.Grab(Rect);
                bool changed = !pixels.SequenceEqual(prev);
                if (changed || t0 - lastSent > 1.0)
                {
                    if (changed)
                    {
                        if (prev.Length != pixels.Length) prev = new byte[pixels.Length];
                        pixels.CopyTo(prev);
                    }
                    // pakkaus säikeistössä: tähän säikeeseen ei saa syntyä WPF-ikkunaa (työpöydän vaihto)
                    var c = cap;
                    sender.Send(Proto.Frame, OffThread.Run(() => c.EncodeJpeg(quality)));
                    lastSent = t0;
                }
                double delay = 1.0 / fps - (sw.Elapsed.TotalSeconds - t0);
                if (delay > 0) Thread.Sleep(TimeSpan.FromSeconds(delay));
            }
        }
        catch (Exception e)
        {
            if (!stop) server.L(Loc.F("Kaappaus päättyi: {0}", e.Message));
        }
        finally
        {
            cap?.Dispose();
            Stop();
        }
    }
}
