using System.Text.Encodings.Web;
using System.Text.Json;

namespace Etayhteys.Core;

/// <summary>Asetustiedostot kansiossa %APPDATA%\FarLink (sama JSON-muoto kuin Python-versiossa).</summary>
public static class Store
{
    public static readonly string DataDir = Environment.GetEnvironmentVariable("ETAYHTEYS_DATA") is { Length: > 0 } d
        ? d
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FarLink");

    private static readonly JsonSerializerOptions Opt = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static T Load<T>(string name) where T : new()
    {
        var p = Path.Combine(DataDir, name);
        if (!File.Exists(p)) return new T();
        try { return JsonSerializer.Deserialize<T>(File.ReadAllText(p), Opt) ?? new T(); }
        catch { return new T(); }
    }

    public static void Save<T>(string name, T value)
    {
        Directory.CreateDirectory(DataDir);
        var p = Path.Combine(DataDir, name);
        File.WriteAllText(p + ".tmp", JsonSerializer.Serialize(value, Opt));
        File.Move(p + ".tmp", p, true);
    }
}

public sealed class RuleEntry
{
    public string From { get; set; } = "";
    public string To { get; set; } = "";
}

/// <summary>Palvelimen käyttäjä: tunnus ja sen salasanan tiiviste (ei selväkielistä salasanaa).</summary>
public sealed class UserEntry
{
    public string Name { get; set; } = "";
    public PasswordRecord Password { get; set; } = new();
    /// <summary>Oikeudet: kohdekoneen oma näyttö, virtuaalinäyttö, ääni ja leikepöytä sekä tiedostot.</summary>
    public bool AllowPhysical { get; set; } = true;
    public bool AllowVirtual { get; set; } = true;
    public bool AllowAudio { get; set; } = true;
    public bool AllowFiles { get; set; } = true;
}

public sealed class PasswordRecord
{
    public string Salt { get; set; } = "";
    public int Iterations { get; set; }
    public string Key { get; set; } = "";
}

public sealed class ServerSettings
{
    public const string File = "server_config.json";
    public string ListenAddress { get; set; } = "0.0.0.0";
    public int Port { get; set; } = 47900;
    public List<RuleEntry> Rules { get; set; } = new();
    /// <summary>Oletussalasana: käytetään, kun asiakas ei anna käyttäjätunnusta.</summary>
    public PasswordRecord? Password { get; set; }
    /// <summary>Lisäkäyttäjät, joilla on oma tunnus ja salasana.</summary>
    public List<UserEntry> Users { get; set; } = new();
    public int MaxWidth { get; set; } = 7680;
    public int MaxHeight { get; set; } = 4320;
    public int MaxFps { get; set; } = 60;
    public int CustomResolutionSlot { get; set; } = 4;
    /// <summary>Sallii asiakkaan jakaa tämän koneen oman näytön virtuaalinäytön sijaan.</summary>
    public bool AllowPhysicalDisplay { get; set; } = true;
    /// <summary>Sallii äänen kuuntelun ja leikepöydän synkronoinnin asiakkaalle.</summary>
    public bool AllowAudioClipboard { get; set; } = true;
    public bool AutoStart { get; set; }
    public void Save() => Store.Save(File, this);
    public static ServerSettings Load() => Store.Load<ServerSettings>(File);
}

public sealed class LastConnection
{
    public string Host { get; set; } = "";
    public int Port { get; set; } = 47900;
    public int Width { get; set; } = 1920;
    public int Height { get; set; } = 1080;
    public int Hz { get; set; } = 60;
    public int Fps { get; set; } = 60;
    public int Quality { get; set; } = 70;
    /// <summary>Avaa virtuaalinäyttö (Parsec VDD) yhteytenä.</summary>
    public bool Virtual { get; set; } = true;
    /// <summary>Kohdekoneen fyysisten näyttöjen laitenimet (esim. \\.\DISPLAY2), joiden jaetaan omiin ikkunoihinsa.</summary>
    public List<string> Displays { get; set; } = new();
    /// <summary>
    /// Valittujen näyttöjen sijainti, koko, ensisijaisuus ja järjestys laitenimen mukaan. Windows voi vaihtaa
    /// laitenimiä (esim. uudelleenkäynnistyksessä), joten näyttö tunnistetaan näiden avulla uudelleen.
    /// </summary>
    public Dictionary<string, DisplayHint> DisplayHints { get; set; } = new();
    /// <summary>Käyttäjätunnus palvelimella (tyhjä = oletussalasana).</summary>
    public string User { get; set; } = "";
    /// <summary>Kuuntele kohdekoneen ääni tässä koneessa.</summary>
    public bool Audio { get; set; } = true;
    /// <summary>Synkronoi leikepöytä kohdekoneen kanssa.</summary>
    public bool Clipboard { get; set; } = true;
}

