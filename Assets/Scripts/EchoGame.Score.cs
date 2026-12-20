using UnityEngine;

// Music is non-spatial and never makes a gameplay wave. All three 24-second
// stems share one DSP start so changes of intensity preserve the downbeat.
public partial class EchoGame
{
    AudioSource foundation, bowed, pulse;
    float dread, shock;
    bool scoreMuted;
    Radio receiver;

    public float BroadcastGain => PlayerCaught || Escaped ? 0 :
        LineBusy || BrideCalling || Time.time < intercomUntil ? .15f :
        monster && monster.Waiting ? .48f : 1;

    AudioSource Stem(string clipName, double start)
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.clip = Resources.Load<AudioClip>("Acoustic/" + clipName);
        source.spatialBlend = 0;
        source.loop = true;
        source.volume = 0;
        source.priority = 48;
        source.PlayScheduled(start);
        return source;
    }

    void StartScore()
    {
        if (Mode != "house" && Mode != WeddingMode && Mode != RainMode) return;
        double start = AudioSettings.dspTime + .25;
        foundation = Stem("Foundation", start);
        bowed = Stem("Bowed", start);
        pulse = Stem("Pulse", start);
    }

    public void Accent(float strength) => shock = Mathf.Max(shock, strength);

    void UpdateScore()
    {
        if (!foundation) return;
        if (Input.GetKeyDown(KeyCode.M)) scoreMuted = !scoreMuted;
        float dt = Time.deltaTime;
        float near = 0, hunt = 0;
        if (monster && monster.IsAwake)
        {
            near = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.2f, 13, Vector3.Distance(monster.transform.position, body.transform.position)));
            hunt = monster.Hunting ? .34f + .18f * monster.BreathLevel : 0;
        }
        float target = Mathf.Clamp01(.72f * near + hunt + shock);
        dread = Mathf.MoveTowards(dread, target, dt * (target > dread ? .85f : .16f));
        shock = Mathf.MoveTowards(shock, 0, dt * .23f);
        bool hush = monster && (monster.Waiting || weddingCall != null);
        float mix = scoreMuted || PlayerCaught || Escaped ? 0 : hush ? .09f : listenOnly ? .55f : 1;
        // Give the nearby radio room. The danger layer still rises on pursuit.
        float bed = receiver && receiver.volume > 0 ?
            Mathf.Lerp(.23f,1,Mathf.InverseLerp(1.8f,10,Vector3.Distance(head.position,receiver.transform.position))) : 1;
        mix *= Mathf.Lerp(bed,1,dread);
        if (LineBusy) mix *= .28f;
        foundation.volume = Mathf.MoveTowards(foundation.volume, mix * (.095f + .055f*dread), dt*.46f);
        bowed.volume = Mathf.MoveTowards(bowed.volume, mix * .18f * Mathf.SmoothStep(0,1,dread), dt*.38f);
        pulse.volume = Mathf.MoveTowards(pulse.volume, mix * .25f * Mathf.InverseLerp(.43f,.97f,dread), dt*.65f);
    }
}
