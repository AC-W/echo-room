using System.Collections.Generic;
using UnityEngine;

// The bucket of little balls. Pour them out anywhere; they scatter, roll and settle against
// walls and furniture. Each ball "hears" sound from much further away than ordinary surfaces,
// so after pouring, even a quiet sound lights up a cloud of dots that traces the shape of the
// floor and whatever the balls are resting against.
public partial class EchoGame
{
    const int BallLayer = 1;                 // TransparentFX: not hit by interaction rays or sound occlusion
    const int BallCount = 150;
    const float BallRadius = 0.032f;
    const float BallReach = 2.5f;            // balls hear sounds 2.5x further than walls and furniture
    const float PourRate = 75f;              // balls per second while tipped
    const float ScoopRadius = 1.3f;

    readonly List<Rigidbody> balls = new List<Rigidbody>();
    Rigidbody bucketRb;
    Transform bucketFill;
    int ballsInBucket;
    float pourTilt, pourCarry, nextTickSound, nextTickReveal, nextPourSound;
    bool testPour;                           // self-test only
    readonly Collider[] overlapBuf = new Collider[64];

    void BuildBucket(Vector3 floorPos)
    {
        var ballMat = new Material(surfaceMat);
        ballMat.SetFloat("_EchoReach", BallReach);
        ballMat.SetFloat("_EchoGlow", 0.75f);   // tiny: draw as solid glowing dots, not outlines
        ballMat.SetColor("_EchoColor", new Color(0.8f, 0.95f, 1f));

        // Bucket: one solid box collider; visuals are staves, a bottom, a handle and the balls inside
        var root = new GameObject("bucket");
        root.transform.position = floorPos + Vector3.up * 0.17f;
        var box = root.AddComponent<BoxCollider>();
        box.size = new Vector3(0.36f, 0.32f, 0.36f);
        bucketRb = root.AddComponent<Rigidbody>();
        bucketRb.mass = 2.5f;
        bucketRb.interpolation = RigidbodyInterpolation.Interpolate;
        bucketRb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        root.AddComponent<Prop>().displayName = "bucket of balls";

        var visuals = new List<Transform>();
        const int staves = 16;
        for (int i = 0; i < staves; i++)
        {
            float a = i * 360f / staves;
            visuals.Add(Box(root.transform, Quaternion.Euler(0, a, 0) * new Vector3(0, 0, 0.165f), new Vector3(0.068f, 0.32f, 0.014f), new Vector3(0, a, 0)));
        }
        visuals.Add(Prim(PrimitiveType.Cylinder, root.transform, new Vector3(0, -0.155f, 0), new Vector3(0.33f, 0.006f, 0.33f)));
        for (int j = 0; j <= 8; j++)
        {
            float th = j * 180f / 8;
            var p = new Vector3(Mathf.Cos(th * Mathf.Deg2Rad) * 0.17f, 0.16f + Mathf.Sin(th * Mathf.Deg2Rad) * 0.11f, 0);
            visuals.Add(Box(root.transform, p, new Vector3(0.012f, 0.05f, 0.012f), new Vector3(0, 0, th)));
        }
        bucketFill = new GameObject("fill").transform;
        bucketFill.SetParent(root.transform, false);
        var rnd = new System.Random(7);
        for (int i = 0; i < 26; i++)
        {
            float r = 0.13f * Mathf.Sqrt((float)rnd.NextDouble()), a = (float)rnd.NextDouble() * Mathf.PI * 2;
            visuals.Add(Prim(PrimitiveType.Sphere, bucketFill, new Vector3(Mathf.Cos(a) * r, (float)rnd.NextDouble() * 0.03f, Mathf.Sin(a) * r), Vector3.one * BallRadius * 2, ballMat));
        }
        foreach (var v in visuals) DestroyImmediate(v.GetComponent<Collider>());

        // The balls themselves, pooled (inactive while in the bucket)
        var bouncy = new PhysicsMaterial("ball") { bounciness = 0.4f, bounceCombine = PhysicsMaterialCombine.Maximum, dynamicFriction = 0.5f, staticFriction = 0.6f };
        for (int i = 0; i < BallCount; i++)
        {
            var t = Prim(PrimitiveType.Sphere, null, Vector3.zero, Vector3.one * BallRadius * 2, ballMat);
            t.name = "ball";
            t.gameObject.layer = BallLayer;
            t.GetComponent<Collider>().sharedMaterial = bouncy;
            var rb = t.gameObject.AddComponent<Rigidbody>();
            rb.mass = 0.03f;
            rb.linearDamping = 0.5f;    // rolling resistance: they spread out a bit,
            rb.angularDamping = 4f;     // then settle instead of rolling across the whole room
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            t.gameObject.AddComponent<Ball>();
            t.gameObject.SetActive(false);
            balls.Add(rb);
        }
        ballsInBucket = BallCount;
        Physics.IgnoreLayerCollision(BallLayer, 2, true);   // the player (and whatever you hold) walk through balls; see KickBalls
        UpdateBucketFill();
    }

