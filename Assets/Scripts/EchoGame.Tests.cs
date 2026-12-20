using System.Collections;
using UnityEngine;

// Self-tests for the physical furniture and the cat (run with -selftest).
public partial class EchoGame
{
    void LogFurnitureSettled()
    {
        float maxTilt = 0f, maxDrift = 0f; string worst = "";
        int n = 0;
        foreach (var f in FindObjectsByType<Furniture>(FindObjectsSortMode.None))
        {
            n++;
            if (f.name.Contains("fallen")) continue;   // lying on its side on purpose
            if (f.Tilt > maxTilt) { maxTilt = f.Tilt; worst = f.name; }
            maxDrift = Mathf.Max(maxDrift, f.Drift);
        }
        Debug.Log($"[SelfTest] furniture settled: {n} physical pieces, max tilt {maxTilt:0.0}° ({worst}), max drift {maxDrift * 100f:0.0} cm");
    }

    IEnumerator WalkInto(Vector3 from, float yawDeg, float seconds)
    {
        Teleport(from, yawDeg, 0f);
        yield return null;
        float until = Time.time + seconds;
        while (Time.time < until)
        {
            body.Move(body.transform.forward * WalkSpeed * Time.deltaTime + Vector3.down * 0.01f);
            yield return null;
        }
    }

    Furniture FindFurniture(string name, Vector3 near)
    {
        Furniture best = null; float bestD = float.MaxValue;
        foreach (var f in FindObjectsByType<Furniture>(FindObjectsSortMode.None))
        {
            if (f.name != name) continue;
            float d = Vector3.Distance(f.transform.position, near);
            if (d < bestD) { bestD = d; best = f; }
        }
        return best;
    }

    // "-selftest cat,monster": only the named sections
    IEnumerator SelectedTests(string list)
    {
        yield return new WaitForSeconds(3f);
        foreach (var raw in list.Split(','))
        {
            switch (raw.Trim())
            {
                case "story": yield return StoryTests(); break;
                case "echo": yield return TestEcho(); break;
                case "radio": yield return TestBroadcast(); break;
                case "tenant": yield return FilmTenant(); break;
                case "wedding": yield return TestWedding(); break;
                case "last": yield return FilmLastEcho(); break;
                case "cat": yield return StartCoroutine(TestCatLook()); break;
                case "monster": yield return StartCoroutine(TestMonster()); break;
                case "escape": yield return StartCoroutine(TestEscape()); break;
                case "wing": yield return StartCoroutine(TestWing()); break;
                case "clicks": yield return StartCoroutine(TestClicks()); break;
                case "bucket": yield return StartCoroutine(SelfTestBucket()); break;
                case "furniture": yield return StartCoroutine(SelfTestFurnitureAndCat()); break;
                case "meadow": yield return StartCoroutine(TestMeadow()); break;
                default: Debug.Log($"[SelfTest] unknown section '{raw}'"); break;
            }
        }
        Debug.Log("[SelfTest] done");
        Application.Quit();
    }

    // -selftest echo, optionally with -meadow. Leave ambient sources running.
    IEnumerator TestEcho()
    {
        if (Mode == "house") Teleport(new Vector3(-5.5f,.05f,-5.3f), 12f, 14f);
        else if (Mode == WeddingMode) WeddingSpawn();
        else if (Mode == RainMode) RainSpawn();
        else Teleport(meadowStartPos, meadowStartYaw, 17f);
        yield return null;
        float start = Time.time;
        MakeSound(Feet, 1f, heard: false);
        foreach (int ms in new[] { 450, 950, 1500, 2400, 4300, 8000 })
        {
            while (Time.time - start < ms * .001f) yield return null;
            CaptureEcho(Shot($"{Mode}_echo_{ms}.png"));
            yield return null;
        }
        SetListening(true);
        MakeSound(Feet, 1f, heard: false);
        yield return new WaitForSeconds(1.3f);
        CaptureEcho(Shot($"{Mode}_listen.png"));
        SetListening(false);
        yield return new WaitForSeconds(.45f);
        CaptureEcho(Shot($"{Mode}_restored.png"));
        if (Mode == "house")
        {
            yield return TestScanMotion();
            yield return TestHunt();
            yield return TestBlindHunt();
        }
    }

