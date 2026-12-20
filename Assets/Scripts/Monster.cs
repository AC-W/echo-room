using System.Collections.Generic;
using UnityEngine;

// The thing in the bedroom corner. It is blind, like you, and hunts by sound.
//  - It HEARS every sound in the house (your voice, steps, bumps, throws, the cat, the radio), further in
//    the open, much less through walls, and runs to where it came from.
//  - It checks each noise once: after it has been to a spot it ignores sounds from there for a while and
//    listens for something else.
//  - The longer it runs toward a sound, the harder it "breathes": audible pulses that light the room (and objects
//    around it) up, bigger and quicker the more worked up it is. Watch for them.
//  - It opens doors, shoves furniture aside, and stoops under door frames.
//  - It can't echolocate: if you stay silent, it can walk right past you (it only catches you by touch).
public partial class Monster : MonoBehaviour
{
    const int Layer = Cat.Layer;
    const float WanderSpeed = 0.6f, StalkSpeed = 0.8f, RunSpeed = 2.05f, TurnSpeed = 170f;
    const float WakeAfter = 25f;               // stands in its corner this long at the start (unless woken by noise)
    const float HearingFactor = 1.85f;          // hears a sound out to 1.85x the distance the sound lights up
    const float WallMuffle = 0.45f;            // ...but less than half as far through a wall
    const float CheckedRadius = 2.5f, CheckedFor = 7f;   // a spot it has checked: sounds within 2.5 m are ignored for 7 s
    const float SameSourceRadius = 1.5f;       // more noise near where it's already heading = the same source
    const float BuildUp = 1f / 7f, CalmDown = 1f / 6f;    // breathing: all-out panting after ~7 s of running
    const float BreathWaveCalm = 0.1f, BreathWavePanting = 0.42f;    // pulses only once it's worked up: 1.2 m .. 5 m around it
    const float PulseFrom = 0.35f;             // below this (walking about, standing) it gives off no pulses at all
    const float CatchDistance = 0.85f;
    const float StepVolume = 0.06f, StrideLength = 0.8f;   // its steps barely show
    const int CreatureMask = (1 << 1) | (1 << 2) | (1 << Layer);   // balls, player/held things, creatures
    const int AvoidMask = ~CreatureMask;
    const int SightMask = ~CreatureMask;

    enum State { Dormant, Wander, Investigate, Search, OpenDoor, Bait, Flank }

    // Stats for the self-test
    public int doorsOpened, heard, investigated, ignoredChecked, breaths, stoops;
    public float travelled, peakBreath;
    public float BreathLevel => breath;
    public string Status => $"{state}" + (state == State.Investigate ? $" → {Vector3.Distance(transform.position, goal):0.0} m to go" : "") + $", breathing {breath * 100f:0}%";
    public string Debug => $"at {transform.position}, next {(path != null && path.Count > 0 ? path[0].p.ToString() + (path[0].door != null ? " (door)" : "") : "-")}, {(path != null ? path.Count : 0)} waypoints, stuck {stuckCount}";
    public bool IsAwake => state != State.Dormant;

    EchoGame game;
    CharacterController cc;
    Transform model, upper, headT;
    float duck;                                 // 0 upright .. 1 folded over at the hips (doorways are 2.1 m, it is 2.15 m)

    State state = State.Dormant, resumeState;
    float stateTime, stateLength, wakeAt;
    List<EchoGame.Waypoint> path;
    Vector3 goal, home, homeFwd;
    float goalLoudness, fallSpeed, strideDist, gait, moveSpeed, breath, nextBreath;
    Vector3 checkPos; float nextStuckCheck; int stuckCount; Vector3 detourDir; float detourUntil;
    readonly List<Vector4> checkedSpots = new List<Vector4>();   // xyz = where, w = ignored until

    // ------------------------------------------------------------------ setup

