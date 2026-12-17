using System.Collections.Generic;
using UnityEngine;

// The thing in the bedroom corner. It is blind, like you, and hunts by sound.
//  - It HEARS every sound in the house (your voice, steps, bumps, throws, the cat, the radio), further in
//    the open, much less through walls, and runs to where it came from.
//  - It checks each noise once: after it has been to a spot it ignores sounds from there for a while and
//    listens for something else.
//  - The longer it runs toward a sound, the harder it "breathes": silent pulses that light it (and the room
//    around it) up, bigger and quicker the more worked up it is. Watch for them.
//  - It opens doors, shoves furniture aside, and stoops under door frames.
public class Monster : MonoBehaviour
{
    const int Layer = Cat.Layer;
    const float WanderSpeed = 0.6f, StalkSpeed = 0.8f, RunSpeed = 1.6f, TurnSpeed = 170f;
    const float WakeAfter = 25f;               // stands in its corner this long at the start (unless woken by noise)
    const float HearingFactor = 1.4f;          // hears a sound out to 1.4x the distance the sound lights up
    const float WallMuffle = 0.45f;            // ...but less than half as far through a wall
    const float CheckedRadius = 2.5f, CheckedFor = 40f;   // a spot it has checked: sounds within 2.5 m are ignored for 40 s
    const float SameSourceRadius = 1.5f;       // more noise near where it's already heading = the same source
    const float BuildUp = 1f / 7f, CalmDown = 1f / 6f;    // breathing: all-out panting after ~7 s of running
    const float BreathWaveCalm = 0.1f, BreathWavePanting = 0.42f;    // pulses only once it's worked up: 1.2 m .. 5 m around it
    const float PulseFrom = 0.35f;             // below this (walking about, standing) it gives off no pulses at all
    const float ClickRange = 7f;               // closer than this, it clicks to find you...
    const float ClickIntervalFar = 1.4f, ClickIntervalNear = 0.22f;   // ...faster the closer it is
    const float ClickVolume = 0.16f;           // each click lights ~2 m around its head
    const float CatchDistance = 0.85f;
    const float StepVolume = 0.06f, StrideLength = 0.8f;   // its steps barely show
    const int CreatureMask = (1 << 1) | (1 << 2) | (1 << Layer);   // balls, player/held things, creatures
    const int AvoidMask = ~CreatureMask;
    const int SightMask = ~CreatureMask;

    enum State { Dormant, Wander, Investigate, Search, OpenDoor }

    // Stats for the self-test
    public int doorsOpened, heard, investigated, ignoredChecked, breaths, stoops, clicks, locatedYou;
    public float travelled, peakBreath;
    public float BreathLevel => breath;
    public string Status => $"{state}" + (state == State.Investigate ? $" → {Vector3.Distance(transform.position, goal):0.0} m to go" : "") + $", breathing {breath * 100f:0}%";
    public string Debug => $"at {transform.position}, next {(path != null && path.Count > 0 ? path[0].p.ToString() + (path[0].door != null ? " (door)" : "") : "-")}, {(path != null ? path.Count : 0)} waypoints, stuck {stuckCount}";
    public bool IsAwake => state != State.Dormant;
    public AudioClip ScreamClip => scream;

    EchoGame game;
    CharacterController cc;
    Transform model, upper, headT;
    float duck;                                 // 0 upright .. 1 folded over at the hips (doorways are 2.1 m, it is 2.15 m)
    Transform[] arms, legs;
    State state = State.Dormant, resumeState;
    float stateTime, stateLength, wakeAt;
    List<EchoGame.Waypoint> path;
    Vector3 goal, home, homeFwd;
    float goalLoudness, fallSpeed, strideDist, gait, moveSpeed, breath, nextBreath;
    Vector3 checkPos; float nextStuckCheck; int stuckCount; Vector3 detourDir; float detourUntil;
    readonly List<Vector4> checkedSpots = new List<Vector4>();   // xyz = where, w = ignored until
    AudioClip scream;
    AudioClip[] clickClips;
    float nextClick;