    IEnumerator TestBlindHunt()
    {
        if (PlayerCaught) yield return new WaitForSeconds(4);
        monster.ResetToCorner();
        monster.PlaceAt(new Vector3(-4,.05f,1),90);
        Teleport(new Vector3(-2,.05f,1), -90, 0);
        int caught = timesCaught;
        yield return new WaitForSeconds(.75f);
        Debug.Log($"[Blind] silent player in front, hunting={monster.Hunting}, caught={timesCaught-caught}");
        // A crash on the opposite side of the listener. Wait for its lure.
        Teleport(new Vector3(-7,.05f,1),90,0);
        var crash = new Vector3(2,.15f,1);
        MakeSound(crash,1);
        float until = Time.time+16;
        while (!monster.Waiting && Time.time<until) yield return null;
        yield return new WaitForSeconds(1.1f);
        Debug.Log($"[Blind] flanks={monster.flanks} imitations={monster.imitations} drawn away={monster.transform.position.x > -4} at={monster.transform.position}");
        var decoy = monster.transform.position + Vector3.right * 1.2f;
        MakeSound(decoy,.95f);
        yield return new WaitForSeconds(.1f);
        Debug.Log($"[Blind] took decoy={Vector3.Distance(monster.LastHeard,decoy)<.01f} rush={monster.Hunting}");
        monster.ResetToCorner();
        monster.PlaceAt(new Vector3(-4,.05f,1),90);
        Teleport(new Vector3(-2,.05f,1),-90,0);
        MakeSound(Feet,1);
        until = Time.time+5;
        while (!PlayerCaught && Time.time<until) yield return null;
        Debug.Log($"[Blind] contact capture={PlayerCaught}");
        if (!PlayerCaught) Caught();
        yield return new WaitForSeconds(.62f);
        CaptureEcho(Shot("seize.png"));
        yield return new WaitForSeconds(3.2f);
        Debug.Log($"[Blind] reset={!PlayerCaught && !monster.IsAwake} mask={head.GetComponent<Camera>().cullingMask}");
    }

    IEnumerator TestHunt()
    {
        var receiver = FindAnyObjectByType<Radio>();
        var rb = receiver.GetComponent<Rigidbody>();
        rb.isKinematic = true;
        receiver.volume = 0;
        receiver.transform.position = new Vector3(-1,.84f,1);
        Teleport(new Vector3(3,.05f,1),-90,1);
        monster.PlaceAt(new Vector3(-5,.05f,1),90);
        for (int i=0;i<3;i++)
        {
            MakeSound(new Vector3(-3.4f + .55f*i,.1f,1),.68f);
            yield return new WaitForSeconds(.5f);
        }
        receiver.volume = .6f;
        float timeout = Time.time + 10;
        while (!monster.Waiting && Time.time < timeout) yield return null;
        yield return new WaitForSeconds(1.95f);
        Debug.Log($"[Hunt] predictions={monster.predictions} knocks={monster.replies} radios={monster.radiosCut} waiting={monster.Waiting} score={foundation.volume}/{bowed.volume}/{pulse.volume}");
        LookAt(monster.transform.position + Vector3.up*1.25f,0);
        MakeSound(head.position,1f,heard:false);
        yield return new WaitForSeconds(1.38f);
        CaptureEcho(Shot("hunter.png"));
        MakeSound(Feet,1);
        yield return new WaitForSeconds(1);
        Debug.Log($"[Hunt] following answer={monster.Hunting} score={foundation.volume}/{bowed.volume}/{pulse.volume}");
    }

