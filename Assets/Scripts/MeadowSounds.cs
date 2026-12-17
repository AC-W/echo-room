using System.Collections.Generic;
using UnityEngine;

// Every sound of the meadow, synthesized: five kinds of birdsong, soft steps on grass, rain, a breeze,
// crickets, a frog, wing flutters, wind chimes and a crackling fire.
public static class MeadowSounds
{
    const int Rate = 44100;
    static System.Random rng;
    static float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
    static float Noise() => (float)(rng.NextDouble() * 2 - 1);

    public static AudioClip[][] Songs;        // [species][variant]
    public static AudioClip[] GrassSteps, Chimes;
    public static AudioClip RainLoop, WindLoop, FireLoop, Cricket, Frog, Flutter;

    public static readonly string[] SpeciesNames = { "robin", "bluebird", "goldfinch", "sparrow", "dove" };

    public static void Build()
    {
        rng = new System.Random(21);
        Songs = new AudioClip[5][];
        for (int s = 0; s < 5; s++)
        {
            Songs[s] = new AudioClip[3];
            for (int v = 0; v < 3; v++) Songs[s][v] = Song($"{SpeciesNames[s]} {v}", SongNotes(s));
        }
        GrassSteps = new AudioClip[4];
        for (int i = 0; i < 4; i++) GrassSteps[i] = GrassStep(i);
        float[] scale = { 1046.5f, 1174.7f, 1318.5f, 1568f, 1760f, 2093f };   // pentatonic: always sounds nice
        Chimes = new AudioClip[scale.Length];
        for (int i = 0; i < scale.Length; i++) Chimes[i] = Chime(scale[i]);
        RainLoop = Rain();
        WindLoop = Wind();
        FireLoop = Fire();
        Cricket = MakeCricket();
        Frog = MakeFrog();
        Flutter = MakeFlutter();
    }

    // ------------------------------------------------------------------ birds

    struct Note { public float t0, dur, f0, f1, vib, amp, buzz; }

    static List<Note> SongNotes(int species)
    {
        var n = new List<Note>();
        float t = 0.02f;
        switch (species)
        {
            case 0: // robin: a run of bright, gliding notes
                for (int i = 0, c = rng.Next(6, 10); i < c; i++)
                {
                    float d = R(0.06f, 0.14f), f = R(2200f, 3700f);
                    n.Add(new Note { t0 = t, dur = d, f0 = f, f1 = f * R(0.8f, 1.25f), amp = R(0.7f, 1f) });
                    t += d + R(0.02f, 0.06f);
                }
                break;
            case 1: // bluebird: two or three soft whistles, each a little lower
                float wf = R(3000f, 3400f);
                for (int i = 0, c = rng.Next(2, 4); i < c; i++)
                {
                    float d = R(0.28f, 0.42f);
                    n.Add(new Note { t0 = t, dur = d, f0 = wf, f1 = wf * 0.93f, vib = 6f, amp = 0.8f });
                    t += d + 0.12f; wf *= R(0.84f, 0.92f);
                }
                break;
            case 2: // goldfinch: a quick sweet trill
                int chirps = rng.Next(12, 19);
                for (int i = 0; i < chirps; i++)
                {
                    float u = i / (float)chirps;
                    n.Add(new Note { t0 = t, dur = 0.045f, f0 = 4400f, f1 = 3300f, amp = Mathf.Sin(Mathf.PI * (0.15f + 0.85f * u)) });
                    t += 1f / 16f;
                }
                break;
            case 3: // sparrow: a couple of clear notes, then a buzzy trill
                n.Add(new Note { t0 = t, dur = 0.12f, f0 = 2800f, f1 = 2900f, amp = 0.9f }); t += 0.17f;
                n.Add(new Note { t0 = t, dur = 0.12f, f0 = 3500f, f1 = 3450f, amp = 0.9f }); t += 0.2f;
                for (int i = 0, c = rng.Next(8, 12); i < c; i++) { n.Add(new Note { t0 = t, dur = 0.03f, f0 = 5200f, f1 = 4700f, amp = 0.7f, buzz = 0.3f }); t += 0.042f; }
                break;
            default: // dove: low, soft cooing
                float[] durs = { 0.25f, 0.45f, 0.3f, 0.3f };
                float[] f0s = { 480f, 560f, 465f, 455f }, f1s = { 520f, 500f, 455f, 440f };
                for (int i = 0; i < 4; i++) { n.Add(new Note { t0 = t, dur = durs[i] * R(0.9f, 1.1f), f0 = f0s[i], f1 = f1s[i], vib = 4f, amp = 0.6f, buzz = 0.25f }); t += durs[i] + 0.12f; }
                break;
        }
        return n;
    }