    // ------------------------------------------------------------------ setup

    public void Init(EchoGame g, Material mat)
    {
        game = g;
        cc = GetComponent<CharacterController>();
        gameObject.layer = Layer;
        home = transform.position;
        homeFwd = transform.forward;
        scream = MonsterVoice.Scream();
        clickClips = new[] { MonsterVoice.Click(0), MonsterVoice.Click(1), MonsterVoice.Click(2) };
        wakeAt = Time.time + WakeAfter;
        BuildBody(mat);
    }

    static Vector2 R(float w, float h) => new Vector2(w, h);

    void BuildBody(Material mat)
    {
        model = new GameObject("model").transform;
        model.SetParent(transform, false);

        // Hunched, too-thin torso
        var torso = ProcMesh.SmoothLoft(
            new[] { new Vector3(0, 0.98f, 0), new Vector3(0, 1.18f, 0.01f), new Vector3(0, 1.42f, 0.04f), new Vector3(0, 1.58f, 0.08f), new Vector3(0, 1.66f, 0.12f), new Vector3(0, 1.76f, 0.16f), new Vector3(0, 1.84f, 0.2f) },
            new[] { R(0.13f, 0.09f), R(0.095f, 0.065f), R(0.16f, 0.1f), R(0.19f, 0.1f), R(0.17f, 0.08f), R(0.045f, 0.045f), R(0.04f, 0.04f) });
        upper = new GameObject("upper").transform;
        upper.SetParent(model, false);
        upper.localPosition = new Vector3(0, 1.0f, 0);
        ProcMesh.Show("torso", upper, torso, mat, Layer, new Vector3(0, -1.0f, 0));

        // Long, faceless head
        headT = new GameObject("head").transform;
        headT.SetParent(upper, false);
        headT.localPosition = new Vector3(0, 0.86f, 0.21f);
        var skull = ProcMesh.SmoothLoft(
            new[] { new Vector3(0, -0.03f, -0.02f), new Vector3(0, 0.05f, 0f), new Vector3(0, 0.14f, 0.03f), new Vector3(0, 0.24f, 0.03f), new Vector3(0, 0.3f, 0f) },
            new[] { R(0.04f, 0.04f), R(0.075f, 0.07f), R(0.085f, 0.08f), R(0.07f, 0.07f), R(0.035f, 0.035f) });
        ProcMesh.Show("skull", headT, skull, mat, Layer);

        arms = new Transform[2];
        legs = new Transform[2];
        for (int i = 0; i < 2; i++)
        {
            float s = i == 0 ? -1f : 1f;
            // Arms hang almost to the knees, with long fingers
            arms[i] = new GameObject("arm").transform;
            arms[i].SetParent(upper, false);
            arms[i].localPosition = new Vector3(s * 0.2f, 0.62f, 0.1f);
            ProcMesh.Show("arm", arms[i], ProcMesh.SmoothLoft(
                new[] { Vector3.zero, new Vector3(s * 0.04f, -0.4f, 0.02f), new Vector3(s * 0.06f, -0.8f, 0.05f), new Vector3(s * 0.065f, -0.87f, 0.06f), new Vector3(s * 0.07f, -1.03f, 0.07f) },
                new[] { R(0.045f, 0.045f), R(0.032f, 0.032f), R(0.023f, 0.021f), R(0.035f, 0.014f), R(0.02f, 0.007f) }, 4, 10), mat, Layer);

            legs[i] = new GameObject("leg").transform;
            legs[i].SetParent(model, false);
            legs[i].localPosition = new Vector3(s * 0.1f, 1.0f, 0);
            ProcMesh.Show("leg", legs[i], ProcMesh.SmoothLoft(
                new[] { Vector3.zero, new Vector3(s * 0.01f, -0.47f, 0.05f), new Vector3(s * 0.01f, -0.93f, -0.02f), new Vector3(s * 0.01f, -0.965f, 0.12f), new Vector3(s * 0.01f, -0.972f, 0.2f) },
                new[] { R(0.065f, 0.065f), R(0.045f, 0.045f), R(0.03f, 0.03f), R(0.035f, 0.014f), R(0.02f, 0.008f) }, 4, 10), mat, Layer);
        }
    }

