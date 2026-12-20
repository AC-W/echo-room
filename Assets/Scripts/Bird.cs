using System.Collections;
using UnityEngine;

// A little songbird in the treetops. It sings now and then (each song gently lights up the tree around it),
// looks about, and every so often flutters off to another tree. It keeps quiet in the rain, and the birds
// all start up again when the rain stops.
public class Bird : MonoBehaviour
{
    const float SongGapMin = 5f, SongGapMax = 14f;
    const float MoveGapMin = 30f, MoveGapMax = 90f;
    const float FlySpeed = 5f;
    const float SongGlowVolume = 0.55f, DoveGlowVolume = 0.65f;  // ~6.6 m / 7.8 m of glow while singing: lights up the whole tree
    const float GlowWithin = 45f;              // don't bother lighting up birds this far away

    static Mesh blob;
    EchoGame game;
    int species;
    Transform model, head, wingL, wingR;
    Vector3 from, to;
    float flyT, flyDur, nextSong, nextMove, nextFlutter, nextLook, headYaw, targetHeadYaw;
    bool flying;
    public int songs;
    public bool Flying => flying;

    public void Init(EchoGame g, int sp, Material mat, Vector3 perch)
    {
        game = g;
        species = sp;
        gameObject.layer = 1;
        transform.position = perch;
        transform.rotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
        if (blob == null)
            blob = ProcMesh.SmoothLoft(new[] { new Vector3(0, 0, -1), new Vector3(0, 0, 0), new Vector3(0, 0, 1) },
                                       new[] { new Vector2(0.8f, 0.8f), new Vector2(1, 1), new Vector2(0.7f, 0.7f) }, 3, 10);
        float size = sp == 4 ? 1.35f : 1f;   // doves are bigger
        model = new GameObject("model").transform;
        model.SetParent(transform, false);
        model.localScale = Vector3.one * size;
        Part(model, new Vector3(0, 0.05f, 0), new Vector3(0.05f, 0.045f, 0.075f), mat);                       // body
        head = Part(model, new Vector3(0, 0.1f, 0.06f), new Vector3(0.033f, 0.033f, 0.035f), mat);             // head
        Part(head, new Vector3(0, -0.1f, 1.1f), new Vector3(0.25f, 0.2f, 0.5f), mat);                           // beak (relative to head)
        var tail = Part(model, new Vector3(0, 0.06f, -0.1f), new Vector3(0.025f, 0.006f, 0.05f), mat);
        tail.localRotation = Quaternion.Euler(-15, 0, 0);
        wingL = Wing(-1, mat);
        wingR = Wing(1, mat);
        nextSong = Time.time + Random.Range(1f, 10f);
        nextMove = Time.time + Random.Range(MoveGapMin, MoveGapMax);
    }

    Transform Part(Transform parent, Vector3 pos, Vector3 scale, Material mat)
    {
        var t = ProcMesh.Show("part", parent, blob, mat, 1, pos);
        t.localScale = scale;
        return t;
    }

    Transform Wing(float side, Material mat)
    {
        var pivot = new GameObject("wing").transform;
        pivot.SetParent(model, false);
        pivot.localPosition = new Vector3(side * 0.035f, 0.07f, 0.005f);
        Part(pivot, new Vector3(side * 0.04f, 0, -0.01f), new Vector3(0.045f, 0.006f, 0.04f), mat);
        return pivot;
    }

    /// Sing again soon (after the rain).
    public void Chorus() => nextSong = Time.time + Random.Range(0.5f, 5f);

    public void SingNow() => nextSong = 0f;

    void Update()
    {
        if (flying) { Fly(); return; }

        // Look about
        if (Time.time >= nextLook) { targetHeadYaw = Random.Range(-60f, 60f); nextLook = Time.time + Random.Range(0.6f, 2.5f); }
        headYaw = Mathf.MoveTowards(headYaw, targetHeadYaw, 400f * Time.deltaTime);
        head.localRotation = Quaternion.Euler(0, headYaw, 0);
        wingL.localRotation = Quaternion.Euler(0, 0, 8);
        wingR.localRotation = Quaternion.Euler(0, 0, -8);

        if (!game.Raining && Time.time >= nextSong) Sing();
        if (Time.time >= nextMove) FlyTo(game.RandomPerch(transform.position, 28f));
    }

    void Sing()
    {
        var clips = MeadowSounds.Songs[species];
        var clip = clips[Random.Range(0, clips.Length)];
        float d = Vector3.Distance(transform.position, game.PlayerHead);
        game.PlaySfx(clip, transform.position, species == 4 ? .32f : .42f, .035f, .87f + species*.055f, d < 6f);
        songs++;
        game.birdSongs++;
        if (d < GlowWithin) StartCoroutine(SongGlow(clip.length));
        nextSong = Time.time + clip.length + Random.Range(SongGapMin, SongGapMax);
    }

    IEnumerator SongGlow(float len)
    {
        for (float t = 0; t < len; t += 0.3f)
        {
            game.MakeSound(transform.position + Vector3.up * 0.06f, species == 4 ? DoveGlowVolume : SongGlowVolume, 1.0f, 1.8f, false, false);
            yield return new WaitForSeconds(0.3f);
        }
    }

    public void FlyTo(Vector3 target)
    {
        from = transform.position;
        to = target;
        flyT = 0f;
        flyDur = Mathf.Max(1.2f, Vector3.Distance(from, to) / FlySpeed);
        flying = true;
        float d = Vector3.Distance(from, game.PlayerHead);
        if (d < 20f) game.PlaySfx(MeadowSounds.Flutter, from, 0.35f, 0.1f, 1f, false);
    }

    void Fly()
    {
        flyT += Time.deltaTime / flyDur;
        float u = Mathf.Clamp01(flyT);
        Vector3 ctrl = (from + to) / 2 + Vector3.up * (1.5f + Vector3.Distance(from, to) * 0.15f);
        Vector3 p = (1 - u) * (1 - u) * from + 2 * (1 - u) * u * ctrl + u * u * to;
        Vector3 dir = p - transform.position; dir.y = 0;
        if (dir.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), Time.deltaTime * 8f);
        transform.position = p;
        float flap = Mathf.Sin(Time.time * 2 * Mathf.PI * 11f) * 60f;
        wingL.localRotation = Quaternion.Euler(0, 0, flap);
        wingR.localRotation = Quaternion.Euler(0, 0, -flap);

        // A faint shimmer of wingbeats
        if (Time.time >= nextFlutter && Vector3.Distance(p, game.PlayerHead) < 30f)
        {
            nextFlutter = Time.time + 0.3f;
            game.MakeSound(p, 0.05f, 0.6f, 1.0f, false, false);
        }
        if (u >= 1f)
        {
            flying = false;
            nextMove = Time.time + Random.Range(MoveGapMin, MoveGapMax);
            nextSong = Mathf.Max(nextSong, Time.time + Random.Range(1.5f, 4f));
        }
    }
}
