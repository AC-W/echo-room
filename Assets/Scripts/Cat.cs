using System.Collections.Generic;
using UnityEngine;

// A house cat: a first test of how an NPC lives in the dark house.
// It roams between rooms (only through open doors), sits for a while, goes over to small
// objects and swats them off tables, meows now and then, and bolts if you walk into it.
// It moves almost silently: only tiny glimmers under its paws. Its meows light up the area around it.
public class Cat : MonoBehaviour
{
    public const int Layer = 4;                 // its own layer, so it can ignore the balls
    const float WalkSpeed = 0.6f, RunSpeed = 2.4f, TurnSpeed = 260f;
    const float MeowVolume = 0.3f, PawVolume = 0.03f, PawStride = 0.28f;
    const float SwatReach = 0.95f, SwatMaxHeight = 1.25f;
    const int AvoidMask = ~((1 << 1) | (1 << Layer));   // everything but balls and the cat itself

    enum State { Idle, Roam, Hunt, Swat, Flee }

    // Stats for the self-test
    public int meows, swats, roomsVisited;
    public float travelled;
    public string Status => $"{state}{(target != null ? " → " + target.displayName : "")} in the {game.rooms[game.RoomAt(transform.position)].name}";

    EchoGame game;
    CharacterController cc;
    Transform model, tailPivot, headT;
    Transform[] legs;                            // FL, FR, BL, BR pivots
    State state = State.Idle;
    float stateTime, stateLength;
    List<EchoGame.Waypoint> path;
    Prop target;
    Prop[] props;
    float nextMeow, nextHunt, fallSpeed, pawDistance, gait, pose, rear, swatDone;
    float moveSpeed;
    Vector3 checkPos; float nextStuckCheck; int stuckCount;
    Vector3 detourDir; float detourUntil;
    int lastRoom = -1;
    readonly Collider[] ballBuf = new Collider[16];

    // ------------------------------------------------------------------ setup

