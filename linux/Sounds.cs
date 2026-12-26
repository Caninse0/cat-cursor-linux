using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;

/// Short sounds for what the cat does. The files are made by promo/sound.py and live inside the binary.
static class Sounds
{
    public static readonly string[] Names = new[] { "tap", "tap2", "roll", "purr", "fall" }.Concat(Enum.GetNames(typeof(Animal)).Select(a => "voice-" + a)).ToArray();
    static string Name(Act a, Animal n)
    {
        switch (a)
        {
            case Act.leftPaw: case Act.bothPaws: return "tap";
            case Act.rightPaw: return "tap2";
            case Act.roll: case Act.purr: case Act.fall: return a.ToString();
            case Act.meow: return "voice-" + n;
            default: return null;
        }
    }

    [StructLayout(LayoutKind.Sequential)] struct Spec { public int format; public uint rate; public byte channels; }
    [DllImport("libpulse-simple.so.0")] static extern IntPtr pa_simple_new(string server, string name, int dir, string dev, string stream, ref Spec ss, IntPtr map, IntPtr attr, out int error);
    [DllImport("libpulse-simple.so.0")] static extern int pa_simple_write(IntPtr s, byte[] data, uint bytes, out int error);
    [DllImport("libpulse-simple.so.0")] static extern void pa_simple_free(IntPtr s);

    const int PLAYBACK = 1, S16LE = 3;
    static readonly Dictionary<string, byte[]> pcm = new Dictionary<string, byte[]>();
    static readonly object gate = new object();
    static IntPtr simple; static Spec spec;

    /// Reads the 16-bit samples out of an embedded WAV, so the file header never reaches the sound card.
    static byte[] Load(string name)
    {
        lock (pcm)
        {
            if (pcm.TryGetValue(name, out var hit)) return hit;
            byte[] all; using (var r = Assembly.GetExecutingAssembly().GetManifestResourceStream(name + ".wav")) { if (r == null) return null; using (var m = new MemoryStream()) { r.CopyTo(m); all = m.ToArray(); } }
            int at = 12; while (at + 8 <= all.Length)
            {
                string id = System.Text.Encoding.ASCII.GetString(all, at, 4); int len = BitConverter.ToInt32(all, at + 4);
                if (id == "data") { var d = new byte[Math.Min(len, all.Length - at - 8)]; Array.Copy(all, at + 8, d, 0, d.Length); pcm[name] = d; return d; }
                at += 8 + len + (len & 1);
            }
            return null;
        }
    }
    /// The names of any sound files that are missing or unreadable, for the self-test.
    public static string[] Broken() => Names.Where(n => Load(n) == null || Load(n).Length == 0).ToArray();

    /// Plays on a background thread, so the cat never waits for the sound card.
    public static void Play(Act a, Animal animal, double volume)
    {
        string n = Name(a, animal); if (n == null) return;
        var data = Load(n); if (data == null) return;
        ThreadPool.QueueUserWorkItem(_ =>
        {
            lock (gate)
            {
                try
                {
                    if (simple == IntPtr.Zero)
                    {
                        spec = new Spec { format = S16LE, rate = 48000, channels = 1 };
                        simple = pa_simple_new(null, "Cat Cursor", PLAYBACK, null, "Cat Cursor", ref spec, IntPtr.Zero, IntPtr.Zero, out int e);
                        if (simple == IntPtr.Zero) return;
                    }
                    // Every sound is 48 kHz mono 16-bit, so the volume is a plain scale on the samples.
                    double k = Math.Max(0, Math.Min(1, volume));
                    var scaled = new byte[data.Length];
                    for (int i = 0; i + 1 < data.Length; i += 2)
                    {
                        short v = (short)(BitConverter.ToInt16(data, i) * k);
                        scaled[i] = (byte)(v & 255); scaled[i + 1] = (byte)(v >> 8 & 255);
                    }
                    pa_simple_write(simple, scaled, (uint)scaled.Length, out int ignored);
                }
                catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException) { simple = IntPtr.Zero; }     // no sound card: stay silent
            }
        });
    }
}
