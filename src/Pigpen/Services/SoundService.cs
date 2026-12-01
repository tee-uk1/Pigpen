using System.IO;
using System.Media;

namespace Pigpen.Services;

/// <summary>
/// The optional "oink" on a successful grab. Off by default.
/// If an <c>Assets\oink.wav</c> file ships next to the exe it is used; otherwise a short, quiet
/// original grunt is synthesised in code (no third-party audio). It plays through the normal
/// Windows audio session, so the system mute and volume mixer apply to it.
/// </summary>
public sealed class SoundService : IDisposable
{
    private readonly Lazy<SoundPlayer> _player = new(CreatePlayer);

    public void PlayOink()
    {
        try
        {
            _player.Value.Play(); // asynchronous, never blocks the grab
        }
        catch (Exception)
        {
            // No audio device, or the device is busy: a missing oink is not worth an error.
        }
    }

    private static SoundPlayer CreatePlayer()
    {
        var file = Path.Combine(AppContext.BaseDirectory, "Assets", "oink.wav");
        var player = File.Exists(file)
            ? new SoundPlayer(file)
            : new SoundPlayer(new MemoryStream(SynthesiseOink()));
        player.Load();
        return player;
    }

    /// <summary>
    /// A ~0.32 s two-part grunt: a buzzy glottal pulse train whose pitch rises then falls,
    /// shaped by two nasal-ish formants, with a little breath noise. Peak level is kept low.
    /// </summary>
    internal static byte[] SynthesiseOink()
    {
        const int sampleRate = 44100;
        const double duration = 0.32;
        const double peak = 0.28;
        int count = (int)(sampleRate * duration);
        var samples = new double[count];

        var formant1 = new Resonator(sampleRate, 650, 140);
        var formant2 = new Resonator(sampleRate, 1250, 220);
        var nasal = new Resonator(sampleRate, 300, 90);
        var random = new Random(7);

        double phase = 0;
        for (int i = 0; i < count; i++)
        {
            double t = (double)i / count;

            // Pitch: quick rise to ~190 Hz then a fall to ~110 Hz ("oi-nk").
            double f0 = t < 0.3 ? 140 + 170 * t : 191 - 115 * (t - 0.3);
            f0 *= 1 + 0.03 * Math.Sin(2 * Math.PI * 23 * i / sampleRate); // a bit of rasp

            phase += f0 / sampleRate;
            if (phase >= 1) phase -= 1;
            double pulse = phase < 0.12 ? Math.Sin(Math.PI * phase / 0.12) : 0; // glottal-ish pulse
            double noise = (random.NextDouble() * 2 - 1) * 0.15;
            double source = pulse + noise;

            double voiced = formant1.Next(source) * 1.0 + formant2.Next(source) * 0.6 + nasal.Next(source) * 0.8;

            // Envelope: 15 ms attack, a slight dip mid-way (two syllables), smooth release.
            double attack = Math.Min(1, t * duration / 0.015);
            double release = Math.Min(1, (1 - t) * duration / 0.08);
            double dip = 1 - 0.45 * Math.Exp(-Math.Pow((t - 0.42) / 0.06, 2));
            samples[i] = voiced * attack * release * dip;
        }

        double max = samples.Max(Math.Abs);
        double gain = max > 0 ? peak / max : 0;

        using var ms = new MemoryStream();
        using (var w = new BinaryWriter(ms, System.Text.Encoding.ASCII, leaveOpen: true))
        {
            int dataBytes = count * 2;
            w.Write("RIFF"u8);
            w.Write(36 + dataBytes);
            w.Write("WAVE"u8);
            w.Write("fmt "u8);
            w.Write(16);
            w.Write((short)1);           // PCM
            w.Write((short)1);           // mono
            w.Write(sampleRate);
            w.Write(sampleRate * 2);     // byte rate
            w.Write((short)2);           // block align
            w.Write((short)16);          // bits per sample
            w.Write("data"u8);
            w.Write(dataBytes);
            foreach (var s in samples)
                w.Write((short)Math.Clamp(s * gain * short.MaxValue, short.MinValue, short.MaxValue));
        }
        return ms.ToArray();
    }

    /// <summary>A simple two-pole resonator (band-pass) for formant shaping.</summary>
    private sealed class Resonator(int sampleRate, double frequency, double bandwidth)
    {
        private readonly double _r = Math.Exp(-Math.PI * bandwidth / sampleRate);
        private readonly double _cos = Math.Cos(2 * Math.PI * frequency / sampleRate);
        private double _y1, _y2;

        public double Next(double x)
        {
            double y = (1 - _r) * x + 2 * _r * _cos * _y1 - _r * _r * _y2;
            _y2 = _y1;
            _y1 = y;
            return y;
        }
    }

    public void Dispose()
    {
        if (_player.IsValueCreated)
            _player.Value.Dispose();
    }
}