    public void Init(EchoGame g, Material mat)
    {
        game = g;
        cc = GetComponent<CharacterController>();
        gameObject.layer = Layer;
        home = transform.position;
        homeFwd = transform.forward;
        receivers = FindObjectsByType<Radio>();
        wakeAt = Time.time + WakeAfter;
        if (EchoGame.Mode == EchoGame.WeddingMode) BuildBride(mat);
        else if (EchoGame.Mode == "house") BuildTenant(mat);
        else BuildBody(mat);
    }

    float rushUntil, flankCooldown;
    bool imitate;
    public int flanks, imitations;
    public Vector3 LastHeard => lastNoise;

    // A solitary distant call is a chance to cut off an exit. The room and
    // approach vector come from the sound alone, including thrown decoys.
    bool TryFlank(Vector3 pos)
    {
        if (Time.time < flankCooldown || Flat(pos-transform.position).magnitude < 4.5f) return false;
        int room = game.RoomAt(pos);
        float best = float.MaxValue;
        Vector3 hide = default;
        foreach (var link in game.doorLinks)
        {
            if (link.a != room && link.b != room) continue;
            Vector3 inward = link.a == room ? -link.normal : link.normal;
            Vector3 side = Vector3.Cross(Vector3.up,inward);
            foreach (float sign in new[] {-1f,1f})
            {
                Vector3 spot = link.center + inward*.9f + sign*side*.86f;
                spot.y = .05f;
                float range = Flat(spot-pos).magnitude;
                if (range < 1.35f || range > 8 || game.RoomAt(spot)!=room) continue;
                if (Physics.CheckCapsule(spot+Vector3.up*.35f,spot+Vector3.up*1.45f,.29f,AvoidMask)) continue;
                float cost = Flat(spot-transform.position).magnitude + .45f*range;
                if (cost < best) { hide=spot; best=cost; }
            }
        }
        if (best==float.MaxValue) return false;
        var route = game.PlanPath(transform.position,hide,true);
        if (route == null) return false;
        path=route;
        goal=hide;
        flankCooldown=Time.time+14;
        flanks++;
        Enter(State.Flank,12);
        return true;
    }

    Radio[] receivers;
    Vector3 lastNoise, previousStep;
    float lastHeard = -100, answerGap = .45f;
    int taps;
    public int predictions, replies, radiosCut;
    public bool Hunting => state == State.Investigate || (state == State.OpenDoor && resumeState == State.Investigate);
    public bool Waiting => state == State.Bait;

    // Two consecutive displacements in the same direction suggest a moving
    // source. Predict from those samples alone. Turning or stopping fools it.
    Vector3 Track(Vector3 pos)
    {
        float gap = Time.time - lastHeard;
        Vector3 step = Flat(pos - lastNoise);
        Vector3 lead = Vector3.zero;
        if (gap > .14f && gap < 2.5f && step.magnitude > .21f && step.magnitude < 2.8f)
        {
            answerGap = Mathf.Clamp(gap, .29f, .92f);
            if (Vector3.Dot(previousStep.normalized, step.normalized) > .45f)
            {
                lead = Vector3.ClampMagnitude((step + previousStep) * (.85f / gap), 2.3f);
                Vector3 shoulder = pos + Vector3.up * .6f;
                if (Physics.SphereCast(shoulder,.26f,lead.normalized,out var hit,lead.magnitude,AvoidMask))
                    lead = lead.normalized * Mathf.Max(0,hit.distance - .12f);
                if (lead.magnitude > .2f) predictions++;
            }
            previousStep = step;
        }
        else previousStep = Vector3.zero;
        lastNoise = pos;
        lastHeard = Time.time;
        return pos + lead;
    }

