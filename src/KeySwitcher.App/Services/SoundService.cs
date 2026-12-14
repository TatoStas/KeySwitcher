using System.IO;
using System.Runtime.InteropServices;
using KeySwitcher.Core.Engine;

namespace KeySwitcher.App.Services;

/// <summary>
/// Synthesizes soft in-memory PCM WAV chimes and plays them asynchronously via Win32 winmm.dll.
/// </summary>
public sealed class SoundService : IDisposable
{
    private const uint SND_ASYNC = 0x0001;
    private const uint SND_NODEFAULT = 0x0002;
    private const uint SND_MEMORY = 0x0004;

    private readonly Dictionary<SwitchKind, (byte[] Bytes, GCHandle Pin)> _sounds = new();

    public SoundService()
    {
        Register(SwitchKind.AutoLayout, BuildTwoToneWav(520, 760, 32, 42, 0.16));
        Register(SwitchKind.Transliterate, BuildTwoToneWav(480, 720, 35, 45, 0.16));
        Register(SwitchKind.ManualLayout, BuildTwoToneWav(640, 640, 22, 22, 0.14));
        Register(SwitchKind.TypoFix, BuildTwoToneWav(840, 960, 20, 25, 0.12));
        Register(SwitchKind.Undo, BuildTwoToneWav(580, 390, 32, 45, 0.15));
    }

    public void Play(SwitchKind kind)
    {
        if (_sounds.TryGetValue(kind, out var entry))
        {
            PlaySound(entry.Pin.AddrOfPinnedObject(), nint.Zero, SND_MEMORY | SND_ASYNC | SND_NODEFAULT);
        }
    }

    private void Register(SwitchKind kind, byte[] wav)
    {
        var pin = GCHandle.Alloc(wav, GCHandleType.Pinned);
        _sounds[kind] = (wav, pin);
    }

    private static byte[] BuildTwoToneWav(double freq1Hz, double freq2Hz, int ms1, int ms2, double amplitude)
    {
        const int sampleRate = 22050;
        int samples1 = sampleRate * ms1 / 1000;
        int samples2 = sampleRate * ms2 / 1000;
        int totalSamples = samples1 + samples2;
        int dataBytes = totalSamples * 2;

        using var ms = new MemoryStream(44 + dataBytes);
        using var bw = new BinaryWriter(ms);

        // RIFF WAVE header
        bw.Write("RIFF"u8);
        bw.Write(36 + dataBytes);
        bw.Write("WAVE"u8);
        bw.Write("fmt "u8);
        bw.Write(16); // PCM chunk size
        bw.Write((short)1); // PCM format
        bw.Write((short)1); // Mono
        bw.Write(sampleRate);
        bw.Write(sampleRate * 2);
        bw.Write((short)2);
        bw.Write((short)16);
        bw.Write("data"u8);
        bw.Write(dataBytes);

        WriteTone(bw, freq1Hz, samples1, sampleRate, amplitude);
        WriteTone(bw, freq2Hz, samples2, sampleRate, amplitude);

        return ms.ToArray();
    }

    private static void WriteTone(BinaryWriter bw, double freqHz, int samples, int sampleRate, double amplitude)
    {
        int fadeSamples = Math.Max(1, Math.Min(samples / 3, sampleRate * 8 / 1000));
        for (int i = 0; i < samples; i++)
        {
            double env = 1.0;
            if (i < fadeSamples)
                env = 0.5 * (1.0 - Math.Cos(Math.PI * i / fadeSamples));
            else if (i > samples - fadeSamples)
                env = 0.5 * (1.0 - Math.Cos(Math.PI * (samples - i) / fadeSamples));

            double val = Math.Sin(2.0 * Math.PI * freqHz * i / sampleRate) * amplitude * env;
            short pcm = (short)Math.Clamp(val * short.MaxValue, short.MinValue, short.MaxValue);
            bw.Write(pcm);
        }
    }

    [DllImport("winmm.dll", SetLastError = false)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PlaySound(nint pszSound, nint hmod, uint fdwSound);

    public void Dispose()
    {
        // Stop any async playback before unpinning buffers
        PlaySound(nint.Zero, nint.Zero, 0);
        foreach (var entry in _sounds.Values)
        {
            if (entry.Pin.IsAllocated)
                entry.Pin.Free();
        }
        _sounds.Clear();
    }
}
