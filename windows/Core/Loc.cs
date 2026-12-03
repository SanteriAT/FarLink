namespace Etayhteys.Core;

/// <summary>
/// Kielet koko ohjelmalle (käyttöliittymä ja Core-viestit). Avaimena on suomenkielinen teksti, joten puuttuva
/// käännös näyttää suomen. Muotoilu: Loc.F("Yhdistetään {0}", host). Käännökset ovat LocTable*.cs-tiedostoissa.
/// </summary>
public static partial class Loc
{
    public static readonly string[] Languages = ["fi", "en", "sv", "de", "fr", "it", "es"];

    /// <summary>Kielen nimi kielen omalla kielellä (valitsimeen).</summary>
    public static readonly string[] Names = ["Suomi", "English", "Svenska", "Deutsch", "Français", "Italiano", "Español"];

    public static string Lang { get; set; } = "fi";

    /// <summary>Käyttöjärjestelmän kieli, jos se on tuettu; muuten englanti.</summary>
    public static string Default()
    {
        var two = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        return Array.IndexOf(Languages, two) >= 0 ? two : "en";
    }

    public static bool IsSupported(string? code) => code != null && Array.IndexOf(Languages, code) >= 0;

    /// <summary>Muotoiltu teksti: suomenkielinen muotoilumalli ({0}, {1}…) käännetään ja täytetään.</summary>
    public static string F(string fi, params object?[] args) => string.Format(T(fi), args);

    public static string T(string fi)
    {
        if (Lang == "fi") return fi;
        if (!table.TryGetValue(fi, out var row) && !table2.TryGetValue(fi, out row)) return fi;
        int i = Array.IndexOf(Languages, Lang);
        return i > 0 && i < row.Length && !string.IsNullOrEmpty(row[i]) ? row[i] : fi;
    }
}