    void LayTrap()
    {
        imitate = state == State.Flank || investigated % 2 == 1;
        checkedSpots.Add(new Vector4(lastNoise.x,lastNoise.y,lastNoise.z,Time.time + CheckedFor));
        investigated++;
        goalLoudness = 0;
        taps = 0;
        foreach (var radio in receivers)
        {
            if (!radio || Vector3.Distance(radio.transform.position,transform.position + Vector3.up*.8f) > 1.65f) continue;
            Vector3 hand = transform.position + Vector3.up * 1.25f;
            Vector3 toRadio = radio.transform.position - hand;
            // The receiver itself can be the first collider hit.
            if (Physics.Raycast(hand, toRadio.normalized, out var hit, toRadio.magnitude, SightMask,
                QueryTriggerInteraction.Ignore) && hit.collider.GetComponentInParent<Radio>() != radio) continue;
            if (!radio.CutPower()) continue;
            radiosCut++;
            game.PlaySfx(MonsterVoice.Cut,radio.transform.position,.68f);
            game.MakeSound(radio.transform.position,.28f,1,1.2f,true,false,true);
        }
        Enter(State.Bait, 4.6f);
    }

    void Answer()
    {
        if (imitate && taps==0 && stateTime>.54f)
        {
            game.PlaySfx(bride ? game.Lament : tenant ? whispers[3] : MonsterVoice.Borrowed,headT.position,.71f,.02f);
            game.MakeSound(headT.position,.47f,.9f,1.8f,true,false,true);
            imitations++;
            taps=2;
        }
        // Return two knocks at the cadence of the last trail, then hold still.
        if (taps < 2 && stateTime >= .72f + taps * answerGap)
        {
            var at = headT.position;
            game.PlaySfx(MonsterVoice.Answer,at,.64f,.015f,taps == 0 ? .91f : .73f);
            game.MakeSound(at,.31f,.86f,1.45f,true,false,true);
            taps++;
            replies++;
        }
        if (stateTime > stateLength) PickWander();
    }

    // ------------------------------------------------------------------ senses

