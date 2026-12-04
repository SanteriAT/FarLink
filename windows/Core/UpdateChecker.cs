using System.Diagnostics;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;

namespace Etayhteys.Core;

/// <summary>Uusin GitHub-julkaisu, jos se on uudempi kuin käynnissä oleva versio.</summary>
public sealed record UpdateInfo(
    Version Version, string Tag, string Name, string PageUrl, string Notes,
    string? InstallerName, string? InstallerUrl, long InstallerSize, string? ChecksumUrl);

/// <summary>
/// Päivitysten tarkistus GitHubin julkaisuista (SanteriAT/FarLink). Uusin julkaisu luetaan GitHubin
/// rajapinnasta (esijulkaisut ja luonnokset ohitetaan). Asennusohjelma ladataan väliaikaiskansioon ja sen
/// SHA256-tarkistussumma verrataan julkaisun .sha256- tai SHA256SUMS.txt-tiedostoon ennen ajoa.
/// GitHubille lähtee vain tavallinen HTTPS-pyyntö ohjelman nimellä ja versiolla; muita tietoja ei lähetetä.
/// </summary>
public static class UpdateChecker
{
    public const string Repository = "SanteriAT/FarLink";
    public const string ReleasesPage = "https://github.com/" + Repository + "/releases";
    private const string LatestApi = "https://api.github.com/repos/" + Repository + "/releases/latest";

    private static readonly HttpClient http = CreateClient();

