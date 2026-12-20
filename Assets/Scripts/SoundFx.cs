using System;
using UnityEngine;

// Generated effects and field recordings. See Acoustic/CREDITS.txt.
public static class SoundFx
{
    const int Rate = 44100;

    public static AudioClip[] Footsteps, Knocks, Meows;
    public static AudioClip Mrrp, Focus;
    public static AudioClip WallThud, FurnitureThud, Scrape, Creak, Rattle, CaneTap, RadioLoop, BallTick, Pour;

    static System.Random rng = new System.Random(1234);
    static float Noise() => (float)(rng.NextDouble() * 2.0 - 1.0);

    public static void Build()
    {
        // A soft, pitched contact cue for audio-only interaction.
        Focus = Make("focus", .16f, t =>
        {
            float phase = 2 * Mathf.PI * 610f * t;
            float envelope = Mathf.Clamp01(t / .006f) * Mathf.Exp(-29f * t);
            return envelope * (Mathf.Sin(phase) + .25f * Mathf.Sin(phase * 2.02f));
        });

        Footsteps = new AudioClip[4];
        for (int i = 0; i < Footsteps.Length; i++)
            Footsteps[i] = Resources.Load<AudioClip>("Acoustic/Floor" + i);

        float lp2 = 0f;
        WallThud = Make("wallthud", 0.45f, t =>
        {
            lp2 += 0.08f * (Noise() - lp2);
            float f = 48f + 20f * Mathf.Exp(-t * 20f);              // slight pitch drop
            return Mathf.Sin(2 * Mathf.PI * f * t) * Mathf.Exp(-t * 10f) + 2.0f * lp2 * Mathf.Exp(-t * 30f);
        });

        float lp3 = 0f;
        FurnitureThud = Make("furniturethud", 0.4f, t =>
        {
            lp3 += 0.2f * (Noise() - lp3);
            float body = Mathf.Sin(2 * Mathf.PI * 110f * t) * Mathf.Exp(-t * 14f)
                       + 0.5f * Mathf.Sin(2 * Mathf.PI * 235f * t) * Mathf.Exp(-t * 22f);   // hollow wooden knock
            return 0.8f * body + 1.2f * lp3 * Mathf.Exp(-t * 60f);
        });

        // Table legs dragging on the floor: band-passed noise with stick-slip judder
        float a = 0f, b = 0f;
        Scrape = Make("scrape", 0.5f, t =>
        {
            float n = Noise();
            a += 0.35f * (n - a);
            b += 0.04f * (n - b);
            float band = a - b;
            float env = Mathf.Clamp01(t / 0.03f) * Mathf.Clamp01((0.5f - t) / 0.2f);
            float judder = 0.55f + 0.45f * Mathf.Sin(2 * Mathf.PI * 31f * t + 3f * Mathf.Sin(2 * Mathf.PI * 7f * t));
            return 2.2f * band * env * judder;
        });

        // Door hinge creak: stick-slip pulses at a wobbling pitch
        float ph = 0f, lp4 = 0f;
        Creak = Make("creak", 0.8f, t =>
        {
            float f = 150f + 70f * Mathf.Sin(2 * Mathf.PI * 1.1f * t) + 30f * t;
            ph += f / Rate;
            float saw = 2f * (ph - Mathf.Floor(ph)) - 1f;
            lp4 += 0.25f * (saw - lp4);
            float pulses = Mathf.Repeat(t * 38f, 1f) < 0.35f ? 1f : 0.25f;
            float env = Mathf.Clamp01(t / 0.05f) * Mathf.Clamp01((0.8f - t) / 0.25f);
            return 0.5f * lp4 * pulses * env;
        });

        Knocks = new AudioClip[3];
        float[] pitches = { 340f, 520f, 760f };
        for (int i = 0; i < Knocks.Length; i++)
        {
            float f = pitches[i];
            Knocks[i] = Make("knock" + i, 0.3f, t =>
                Mathf.Sin(2 * Mathf.PI * f * t) * Mathf.Exp(-t * 26f)
                + 0.45f * Mathf.Sin(2 * Mathf.PI * f * 2.7f * t) * Mathf.Exp(-t * 45f)
                + 0.5f * Noise() * Mathf.Exp(-t * 220f));
        }

        // Locked door: handle jiggled a few times
        Rattle = Make("rattle", 0.55f, t =>
        {
            float local = Mathf.Repeat(t, 0.13f);
            float hit = Mathf.Sin(2 * Mathf.PI * 1250f * local) * Mathf.Exp(-local * 60f)
                      + 0.6f * Noise() * Mathf.Exp(-local * 120f);
            return t < 0.52f ? 0.7f * hit : 0f;
        });

        RadioLoop = Resources.Load<AudioClip>("Acoustic/Receiver");

        CaneTap = Make("canetap", 0.18f, t =>
            Mathf.Sin(2 * Mathf.PI * 1450f * t) * Mathf.Exp(-t * 55f) + 0.6f * Noise() * Mathf.Exp(-t * 160f));

        Meows = new[] { Resources.Load<AudioClip>("Acoustic/Silas"),
            Resources.Load<AudioClip>("Acoustic/Trill"), Resources.Load<AudioClip>("Acoustic/Call") };
        Mrrp = Meows[1];

        // One small plastic ball bouncing: a hollow "tik"
        BallTick = Make("balltick", 0.07f, t =>
            Mathf.Sin(2 * Mathf.PI * 2900f * t) * Mathf.Exp(-t * 85f)
            + 0.5f * Mathf.Sin(2 * Mathf.PI * 4700f * t) * Mathf.Exp(-t * 120f)
            + 0.4f * Noise() * Mathf.Exp(-t * 500f));

        // A bucket of balls pouring out / being scooped: a dense cascade of ticks
        var vf = new float[8]; var va = new float[8]; var vt = new float[8];
        int next = 0;
        Pour = Make("pour", 1.4f, t =>
        {
            float density = 140f * Mathf.Clamp01(t / 0.15f) * Mathf.Clamp01((1.4f - t) / 0.6f);
            if (rng.NextDouble() < density / Rate)
            {
                vf[next] = 2200f + (float)rng.NextDouble() * 2800f;
                va[next] = 0.3f + (float)rng.NextDouble() * 0.7f;
                vt[next] = t;
                next = (next + 1) % vf.Length;
            }
            float s = 0f;
            for (int k = 0; k < vf.Length; k++)
            {
                if (va[k] <= 0f) continue;
                float lt = t - vt[k];
                s += va[k] * Mathf.Sin(2 * Mathf.PI * vf[k] * lt) * Mathf.Exp(-lt * 90f);
            }
            return s;
        });
    }

    static AudioClip Make(string name, float seconds, Func<float, float> sample)
    {
        int n = Mathf.CeilToInt(seconds * Rate);
        var data = new float[n];
        float peak = 1e-6f;
        for (int i = 0; i < n; i++) { data[i] = sample((float)i / Rate); peak = Mathf.Max(peak, Mathf.Abs(data[i])); }
        float norm = 0.9f / peak;
        for (int i = 0; i < n; i++)
        {
            float fadeOut = Mathf.Clamp01((n - i) / (0.01f * Rate)); // avoid clicks at the end
            data[i] *= norm * fadeOut;
        }
        var clip = AudioClip.Create(name, n, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