    // A moving target isolated above the level. It reaches centre before the
    // pulse arrives, then moves right. Only a second pulse may reveal the right.
    IEnumerator TestScanMotion()
    {
        Vector3 eye = Vector3.up * 100;
        var marker = Prim(PrimitiveType.Cube, null, eye + new Vector3(-1,0,3), Vector3.one * .6f);
        Destroy(marker.GetComponent<Collider>());
        TrackScanTarget(marker);
        MakeSound(eye, 1f, occlude: false, heard: false);
        yield return new WaitForSeconds(.2f);
        marker.position += Vector3.right;
        yield return new WaitForSeconds(.95f);
        void Record(string label)
        {
            var pos = head.position;
            var rotation = head.rotation;
            head.SetPositionAndRotation(eye, Quaternion.identity);
            CaptureEcho(Shot("scan_" + label + ".png"));
            head.SetPositionAndRotation(pos, rotation);
        }
        Record("hit");
        marker.position += Vector3.right;
        yield return new WaitForSeconds(.45f);
        Record("moved");
        MakeSound(eye, 1f, occlude: false, heard: false);
        yield return new WaitForSeconds(1.15f);
        Record("second");
        Destroy(marker.gameObject);
    }

    // Batch players can have a black backbuffer. Render the real camera offscreen.
    void CaptureEcho(string path)
    {
        var cam = head.GetComponent<Camera>();
        var previous = RenderTexture.active;
        var target = cam.targetTexture;
        var rt = RenderTexture.GetTemporary(1600, 900, 24);
        var frame = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        try
        {
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            frame.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            System.IO.File.WriteAllBytes(path, frame.EncodeToPNG());
        }
        finally
        {
            cam.targetTexture = target;
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            Destroy(frame);
        }
    }

    // The meadow: counts, birdsong over a while, a walk along the path, rain, frame time, screenshots
    IEnumerator TestMeadow()
    {
        Debug.Log($"[SelfTest] meadow: {meadowTrees} trees, {birds.Count} birds, {meadowBlades} grass blades, {meadowFlowers} flowers, path loop {PathLength:0} m, monster: {(monster != null ? "yes" : "none")}");
        yield return new WaitForSeconds(1f);
        ScreenCapture.CaptureScreenshot(Shot("meadow_start.png"));
        yield return null;

        // Walk the path for 20 s (stepping from stone to stone), listening to the birds
        int songs0 = birdSongs, flights = 0;
        float worst = 0f, sum = 0f; int frames = 0;
        int k = 0;
        for (int i = 0; i < pathPts.Count; i++) if (Vector3.Distance(pathPts[i], body.transform.position) < Vector3.Distance(pathPts[k], body.transform.position)) k = i;
        float until = Time.time + 20f;
        bool[] wasFlying = new bool[birds.Count];
        while (Time.time < until)
        {
            Vector3 target = pathPts[(k + 4) % pathPts.Count];
            Vector3 to = target - body.transform.position; to.y = 0;
            if (to.magnitude < 0.8f) k = (k + 1) % pathPts.Count;
            yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg; pitch = -5f;
            body.Move(to.normalized * WalkSpeed * Time.deltaTime + Vector3.down * 0.05f);
            for (int b = 0; b < birds.Count; b++) { if (birds[b].Flying && !wasFlying[b]) flights++; wasFlying[b] = birds[b].Flying; }
            worst = Mathf.Max(worst, Time.unscaledDeltaTime); sum += Time.unscaledDeltaTime; frames++;
            yield return null;
        }
        Debug.Log($"[SelfTest] meadow walk 20 s: at {body.transform.position} (ground {GroundH(body.transform.position.x, body.transform.position.z):0.00}), birds sang {birdSongs - songs0}x, {flights} took off, crickets {crickets}, chimes {chimeRings}, frog {frogCroaks}, frame {1000f * sum / frames:0.0} ms avg / {1000f * worst:0} ms worst");

        // Make a bird fly so we can see it
        birds[0].FlyTo(RandomPerch(birds[0].transform.position, 30f));
        // Look up at the trees and sky
        pitch = 12f;
        yield return new WaitForSeconds(1.5f);
        ScreenCapture.CaptureScreenshot(Shot("meadow_clear.png"));
        yield return null;

        // Rain
        int drops0 = rainDrops, songsBefore = birdSongs;
        SetRain(true, true);
        pitch = -8f;
        yield return new WaitForSeconds(6f);
        ScreenCapture.CaptureScreenshot(Shot("meadow_rain.png"));
        yield return null;
        yield return new WaitForSeconds(4f);
        Debug.Log($"[SelfTest] meadow rain 10 s: {rainDrops - drops0} drop splashes, rain level {RainLevel:0.00}, rain volume {rainSrc.volume:0.00}, birds sang {birdSongs - songsBefore}x in the rain");
        SetRain(false, false);
        float t0 = Time.time;
        while (rain > 0.02f && Time.time - t0 < 15f) yield return null;
        int afterRain = birdSongs;
        yield return new WaitForSeconds(6f);
        Debug.Log($"[SelfTest] meadow after rain: cleared in {Time.time - t0:0.0} s, chorus: {birdSongs - afterRain} songs in 6 s");

        // The cabin: by the fire
        Teleport(OnGround(CabinXZ.x - 1.5f, CabinXZ.y - 4.5f, 0.1f), 20f, -6f);
        yield return new WaitForSeconds(2f);
        ScreenCapture.CaptureScreenshot(Shot("meadow_cabin.png"));
        yield return null;
        // Step clip check: grass vs. stone
        Vector3 grassSpot = OnGround(20f, 20f), stoneSpot = pathPts[50];
        Debug.Log($"[SelfTest] meadow steps: grass -> {StepClip(grassSpot).name}, stones -> {StepClip(stoneSpot).name}, cabin -> {StepClip(new Vector3(CabinXZ.x, 0, CabinXZ.y)).name}");
    }