    /// A sound happened somewhere in the house.
    public void Hear(Vector3 pos, float volume)
    {
        if (game.PlayerCaught || !enabled || (bride && game.BrideCalling)) return;
        Vector3 ear = headT.position;
        float d = Vector3.Distance(pos, ear);
        float radius = EchoGame.SoundRange * volume * HearingFactor * (Waiting ? 1.85f : 1);
        if (d > radius) return;
        if (d > radius * WallMuffle && Blocked(pos + Vector3.up * 0.1f, ear)) return;
        float loudness = volume * (1f - d / radius);

        // Already been there: it wants a different sound
        if (AlreadyChecked(pos) && !(Waiting && stateTime > .58f && volume > .09f)) { ignoredChecked++; return; }

        if (state == State.Dormant) wakeAt = 0f;
        // While circling, update the trail without snapping to every pulse.
        if (state==State.Flank && Flat(pos-lastNoise).magnitude < SameSourceRadius && volume<.88f)
        {
            Track(pos);
            return;
        }
        bool busy = state == State.Investigate || state == State.OpenDoor;
        if (busy && Flat(pos - lastNoise).magnitude < SameSourceRadius)
        {
            // Same source still making noise: home in on it
            goal = Track(pos);
            goalLoudness = Mathf.Max(goalLoudness, loudness);
            if (state == State.Investigate) Replan();
            return;
        }
        if (busy && loudness < goalLoudness * 0.7f) return;   // keeps going after the louder lead

        bool answering = Waiting;
        bool firstCall = !busy && !answering && state != State.Flank && Time.time-lastHeard > 3;
        if (answering)
        {
            rushUntil=Time.time+2.45f;
            game.PlaySfx(MonsterVoice.Skitter,headT.position,.68f);
            previousStep=Vector3.zero;
        }
        game.Accent(answering ? .95f : .49f);
        heard++;
        goal = Track(pos);
        goalLoudness = loudness;
        if (firstCall && TryFlank(pos)) return;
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

    /// Its breathing quickens the longer it runs; every breath is a visible pulse around it,
    /// bigger and more frequent the more worked up it is.
    void Breathe(float dt)
    {
        bool running = state == State.Investigate || (state == State.OpenDoor && resumeState == State.Investigate);
        float target = running ? 1f : state == State.Wander ? 0.15f : 0f;
        breath = Mathf.MoveTowards(breath, target, dt * (target > breath ? BuildUp : CalmDown));
        peakBreath = Mathf.Max(peakBreath, breath);
        if (Waiting || Time.time < nextBreath) return;
        if (breath < PulseFrom) { nextBreath = Time.time + 0.5f; return; }

        Vector3 mouth = headT.position + headT.forward * 0.12f;
        var intake = bride ? game.Lament : tenant ? whispers[breaths%3] : MonsterVoice.Intakes[breaths % 3];
        game.PlaySfx(intake,mouth,.36f + .32f*breath,.06f,.74f + .38f*breath);
        game.MakeSound(mouth, Mathf.Lerp(BreathWaveCalm, BreathWavePanting, (breath - PulseFrom) / (1f - PulseFrom)), 0.7f, -1f, true, false, true);
        breaths++;
        nextBreath = Time.time + Mathf.Lerp(4.1f, 1.87f, breath) * Random.Range(0.9f, 1.1f);
    }

    // ------------------------------------------------------------------ public

    public void Wake() => wakeAt = 0f;

    /// For tests: put it somewhere, awake and calm.
    public void PlaceAt(Vector3 p, float yawDeg)
    {
        cc.enabled = false;
        transform.SetPositionAndRotation(p, Quaternion.Euler(0, yawDeg, 0));
        cc.enabled = true;
        path = null; breath = 0f; moveSpeed = 0; detourUntil = 0;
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
        moveSpeed = 0; detourUntil = 0;
        state = State.Dormant;
        wakeAt = Time.time + 15f;
        goalLoudness = 0f;
        breath = 0f;
        rushUntil=flankCooldown=0;
        lastHeard = -100;
        previousStep = Vector3.zero;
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
        if (game.PlayerCaught) return;
        float dt = Time.deltaTime;
        if (bride && game.BrideCalling) { AnimateBride(dt); return; }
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

            case State.Flank:
                speed = 1.48f;
                wish = Follow(.45f);
                if (state==State.Flank && (path==null || path.Count==0 || stateTime>stateLength)) LayTrap();
                break;

            case State.Investigate:
                speed = Time.time < rushUntil ? 3.45f : Mathf.Lerp(StalkSpeed, RunSpeed, breath);   // the more worked up, the faster
                wish = Follow(0.5f);
                if (path == null || path.Count == 0 || stateTime > stateLength)
                {
                    LayTrap();
                }
                break;

            case State.Bait:
                Face(lastNoise-transform.position,dt);
                Answer();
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
        if (bride) AnimateBride(dt);
        else if (tenant) AnimateTenant(dt);
        else Animate(dt);

        // Player contact is handled only by the two collision callbacks.
        // Never sample the listener position when deciding where to move.

        // Caught the cat? It doesn't survive.
        var cat = game.TheCat;
        if (cat != null && !cat.Dead && state != State.Dormant)
        {
            Vector3 off = cat.transform.position - transform.position; off.y = 0;
            if (off.magnitude < CatchDistance) cat.Kill();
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
                    game.Accent(.78f);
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
            game.PlaySfx(bride ? game.Silk : state==State.Flank || Hunting ? MonsterVoice.Skitter : MonsterVoice.Drag,
                foot, state==State.Flank ? .26f : .64f, .12f, .79f + breath*.24f);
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
        var hitCat = hit.collider.GetComponent<Cat>();
        if (hitCat != null)
        {
            if (state != State.Dormant) hitCat.Kill();
            return;
        }
        if (hit.rigidbody == null || hit.rigidbody.isKinematic || hit.normal.y > 0.5f) return;
        Vector3 d = hit.moveDirection; d.y = 0;
        if (d.sqrMagnitude < 1e-4f) return;
        hit.rigidbody.AddForceAtPosition(d.normalized * 260f * (Time.deltaTime / Time.fixedDeltaTime), hit.point, ForceMode.Force);
    }

}