    // ------------------------------------------------------------------ senses

    /// A sound happened somewhere in the house.
    public void Hear(Vector3 pos, float volume)
    {
        if (game.PlayerCaught || !enabled) return;
        Vector3 ear = headT.position;
        float d = Vector3.Distance(pos, ear);
        float radius = EchoGame.SoundRange * volume * HearingFactor;
        if (d > radius) return;
        if (d > radius * WallMuffle && Blocked(pos + Vector3.up * 0.1f, ear)) return;
        float loudness = volume * (1f - d / radius);

        // Already been there: it wants a different sound
        if (AlreadyChecked(pos)) { ignoredChecked++; return; }

        if (state == State.Dormant) wakeAt = 0f;
        bool busy = state == State.Investigate || state == State.OpenDoor;
        if (busy && Flat(pos - goal).magnitude < SameSourceRadius)
        {
            // Same source still making noise: home in on it
            goal = pos;
            goalLoudness = Mathf.Max(goalLoudness, loudness);
            if (state == State.Investigate) Replan();
            return;
        }
        if (busy && loudness < goalLoudness * 0.7f) return;   // keeps going after the louder lead

        heard++;
        goal = pos;
        goalLoudness = loudness;
        if (state == State.OpenDoor) { resumeState = State.Investigate; return; }   // finishes opening first
        Replan();
        if (path != null && state != State.Investigate) Enter(State.Investigate, 40f);
    }

    static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

    bool AlreadyChecked(Vector3 pos)
    {
        for (int i = checkedSpots.Count - 1; i >= 0; i--)
        {
            var s = checkedSpots[i];
            if (Time.time > s.w) { checkedSpots.RemoveAt(i); continue; }
            if (Flat(pos - (Vector3)s).magnitude < CheckedRadius) return true;
        }
        return false;
    }

    void Replan()
    {
        var p = game.PlanPath(transform.position, goal, true);
        if (p != null) path = p;
    }

    bool Blocked(Vector3 a, Vector3 b)
    {
        // Walls, closed doors and big furniture muffle; small things and open doors (sound goes round them) don't
        Vector3 dir = (b - a).normalized;
        float left = Vector3.Distance(a, b);
        for (int i = 0; i < 6; i++)
        {
            if (!Physics.Raycast(a, dir, out var hit, left, SightMask, QueryTriggerInteraction.Ignore)) return false;
            var door = hit.collider.GetComponentInParent<Door>();
            var rb = hit.collider.attachedRigidbody;
            if (door != null ? !door.IsOpen : rb == null || rb.isKinematic || rb.mass > 30f) return true;
            // Step past whatever didn't count and keep looking
            float step = hit.distance + 0.06f;
            a += dir * step;
            left -= step;
            if (left <= 0f) return false;
        }
        return false;
    }

    // ------------------------------------------------------------------ breathing

    /// Its "breathing" (silent) quickens the longer it runs; every breath is a visible pulse around it,
    /// bigger and more frequent the more worked up it is.
    void Breathe(float dt)
    {
        bool running = state == State.Investigate || (state == State.OpenDoor && resumeState == State.Investigate);
        float target = running ? 1f : state == State.Wander ? 0.15f : 0f;
        breath = Mathf.MoveTowards(breath, target, dt * (target > breath ? BuildUp : CalmDown));
        peakBreath = Mathf.Max(peakBreath, breath);
        if (Time.time < nextBreath) return;
        if (breath < PulseFrom) { nextBreath = Time.time + 0.5f; return; }

        Vector3 mouth = headT.position + headT.forward * 0.12f;
        game.MakeSound(mouth, Mathf.Lerp(BreathWaveCalm, BreathWavePanting, (breath - PulseFrom) / (1f - PulseFrom)), 0.7f, -1f, true, false, true);
        breaths++;
        nextBreath = Time.time + Mathf.Lerp(3.6f, 0.55f, breath) * Random.Range(0.9f, 1.1f);
    }