    string Shot(string file) => System.IO.Path.Combine(Application.persistentDataPath, file);

    void LookAt(Vector3 target, float pitchDeg)
    {
        Vector3 to = target - body.transform.position;
        yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
        pitch = pitchDeg;
    }

    // Close-ups of the new cat model, lit by a sound
    IEnumerator TestCatLook()
    {
        cat.Pet();                                   // it sits still for a few seconds
        yield return new WaitForSeconds(0.8f);
        Vector3 cp = cat.transform.position;
        Vector3 stand = cp + cat.transform.forward * 0.8f + cat.transform.right * 0.8f; stand.y = 0.05f;
        Teleport(stand, 0f, 0f);
        LookAt(cp, 48f);
        yield return new WaitForSeconds(0.2f);
        MakeSound(cp + Vector3.up * 0.3f + cat.transform.forward * 0.4f, 0.3f);
        yield return new WaitForSeconds(0.9f);
        ScreenCapture.CaptureScreenshot(Shot("cat_sitting.png"));
        yield return new WaitForSeconds(3f);

        // And walking: follow it from the side
        float until = Time.time + 12f;
        while (Time.time < until && cat.Status.StartsWith("Idle")) yield return null;
        yield return new WaitForSeconds(0.6f);
        cp = cat.transform.position;
        stand = cp + cat.transform.right * 1.3f + cat.transform.forward * 0.5f; stand.y = 0.05f;
        Teleport(stand, 0f, 0f);
        LookAt(cp + cat.transform.forward * 0.3f, 40f);
        MakeSound(cp + Vector3.up * 0.3f, 0.3f);
        yield return new WaitForSeconds(0.8f);
        ScreenCapture.CaptureScreenshot(Shot("cat_walking.png"));
        yield return new WaitForSeconds(0.3f);
        Debug.Log($"[SelfTest] cat pictures taken; cat: {cat.Status}");
    }