    public void Init(EchoGame g, Material mat)
    {
        game = g;
        cc = GetComponent<CharacterController>();
        gameObject.layer = Layer;

        // Model pivots around the hind legs, so tilting it makes the cat sit or rear up
        model = new GameObject("model").transform;
        model.SetParent(transform, false);
        model.localPosition = new Vector3(0, 0, -0.12f);
        Vector3 o = new Vector3(0, 0, 0.12f);    // offset from pivot back to the cat's centre

        // Smooth body, from the base of the tail to the top of the neck (control points: z, y, half-width, half-height)
        var body = ProcMesh.SmoothLoft(
            new[] { P(-0.215f, 0.215f), P(-0.175f, 0.215f), P(-0.10f, 0.21f), P(0f, 0.2f), P(0.10f, 0.215f), P(0.17f, 0.235f), P(0.22f, 0.27f), P(0.255f, 0.30f) },
            new[] { R(0.03f, 0.03f), R(0.075f, 0.08f), R(0.085f, 0.09f), R(0.08f, 0.09f), R(0.075f, 0.09f), R(0.065f, 0.075f), R(0.045f, 0.05f), R(0.035f, 0.04f) });
        ProcMesh.Show("body", model, body, mat, Layer, o);

        // Head: rounded skull narrowing to a small muzzle, with two thin pointed ears
        headT = new GameObject("head").transform;
        headT.SetParent(model, false);
        headT.localPosition = o + new Vector3(0, 0.31f, 0.28f);
        var skull = ProcMesh.SmoothLoft(
            new[] { new Vector3(0, 0, -0.065f), new Vector3(0, 0.005f, -0.045f), new Vector3(0, 0.005f, -0.01f), new Vector3(0, -0.002f, 0.025f), new Vector3(0, -0.012f, 0.05f), new Vector3(0, -0.016f, 0.068f) },
            new[] { R(0.02f, 0.02f), R(0.05f, 0.047f), R(0.06f, 0.054f), R(0.052f, 0.045f), R(0.034f, 0.03f), R(0.018f, 0.016f) });
        ProcMesh.Show("skull", headT, skull, mat, Layer);
        foreach (float side in new[] { -1f, 1f })
        {
            var ear = ProcMesh.SmoothLoft(
                new[] { new Vector3(side * 0.03f, 0.03f, -0.012f), new Vector3(side * 0.037f, 0.06f, -0.01f), new Vector3(side * 0.045f, 0.088f, -0.006f) },
                new[] { R(0.022f, 0.008f), R(0.013f, 0.005f), R(0.002f, 0.002f) }, 3, 8);
            ProcMesh.Show("ear", headT, ear, mat, Layer);
        }

        // Legs: slim front legs, hind legs with a thigh and a backward-bending hock. Each pivots at the top.
        legs = new Transform[4];
        var front = ProcMesh.SmoothLoft(
            new[] { new Vector3(0, 0.02f, 0), new Vector3(0, -0.08f, 0.005f), new Vector3(0, -0.17f, 0.01f), new Vector3(0, -0.19f, 0.025f), new Vector3(0, -0.195f, 0.042f) },
            new[] { R(0.03f, 0.032f), R(0.02f, 0.022f), R(0.015f, 0.016f), R(0.018f, 0.012f), R(0.011f, 0.007f) }, 3, 10);
        var hind = ProcMesh.SmoothLoft(
            new[] { new Vector3(0, 0.01f, 0), new Vector3(0, -0.07f, 0.035f), new Vector3(0, -0.13f, -0.03f), new Vector3(0, -0.185f, -0.005f), new Vector3(0, -0.195f, 0.02f), new Vector3(0, -0.198f, 0.037f) },
            new[] { R(0.042f, 0.05f), R(0.028f, 0.03f), R(0.017f, 0.017f), R(0.015f, 0.014f), R(0.018f, 0.012f), R(0.01f, 0.007f) }, 3, 10);
        Vector3[] hips = { new Vector3(-0.042f, 0.2f, 0.16f), new Vector3(0.042f, 0.2f, 0.16f), new Vector3(-0.05f, 0.2f, -0.12f), new Vector3(0.05f, 0.2f, -0.12f) };
        for (int i = 0; i < 4; i++)
        {
            legs[i] = new GameObject("leg").transform;
            legs[i].SetParent(model, false);
            legs[i].localPosition = o + hips[i];
            ProcMesh.Show("limb", legs[i], i < 2 ? front : hind, mat, Layer);
        }

        // Tail: a tapering tube re-bent every frame
        tailPivot = new GameObject("tail").transform;
        tailPivot.SetParent(model, false);
        tailPivot.localPosition = o + new Vector3(0, 0.215f, -0.2f);
        tailMesh = new Mesh { name = "tail" };
        tailMesh.MarkDynamic();
        ProcMesh.Show("tail", tailPivot, tailMesh, mat, Layer);
        BendTail(0f, 0f);
        nextMeow = Time.time + Random.Range(4f, 9f);
        nextHunt = Time.time + Random.Range(6f, 12f);
        Enter(State.Idle, Random.Range(1.5f, 3f));
    }

    void Start() => props = FindObjectsByType<Prop>(FindObjectsSortMode.None);

    static Vector3 P(float z, float y) => new Vector3(0, y, z);
    static Vector2 R(float w, float h) => new Vector2(w, h);

    Mesh tailMesh;
    readonly Vector3[] tailPts = new Vector3[7];
    readonly Vector2[] tailRadii = { R(0.019f, 0.019f), R(0.017f, 0.017f), R(0.016f, 0.016f), R(0.015f, 0.015f), R(0.014f, 0.014f), R(0.012f, 0.012f), R(0.008f, 0.008f) };

    // Tail curve: back and up from the rump, with a sideways sway that travels to the tip
    void BendTail(float swayPhase, float swayAmount)
    {
        for (int i = 0; i < tailPts.Length; i++)
        {
            float s = i / (float)(tailPts.Length - 1);
            float x = Mathf.Sin(swayPhase - s * 2.2f) * swayAmount * s;
            tailPts[i] = new Vector3(x, 0.03f * s + 0.2f * s * s, -0.05f - 0.22f * s + 0.08f * s * s * s);
        }
        ProcMesh.Fill(tailMesh, ProcMesh.Smooth(tailPts, 3), ProcMesh.SmoothRadii(tailRadii, 3), 8);
    }