    void UpdateBucketFill()
    {
        float frac = (float)ballsInBucket / BallCount;
        bucketFill.gameObject.SetActive(ballsInBucket > 0);
        bucketFill.localPosition = new Vector3(0, -0.14f + 0.26f * frac, 0);
    }

    /// While holding the bucket: hold F to tip it and pour, R to scoop up balls near it. Returns the prompt.
    string UpdateBucketHeld()
    {
        bool pour = (Input.GetKey(KeyCode.F) || testPour) && ballsInBucket > 0;
        pourTilt = Mathf.MoveTowards(pourTilt, pour ? 135f : 0f, 320f * Time.deltaTime);

        if (Input.GetKeyDown(KeyCode.R)) ScoopBalls();

        return ballsInBucket > 0
            ? $"Holding bucket ({ballsInBucket} balls) — [Hold F] pour   [R] scoop up nearby   [Left click] throw   [E] put down"
            : "Holding empty bucket — [R] scoop up nearby balls   [Left click] throw   [E] put down";
    }

    int ScoopBalls()
    {
        int got = 0;
        Vector3 c = bucketRb.position;
        foreach (var b in balls)
        {
            if (!b.gameObject.activeSelf) continue;
            Vector3 off = b.position - c; off.y = Mathf.Max(0f, off.y);   // reaching down to the floor is free
            if (off.magnitude > ScoopRadius) continue;
            b.gameObject.SetActive(false);
            got++;
        }
        if (got > 0)
        {
            ballsInBucket += got;
            UpdateBucketFill();
            PlaySfx(SoundFx.Pour, c, 0.45f, 0.1f);
            MakeSound(c, 0.25f);
        }
        return got;
    }

    // Called from FixedUpdate while the bucket is held: keep it upright (or tipped forward) and pour
    void FixedUpdateBucket()
    {
        held.angularVelocity = Vector3.zero;
        held.MoveRotation(Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(pourTilt, 0, 0));
        if (pourTilt < 70f || ballsInBucket <= 0) { pourCarry = 0f; return; }

        Vector3 up = held.rotation * Vector3.up;            // the bucket's mouth direction
        Vector3 side = held.rotation * Vector3.right, fwd = held.rotation * Vector3.forward;
        Vector3 mouth = held.position + up * 0.2f;
        pourCarry += PourRate * Time.fixedDeltaTime * Mathf.InverseLerp(70f, 120f, pourTilt);
        while (pourCarry >= 1f && ballsInBucket > 0)
        {
            pourCarry -= 1f;
            var b = balls.Find(x => !x.gameObject.activeSelf);
            if (b == null) { ballsInBucket = 0; break; }
            Vector2 r = Random.insideUnitCircle * 0.12f;
            Vector3 p = mouth + side * r.x + fwd * r.y;
            b.transform.position = p;
            b.position = p;
            b.gameObject.SetActive(true);
            b.linearVelocity = held.linearVelocity * 0.5f + up * Random.Range(0.3f, 0.8f) + Random.insideUnitSphere * 0.25f;
            b.angularVelocity = Random.insideUnitSphere * 10f;
            ballsInBucket--;
        }
        UpdateBucketFill();
        if (Time.time >= nextPourSound)
        {
            nextPourSound = Time.time + 1.0f;
            PlaySfx(SoundFx.Pour, mouth, 0.4f, 0.12f);
        }
    }

    /// A ball bounced. Rate-limited so a whole bucket doesn't flood the audio or the sound slots.
    public void BallTick(Vector3 p, float v)
    {
        if (Time.time >= nextTickSound)
        {
            nextTickSound = Time.time + 0.03f;
            PlaySfx(SoundFx.BallTick, p, Mathf.Clamp01(v / 4f) * 0.22f, 0.25f);
        }
        if (Time.time >= nextTickReveal)
        {
            nextTickReveal = Time.time + 0.08f;
            MakeSound(p, Mathf.Clamp(v / 50f, 0.02f, 0.05f), 1f, 0.8f, false);   // tiny, short, no occlusion (cheap)
        }
    }