    // The monster: runs to a noise (breathing harder as it goes), checks it once, ignores that spot after,
    // and goes after a different noise instead.
    IEnumerator TestMonster()
    {
        Teleport(new Vector3(8.3f, 0.05f, 1.0f), -90f, 0f);    // east end of the hallway, by the front door
        yield return new WaitForSeconds(1f);
        Vector3 a = new Vector3(-7f, 0.1f, 1.0f), b = new Vector3(5.0f, 0.1f, 1.0f);
        int caught0 = timesCaught;
        float t0 = Time.time;
        MakeSound(a, 1f);                                        // something crashes at the west end of the hallway
        Debug.Log($"[SelfTest] crash at the west end of the hallway: monster {monster.Status}, heard {monster.heard}x");

        float nextLog = Time.time + 2f;
        while (monster.investigated < 1 && Time.time - t0 < 30f) { Log(ref nextLog, t0); yield return null; }
        Debug.Log($"[SelfTest] reached it after {Time.time - t0:0.0} s; breathing peaked at {monster.peakBreath * 100f:0}%, {monster.breaths} breaths so far, opened {monster.doorsOpened} door(s)");

        yield return new WaitForSeconds(0.5f);
        int heard0 = monster.heard, ign0 = monster.ignoredChecked;
        MakeSound(a + new Vector3(0.6f, 0, 0.3f), 1f);           // same spot again
        yield return new WaitForSeconds(0.3f);
        Debug.Log($"[SelfTest] same spot again: ignored {monster.ignoredChecked > ign0}, new lead {monster.heard > heard0}; monster {monster.Status}");

        yield return new WaitForSeconds(1.5f);
        float peak0 = monster.peakBreath; monster.peakBreath = 0f;
        float t1 = Time.time;
        MakeSound(b, 1f);                                        // a different noise, near you
        Debug.Log($"[SelfTest] different noise 12 m east: monster {monster.Status}");
        bool shot = false;
        while (monster.investigated < 2 && Time.time - t1 < 30f && timesCaught == caught0)
        {
            Vector3 mp = monster.transform.position;
            LookAt(mp + Vector3.up * 1.2f, 0f);
            if (!shot && Vector3.Distance(mp, body.transform.position) < 6.5f && monster.BreathLevel > 0.5f)
            {
                shot = true;
                yield return new WaitForSeconds(0.25f);
                LookAt(monster.transform.position + Vector3.up * 1.2f, 0f);
                yield return null;
                ScreenCapture.CaptureScreenshot(Shot("monster.png"));
            }
            Log(ref nextLog, t0);
            yield return null;
        }
        Debug.Log($"[SelfTest] second noise reached after {Time.time - t1:0.0} s, breathing peaked at {monster.peakBreath * 100f:0}%; total breaths {monster.breaths}, spots checked {monster.investigated}, caught you {timesCaught - caught0}x, screenshot {shot}");
        yield return new WaitForSeconds(6f);
        Debug.Log($"[SelfTest] 6 s after: {monster.Status}");
    }

    void Log(ref float nextLog, float t0)
    {
        if (Time.time < nextLog) return;
        nextLog = Time.time + 2f;
        Debug.Log($"[SelfTest] t={Time.time - t0:0}s monster: {monster.Status}, {Vector3.Distance(monster.transform.position, body.transform.position):0.0} m from you, stooped {monster.stoops}x");
    }

    // Walk down the hallway, open the front door, step outside, then play again
    IEnumerator TestEscape()
    {
        InspectStation(devices[0]);
        InspectStation(devices[1]);
        InspectStation(devices[2]);
        foreach(int n in new[]{4,6,7,1})NumberKey(n);
        Teleport(new Vector3(OutsideX - 2.0f, 0.05f, WingZ0 + WingCell / 2), 90f, 0f);    // last room, facing the way out
        yield return new WaitForSeconds(0.5f);
        var front = FindObjectsByType<Door>(FindObjectsSortMode.None);
        Door fd = null;
        foreach (var d in front) if (d.transform.position.x > OutsideX - 1f) fd = d;
        Debug.Log($"[SelfTest] front door found: {fd != null}, locked: {fd != null && fd.locked}");
        if (fd == null) yield break;
        fd.Toggle(body.transform.position);
        yield return new WaitForSeconds(1.2f);
        float t0 = Time.time;
        while (!Escaped && Time.time - t0 < 8f)
        {
            body.Move(Vector3.right * WalkSpeed * Time.deltaTime + Vector3.down * 0.01f);
            yield return null;
        }
        Debug.Log(Escaped ? $"[SelfTest] escaped: you're at {body.transform.position} (on the porch: {body.transform.position.y > -0.5f})" : $"[SelfTest] did NOT escape; stuck at {body.transform.position}");
        yield return new WaitForSeconds(2.5f);
        ScreenCapture.CaptureScreenshot(Shot("escaped.png"));
        yield return new WaitForSeconds(0.5f);
        if (Escaped) PlayAgain();   // the new game logs itself and quits
    }