    Transform Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default)
    {
        var go = GameObject.CreatePrimitive(type);
        DestroyImmediate(go.GetComponent<Collider>());
        go.layer = Layer;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localEulerAngles = euler;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go.transform;
    }

    // ------------------------------------------------------------------ public

    /// You walked into it: it yowls and bolts away from you.
    public void Startle(Vector3 from)
    {
        if (state == State.Flee) return;
        Meow(2, 1.0f, MeowVolume + 0.1f);
        Vector3 best = transform.position; float bestD = -1f;
        foreach (int r in game.ReachableRooms(transform.position))
            for (int i = 0; i < 2; i++)
            {
                var p = game.RandomSpotIn(r);
                float d = Vector3.Distance(p, from);
                if (d > bestD) { bestD = d; best = p; }
            }
        target = null;
        if (!GoTo(best)) { Enter(State.Idle, 2f); return; }
        Enter(State.Flee, 12f);
    }

    /// Petted: a little trilled "mrrp", and it sits with you for a moment.
    public void Pet()
    {
        game.PlaySfx(SoundFx.Mrrp, headT.position, 0.6f, 0.08f);
        game.MakeSound(headT.position, 0.15f);
        target = null;
        path = null;
        Enter(State.Idle, 3f);
    }

    public bool Dead { get; private set; }

    /// Caught by the monster: one last strangled yowl (it lights up the spot), and the cat is gone.
    public void Kill()
    {
        if (Dead) return;
        Dead = true;
        game.PlaySfx(SoundFx.Meows[SoundFx.Meows.Length - 1], headT.position, 1f, 0.02f, 0.55f, false);
        game.MakeSound(headT.position, 0.5f, 1f, -1f, true, false);
        Destroy(gameObject);
    }

    /// Self-test: go and swat this.
    public void DebugHunt(Prop p)
    {
        target = p;
        if (GoTo(p.transform.position)) Enter(State.Hunt, 25f);
    }

    // ------------------------------------------------------------------ brain

    void Enter(State s, float length)
    {
        state = s; stateTime = 0f; stateLength = length;
        stuckCount = 0;
        checkPos = transform.position; nextStuckCheck = Time.time + 0.7f;
        if (s == State.Swat) swatDone = 0f;
    }

    bool GoTo(Vector3 dest)
    {
        path = game.PlanPath(transform.position, dest);
        return path != null;
    }

    void Decide()
    {
        // After sitting a while: sometimes go and bother something, otherwise wander somewhere
        if (Time.time >= nextHunt && Random.value < 0.6f && PickTarget())
        {
            Enter(State.Hunt, 25f);
            return;
        }
        var reachable = game.ReachableRooms(transform.position);
        int here = game.RoomAt(transform.position);
        int room = (reachable.Count > 1 && Random.value < 0.55f) ? reachable[Random.Range(0, reachable.Count)] : here;
        if (GoTo(game.RandomSpotIn(room))) Enter(State.Roam, 30f);
        else Enter(State.Idle, 2f);
    }

    bool PickTarget()
    {
        var reachable = game.ReachableRooms(transform.position);
        Prop best = null; float bestScore = float.MaxValue;
        foreach (var p in props)
        {
            if (p == null) continue;
            var rb = p.GetComponent<Rigidbody>();
            if (rb == null || rb.mass > 1.6f || game.IsHeld(rb)) continue;
            Vector3 pos = p.transform.position;
            if (pos.y > SwatMaxHeight || !reachable.Contains(game.RoomAt(pos))) continue;
            float score = Vector3.Distance(pos, transform.position) * Random.Range(0.6f, 1.4f);
            if (pos.y > 0.5f) score *= 0.4f;            // things on tables are much more tempting
            if (score < bestScore) { bestScore = score; best = p; }
        }
        if (best == null || !GoTo(best.transform.position)) return false;
        target = best;
        return true;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        stateTime += dt;

        // Where it's heading this frame
        Vector3 wish = Vector3.zero;
        float speed = 0f;
        switch (state)
        {
            case State.Idle:
                if (stateTime >= stateLength) Decide();
                break;

            case State.Roam:
            case State.Flee:
            case State.Hunt:
                speed = state == State.Flee ? RunSpeed : WalkSpeed;
                if (state == State.Hunt)
                {
                    if (target == null || game.IsHeld(target.GetComponent<Rigidbody>())) { target = null; Enter(State.Idle, 1.5f); break; }
                    Vector3 off = target.transform.position - transform.position; off.y = 0;
                    if (off.magnitude <= SwatReach * 0.6f) { Enter(State.Swat, 1.0f); break; }
                    if (path != null && path.Count == 1) path[0] = new EchoGame.Waypoint { p = target.transform.position };  // it may have moved
                }
                if (stateTime > stateLength || path == null) { target = null; Enter(State.Idle, Random.Range(1f, 3f)); break; }
                if (path.Count > 0 && path[0].door != null && !path[0].door.Open)
                {   // someone shut the door on the way
                    if (state == State.Hunt) target = null;
                    Enter(State.Idle, 1.5f);
                    break;
                }
                wish = FollowPath(state == State.Flee ? 0.4f : 0.25f);
                if (path.Count == 0) Arrived();
                break;

            case State.Swat:
                UpdateSwat();
                break;
        }

        Move(wish, speed, dt);
        Animate(dt);

        if (Time.time >= nextMeow && state != State.Flee)
        {
            Meow(Random.Range(0, 2), Random.Range(0.92f, 1.08f), MeowVolume);
            nextMeow = Time.time + Random.Range(10f, 22f);
        }

        int room = game.RoomAt(transform.position);
        if (room != lastRoom) { lastRoom = room; roomsVisited++; }
    }

    void Arrived()
    {
        switch (state)
        {
            case State.Hunt: Enter(State.Swat, 1.0f); break;
            case State.Flee: Enter(State.Idle, Random.Range(3f, 5f)); break;
            default: Enter(State.Idle, Random.Range(2f, 6f)); break;
        }
    }

    Vector3 FollowPath(float arriveRadius)
    {
        while (path.Count > 0)
        {
            Vector3 to = path[0].p - transform.position; to.y = 0;
            float reach = path[0].door != null ? 0.3f : arriveRadius;
            if (to.magnitude > reach) return to.normalized;
            path.RemoveAt(0);
        }
        return Vector3.zero;
    }

    void UpdateSwat()
    {
        // Rear up, swipe once at the top, come back down, then stare at what you did
        rear = stateTime < 0.3f ? stateTime / 0.3f : stateTime < 0.6f ? 1f : Mathf.Max(0f, 1f - (stateTime - 0.6f) / 0.3f);
        if (target != null)
        {
            Vector3 off = target.transform.position - transform.position; off.y = 0;
            if (off.sqrMagnitude > 1e-4f) Face(off.normalized, Time.deltaTime);
            if (swatDone == 0f && stateTime >= 0.35f)
            {
                swatDone = 1f;
                var rb = target.GetComponent<Rigidbody>();
                float h = target.transform.position.y;
                if (rb != null && off.magnitude <= SwatReach && h <= SwatMaxHeight && !game.IsHeld(rb))
                {
                    rb.WakeUp();
                    rb.AddForce(off.normalized * 1.8f + Vector3.up * 0.9f, ForceMode.VelocityChange);
                    rb.AddTorque(Random.insideUnitSphere * 2f, ForceMode.VelocityChange);
                    swats++;
                }
            }
        }
        if (stateTime >= stateLength)
        {
            rear = 0f;
            target = null;
            nextHunt = Time.time + Random.Range(10f, 20f);
            if (Random.value < 0.5f) Meow(Random.Range(0, 2), 1.1f, MeowVolume);
            Enter(State.Idle, Random.Range(1.5f, 3f));
        }
    }

    // ------------------------------------------------------------------ body

    void Move(Vector3 wish, float speed, float dt)
    {
        Vector3 dir = Vector3.zero;
        if (wish != Vector3.zero)
        {
            if (Time.time < detourUntil) dir = detourDir;
            else dir = Steer(wish);
            Face(dir, dt);
            float align = Vector3.Dot(transform.forward, dir);
            speed *= Mathf.Clamp01((align - 0.2f) / 0.6f);           // turn before walking off
        }
        else speed = 0f;
        moveSpeed = Mathf.MoveTowards(moveSpeed, speed, 6f * dt);

        fallSpeed = cc.isGrounded ? -1f : fallSpeed - 9.81f * dt;
        Vector3 before = transform.position;
        cc.Move((transform.forward * moveSpeed + Vector3.up * fallSpeed) * dt);
        Vector3 moved = transform.position - before; moved.y = 0;
        travelled += moved.magnitude;

        // Paws: barely a sound, just a glimmer underfoot
        pawDistance += moved.magnitude;
        if (pawDistance >= PawStride)
        {
            pawDistance = 0f;
            game.MakeSound(transform.position + transform.forward * 0.1f + Vector3.up * 0.03f, state == State.Flee ? PawVolume * 2f : PawVolume, 0.8f, 0.6f, false);
        }

        KickBalls();

        // Stuck? Try going round, and give up after a few tries
        if (wish != Vector3.zero && Time.time >= nextStuckCheck)
        {
            float expected = moveSpeed * 0.7f;
            Vector3 d = transform.position - checkPos; d.y = 0;
            if (expected > 0.1f && d.magnitude < expected * 0.3f)
            {
                stuckCount++;
                float side = Random.value < 0.5f ? -1f : 1f;
                detourDir = Quaternion.Euler(0, side * Random.Range(70f, 120f), 0) * transform.forward;
                detourUntil = Time.time + 0.6f;
                if (stuckCount >= 4)
                {
                    if (state == State.Hunt && target != null && Flat(target.transform.position - transform.position).magnitude <= SwatReach + 0.2f)
                        Enter(State.Swat, 1.0f);
                    else { target = null; Enter(State.Idle, 1f); }
                }
            }
            else if (d.magnitude > expected * 0.6f) stuckCount = 0;
            checkPos = transform.position;
            nextStuckCheck = Time.time + 0.7f;
        }
    }

    Vector3 Steer(Vector3 wish)
    {
        Vector3 origin = transform.position + Vector3.up * 0.18f;
        foreach (float a in new[] { 0f, 30f, -30f, 60f, -60f, 95f, -95f })
        {
            Vector3 d = Quaternion.Euler(0, a, 0) * wish;
            if (!Physics.SphereCast(origin, 0.1f, d, out _, 0.35f, AvoidMask, QueryTriggerInteraction.Ignore)) return d;
        }
        return wish;
    }

    void Face(Vector3 dir, float dt)
    {
        if (dir.sqrMagnitude < 1e-4f) return;
        var want = Quaternion.LookRotation(Flat(dir), Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, want, TurnSpeed * dt);
    }

    static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

    void KickBalls()
    {
        if (moveSpeed < 0.05f) return;
        int n = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up * 0.1f, 0.22f, ballBuf, 1 << 1, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var rb = ballBuf[i].attachedRigidbody;
            if (rb == null) continue;
            Vector3 off = Flat(rb.position - transform.position);
            rb.linearVelocity = (off.sqrMagnitude > 1e-4f ? off.normalized : transform.forward) * (0.3f + moveSpeed) + transform.forward * moveSpeed * 0.5f;
        }
    }

    // Brushing past things nudges them (a cat can push a mug along the floor, not a table)
    void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (hit.rigidbody == null || hit.rigidbody.isKinematic || hit.normal.y > 0.5f) return;
        Vector3 d = Flat(hit.moveDirection);
        if (d.sqrMagnitude < 1e-4f) return;
        hit.rigidbody.AddForceAtPosition(d.normalized * 18f * (Time.deltaTime / Time.fixedDeltaTime), hit.point, ForceMode.Force);
    }

    void Meow(int which, float pitch, float volume)
    {
        var clip = SoundFx.Meows[Mathf.Clamp(which, 0, SoundFx.Meows.Length - 1)];
        game.PlaySfx(clip, headT.position, 0.75f, 0.06f * pitch);
        game.MakeSound(headT.position, volume);
        meows++;
    }

    void Animate(float dt)
    {
        // Gait: diagonal legs swing together
        gait += moveSpeed * dt * 9f;
        float swing = Mathf.Clamp01(moveSpeed / WalkSpeed) * 28f;
        float s = Mathf.Sin(gait) * swing;
        bool sitting = state == State.Idle && stateTime > 0.4f;
        pose = Mathf.MoveTowards(pose, sitting ? 1f : 0f, dt * 3f);
        float tilt = -22f * pose - 55f * rear;
        model.localRotation = Quaternion.Euler(tilt, 0, 0);
        model.localPosition = new Vector3(0, Mathf.Abs(Mathf.Sin(gait)) * 0.008f * Mathf.Clamp01(moveSpeed), -0.12f);

        legs[0].localRotation = Quaternion.Euler(s - tilt * (rear > 0 ? 0.3f : 0f), 0, 0);
        legs[1].localRotation = Quaternion.Euler(-s + (rear > 0.5f ? -70f : 0f), 0, 0);   // right paw swipes when rearing
        legs[2].localRotation = Quaternion.Euler(-s - tilt, 0, 0);                         // hind legs stay planted
        legs[3].localRotation = Quaternion.Euler(s - tilt, 0, 0);

        tailPivot.localRotation = Quaternion.Euler(tilt * -0.6f, 0, 0);
        BendTail(Time.time * (state == State.Flee ? 7f : 1.8f), state == State.Idle ? 0.09f : 0.05f);
    }
}