    private static HttpClient CreateClient()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        c.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("FarLink", Program.Version));
        return c;
    }

    public static Version Current => Version.TryParse(Program.Version, out var v) ? v : new Version(0, 0, 0);

    /// <summary>Julkaisun tunnisteesta versio: "v2.16.5" → 2.16.5. Null, jos tunniste ei ole versio.</summary>
    public static Version? ParseTag(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag)) return null;
        var t = tag.Trim().TrimStart('v', 'V');
        int dash = t.IndexOfAny(['-', '+', ' ']);
        if (dash > 0) t = t[..dash];
        return Version.TryParse(t, out var v) ? Normalize(v) : null;
    }

    /// <summary>2.16 ja 2.16.0 ovat sama versio.</summary>
    private static Version Normalize(Version v) => new(v.Major, v.Minor, Math.Max(0, v.Build));

    /// <summary>Hakee uusimman julkaisun. Palauttaa null, jos se ei ole uudempi kuin tämä versio.</summary>
    public static async Task<UpdateInfo?> CheckAsync(CancellationToken ct = default)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, LatestApi);
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        using var resp = await http.SendAsync(req, timeout.Token);
        if (resp.StatusCode == System.Net.HttpStatusCode.NotFound) return null; // ei yhtään julkaisua
        if (!resp.IsSuccessStatusCode)
            throw new InvalidOperationException(Loc.F("GitHub vastasi {0} {1}", (int)resp.StatusCode, resp.ReasonPhrase));
        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(timeout.Token));
        var root = doc.RootElement;
        if (Bool(root, "draft") || Bool(root, "prerelease")) return null;
        var tag = Str(root, "tag_name");
        var version = ParseTag(tag);
        if (version == null || version <= Normalize(Current)) return null;

        string? installerName = null, installerUrl = null, checksumUrl = null, sumsUrl = null;
        long installerSize = 0;
        var assets = root.TryGetProperty("assets", out var a) && a.ValueKind == JsonValueKind.Array ? a.EnumerateArray().ToList() : [];
        foreach (var asset in assets)
        {
            var name = Str(asset, "name") ?? "";
            if (name.EndsWith("-asennus.exe", StringComparison.OrdinalIgnoreCase))
            {
                installerName = name;
                installerUrl = Str(asset, "browser_download_url");
                installerSize = asset.TryGetProperty("size", out var s) && s.TryGetInt64(out var n) ? n : 0;
            }
            else if (name.Equals("SHA256SUMS.txt", StringComparison.OrdinalIgnoreCase)) sumsUrl = Str(asset, "browser_download_url");
        }
        if (installerName != null)
            checksumUrl = assets.Where(x => string.Equals(Str(x, "name"), installerName + ".sha256", StringComparison.OrdinalIgnoreCase))
                                .Select(x => Str(x, "browser_download_url")).FirstOrDefault() ?? sumsUrl;
        return new UpdateInfo(version, tag!, Str(root, "name") ?? tag!, Str(root, "html_url") ?? ReleasesPage,
                              Str(root, "body") ?? "", installerName, installerUrl, installerSize, checksumUrl);
    }

    /// <summary>
    /// Lataa asennusohjelman väliaikaiskansioon ja tarkistaa sen koon ja SHA256-tarkistussumman.
    /// Palauttaa tiedoston polun. Heittää poikkeuksen, jos tarkistus ei täsmää.
    /// </summary>
    public static async Task<string> DownloadAsync(UpdateInfo u, IProgress<double>? progress, CancellationToken ct = default)
    {
        if (u.InstallerUrl == null || u.InstallerName == null) throw new InvalidOperationException(Loc.T("Julkaisussa ei ole asennusohjelmaa."));
        if (u.ChecksumUrl == null) throw new InvalidOperationException(Loc.T("Julkaisussa ei ole tarkistussummaa, joten asennusohjelmaa ei ajeta automaattisesti. Lataa se julkaisusivulta."));
        var expected = ExpectedHash(await http.GetStringAsync(u.ChecksumUrl, ct), u.InstallerName)
            ?? throw new InvalidOperationException(Loc.T("Asennusohjelman tarkistussummaa ei löytynyt julkaisusta."));

        var dir = Path.Combine(Path.GetTempPath(), "FarLink-paivitys");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, Path.GetFileName(u.InstallerName));
        using (var resp = await http.GetAsync(u.InstallerUrl, HttpCompletionOption.ResponseHeadersRead, ct))
        {
            resp.EnsureSuccessStatusCode();
            long total = resp.Content.Headers.ContentLength ?? u.InstallerSize;
            await using var src = await resp.Content.ReadAsStreamAsync(ct);
            await using var dst = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
            var buf = new byte[1 << 16];
            long done = 0;
            int n;
            while ((n = await src.ReadAsync(buf, ct)) > 0)
            {
                await dst.WriteAsync(buf.AsMemory(0, n), ct);
                done += n;
                if (total > 0) progress?.Report((double)done / total);
            }
        }
        string actual;
        await using (var fs = File.OpenRead(path)) actual = Convert.ToHexStringLower(await SHA256.HashDataAsync(fs, ct));
        if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
        {
            File.Delete(path);
            throw new InvalidOperationException(Loc.T("Ladatun asennusohjelman tarkistussumma ei täsmää julkaisuun. Tiedosto poistettiin."));
        }
        return path;
    }

    /// <summary>Tarkistussumma tiedostolle: "&lt;hash&gt;  &lt;nimi&gt;" -rivit (sha256sum) tai pelkkä tiivistearvo.</summary>
    internal static string? ExpectedHash(string text, string fileName)
    {
        var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var line in lines)
        {
            var parts = line.Split((char[])[' ', '\t'], 2, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 2 && parts[1].TrimStart('*').Trim().Equals(fileName, StringComparison.OrdinalIgnoreCase) && IsHash(parts[0]))
                return parts[0].ToLowerInvariant();
        }
        return lines.Length == 1 && IsHash(lines[0].Split(' ')[0]) ? lines[0].Split(' ')[0].ToLowerInvariant() : null;
    }

    private static bool IsHash(string s) => s.Length == 64 && s.All(Uri.IsHexDigit);

    /// <summary>Käynnistää asennusohjelman (järjestelmänvalvojan kehote). Heittää Win32Exceptionin, jos kehote perutaan.</summary>
    public static void RunInstaller(string path) =>
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true, Verb = "runas" });

    private static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static bool Bool(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;
}