    // The big wing: size, that every room can be reached, how fast it runs, and a look inside
    IEnumerator TestWing()
    {
        int reachable = 0;
        for (int i = 0; i < rooms.Count; i++)
            if (PlanPath(new Vector3(-5.5f, 0, -5.3f), RoomCenter(i), true) != null) reachable++;
        var exitPath = PlanPath(new Vector3(-5.5f, 0, -5.3f), new Vector3(OutsideX - 2f, 0, WingZ0 + WingCell / 2), true);
        Debug.Log($"[SelfTest] wing: {wingRooms} rooms ({WingCols * WingCell:0} x {WingRows * WingCell:0} m), {wingDoors} doors, {doorLinks.Count} openings in all, {wingFurniture} corner pieces; " +
                  $"{reachable}/{rooms.Count} rooms reachable from the start; doorways from the start to the way out: {(exitPath == null ? -1 : exitPath.Count / 2 - 0)}");
        yield return new WaitForSeconds(2f);
        LogFurnitureSettled();

        // Stand in a wing room and make noise; measure frame time while the sounds render
        Teleport(new Vector3(WingX0 + 2.5f * WingCell, 0.05f, 0.5f), 70f, 5f);
        yield return new WaitForSeconds(0.5f);
        int frames = 0; float t0 = Time.realtimeSinceStartup, worst = 0f;
        for (int i = 0; i < 12; i++)
        {
            MakeSound(Feet, 0.8f);
            float until = Time.time + 0.25f;
            while (Time.time < until) { frames++; worst = Mathf.Max(worst, Time.unscaledDeltaTime); yield return null; }
        }
        float avg = (Time.realtimeSinceStartup - t0) / frames;
        Debug.Log($"[SelfTest] wing frame time while making 12 loud sounds: avg {avg * 1000f:0.0} ms ({1f / avg:0} fps), worst {worst * 1000f:0} ms");
        yield return new WaitForSeconds(1.2f);
        ScreenCapture.CaptureScreenshot(Shot("wing.png"));
        yield return new WaitForSeconds(0.3f);
    }

    Vector3 RoomCenter(int i) => new Vector3((rooms[i].x0 + rooms[i].x1) / 2, 0, (rooms[i].z0 + rooms[i].z1) / 2);

    // It can't echolocate: close by, if you make no sound, it doesn't come for you
    IEnumerator TestClicks()
    {
        Teleport(new Vector3(8.3f, 0.05f, 1.0f), -90f, 0f);           // east end of the house hallway
        monster.PlaceAt(new Vector3(2.0f, 0.02f, 1.0f), 90f);          // 6.3 m away down the hallway, facing you
        int heard0 = monster.heard;
        float t0 = Time.time, closest = float.MaxValue;
        while (Time.time - t0 < 10f)
        {
            closest = Mathf.Min(closest, Vector3.Distance(monster.transform.position, body.transform.position));
            yield return null;
        }
        Debug.Log($"[SelfTest] silent nearby for 10 s: heard {monster.heard - heard0} sounds, closest {closest:0.0} m, {monster.Status} (it should not have homed in unless it heard something)");
    }

