using UnityEngine;

// A portable radio that keeps playing. Its sound reveals the world around it continuously,
// so you can see without talking. Turn it up to see further, down (to 0 = off) to go dark.
// Carry it with you, or leave it in a room to keep that room visible.
public class Radio : MonoBehaviour
{
    public float volume = 0.3f;       // 0..1, in steps of 10%
    const float PulseInterval = 0.5f; // a new reveal this often while playing
    const float MaxAudioGain = .76f;

    public string Track { get; private set; }
    public int Pulses { get; private set; }
    float mix = 1;

    AudioSource src;
    float timer;

    void Start()
    {
        src = gameObject.AddComponent<AudioSource>();
        Track = EchoGame.Mode switch
        {
            "house" => "Below the Boards",
            "meadow" => "The Hollow Choir",
            EchoGame.WeddingMode => "Thread for Two",
            EchoGame.RainMode => "Last Lift",
            _ => null
        };
        src.clip = Track == null ? null : Resources.Load<AudioClip>("Broadcast/" + Track);
        if (!src.clip)
        {
            Debug.LogWarning("Missing radio broadcast for " + EchoGame.Mode);
            Track = "Receiver";
            src.clip = SoundFx.RadioLoop;
        }
        src.loop = true;
        src.spatialBlend = 1f;
        src.dopplerLevel = .18f;
        src.minDistance = 1.8f;
        src.maxDistance = 32f;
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

    public bool CutPower()
    {
        if (volume < .05f || EchoGame.Instance.IsHeld(GetComponent<Rigidbody>())) return false;
        volume = 0;
        src.volume = 0;
        timer = 0;
        return true;
    }

    void Update()
    {
        var game = EchoGame.Instance;
        if (!game) return;
        // Ride the fader during a signal or a capture. The physical volume
        // still controls how far the sound carries to the hunter.
        mix = Mathf.MoveTowards(mix, game.BroadcastGain, Time.deltaTime * 4);
        src.volume = volume * MaxAudioGain * mix;
        if (volume < 0.05f) return;
        timer += Time.deltaTime;
        if (timer < PulseInterval) return;
        timer = 0f;
        Pulses++;
        var origin = transform.position + Vector3.up * .15f;
        game.MakeSound(origin, volume, .45f, 1.6f);
        if (EchoGame.Mode == EchoGame.RainMode) game.IntercomSignal(origin,volume);
    }
}