    static AudioClip Song(string name, List<Note> notes)
    {
        float len = 0f;
        foreach (var nt in notes) len = Mathf.Max(len, nt.t0 + nt.dur);
        int n = (int)((len + 0.05f) * Rate);
        var o = new float[n];
        foreach (var nt in notes)
        {
            int a = (int)(nt.t0 * Rate), b = Mathf.Min(n, (int)((nt.t0 + nt.dur) * Rate));
            double ph = 0;
            for (int i = a; i < b; i++)
            {
                float u = (i - a) / (float)(b - a), lt = (i - a) / (float)Rate;
                float f = Mathf.Lerp(nt.f0, nt.f1, u) * (1f + 0.025f * Mathf.Sin(2 * Mathf.PI * nt.vib * lt));
                ph += 2 * Mathf.PI * f / Rate;
                float env = Mathf.Pow(Mathf.Sin(Mathf.PI * u), 0.7f) * nt.amp;
                float s = Mathf.Sin((float)ph) + 0.12f * Mathf.Sin(2f * (float)ph) + nt.buzz * Mathf.Sin(3f * (float)ph);
                o[i] += s * env;
            }
        }
        return Clip(name, o, 0.85f);
    }

    static AudioClip MakeFlutter()
    {
        int n = (int)(0.4f * Rate);
        var o = new float[n];
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            lp += 0.25f * (Noise() - lp);
            o[i] = lp * Mathf.Abs(Mathf.Sin(2 * Mathf.PI * 16f * t)) * Mathf.Sin(Mathf.PI * t / 0.4f);
        }
        return Clip("flutter", o, 0.7f);
    }

    // ------------------------------------------------------------------ ground

    static AudioClip GrassStep(int v)
    {
        float len = 0.24f;
        int n = (int)(len * Rate);
        var o = new float[n];
        float lpA = 0f, lpB = 0f, crackle = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float w = Noise();
            lpA += (0.3f + v * 0.03f) * (w - lpA);
            lpB += 0.04f * (lpA - lpB);
            if (rng.NextDouble() < 0.004) crackle = R(0.3f, 0.7f) * (rng.NextDouble() < 0.5 ? 1 : -1);
            crackle *= 0.985f;
            float env = Mathf.Clamp01(t / 0.015f) * Mathf.Exp(-t * 14f);
            o[i] = ((lpA - lpB) * 2.5f + crackle * 0.4f) * env;
        }
        return Clip("grass step " + v, o, 0.8f);
    }

    static AudioClip MakeCricket()
    {
        int n = (int)(0.16f * Rate);
        var o = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            for (int p = 0; p < 3; p++)
            {
                float lt = t - p * 0.045f;
                if (lt < 0 || lt > 0.03f) continue;
                o[i] += Mathf.Sin(2 * Mathf.PI * 4600f * t) * Mathf.Sin(Mathf.PI * lt / 0.03f);
            }
        }
        return Clip("cricket", o, 0.8f);
    }

    static AudioClip MakeFrog()
    {
        int n = (int)(0.34f * Rate);
        var o = new float[n];
        float[] starts = { 0f, 0.14f }, lens = { 0.08f, 0.11f };
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            for (int p = 0; p < 2; p++)
            {
                float lt = t - starts[p];
                if (lt < 0 || lt > lens[p]) continue;
                float buzz = 0f;
                for (int k = 1; k <= 8; k++) buzz += Mathf.Sin(2 * Mathf.PI * k * 230f * t) / k;
                o[i] += buzz * (0.6f + 0.4f * Mathf.Sin(2 * Mathf.PI * 32f * t)) * Mathf.Sin(Mathf.PI * lt / lens[p]);
            }
        }
        return Clip("frog", o, 0.8f);
    }

    // ------------------------------------------------------------------ weather & home

    static AudioClip Rain()
    {
        return Loop("rain", 6f, t =>
        {
            float w = Noise();
            rainLp1 += 0.08f * (w - rainLp1);
            rainLp2 += 0.45f * (w - rainLp2);
            float s = rainLp1 * 1.5f + (w - rainLp2) * 0.22f;
            // Individual drops pattering on leaves and grass
            if (rng.NextDouble() < 170.0 / Rate && drops.Count < 24) drops.Add(new Vector3(R(1400f, 4600f), R(120f, 380f), R(0.08f, 0.45f)));
            for (int k = drops.Count - 1; k >= 0; k--)
            {
                var d = drops[k];
                s += Mathf.Sin(dropPhase[k % 24] += 2 * Mathf.PI * d.x / Rate) * d.z;
                d.z *= 1f - d.y / Rate;
                drops[k] = d;
                if (d.z < 0.005f) drops.RemoveAt(k);
            }
            return s;
        }, 0.8f);
    }
    static float rainLp1, rainLp2;
    static readonly List<Vector3> drops = new List<Vector3>();
    static readonly float[] dropPhase = new float[24];

    static AudioClip Wind()
    {
        float lp = 0f, lp2 = 0f;
        return Loop("wind", 10f, t =>
        {
            float w = Noise();
            lp += 0.015f * (w - lp);
            lp2 += 0.06f * (w - lp2);
            float swell = 0.55f + 0.3f * Mathf.Sin(2 * Mathf.PI * 0.1f * t) + 0.15f * Mathf.Sin(2 * Mathf.PI * 0.23f * t + 1f);
            return (lp * 3f + lp2 * 0.25f) * swell;
        }, 0.6f);
    }

    static AudioClip Fire()
    {
        float lp = 0f, pop = 0f, popDecay = 0.99f, popLp = 0f;
        return Loop("fire", 6f, t =>
        {
            float w = Noise();
            lp += 0.01f * (w - lp);
            if (rng.NextDouble() < 28.0 / Rate) { pop = R(0.3f, 1f); popDecay = 1f - 1f / (R(0.004f, 0.03f) * Rate); }
            pop *= popDecay;
            popLp += 0.5f * (w * pop - popLp);
            return lp * 2.5f + popLp * 1.2f;
        }, 0.7f);
    }

    static AudioClip Chime(float f)
    {
        float len = 2.6f;
        int n = (int)(len * Rate);
        var o = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float strike = Mathf.Clamp01(t / 0.003f);
            o[i] = strike * (Mathf.Sin(2 * Mathf.PI * f * t) * Mathf.Exp(-t * 1.6f)
                           + 0.4f * Mathf.Sin(2 * Mathf.PI * f * 2.76f * t) * Mathf.Exp(-t * 4f)
                           + 0.15f * Mathf.Sin(2 * Mathf.PI * f * 5.4f * t) * Mathf.Exp(-t * 9f));
        }
        return Clip("chime " + f, o, 0.8f);
    }

    // ------------------------------------------------------------------ helpers

    /// A seamless loop: render a bit extra and crossfade the tail into the head.
    static AudioClip Loop(string name, float seconds, System.Func<float, float> sample, float peak)
    {
        int n = (int)(seconds * Rate), xf = (int)(0.5f * Rate);
        var buf = new float[n + xf];
        for (int i = 0; i < buf.Length; i++) buf[i] = sample(i / (float)Rate);
        var o = new float[n];
        for (int i = 0; i < n; i++) o[i] = buf[i];
        for (int i = 0; i < xf; i++) { float g = i / (float)xf; o[i] = buf[i] * g + buf[n + i] * (1f - g); }
        return Clip(name, o, peak, false);
    }

    static AudioClip Clip(string name, float[] o, float peak, bool fadeEdges = true)
    {
        int f = fadeEdges ? Mathf.Min(o.Length / 2, (int)(0.004f * Rate)) : 0;
        for (int i = 0; i < f; i++) { float g = i / (float)f; o[i] *= g; o[o.Length - 1 - i] *= g; }
        float m = 1e-6f;
        foreach (var x in o) m = Mathf.Max(m, Mathf.Abs(x));
        for (int i = 0; i < o.Length; i++) o[i] *= peak / m;
        var clip = AudioClip.Create(name, o.Length, 1, Rate, false);
        clip.SetData(o, 0);
        return clip;
    }
}