    // ------------------------------------------------------------------ clicking

    /// When you're close, it clicks, faster the closer you are, and each click that reaches you
    /// (nothing solid in between) tells it exactly where you are.
    void Click()
    {
        if (state == State.Dormant || game.PlayerCaught || game.PlayerBody == null) return;
        Vector3 mouth = headT.position + headT.forward * 0.12f;
        float d = Vector3.Distance(mouth, game.PlayerHead);
        if (d > ClickRange || Time.time < nextClick) return;

        float k = Mathf.InverseLerp(1f, ClickRange, d);
        nextClick = Time.time + Mathf.Lerp(ClickIntervalNear, ClickIntervalFar, k) * Random.Range(0.85f, 1.15f);
        // A click (sometimes a quick double click); doesn't shut the mic: it's too short to set it off
        game.PlaySfx(clickClips[Random.Range(0, clickClips.Length)], mouth, 0.85f, 0.08f, 1f, false);
        game.MakeSound(mouth, ClickVolume, 0.6f, -1f, true, false, true);
        clicks++;

        if (!Blocked(mouth, game.PlayerHead))
        {
            locatedYou++;
            goal = game.PlayerBody.position;
            goalLoudness = 1f;
            if (state == State.OpenDoor) { resumeState = State.Investigate; return; }
            Replan();
            if (path != null && state != State.Investigate) Enter(State.Investigate, 40f);
        }
    }

    // ------------------------------------------------------------------ public

    public void Wake() => wakeAt = 0f;

    /// For tests: put it somewhere, awake and calm.
    public void PlaceAt(Vector3 p, float yawDeg)
    {
        cc.enabled = false;
        transform.SetPositionAndRotation(p, Quaternion.Euler(0, yawDeg, 0));
        cc.enabled = true;
        path = null; breath = 0f;
        Enter(State.Search, 1.5f);
    }

    /// You walked straight into it.
    public void Touched()
    {
        if (state == State.Dormant) { wakeAt = 0f; return; }
        game.Caught();
    }

    /// After it catches you: back to its corner, asleep for a while.
    public void ResetToCorner()
    {
        cc.enabled = false;
        transform.position = home;
        transform.rotation = Quaternion.LookRotation(homeFwd);
        cc.enabled = true;
        path = null;
        state = State.Dormant;
        wakeAt = Time.time + 15f;
        goalLoudness = 0f;
        breath = 0f;
        checkedSpots.Clear();
    }

    // ------------------------------------------------------------------ brain

    void Enter(State s, float length = 999f)
    {
        state = s; stateTime = 0f; stateLength = length;
        stuckCount = 0; checkPos = transform.position; nextStuckCheck = Time.time + 0.8f;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        stateTime += dt;
        goalLoudness *= Mathf.Exp(-dt / 6f);   // an old lead fades, so newer sounds can pull it away
        Vector3 wish = Vector3.zero;
        float speed = 0f;

        switch (state)
        {
            case State.Dormant:
                if (Time.time >= wakeAt) Enter(State.Search, 3f);
                break;

            case State.Wander:
                speed = WanderSpeed;
                wish = Follow(0.4f);
                if (path == null || path.Count == 0 || stateTime > stateLength) PickWander();
                break;

            case State.Investigate:
                speed = Mathf.Lerp(StalkSpeed, RunSpeed, breath);   // the more worked up, the faster
                wish = Follow(0.5f);
                if (path == null || path.Count == 0 || stateTime > stateLength)
                {
                    // Got there: this spot is done; stand and listen for something else
                    checkedSpots.Add(new Vector4(goal.x, goal.y, goal.z, Time.time + CheckedFor));
                    investigated++;
                    goalLoudness = 0f;
                    Enter(State.Search, Random.Range(2.5f, 4f));
                }
                break;

            case State.Search:
                // Stand still, head cocked, listening
                if (stateTime > stateLength) PickWander();
                break;

            case State.OpenDoor:
                if (stateTime > stateLength)
                {
                    Enter(resumeState, 40f);
                    if (state == State.Investigate) Replan();
                }
                break;
        }

        Move(wish, speed, dt);
        Breathe(dt);
        Click();
        Animate(dt);

        // Caught you?
        var player = game.PlayerBody;
        if (player != null && state != State.Dormant && !game.PlayerCaught)
        {
            Vector3 off = player.position - transform.position; off.y = 0;
            if (off.magnitude < CatchDistance) game.Caught();
        }
    }

