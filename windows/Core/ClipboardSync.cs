using System.Collections.Specialized;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Etayhteys.Core;

/// <summary>
/// Leikepöydän kaksisuuntainen synkronointi: teksti (Proto.Clip), kuvat PNG-muodossa (Proto.Image) ja tiedostot.
/// Tiedostot lähetetään tiedostonsiirrolla ja vastaanottopuolella asetetaan leikepöydälle vastaanotetut tiedostot.
/// Kuvat ja tiedostot lähetetään vain, jos toinen puoli tukee niitä. Muutokset tunnistetaan Windowsin
/// leikepöydän sekvenssinumerolla. Toiselta puolelta saatu sisältö asetetaan leikepöydälle, eikä sitä lähetetä takaisin.
/// </summary>
public sealed class ClipboardSync
{
    public const int MaxBytes = 8 * 1024 * 1024;
    private readonly Action<byte, byte[]> send;
    private readonly bool images;
    private readonly Action<string[]>? sendFiles;
    private readonly Dispatcher ui;
    private DispatcherTimer? timer;
    private string? last;        // vain UI-säikeen käyttämä: viimeisin teksti
    private string? lastImage;   // vain UI-säikeen käyttämä: viimeisimmän kuvan tiivistearvo
    private uint lastSeq;        // vain UI-säikeen käyttämä: viimeksi käsitelty leikepöydän sekvenssinumero
    private bool disposed;       // vain UI-säikeen käyttämä
    private int expectedFiles;                             // vain UI-säikeen käyttämä
    private readonly List<string> receivedFiles = new();   // vain UI-säikeen käyttämä

    /// <param name="send">Lähettää viestin (tyyppi, data). Kutsutaan taustasäikeestä.</param>
    /// <param name="images">Lähetetäänkö kuvia (vain jos vastapuoli tukee niitä).</param>
    /// <param name="sendFiles">Lähettää leikepöydän tiedostot vastapuolelle. Null = tiedostoja ei lähetetä.</param>
    public ClipboardSync(Action<byte, byte[]> send, bool images, Action<string[]>? sendFiles = null)
    {
        this.send = send;
        this.images = images;
        this.sendFiles = sendFiles;
        ui = Application.Current.Dispatcher;
        // alkutila: olemassa oleva leikepöydän sisältö ei lähde toiselle puolelle
        ui.Invoke(() =>
        {
            lastSeq = GetClipboardSequenceNumber();
            last = ReadText() ?? "";
            timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(400) };
            timer.Tick += (_, _) => Poll();
            timer.Start();
        });
    }

    private void Poll()
    {
        if (disposed) return;
        uint seq = GetClipboardSequenceNumber();
        if (seq == lastSeq) return;
        if (ReadText() is not { } text) return; // leikepöytä lukittu: yritetään seuraavalla kerralla
        lastSeq = seq;
        if (text.Length > 0)
        {
            if (text == last) return;
            last = text;
            var bytes = Encoding.UTF8.GetBytes(text);
            if (bytes.Length <= MaxBytes) Send(Proto.Clip, bytes);
            return;
        }
        if (sendFiles != null && SendFilesIfAny()) return;
        if (images) SendImageIfAny();
    }

    /// <summary>Tiedostot leikepöydällä: lähetetään vain olemassa olevat tiedostot (kansioita ei lähetetä).</summary>
    private bool SendFilesIfAny()
    {
        try
        {
            if (!Clipboard.ContainsFileDropList()) return false;
            var paths = Clipboard.GetFileDropList().Cast<string>().Where(File.Exists).ToArray();
            if (paths.Length == 0) return false;
            var send = sendFiles!;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try { send(paths); }
                catch { /* yhteys on jo poikki */ }
            });
            return true;
        }
        catch (ExternalException) { return false; }
    }

    private void SendImageIfAny()
    {
        try
        {
            if (!Clipboard.ContainsImage() || Clipboard.GetImage() is not { } src) return;
            byte[] png;
            using (var ms = new MemoryStream())
            {
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(src));
                enc.Save(ms);
                png = ms.ToArray();
            }
            if (png.Length > MaxBytes) return;
            var hash = Convert.ToHexString(SHA256.HashData(png));
            if (hash == lastImage) return;
            lastImage = hash;
            Send(Proto.Image, png);
        }
        catch (ExternalException) { /* leikepöytä varattu */ }
    }

    private void Send(byte type, byte[] data) =>
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try { send(type, data); }
            catch { /* yhteys on jo poikki */ }
        });

    /// <summary>Vastapuoli kertoo, montako tiedostoa on tulossa leikepöydän kautta. Kutsutaan mistä tahansa säikeestä.</summary>
    public void ExpectFiles(int count) => ui.BeginInvoke(() =>
    {
        if (disposed) return;
        expectedFiles = Math.Clamp(count, 0, 1000);
        receivedFiles.Clear();
    });

    /// <summary>Yksi tiedosto on vastaanotettu. Kun kaikki odotetut ovat tulleet, ne asetetaan leikepöydälle.</summary>
    public void FileReceived(string path) => ui.BeginInvoke(() =>
    {
        if (disposed || expectedFiles <= 0) return;
        receivedFiles.Add(path);
        if (receivedFiles.Count < expectedFiles) return;
        var list = new StringCollection();
        list.AddRange(receivedFiles.ToArray());
        expectedFiles = 0;
        receivedFiles.Clear();
        try
        {
            Clipboard.SetFileDropList(list);
            lastSeq = GetClipboardSequenceNumber(); // oma muutos: ei lähetetä takaisin
        }
        catch (ExternalException) { /* leikepöytä varattu */ }
    });

    /// <summary>Asettaa toiselta puolelta saadun sisällön leikepöydälle. Kutsutaan mistä tahansa säikeestä.</summary>
    public void Apply(byte type, byte[] data)
    {
        if (data.Length > MaxBytes) return;
        if (type == Proto.Image)
        {
            ui.BeginInvoke(() =>
            {
                if (disposed) return;
                try
                {
                    var bi = new BitmapImage();
                    using (var ms = new MemoryStream(data))
                    {
                        bi.BeginInit();
                        bi.CacheOption = BitmapCacheOption.OnLoad;
                        bi.StreamSource = ms;
                        bi.EndInit();
                    }
                    bi.Freeze();
                    Clipboard.SetImage(bi);
                    lastSeq = GetClipboardSequenceNumber(); // oma muutos: ei lähetetä takaisin
                    lastImage = Convert.ToHexString(SHA256.HashData(data));
                }
                catch (Exception) { /* virheellinen kuva tai leikepöytä varattu */ }
            });
            return;
        }
        var text = Encoding.UTF8.GetString(data);
        ui.BeginInvoke(() =>
        {
            if (disposed) return;
            last = text;
            try
            {
                Clipboard.SetText(text);
                lastSeq = GetClipboardSequenceNumber();
            }
            catch (ExternalException) { /* leikepöytä on varattu toisen sovelluksen käytössä */ }
        });
    }

    public void Dispose()
    {
        try { ui.BeginInvoke(() => { disposed = true; timer?.Stop(); }); }
        catch (InvalidOperationException) { /* sovellus sulkeutuu */ }
    }

    private static string? ReadText()
    {
        try { return Clipboard.ContainsText() ? Clipboard.GetText() : ""; }
        catch (ExternalException) { return null; }
    }

    [DllImport("user32.dll")]
    private static extern uint GetClipboardSequenceNumber();
}
