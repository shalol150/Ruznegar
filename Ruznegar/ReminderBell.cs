using System.Runtime.InteropServices;

namespace Ruznegar;

internal static class ReminderBell
{
    static readonly byte[] Chime = MakeChime();
    static Task<bool>? playback;
#if DESKTOP_SMOKE
    internal static Task<bool>? LastPlayback => playback;
#endif

    // Called on the UI thread. Simultaneous reminders share one chime.
    public static Task<bool> PlayAsync()
    {
        if (playback is { IsCompleted: false }) return playback;
        playback = Task.Run(() =>
        {
            try
            {
                // Synchronous playback on a worker keeps the WAV pinned until playback finishes.
                const uint memory = 0x0004, noDefault = 0x0002;
                if (PlaySound(Chime, 0, memory | noDefault)) return true;
                App.Log(new InvalidOperationException("Windows could not play the reminder bell."));
            }
            catch (Exception ex) { App.Log(ex); }
            return false;
        });
        return playback;
    }

    [DllImport("winmm.dll", EntryPoint = "PlaySoundW", ExactSpelling = true)]
    static extern bool PlaySound(byte[] data, nint module, uint flags);

    static byte[] MakeChime()
    {
        const int rate = 44100, samples = rate * 2, bytes = samples * 2;
        using var buffer = new MemoryStream(44 + bytes);
        using var writer = new BinaryWriter(buffer);
        writer.Write("RIFF"u8);
        writer.Write(36 + bytes);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1); // PCM
        writer.Write((short)1); // mono
        writer.Write(rate);
        writer.Write(rate * 2);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(bytes);

        static double Note(double t, double hz)
        {
            if (t <= 0) return 0;
            double phase = Math.Tau * hz * t;
            return (1 - Math.Exp(-350 * t)) * (Math.Sin(phase) * Math.Exp(-3.6 * t)
                + .28 * Math.Sin(2.01 * phase) * Math.Exp(-6 * t)
                + .11 * Math.Sin(3.96 * phase) * Math.Exp(-10 * t));
        }
        for (int i = 0; i < samples; i++)
        {
            double t = (double)i / rate;
            double tone = Note(t, 783.99) + .82 * Note(t - .24, 1046.50);
            writer.Write((short)(12000 * tone * Math.Min(1, (2 - t) * 40)));
        }
        return buffer.ToArray();
    }
}