    void PickWander()
    {
        var rooms = game.rooms;
        int r = Random.Range(0, rooms.Count);
        var p = game.PlanPath(transform.position, game.RandomSpotIn(r), true);
        if (p == null) { Enter(State.Search, 2f); return; }
        path = p;
        Enter(State.Wander, 40f);
    }

    Vector3 Follow(float arrive)
    {
        if (path == null) return Vector3.zero;
        while (path.Count > 0)
        {
            var w = path[0];
            // Closed door ahead: stop and open it (the creak gives it away)
            if (w.door != null && !w.door.Open && w.door.door != null)
            {
                Vector3 toDoor = w.door.center - transform.position; toDoor.y = 0;
                if (toDoor.magnitude < 1.4f && !w.door.door.IsMoving)
                {
                    w.door.door.Toggle(transform.position);
                    var knob = w.door.center + Vector3.up * 1.0f;
                    game.PlaySfx(SoundFx.Creak, knob, 0.6f, 0.05f, 0.75f);
                    game.MakeSound(knob, 0.25f, 1f, -1f, true, false, true);
                    doorsOpened++;
                    resumeState = state;
                    Enter(State.OpenDoor, 1.1f);
                    return Vector3.zero;
                }
            }
            Vector3 to = w.p - transform.position; to.y = 0;
            if (to.magnitude > (w.door != null ? 0.35f : arrive)) return to.normalized;
            path.RemoveAt(0);
        }
        return Vector3.zero;
    }

    // ------------------------------------------------------------------ body

    void Move(Vector3 wish, float speed, float dt)
    {
        Vector3 dir = Vector3.zero;
        if (wish != Vector3.zero)
        {
            dir = Time.time < detourUntil ? detourDir : Steer(wish);
            Face(dir, dt);
            speed *= Mathf.Clamp01((Vector3.Dot(transform.forward, dir) - 0.3f) / 0.5f);
        }
        else speed = 0f;
        moveSpeed = Mathf.MoveTowards(moveSpeed, speed, 2.5f * dt);

        fallSpeed = cc.isGrounded ? -1f : fallSpeed - 9.81f * dt;
        Vector3 before = transform.position;
        cc.Move((transform.forward * moveSpeed + Vector3.up * fallSpeed) * dt);
        Vector3 moved = transform.position - before; moved.y = 0;
        travelled += moved.magnitude;

        // Heavy, slow footsteps
        strideDist += moved.magnitude;
        if (strideDist >= StrideLength)
        {
            strideDist = 0f;
            Vector3 foot = transform.position + Vector3.up * 0.1f + transform.right * (Random.value < 0.5f ? -0.1f : 0.1f);
            game.PlaySfx(SoundFx.Footsteps[Random.Range(0, SoundFx.Footsteps.Length)], foot, 0.9f, 0.05f, 0.7f);
            game.MakeSound(foot, StepVolume, 0.6f, -1f, true, false, true);
        }

        if (wish != Vector3.zero && Time.time >= nextStuckCheck)
        {
            Vector3 d = transform.position - checkPos; d.y = 0;
            float expected = moveSpeed * 0.8f;
            if (expected > 0.15f && d.magnitude < expected * 0.3f)
            {
                stuckCount++;
                detourDir = Quaternion.Euler(0, (Random.value < 0.5f ? -1f : 1f) * Random.Range(60f, 110f), 0) * transform.forward;
                detourUntil = Time.time + 0.8f;
                if (stuckCount >= 4) PickWander();
            }
            else if (d.magnitude > expected * 0.6f) stuckCount = 0;
            checkPos = transform.position;
            nextStuckCheck = Time.time + 0.8f;
        }
    }

