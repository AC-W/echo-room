using UnityEngine;

// A portable radio that keeps playing. Its sound reveals the world around it continuously,
// so you can see without talking. Turn it up to see further, down (to 0 = off) to go dark.
// Carry it with you, or leave it in a room to keep that room visible.
public class Radio : MonoBehaviour
{
    public float volume = 0.3f;       // 0..1, in steps of 10%
    const float PulseInterval = 0.5f; // a new reveal this often while playing
    const float MaxAudioGain = 0.5f;

    AudioSource src;
    float timer;

    void Start()
    {
        src = gameObject.AddComponent<AudioSource>();
        src.clip = SoundFx.RadioLoop;
        src.loop = true;
        src.spatialBlend = 1f;
        src.minDistance = 1f;
        src.maxDistance = 20f;
        src.rolloffMode = AudioRolloffMode.Logarithmic;
        src.volume = volume * MaxAudioGain;
        src.Play();
        timer = PulseInterval; // reveal straight away
    }

    public void Step(int dir)
    {
        if (dir == 0) return;
        volume = Mathf.Clamp01(Mathf.Round((volume + dir * 0.1f) * 10f) / 10f);
    }

    void Update()
    {
        src.volume = volume * MaxAudioGain;
        if (volume < 0.05f) return;
        timer += Time.deltaTime;
        if (timer < PulseInterval) return;
        timer = 0f;
        var game = EchoGame.Instance;
        // Short-lived, dim pulses that overlap into a steady glow around the radio
        if (game != null) game.MakeSound(transform.position + Vector3.up * 0.15f, volume, 0.45f, 1.6f);
    }
}
