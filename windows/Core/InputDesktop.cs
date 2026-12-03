using System.Runtime.InteropServices;

namespace Etayhteys.Core;

/// <summary>
/// Seuraa Windowsin syötetyöpöytää (Default ↔ Winlogon). Kun FarLink-palvelu ajaa palvelinta SYSTEM-tilissä
/// käyttäjän istunnossa, kirjautumisruutu, lukitusnäyttö ja UAC-kehote näkyvät omalla turvallisella
/// työpöydällään (Winlogon). Kaappaus- ja syötesäikeet siirretään sille työpöydälle, joka kulloinkin
/// vastaanottaa syötteen, jolloin etäkäyttäjä näkee ja voi käyttää myös näitä näkymiä (kuten Parsecissa).
/// Tavallisessa käyttäjätilassa Winlogon-työpöytää ei voi avata, joten seuranta on pois päältä.
/// </summary>
public static class InputDesktop
{
    /// <summary>Päällä vain palvelun käynnistämässä palvelinprosessissa (SYSTEM).</summary>
    public static bool Follow { get; set; }

    [ThreadStatic] private static IntPtr opened;   // tämän säikeen itse avaama työpöytä (suljetaan vaihdettaessa)
    [ThreadStatic] private static long lastCheck;
    [ThreadStatic] private static int switchError;

    /// <summary>Viimeisimmän epäonnistuneen työpöydän vaihdon Windows-virhe tällä säikeellä (0 = onnistui).</summary>
    public static int SwitchError => switchError;

    /// <summary>
    /// Siirtää kutsuvan säikeen nykyiselle syötetyöpöydälle. Palauttaa true, jos työpöytä vaihtui
    /// (kaappaus pitää silloin luoda uudelleen). Säikeellä ei saa olla omia ikkunoita tai koukkuja.
    /// </summary>
    public static bool Sync()
    {
        if (!Follow) return false;
        lastCheck = Environment.TickCount64;
        var input = OpenInputDesktop(0, false, MaximumAllowed);
        if (input == IntPtr.Zero) return false;
        var current = GetThreadDesktop(GetCurrentThreadId());
        if (current != IntPtr.Zero && string.Equals(Name(input), Name(current), StringComparison.OrdinalIgnoreCase))
        {
            CloseDesktop(input);
            switchError = 0;
            return false;
        }
        if (!SetThreadDesktop(input))
        {
            // tyypillisesti ERROR_BUSY (170): säikeellä on ikkuna tai koukku nykyisellä työpöydällä
            switchError = Marshal.GetLastWin32Error();
            CloseDesktop(input);
            return false;
        }
        switchError = 0;
        if (opened != IntPtr.Zero) CloseDesktop(opened);
        opened = input;
        return true;
    }

    /// <summary>Kuten <see cref="Sync"/>, mutta tarkistaa enintään kerran intervalMs-välein.</summary>
    public static bool SyncThrottled(int intervalMs = 250)
    {
        if (!Follow || Environment.TickCount64 - lastCheck < intervalMs) return false;
        return Sync();
    }

    /// <summary>Syötetyöpöydän nimi (esim. "Default" tai "Winlogon"), tai null, jos sitä ei voi lukea.</summary>
    public static string? CurrentInputName()
    {
        var input = OpenInputDesktop(0, false, MaximumAllowed);
        if (input == IntPtr.Zero) return null;
        try { return Name(input); }
        finally { CloseDesktop(input); }
    }

    private static string? Name(IntPtr desktop)
    {
        var buf = new char[256];
        return GetUserObjectInformationW(desktop, 2 /* UOI_NAME */, buf, buf.Length * 2, out int needed)
            ? new string(buf, 0, Math.Max(0, needed / 2 - 1))
            : null;
    }

    /// <summary>
    /// Lähettää Ctrl+Alt+Del-yhdistelmän (Secure Attention Sequence). Toimii vain SYSTEM-tilissä,
    /// kun ryhmäkäytäntö SoftwareSASGeneration sallii sen palveluille (palvelun asennus asettaa sen).
    /// </summary>
    public static bool SendSecureAttention()
    {
        try { SendSAS(false); return true; }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) { return false; }
    }

    private const uint MaximumAllowed = 0x02000000;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr OpenInputDesktop(uint flags, bool inherit, uint access);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr GetThreadDesktop(uint threadId);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetThreadDesktop(IntPtr desktop);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool CloseDesktop(IntPtr desktop);
    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool GetUserObjectInformationW(IntPtr obj, int index, [Out] char[] info, int length, out int needed);
    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();
    [DllImport("sas.dll")]
    private static extern void SendSAS(bool asUser);
}