/// <summary>Kohdekoneen näytön tunnistetiedot laitenimen vaihtumisen varalle.</summary>
public sealed class DisplayHint
{
    public int X { get; set; }
    public int Y { get; set; }
    public int W { get; set; }
    public int H { get; set; }
    public bool Primary { get; set; }
    /// <summary>Järjestys vasemmalta oikealle (0 = vasemmanpuoleisin).</summary>
    public int Index { get; set; } = -1;
}

/// <summary>Nimetty yhteysasetus, esim. "Toimisto".</summary>
public sealed class ConnectionProfile
{
    public string Name { get; set; } = "";
    public LastConnection Settings { get; set; } = new();
}

public sealed class ClientSettings
{
    public const string File = "client_config.json";
    public List<RuleEntry> Rules { get; set; } = new();
    public string? SourceIp { get; set; }
    public LastConnection Last { get; set; } = new();
    /// <summary>Kohdekoneen MAC-osoite (Wake-on-LAN) kohdekoneen osoitteen mukaan, esim. "192.168.1.10" → "AA:BB:…".</summary>
    public Dictionary<string, string> WakeMacs { get; set; } = new();
    /// <summary>Tallennetut yhteysasetukset. Salasanaa ei tallenneta.</summary>
    public List<ConnectionProfile> Profiles { get; set; } = new();
    public void Save() => Store.Save(File, this);
    public static ClientSettings Load() => Store.Load<ClientSettings>(File);
}

/// <summary>Ikkunan paikka fyysisinä pikseleinä (tarkistetaan näyttöjä vasten ennen käyttöä).</summary>
public sealed class WindowPlacement
{
    public int Left { get; set; }
    public int Top { get; set; }
    public int Right { get; set; }
    public int Bottom { get; set; }
    public bool Maximized { get; set; }
}

/// <summary>Etäikkunan yhteyspalkin paikka (oma tiedosto, ettei pääikkunan asetusten tallennus korvaa sitä).</summary>
public sealed class ViewerSettings
{
    public const string File = "viewer.json";
    /// <summary>Kahvan vaakasijainti ikkunan leveydestä (0 = vasen reuna, 1 = oikea reuna).</summary>
    public double BarX { get; set; } = 0.5;
    /// <summary>Kahva ikkunan alareunassa (muuten yläreunassa).</summary>
    public bool BarBottom { get; set; }
    /// <summary>Kahva piilossa: palkki avautuu, kun hiiri pysähtyy ikkunan yläreunan keskelle.</summary>
    public bool HideHandle { get; set; }
    public void Save() => Store.Save(File, this);
    public static ViewerSettings Load() => Store.Load<ViewerSettings>(File);
}

public sealed class UiSettings
{
    public const string File = "ui.json";
    public string Theme { get; set; } = "aurora";
    public WindowPlacement? Window { get; set; }
    /// <summary>Rasti pienentää ilmoitusalueelle (oletus) – muuten ohjelma sulkeutuu.</summary>
    public bool CloseToTray { get; set; } = true;
    public bool TrayHintShown { get; set; }
    /// <summary>Käyttöliittymän kieli (fi, en, sv, de, fr, it, es). Tyhjä = käyttöjärjestelmän kieli.</summary>
    public string? Language { get; set; }
    /// <summary>Tarkistetaanko GitHubista kerran päivässä, onko uudempi versio julkaistu.</summary>
    public bool CheckUpdates { get; set; } = true;
    public DateTime? LastUpdateCheck { get; set; }
    /// <summary>Versio, josta käyttäjä ei halua muistutusta (esim. "2.16.6").</summary>
    public string? SkippedVersion { get; set; }
    public void Save() => Store.Save(File, this);
    public static UiSettings Load() => Store.Load<UiSettings>(File);
}