    Vector3 Steer(Vector3 wish)
    {
        Vector3 origin = transform.position + Vector3.up * 0.6f;
        foreach (float a in new[] { 0f, 25f, -25f, 50f, -50f, 80f, -80f })
        {
            Vector3 d = Quaternion.Euler(0, a, 0) * wish;
            if (!Physics.SphereCast(origin, 0.22f, d, out var hit, 0.6f, AvoidMask, QueryTriggerInteraction.Ignore)) return d;
            // Light furniture doesn't count as in the way: it just shoves it
            var rb = hit.collider.attachedRigidbody;
            if (rb != null && !rb.isKinematic && rb.mass <= 30f) return d;
        }
        return wish;
    }

    void Face(Vector3 dir, float dt)
    {
        dir.y = 0;
        if (dir.sqrMagnitude < 1e-4f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), TurnSpeed * dt);
    }

    void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (game.PlayerBody != null && hit.collider.transform == game.PlayerBody && state != State.Dormant)
        {
            game.Caught();
            return;
        }
        if (hit.rigidbody == null || hit.rigidbody.isKinematic || hit.normal.y > 0.5f) return;
        Vector3 d = hit.moveDirection; d.y = 0;
        if (d.sqrMagnitude < 1e-4f) return;
        hit.rigidbody.AddForceAtPosition(d.normalized * 260f * (Time.deltaTime / Time.fixedDeltaTime), hit.point, ForceMode.Force);
    }

    void Animate(float dt)
    {
        gait += moveSpeed * dt * 4.2f;
        float k = Mathf.Clamp01(moveSpeed / 0.6f);
        float swing = Mathf.Sin(gait) * 22f * k;
        legs[0].localRotation = Quaternion.Euler(swing, 0, 0);
        legs[1].localRotation = Quaternion.Euler(-swing, 0, 0);
        float dangle = Mathf.Sin(Time.time * 1.3f) * 3f;
        arms[0].localRotation = Quaternion.Euler(-swing * 0.4f - 6f + dangle, 0, -4f);
        arms[1].localRotation = Quaternion.Euler(swing * 0.4f - 6f - dangle, 0, 4f);

        bool listening = state == State.Search || state == State.Dormant;
        float roll = state == State.Search ? Mathf.Sin(stateTime * 0.9f) * 28f : 0f;
        float headPitch = state == State.Dormant ? 30f : breath > 0.55f ? -8f : 6f;
        headT.localRotation = Quaternion.Slerp(headT.localRotation, Quaternion.Euler(headPitch - duck * 40f, 0, roll), dt * 4f);   // face stays forward while stooped
        float lean = breath > 0.55f ? 10f : listening ? 0f : 4f;
        model.localRotation = Quaternion.Slerp(model.localRotation, Quaternion.Euler(lean, 0, 0), dt * 2f);

        // Fold over at the hips to fit under door frames (looks for anything low within reach ahead/above)
        bool low = false;
        foreach (float ahead in new[] { 0f, 0.45f, 0.9f })
        {
            Vector3 o = transform.position + transform.forward * ahead + Vector3.up * 1.2f;
            if (Physics.SphereCast(o, 0.15f, Vector3.up, out _, 1.05f, AvoidMask, QueryTriggerInteraction.Ignore)) { low = true; break; }
        }
        float was = duck;
        duck = Mathf.MoveTowards(duck, low ? 1f : 0f, dt * (low ? 2.2f : 1.0f));
        if (was < 0.9f && duck >= 0.9f) stoops++;
        float d = Mathf.SmoothStep(0f, 1f, duck);
        upper.localRotation = Quaternion.Euler(d * 52f, 0, 0);
        model.localPosition = new Vector3(0, -Mathf.Abs(Mathf.Sin(gait)) * 0.03f * k, 0);
    }
}
