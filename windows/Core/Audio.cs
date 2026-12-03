using System.Buffers.Binary;
using System.Collections.Concurrent;
using NAudio.Wave;

namespace Etayhteys.Core;

/// <summary>Äänen muoto langassa: 48 kHz, 16-bit, stereo PCM (little-endian).</summary>
public static class AudioFormat
{
    public const int Rate = 48000;
    public const int Channels = 2;
}

/// <summary>
/// Palvelin: kaappaa kohdekoneen äänilähdön (WASAPI loopback), muuntaa sen 48 kHz stereo-16-bit-muotoon
/// ja lähettää sen Proto.Audio-viesteinä. Jono on rajattu: kun asiakas jää jälkeen, vanhimmat paketit pudotetaan,
/// joten viive ei kasva.
/// </summary>
public sealed class AudioCapture : IDisposable
{
    private const int QueueLimit = 40; // noin 0,4 s
    private readonly Sender sender;
    private readonly Action<string> log;
    private readonly BlockingCollection<byte[]> queue = new(QueueLimit);
    private WasapiLoopbackCapture? capture;
    private Thread? worker;
    private int srcRate, srcChannels, srcBytes;
    // uudelleennäytteistyksen tila (vain kaappaussäikeen käyttämä)
    private double pos;
    private float prevL, prevR;

    public AudioCapture(Sender sender, Action<string> log)
    {
        this.sender = sender;
        this.log = log;
    }

    public void Start()
    {
        capture = new WasapiLoopbackCapture();
        var wf = capture.WaveFormat;
        if (wf.BitsPerSample is not (16 or 32))
            throw new InvalidOperationException(Loc.F("äänimuotoa {0} bit ei tueta", wf.BitsPerSample));
        srcRate = wf.SampleRate;
        srcChannels = wf.Channels;
        srcBytes = wf.BitsPerSample / 8; // 32 = liukuluku (WASAPI:n sekoitusmuoto), 16 = kokonaisluku
        worker = new Thread(Pump) { IsBackground = true, Name = "audio-send" };
        worker.Start();
        capture.DataAvailable += (_, e) => Push(Convert(e.Buffer, e.BytesRecorded));
        capture.RecordingStopped += (_, e) => { if (e.Exception != null) log(Loc.F("Äänen kaappaus päättyi: {0}", e.Exception.Message)); };
        capture.StartRecording();
        log(Loc.F("Ääni välitetään ({0} Hz, {1} kanavaa)", srcRate, srcChannels));
    }

    private void Push(byte[] pcm)
    {
        if (pcm.Length == 0) return;
        try
        {
            if (!queue.TryAdd(pcm))
            {
                queue.TryTake(out _); // pudotetaan vanhin, jotta tuorein ääni pääsee perille
                queue.TryAdd(pcm);
            }
        }
        catch (InvalidOperationException) { /* kaappaus on jo lopetettu */ }
    }

    private void Pump()
    {
        try
        {
            foreach (var pcm in queue.GetConsumingEnumerable()) sender.Send(Proto.Audio, pcm);
        }
        catch (Exception)
        {
            // yhteys katkesi; istunnon päättyessä kaappaus lopetetaan
        }
    }

    private byte[] Convert(byte[] buf, int n)
    {
        int frames = n / (srcBytes * srcChannels);
        var inL = new float[frames];
        var inR = new float[frames];
        for (int f = 0; f < frames; f++)
        {
            int o = f * srcChannels * srcBytes;
            inL[f] = ReadSample(buf, o);
            inR[f] = srcChannels > 1 ? ReadSample(buf, o + srcBytes) : inL[f];
        }
        // lineaarinen uudelleennäytteistys lähderataan 48 kHz:iin; tila säilyy kaappausten välillä
        double step = (double)srcRate / AudioFormat.Rate;
        var outBuf = new byte[(int)(frames / step + 2) * 4];
        int k = 0;
        while (pos < frames - 1)
        {
            int i = (int)Math.Floor(pos);
            float t = (float)(pos - i);
            float aL = i < 0 ? prevL : inL[i], aR = i < 0 ? prevR : inR[i];
            float bL = inL[i + 1], bR = inR[i + 1];
            BinaryPrimitives.WriteInt16LittleEndian(outBuf.AsSpan(k * 4), ToPcm(aL + (bL - aL) * t));
            BinaryPrimitives.WriteInt16LittleEndian(outBuf.AsSpan(k * 4 + 2), ToPcm(aR + (bR - aR) * t));
            k++;
            pos += step;
        }
        if (frames > 0)
        {
            prevL = inL[frames - 1];
            prevR = inR[frames - 1];
            pos -= frames;
        }
        return outBuf.AsSpan(0, k * 4).ToArray();
    }

    private float ReadSample(byte[] buf, int o) =>
        srcBytes == 4 ? BitConverter.ToSingle(buf, o) : BitConverter.ToInt16(buf, o) / 32768f;

    private static short ToPcm(float v) => (short)Math.Clamp((int)Math.Round(v * 32767f), short.MinValue, short.MaxValue);

    public void Dispose()
    {
        try { capture?.StopRecording(); } catch { /* ohitetaan */ }
        capture?.Dispose();
        capture = null;
        queue.CompleteAdding();
        worker?.Join(1000);
    }
}

/// <summary>Asiakas: toistaa palvelimelta saadun äänen. Puskuri on rajattu, joten viive ei kasva.</summary>
public sealed class AudioPlayer : IDisposable
{
    private readonly BufferedWaveProvider buffer;
    private readonly WaveOutEvent output;
    private readonly object sync = new();
    private bool disposed;

    public AudioPlayer()
    {
        buffer = new BufferedWaveProvider(new WaveFormat(AudioFormat.Rate, 16, AudioFormat.Channels))
        {
            BufferDuration = TimeSpan.FromMilliseconds(300),
            DiscardOnBufferOverflow = true,
            ReadFully = true,
        };
        output = new WaveOutEvent { DesiredLatency = 80, NumberOfBuffers = 3 };
        output.Init(buffer);
        output.Play();
    }

    public void Play(byte[] pcm)
    {
        lock (sync)
        {
            if (!disposed) buffer.AddSamples(pcm, 0, pcm.Length);
        }
    }

    public void Dispose()
    {
        lock (sync)
        {
            if (disposed) return;
            disposed = true;
        }
        try { output.Stop(); } catch { /* ohitetaan */ }
        output.Dispose();
    }
}