    IEnumerator SelfTestFurnitureAndCat()
    {
        if (held != null) Release(Vector3.zero);

        // Shove the kitchen chair sideways
        var chair = FindFurniture("Kitchen Chair", new Vector3(4.5f, 0, -3.75f));
        Vector3 c0 = chair.transform.position;
        int s0 = sfxCount;
        yield return WalkInto(new Vector3(3.6f, 0.05f, -3.75f), 90f, 2.5f);
        yield return new WaitForSeconds(1.5f);
        Debug.Log($"[SelfTest] walked into kitchen chair: moved {Vector3.Distance(c0, chair.transform.position) * 100f:0} cm, tilted {chair.Tilt:0}°, sound effects {sfxCount - s0} (last: {lastSfx})");

        // Push the floor lamp (light and top-heavy: should topple)
        var lamp = FindFurniture("Floor Lamp", new Vector3(-8.3f, 0, -6.3f));
        s0 = sfxCount;
        yield return WalkInto(new Vector3(-7.4f, 0.05f, -6.3f), -90f, 2.5f);
        yield return new WaitForSeconds(2f);
        Debug.Log($"[SelfTest] walked into floor lamp: moved {lamp.Drift * 100f:0} cm, tilted {lamp.Tilt:0}°, sound effects {sfxCount - s0} (last: {lastSfx})");

        // Push the sofa (heavy, "stable": should slide a little and stay upright)
        var sofa = FindFurniture("Sofa", new Vector3(-2f, 0, -6.45f));
        yield return WalkInto(new Vector3(-2f, 0.05f, -5.2f), 180f, 3f);
        yield return new WaitForSeconds(1f);
        Debug.Log($"[SelfTest] pushed the sofa: moved {sofa.Drift * 100f:0} cm, tilted {sofa.Tilt:0}°");

        // The cat: open every inside door, then watch it live for a while
        foreach (var l in doorLinks) if (l.door != null && !l.door.IsOpen) l.door.Toggle(l.door.transform.position + l.door.transform.forward);
        Teleport(new Vector3(-8f, 0.05f, -1f), 90f, 0f);
        int m0 = cat.meows, sw0 = cat.swats, r0 = cat.roomsVisited; float t0 = cat.travelled;
        for (int i = 0; i < 6; i++)
        {
            yield return new WaitForSeconds(5f);
            Debug.Log($"[SelfTest] cat after {(i + 1) * 5}s: {cat.Status}, at {cat.transform.position}");
        }
        Debug.Log($"[SelfTest] cat in 30 s: walked {cat.travelled - t0:0.0} m, entered {cat.roomsVisited - r0} rooms, meowed {cat.meows - m0}x, swatted {cat.swats - sw0}x");

        // Make it knock the apple off the living-room table
        Prop apple = null;
        foreach (var p in FindObjectsByType<Prop>(FindObjectsSortMode.None))
            if (p.displayName == "apple" && p.transform.position.x < 0) apple = p;
        Vector3 a0 = apple.transform.position;
        int sfxBefore = sfxCount, sw1 = cat.swats;
        cat.DebugHunt(apple);
        float until = Time.time + 30f;
        while (Time.time < until && cat.swats == sw1) yield return null;
        int swatsNow = cat.swats;
        yield return new WaitForSeconds(2f);
        Debug.Log($"[SelfTest] cat sent after the apple: swatted {swatsNow - sw1}x; apple went from height {a0.y:0.00} to {apple.transform.position.y:0.00}, moved {Vector3.Distance(a0, apple.transform.position):0.00} m; sounds since: {sfxCount - sfxBefore} (last: {lastSfx}); cat: {cat.Status}");

        // Picture: stand near the cat and let it meow
        Vector3 cp = cat.transform.position;
        Vector3 stand = cp + Vector3.back * 1.6f;
        if (RoomAt(stand) != RoomAt(cp)) stand = cp + Vector3.forward * 1.6f;
        Vector3 to = cp - stand;
        Teleport(stand, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 28f);
        yield return new WaitForSeconds(4f);   // let earlier reveals fade
        cp = cat.transform.position;            // it may have wandered: look at it again, and pet it so it sits
        to = cp - body.transform.position;
        Teleport(body.transform.position, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 28f);
        cat.Pet();
        yield return new WaitForSeconds(0.3f);
        MakeSound(Feet, 0.3f);
        yield return new WaitForSeconds(1.0f);
        ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Application.persistentDataPath, "cat.png"));
        yield return new WaitForSeconds(0.3f);

        // Bump into it: it should bolt
        float before = cat.travelled;
        cat.Startle(body.transform.position);
        yield return new WaitForSeconds(2f);
        Debug.Log($"[SelfTest] startled the cat: {cat.Status}, ran {cat.travelled - before:0.0} m in 2 s");
    }
}
