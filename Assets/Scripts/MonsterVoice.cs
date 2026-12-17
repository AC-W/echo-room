using UnityEngine;

// The monster's sounds (synthesized): its echolocation clicks, and the scream when it catches you.
public static class MonsterVoice
{
    const int Rate = 44100;
    static readonly System.Random rng = new System.Random(7);

    /// A wet tongue click, for echolocating. A few variants so they don't sound machine-made.
    public static AudioClip Click(int variant)
    {
        float len = 0.07f;
        int n = (int)(len * Rate);
        var o = new float[n];
        float hi = 1750f + variant * 230f, lo = 640f + variant * 90f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float noise = (float)(rng.NextDouble() * 2 - 1);
            o[i] = Mathf.Sin(2 * Mathf.PI * hi * t) * Mathf.Exp(-t * 150f)
                 + 0.6f * Mathf.Sin(2 * Mathf.PI * lo * t) * Mathf.Exp(-t * 85f)
                 + 0.35f * noise * Mathf.Exp(-t * 400f);
        }
        Fade(o);
        Normalize(o, 0.9f);
        var clip = AudioClip.Create("click" + variant, n, 1, Rate, false);
        clip.SetData(o, 0);
        return clip;
    }

    /// The scream when it catches you: a shredded shriek over a roar.
    public static AudioClip Scream()
    {
        float len = 1.8f;
        int n = (int)(len * Rate);
        var o = new float[n];
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            lp += 0.35f * ((float)(rng.NextDouble() * 2 - 1) - lp);
            float roar = lp * (0.6f + 0.4f * Mathf.Sin(2 * Mathf.PI * 31f * t));
            float f = 380f + 260f * Mathf.Sin(t * 5f);
            float shriek = Mathf.Sin(2 * Mathf.PI * f * t) * 0.6f + Mathf.Sin(2 * Mathf.PI * f * 1.51f * t) * 0.4f;
            o[i] = (float)System.Math.Tanh((roar * 1.6f + shriek * 0.5f) * 3f) * Mathf.Clamp01(t / 0.04f) * Mathf.Clamp01((len - t) / 0.5f);
        }
        Normalize(o, 0.95f);
        var clip = AudioClip.Create("scream", n, 1, Rate, false);
        clip.SetData(o, 0);
        return clip;
    }

    static void Normalize(float[] a, float to)
    {
        float peak = 1e-6f;
        foreach (var x in a) peak = Mathf.Max(peak, Mathf.Abs(x));
        for (int i = 0; i < a.Length; i++) a[i] *= to / peak;
    }

    static void Fade(float[] a)
    {
        int f = Mathf.Min(a.Length / 2, (int)(0.01f * Rate));
        for (int i = 0; i < f; i++) { float g = i / (float)f; a[i] *= g; a[a.Length - 1 - i] *= g; }
    }
}