    // The player walks through balls (no collision), so push the ones at your feet out of the way.
    void KickBalls()
    {
        if (planarVel.sqrMagnitude < 0.0025f) return;
        Vector3 c = body.transform.position;
        int n = Physics.OverlapSphereNonAlloc(c + Vector3.up * 0.15f, 0.45f, overlapBuf, 1 << BallLayer, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var rb = overlapBuf[i].attachedRigidbody;
            if (rb == null) continue;
            Vector3 off = rb.position - c; off.y = 0;
            float dist = off.magnitude;
            if (dist > body.radius + BallRadius + 0.02f) continue;
            Vector3 dir = dist > 1e-3f ? off / dist : body.transform.forward;
            if (Vector3.Dot(dir, planarVel) < -0.05f) continue;   // only the ones you're walking into
            rb.linearVelocity = dir * (0.35f + planarVel.magnitude * 1.3f) + planarVel * 0.5f + Vector3.up * 0.15f;
        }
    }

    int ActiveBalls()
    {
        int n = 0;
        foreach (var b in balls) if (b.gameObject.activeSelf) n++;
        return n;
    }

    void Teleport(Vector3 p, float yawDeg, float pitchDeg)
    {
        body.enabled = false;
        body.transform.position = p;
        body.enabled = true;
        yaw = yawDeg; pitch = pitchDeg;
        body.transform.rotation = Quaternion.Euler(0, yaw, 0);
        head.localRotation = Quaternion.Euler(pitch, 0, 0);
        planarVel = Vector3.zero;
    }

    // Self-test: pour the bucket, let the balls settle, make a quiet sound and capture what you'd see.
    System.Collections.IEnumerator SelfTestBucket()
    {
        if (held != null) Release(Vector3.zero);
        Teleport(new Vector3(-5.5f, 0.05f, -5.3f), -35f, 10f);
        yield return new WaitForSeconds(0.3f);
        Grab(bucketRb);
        yield return new WaitForSeconds(0.6f);
        testPour = true;
        float t0 = Time.time;
        while (Time.time - t0 < 3f) { yaw = Mathf.Lerp(-35f, 35f, (Time.time - t0) / 3f); yield return null; }
        testPour = false;
        yield return new WaitForSeconds(0.5f);
        Release(Vector3.zero);
        bucketRb.position = new Vector3(-8.5f, 0.17f, -6.6f);   // set it aside in the corner
        yield return new WaitForSeconds(4f);

        Vector3 mean = Vector3.zero, lo = Vector3.one * 99f, hi = -Vector3.one * 99f;
        int active = 0, resting = 0;
        foreach (var b in balls)
        {
            if (!b.gameObject.activeSelf) continue;
            active++;
            mean += b.position; lo = Vector3.Min(lo, b.position); hi = Vector3.Max(hi, b.position);
            if (b.linearVelocity.magnitude < 0.05f) resting++;
        }
        mean /= Mathf.Max(1, active);
        Debug.Log($"[SelfTest] poured {active} balls ({ballsInBucket} left in bucket); {resting} at rest; spread x {lo.x:0.0}..{hi.x:0.0}, z {lo.z:0.0}..{hi.z:0.0}, lowest y {lo.y:0.00}");

        // Stand back, make a quiet sound, and see how many balls light up beyond the normal reach
        Vector3 stand = new Vector3(-0.8f, 0.05f, -4.4f);   // across the room, most balls beyond the normal reach
        Vector3 to = mean - stand;
        Teleport(stand, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 22f);
        yield return new WaitForSeconds(3f);   // let earlier reveals fade
        ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Application.persistentDataPath, "balls_dark.png"));
        yield return new WaitForSeconds(0.3f);
        const float quiet = 0.25f;
        MakeSound(Feet, quiet);
        int near = 0, extended = 0;
        foreach (var b in balls)
        {
            if (!b.gameObject.activeSelf) continue;
            float d = Vector3.Distance(b.position, Feet);
            if (d <= RangeAtFullVolume * quiet) near++;
            else if (d <= RangeAtFullVolume * quiet * BallReach) extended++;
        }
        Debug.Log($"[SelfTest] quiet sound (reach {RangeAtFullVolume * quiet:0.0} m): {near} balls inside normal reach, {extended} more lit only because balls hear further (up to {RangeAtFullVolume * quiet * BallReach:0.0} m)");
        yield return new WaitForSeconds(3.2f);   // the reveal needs ~3 s to spread out to the far balls
        ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Application.persistentDataPath, "balls_lit.png"));
        yield return new WaitForSeconds(0.5f);

        // Scoop them back up
        Teleport(new Vector3(mean.x, 0.05f, mean.z - 0.6f), 0f, 30f);
        bucketRb.position = new Vector3(mean.x, 0.6f, mean.z - 0.1f);
        yield return new WaitForSeconds(0.2f);
        Grab(bucketRb);
        yield return new WaitForSeconds(0.8f);
        int got = ScoopBalls();
        Debug.Log($"[SelfTest] scooped {got} balls back into the bucket; {ballsInBucket} in bucket, {ActiveBalls()} still on the floor");
    }
}
