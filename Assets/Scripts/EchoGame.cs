using System.Collections.Generic;
using UnityEngine;

// Echo House — proof of concept for a horror game with a blind protagonist.
// The world is pitch black. Every sound (your real voice through the mic, footsteps, bumping
// into things, doors, thrown objects landing) sends out a sound wave from where it happened.
// Surfaces the wave reaches — and that aren't blocked by walls — light up with glowing contours
// and then fade back into darkness. Louder sound = bigger, faster wave.
public partial class EchoGame : MonoBehaviour
{
    public static EchoGame Instance { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (FindAnyObjectByType<EchoGame>() == null)
            new GameObject("EchoGame").AddComponent<EchoGame>();
        // Playing again reloads the scene, which wipes everything built at runtime: build it all again
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (s, m) =>
        {
            if (FindAnyObjectByType<EchoGame>() == null) new GameObject("EchoGame").AddComponent<EchoGame>();
        };
    }

    public static int restarts;

    // ---- Tuning: sound -> what you see ----
    const int MaxSounds = 96;                 // must match MAX_SOUNDS in EchoSurface.shader
    // "Volume" is 0..1. Reach and spreading speed are linear in volume.
    const float RangeAtFullVolume = 12f;      // metres the reveal reaches at full volume
    const float RevealSpeedBase = 1.5f;       // m/s the reveal spreads outward for a whisper...
    const float RevealSpeedPerVolume = 3.0f;  // ...up to 4.5 m/s at full volume
    const float BaseLifetime = 2.0f;          // seconds a revealed area stays visible...
    const float LifetimePerVolume = 3.0f;     // ...plus this much more at full volume

    // ---- Voice ----
    const float FullVolumeRms = 0.12f;        // mic RMS (after sensitivity) that counts as volume 1
    const int MicBlock = 256;                 // mic loudness is measured in ~6 ms blocks, so a sharp click isn't averaged away

    // ---- Voice stamina ----
    // Using your voice drains stamina; resting it (staying quiet) refills it.
    // The loudest wave you can make shrinks as stamina falls.
    const float StaminaDrainBase = 0.10f;      // per second of voice...
    const float StaminaDrainPerVolume = 0.25f; // ...plus this much more at full volume (≈3 s of shouting, ≈5 s of talking)
    const float StaminaRecoverRate = 0.2f;     // per second (≈5 s from empty to full)
    const float MinVolumeCap = 0.1f;           // loudest wave possible when almost out of stamina

    // ---- Audio ----
    const float FootstepGain = 0.35f;
    bool silentWalk;
    float PersonalGain => silentWalk ? .25f : 1f;
    float PersonalSpeed => WalkSpeed * PersonalGain;

    // ---- Other sounds ----
    const float FootstepVolume = 0.11f;       // ~1.3 m around your feet
    const float StrideLength = 0.45f;         // metres walked per footstep
    const float BumpVolume = 0.32f;
    const float DoorVolume = 0.22f;

    // ---- Movement (slow and careful) ----
    const float WalkSpeed = 1.0f;             // m/s
    const float WalkAccel = 2.5f;             // m/s² — you ease into and out of steps
    const float MouseSensitivity = 1.6f;
    const float ReachDistance = 2.0f;         // for doors / picking things up
    const float ThrowSpeed = 7.5f;

    // ---- Sound state ----
    readonly Vector4[] soundPos = new Vector4[MaxSounds];
    readonly Vector4[] soundParams = new Vector4[MaxSounds];
    int soundIndex;
    Material surfaceMat;

    // Occlusion cubemaps
    Camera probeCam;
    RenderTexture probeCube, soundDepth;
    bool occlusion;

    // ---- Player ----
    CharacterController body;
    Transform head;
    float yaw, pitch, fallSpeed;
    Vector3 planarVel;
    float strideDistance, bobPhase;
    bool leftFoot;
    float lastContactTime = -10f, lastBumpTime = -10f, shakeUntil;

    // Holding
    Rigidbody held;
    Collider heldCol;
    string prompt = "";

    // ---- Microphone ----
    bool micOk;
    string micName = "";
    AudioClip micClip;
    float[] micBuf = new float[1024];
    float micLevel;
    int micReadPos;
    float[] micChunk = new float[4096];
    float micSensitivity = DefaultMicSensitivity;  // loaded from the saved setting at startup; - / = keys in game, or the settings page
    float voiceTimer, voicePeak, shownVolume;
    float voicePulseInterval = DefaultVoicePulseInterval;  // seconds between voice waves (settings page); loaded at startup
    float stamina = 1f;
    int sfxCount; string lastSfx = "";  // for the self-test
    int soundsMade;
    bool impactSeen; Vector3 firstImpactPos;
    string lastBumpName = "";
    Collider lastContactCollider;

    float startTime;
    GUIStyle textStyle, smallStyle, promptStyle;

    void Awake()
    {
        Instance = this;
        // Always start fullscreen (overrides any window size Windows remembered from earlier runs)
        var native = Screen.currentResolution;
        Screen.SetResolution(native.width, native.height, FullScreenMode.FullScreenWindow);
        Shader.SetGlobalVectorArray("_SoundPos", soundPos);
        Shader.SetGlobalVectorArray("_SoundParams", soundParams);
        Shader.SetGlobalFloat("_EchoNow", 0f);
        Shader.SetGlobalFloat("_EchoBlackout", 0f);
        Shader.SetGlobalFloat("_EchoDistancePass", 0f);

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = Color.black;
        RenderSettings.skybox = null;

        surfaceMat = Resources.Load<Material>("EchoSurface");
        SoundFx.Build();
        micSensitivity = SavedMicSensitivity;
        voicePulseInterval = SavedVoicePulseInterval;
        Shader.SetGlobalFloat("_EchoAmbient", 0f);   // pitch black (the meadow turns on a little moonlight)
        if (LitTest) Shader.SetGlobalFloat("_EchoAmbient", 1.5f);   // testing: see the world without sound
        Shader.SetGlobalFloat("_EchoCozy", 0f);
        Shader.SetGlobalFloat("_RainActive", 0f);   // the meadow switches raindrop splashes on

        // World shortcuts apply only on launch. Tab should still return to the menu.
        var args = System.Environment.GetCommandLineArgs();
        HandleCoopArgs();
        if (Mode == null && !launchHandled)
        {
            launchHandled = true;
            if (System.Array.IndexOf(args, "-wedding") >= 0) Mode = WeddingMode;
            else if (System.Array.IndexOf(args, "-rain") >= 0) Mode = RainMode;
            else if (System.Array.IndexOf(args, "-meadow") >= 0) Mode = "meadow";
            else if (System.Array.IndexOf(args, "-house") >= 0 || System.Array.IndexOf(args, "-selftest") >= 0) Mode = "house";
        }
        if (Mode == null)
        {
            inMenu = true;
            StartStory();
            BuildPlayer();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            return;
        }

        if (Mode == WeddingMode)
        {
            BuildWeddingFloor();
            BuildPlayer();
            WeddingSpawn();
        }
        else if (Mode == RainMode)
        {
            BuildRainFloor();
            BuildPlayer();
            RainSpawn();
        }
        else if (Mode == "meadow")
        {
            BuildPlayer();
            BuildMeadow();
            Teleport(meadowStartPos, meadowStartYaw, 0f);
            head.GetComponent<Camera>().backgroundColor = SkyColor;
        }
        else
        {
            BuildHouse();
            BuildPlayer();
        }
        StartStory();
        if (monster || (Mode=="meadow" && MonsterEnabled && !CoopActive)) LoadCapture();
        SetupOcclusion();
        SetupScans();
        StartScore();
        if (!SelfTestRun || (Mode != WeddingMode && Mode != RainMode &&
            System.Array.IndexOf(args, "story") < 0 && System.Array.IndexOf(args, "escape") < 0 &&
            System.Array.IndexOf(args, "echo") < 0 && System.Array.IndexOf(args, "radio") < 0 &&
            System.Array.IndexOf(args, "tenant") < 0)) StartMic();

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        startTime = Time.time;

        // -selftest runs everything; "-selftest cat,monster" runs just those sections
        int ti = System.Array.IndexOf(args, "-selftest");
        if (ti >= 0 && restarts > 0)
        {
            Debug.Log($"[SelfTest] played again: new house built, monster asleep in its corner: {monster != null && !monster.IsAwake}, you at {body.transform.position}");
            Application.Quit();
        }
        else if (ti >= 0)
        {
            selfTesting = true;
            if (ti + 1 < args.Length && !args[ti + 1].StartsWith("-")) StartCoroutine(SelectedTests(args[ti + 1]));
            else StartCoroutine(SelfTest());
        }
    }

    bool selfTesting;

    // Launch with -selftest: exercises pick up / throw / doors / sounds and logs to Player.log, then quits.
    System.Collections.IEnumerator SelfTest()
    {
        yield return new WaitForSeconds(3f);
        LogFurnitureSettled();

        Prop nearest = null; float best = float.MaxValue;
        foreach (var p in FindObjectsByType<Prop>(FindObjectsSortMode.None))
        {
            float d = Vector3.Distance(p.transform.position, head.position);
            if (p.displayName == "mug" && d < best) { best = d; nearest = p; }
        }
        Debug.Log($"[SelfTest] nearest prop: {nearest?.displayName} at {best:0.00} m");
        Grab(nearest.GetComponent<Rigidbody>());
        yield return new WaitForSeconds(0.6f);
        float holdDist = Vector3.Distance(held.position, head.position + head.forward * 0.85f - head.up * 0.15f);
        Debug.Log($"[SelfTest] holding: {held != null}, distance from hold point: {holdDist:0.00} m");
        Vector3 throwStart = held.position;
        impactSeen = false;
        Release(head.forward * ThrowSpeed + Vector3.up * 0.8f);
        yield return new WaitForSeconds(2f);
        Debug.Log($"[SelfTest] thrown {nearest.displayName} travelled {Vector3.Distance(throwStart, nearest.transform.position):0.00} m; first impact sound {Vector3.Distance(firstImpactPos, body.transform.position):0.00} m from player, {Vector3.Distance(firstImpactPos, nearest.transform.position):0.00} m from where it came to rest");

        // Radio: pick it up, turn it up and down, check it reveals continuously, and is silent at 0
        var radio = FindAnyObjectByType<Radio>();
        int s0 = soundsMade; yield return new WaitForSeconds(2f);
        Debug.Log($"[SelfTest] radio at volume {radio.volume:0.0}: {soundsMade - s0} reveals in 2 s, reach {RangeAtFullVolume * radio.volume:0.0} m");
        Grab(radio.GetComponent<Rigidbody>());
        for (int i = 0; i < 5; i++) radio.Step(+1);
        yield return new WaitForSeconds(1f);
        Debug.Log($"[SelfTest] radio held: {held == radio.GetComponent<Rigidbody>()}, turned up to {radio.volume:0.0} (reach {RangeAtFullVolume * radio.volume:0.0} m)");
        for (int i = 0; i < 12; i++) radio.Step(-1);
        s0 = soundsMade; yield return new WaitForSeconds(2f);
        Debug.Log($"[SelfTest] radio turned to {radio.volume:0.0}: {soundsMade - s0} reveals in 2 s");
        radio.volume = 0.3f;
        Vector3 radioHome = new Vector3(-3.95f, 0.875f, -3.72f);
        Release(Vector3.zero);
        radio.transform.position = radioHome;   // put it back on the table so the table test below isn't blocked by it

        Door door = null; best = float.MaxValue;
        foreach (var d in FindObjectsByType<Door>(FindObjectsSortMode.None))
        {
            if (d.locked) continue;
            float dist = Vector3.Distance(d.transform.position, head.position);
            if (dist < best) { best = dist; door = d; }
        }
        float yaw0 = door.transform.eulerAngles.y;
        door.Toggle(body.transform.position);
        yield return new WaitForSeconds(1.5f);
        Debug.Log($"[SelfTest] door opened: {door.IsOpen}, swung {Mathf.Abs(Mathf.DeltaAngle(yaw0, door.transform.eulerAngles.y)):0} degrees");
        door.Toggle(body.transform.position);
        yield return new WaitForSeconds(1.5f);
        Debug.Log($"[SelfTest] door closed again: {!door.IsOpen}, now {Mathf.Abs(Mathf.DeltaAngle(yaw0, door.transform.eulerAngles.y)):0} degrees from start");
        Debug.Log($"[SelfTest] occlusion: {occlusion}, fullscreen: {Screen.fullScreenMode} {Screen.width}x{Screen.height}");

        // Voice stamina: "shout" (volume 0.9) for 4 s, then stay quiet for 4 s
        testVoiceVolume = 0.9f;
        testVoiceUntil = Time.time + 4f;
        for (int s = 1; s <= 4; s++)
        {
            yield return new WaitForSeconds(1f);
            Debug.Log($"[SelfTest] shouting {s}s: stamina {stamina:0.00}, max wave volume {VolumeCap:0.00} (reach {RangeAtFullVolume * VolumeCap:0.0} m), exhausted {exhausted}");
        }
        micVoiceFrames = micFrames = 0;
        for (int s = 1; s <= 6; s++)
        {
            yield return new WaitForSeconds(1f);
            Debug.Log($"[SelfTest] resting {s}s: stamina {stamina:0.00}, max wave volume {VolumeCap:0.00}, exhausted {exhausted}");
        }
        Debug.Log($"[SelfTest] mic counted as voice in {100f * micVoiceFrames / Mathf.Max(1, micFrames):0}% of frames while resting (room noise)");

        // Audio: walk into the living-room table and listen for thud + scrape
        Debug.Log($"[SelfTest] audio listener: {FindAnyObjectByType<AudioListener>() != null}, clips: {SoundFx.Footsteps.Length} footsteps, thud {SoundFx.FurnitureThud.length:0.00}s, scrape {SoundFx.Scrape.length:0.00}s, creak {SoundFx.Creak.length:0.00}s");
        var tableT = GameObject.Find("Living Table").transform;
        Vector3 table0 = tableT.position;
        body.enabled = false;
        body.transform.position = new Vector3(-5.1f, 0.05f, -4.9f);   // beside the chair, facing the table
        body.enabled = true;
        yaw = 0; pitch = 0;
        int sfxBefore = sfxCount;
        float walkUntil = Time.time + 2.5f;
        while (Time.time < walkUntil)
        {
            body.Move(Vector3.forward * WalkSpeed * Time.deltaTime + Vector3.down * 0.01f);
            yield return null;
        }
        Debug.Log($"[SelfTest] walked into table: sound effects played {sfxCount - sfxBefore} (last: {lastSfx}), table moved {Vector3.Distance(table0, tableT.position) * 100f:0.0} cm; player at {body.transform.position}, last touched {lastBumpName}");

        FindAnyObjectByType<Radio>().volume = 0f;   // keep the bucket test's pictures clean
        yield return StartCoroutine(SelfTestBucket());
        yield return StartCoroutine(SelfTestFurnitureAndCat());
        Application.Quit();
    }

    // ================================================================== sound

    /// Plays an audible 3D sound effect. Also mutes mic detection while it plays,
    /// so the game's own sounds coming out of the speakers don't count as your voice.
    public void PlaySfx(AudioClip clip, Vector3 pos, float gain, float pitchJitter = 0.06f, float pitch = 1f, bool muteMic = true)
    {
        if (clip == null) return;
        var go = new GameObject("sfx " + clip.name);
        go.transform.position = pos;
        var src = go.AddComponent<AudioSource>();
        src.clip = clip;
        src.volume = Mathf.Clamp01(gain);
        src.pitch = pitch * (1f + Random.Range(-pitchJitter, pitchJitter));
        src.spatialBlend = 1f;
        src.minDistance = 1.2f;
        src.maxDistance = 25f;
        src.rolloffMode = AudioRolloffMode.Logarithmic;
        src.Play();
        sfxCount++;
        lastSfx = clip.name;
        float len = clip.length / src.pitch;
        Destroy(go, len + 0.1f);
    }

    /// Called by thrown / knocked objects when they hit something.
    public void Impact(Vector3 pos, float strength, float mass, float gain = 1)
    {
        if (!impactSeen) { impactSeen = true; firstImpactPos = pos; }
        int i = mass > 0.9f ? 0 : mass > 0.35f ? 1 : 2;   // heavier = lower knock
        PlaySfx(SoundFx.Knocks[i], pos, (0.1f + 0.3f * strength)*gain);
        Accent(.65f * strength*gain);
        MakeSound(pos, strength*gain);
    }

    /// Reveals the world around `pos`. Its reach is linear in `volume` (0..1).
    /// `brightness` < 1 is for continuous sources (the radio), whose overlapping pulses add up.
    public void MakeSound(Vector3 pos, float volume, float brightness = 1f, float lifetime = -1f, bool occlude = true, bool heard = true, bool byMonster = false)
    {
        volume = Mathf.Clamp01(volume);
        if (volume <= 0.005f) return;
        float radius = RangeAtFullVolume * volume;
        float speed = RevealSpeedBase + RevealSpeedPerVolume * volume;
        float life = lifetime > 0 ? lifetime : BaseLifetime + LifetimePerVolume * volume;
        float intensity = (0.75f + 0.5f * volume) * brightness;
        soundsMade++;
        if (heard && volume >= .45f) Accent(volume*.32f);
        if (heard && monster != null) monster.Hear(pos, volume);   // everything that makes a sound can be heard by it

        int slot = soundIndex;
        BeginScan(slot);
        soundCurl[slot] = byMonster ? 1 : dread;
        Shader.SetGlobalFloatArray("_SoundCurl", soundCurl);
        soundIndex = (soundIndex + 1) % MaxSounds;
        if (occlusion && occlude) RenderSoundDepth(slot, pos);

        soundPos[slot] = new Vector4(pos.x, pos.y, pos.z, Time.time);
        if (byMonster) intensity += 100f;   // tag: the monster itself isn't lit by its own sounds
        soundParams[slot] = new Vector4(radius, intensity, occlude ? speed : -speed, life);   // negative speed = shader skips occlusion
        Shader.SetGlobalVectorArray("_SoundPos", soundPos);
        Shader.SetGlobalVectorArray("_SoundParams", soundParams);
    }

    readonly float[] soundCurl = new float[MaxSounds];

    void SetupOcclusion()
    {
        var fmt = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RHalf) ? RenderTextureFormat.RHalf : RenderTextureFormat.RFloat;
        occlusion = SystemInfo.supportsCubemapArrayTextures
                    && (SystemInfo.copyTextureSupport & UnityEngine.Rendering.CopyTextureSupport.DifferentTypes) != 0;
        Shader.SetGlobalFloat("_EchoOcclusion", occlusion ? 1f : 0f);
        if (!occlusion) { Debug.LogWarning("[Echo] Occlusion unsupported on this GPU; sound will pass through walls."); return; }

        const int res = 256;
        probeCube = new RenderTexture(res, res, 16, fmt) { dimension = UnityEngine.Rendering.TextureDimension.Cube, name = "ProbeCube" };
        probeCube.Create();
        soundDepth = new RenderTexture(res, res, 0, fmt)
        {
            dimension = UnityEngine.Rendering.TextureDimension.CubeArray,
            volumeDepth = MaxSounds * 6,
            name = "SoundDepth",
        };
        soundDepth.Create();
        Shader.SetGlobalTexture("_SoundDepth", soundDepth);

        var go = new GameObject("Sound Probe");
        probeCam = go.AddComponent<Camera>();
        probeCam.enabled = false;
        probeCam.clearFlags = CameraClearFlags.SolidColor;
        probeCam.backgroundColor = Color.white;        // = 50 m (nothing there)
        probeCam.nearClipPlane = 0.02f;
        probeCam.farClipPlane = 22f;                     // beyond any sound's reach; keeps the big building cheap to render
        probeCam.cullingMask = ~((1 << 2) | (1 << BallLayer) | (1 << Cat.Layer));   // ignore player, held object, balls and the cat
        probeCam.allowMSAA = false;
        probeCam.allowHDR = false;
    }

    void RenderSoundDepth(int slot, Vector3 origin)
    {
        probeCam.transform.position = origin;
        Shader.SetGlobalVector("_EchoProbePos", origin);
        Shader.SetGlobalFloat("_EchoDistancePass", 1f);
        probeCam.RenderToCubemap(probeCube, 63);
        Shader.SetGlobalFloat("_EchoDistancePass", 0f);
        for (int face = 0; face < 6; face++)
            Graphics.CopyTexture(probeCube, face, 0, soundDepth, slot * 6 + face, 0);
    }

    Vector3 Feet => body.transform.position + Vector3.up * 0.12f;

    // ================================================================== building helpers

    Material Tinted(Color c)
    {
        var m = new Material(surfaceMat);
        m.SetColor("_EchoColor", c);
        return m;
    }

    Transform Prim(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material mat = null, Vector3 euler = default)
    {
        var go = GameObject.CreatePrimitive(type);
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localEulerAngles = euler;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat != null ? mat : surfaceMat;
        return go.transform;
    }

    Transform Box(Transform parent, Vector3 pos, Vector3 scale, Vector3 euler = default) => Prim(PrimitiveType.Cube, parent, pos, scale, null, euler);
    Transform Cyl(Transform parent, Vector3 pos, Vector3 scale) => Prim(PrimitiveType.Cylinder, parent, pos, scale);

    static bool LitTest => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-lit") >= 0;   // "-lit": dim light everywhere, for looking at the models

    Transform Group(string name, Vector3 pos, float yawDeg, Vector3 extraEuler = default)
    {
        var t = new GameObject(name).transform;
        t.position = pos;
        t.eulerAngles = new Vector3(extraEuler.x, yawDeg, extraEuler.z);
        return t;
    }

    void SpawnProp(string name, PrimitiveType type, Vector3 pos, Vector3 scale, float mass, Vector3 euler = default)
    {
        var t = Prim(type, null, pos, scale, null, euler);
        t.name = name;
        var rb = t.gameObject.AddComponent<Rigidbody>();
        rb.mass = mass;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        t.gameObject.AddComponent<Prop>().displayName = name;
    }

    void SpawnRadio(Vector3 pos, float yawDeg, float startVolume)
    {
        var root = new GameObject("radio");
        root.transform.position = pos;
        root.transform.rotation = Quaternion.Euler(0, yawDeg, 0);
        var box = root.AddComponent<BoxCollider>();
        box.size = new Vector3(0.32f, 0.18f, 0.12f);
        var rb = root.AddComponent<Rigidbody>();
        rb.mass = 1.2f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        root.AddComponent<Prop>().displayName = "radio";
        receiver = root.AddComponent<Radio>();
        receiver.volume = startVolume;

        // Looks: body, speaker grille, tuning dial, antenna (visual only)
        var parts = new[]
        {
            Prim(PrimitiveType.Cube, root.transform, Vector3.zero, new Vector3(0.32f, 0.18f, 0.12f)),
            Prim(PrimitiveType.Cylinder, root.transform, new Vector3(-0.07f, 0f, 0.062f), new Vector3(0.11f, 0.004f, 0.11f), null, new Vector3(90, 0, 0)),
            Prim(PrimitiveType.Cylinder, root.transform, new Vector3(0.09f, 0.02f, 0.064f), new Vector3(0.045f, 0.006f, 0.045f), null, new Vector3(90, 0, 0)),
            Prim(PrimitiveType.Cylinder, root.transform, new Vector3(0.12f, 0.26f, -0.03f), new Vector3(0.008f, 0.17f, 0.008f), null, new Vector3(0, 0, -15)),
        };
        foreach (var part in parts) Destroy(part.GetComponent<Collider>());
        // Carry handle, stamped grille, tuning marks and a telescoping aerial.
        // Keep the original single collider so throwing and stacking still work.
        var trim = new WeddingMesh();
        trim.Thread(.007f,new Vector3(-.116f,.085f,0),new Vector3(-.116f,.139f,0),
            new Vector3(-.102f,.153f,0),new Vector3(.083f,.153f,0),
            new Vector3(.093f,.139f,0),new Vector3(.093f,.085f,0));
        trim.Hoop(new Vector3(-.07f,0,.068f),.062f,.062f,.0034f);
        for (int k=-7;k<=7;k++)
        {
            float h=k*.007f;
            trim.Bar(new Vector3(-.07f,h,.069f),2*Mathf.Sqrt(.0031f-h*h),.0026f,.003f);
        }
        trim.Hoop(new Vector3(.089f,.02f,.07f),.027f,.027f,.0026f);
        trim.Bar(new Vector3(.093f,.026f,.072f),.003f,.024f,.004f,-28);
        for (int j=0;j<21;j++)trim.Bar(new Vector3(.023f+.0058f*j,-.039f,.063f),.0018f,j%5==0?.022f:.01f,.004f);
        trim.Bar(new Vector3(.082f,-.059f,.062f),.119f,.004f,.005f);
        trim.Bead(new Vector3(.164f,.424f,-.03f),.006f);
        var chrome = Tinted(Color.white);
        chrome.SetFloat("_EchoGlow",.46f);
        chrome.SetFloat("_Cull",0);
        trim.Show(root.transform,"Receiver trim",chrome);
    }

    // Pushing furniture by walking into it (newtons)
    const float PushForceBase = 80f, PushForcePerKg = 3.5f, PushForceMax = 320f;

    const float WallH = 3f, WallT = 0.12f, DoorW = 1.0f, DoorH = 2.1f;

    // Wall running along X at fixed z, from x0 to x1, with door openings centred at `doors`
    void WallX(Transform p, float z, float x0, float x1, params float[] doors)
    {
        float cur = x0;
        foreach (var d in doors)
        {
            Seg(p, cur, d - DoorW / 2, z, true, 0, WallH);
            Seg(p, d - DoorW / 2, d + DoorW / 2, z, true, DoorH, WallH);   // lintel
            cur = d + DoorW / 2;
        }
        Seg(p, cur, x1, z, true, 0, WallH);
    }

    // Wall running along Z at fixed x
    void WallZ(Transform p, float x, float z0, float z1, params float[] doors)
    {
        float cur = z0;
        foreach (var d in doors)
        {
            Seg(p, cur, d - DoorW / 2, x, false, 0, WallH);
            Seg(p, d - DoorW / 2, d + DoorW / 2, x, false, DoorH, WallH);
            cur = d + DoorW / 2;
        }
        Seg(p, cur, z1, x, false, 0, WallH);
    }

    void Seg(Transform p, float a, float b, float fixedCoord, bool alongX, float y0, float y1)
    {
        if (b - a < 0.01f) return;
        float mid = (a + b) / 2, len = b - a, h = y1 - y0;
        if (alongX) Box(p, new Vector3(mid, y0 + h / 2, fixedCoord), new Vector3(len, h, WallT));
        else        Box(p, new Vector3(fixedCoord, y0 + h / 2, mid), new Vector3(WallT, h, len));
    }

    // Door filling the opening centred at `c` in a wall along X (alongX) or along Z
    Door MakeDoor(float c, float fixedCoord, bool alongX, bool locked = false)
    {
        float yawDeg = alongX ? 0f : -90f;     // local +x runs along the wall
        Vector3 hinge = alongX ? new Vector3(c - DoorW / 2 + 0.02f, 0, fixedCoord)
                               : new Vector3(fixedCoord, 0, c - DoorW / 2 + 0.02f);
        var pivot = new GameObject(locked ? "Front Door (locked)" : "Door");
        pivot.transform.position = hinge;
        pivot.transform.rotation = Quaternion.Euler(0, yawDeg, 0);
        var rb = pivot.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        var door = pivot.AddComponent<Door>();
        door.baseYaw = yawDeg;
        door.locked = locked;

        float w = DoorW - 0.05f;
        Box(pivot.transform, new Vector3(w / 2, 1.03f, 0), new Vector3(w, 2.05f, 0.05f));
        Prim(PrimitiveType.Sphere, pivot.transform, new Vector3(w - 0.1f, 1.0f, 0.06f), Vector3.one * 0.07f);
        Prim(PrimitiveType.Sphere, pivot.transform, new Vector3(w - 0.1f, 1.0f, -0.06f), Vector3.one * 0.07f);
        return door;
    }

    // ================================================================== the house
    //
    //  z = 7  +-----------+--------+-------------+
    //         |  Bedroom  |  Bath  |    Study    |
    //  z = 2  +---D-------+---D----+-------D-----+
    //         |            Hallway               D  <- into the big wing (the way out is on its far side)
    //  z = 0  +------D---------+---------D-------+
    //         |   Living room  D    Kitchen      |
    //  z = -7 +----------------+-----------------+
    //        x=-9             x=1               x=9

    void BuildHouse()
    {
        var shell = new GameObject("House").transform;
        Box(shell, new Vector3(0, -0.05f, 0), new Vector3(18.2f, 0.1f, 14.2f));          // floor
        Box(shell, new Vector3(0, WallH + 0.05f, 0), new Vector3(18.2f, 0.1f, 14.2f));   // ceiling

        WallX(shell, -7, -9, 9);
        WallX(shell, 7, -9, 9);
        WallZ(shell, -9, -7, 7);
        WallZ(shell, 9, -7, 7, 1f);           // front door
        WallX(shell, 0, -9, 9, -4f, 5f);      // living / kitchen  <-> hallway
        WallX(shell, 2, -9, 9, -5.5f, 0f, 5.5f); // hallway <-> bedroom / bath / study
        WallZ(shell, 1, -7, 0, -3.5f);        // living <-> kitchen
        WallZ(shell, -2, 2, 7);               // bedroom | bath
        WallZ(shell, 2, 2, 7);                // bath | study

        var livingHall = MakeDoor(-4f, 0, true);
        var kitchenHall = MakeDoor(5f, 0, true);
        var bedHall = MakeDoor(-5.5f, 2, true);
        var bathHall = MakeDoor(0f, 2, true);
        var studyHall = MakeDoor(5.5f, 2, true);
        var livingKitchen = MakeDoor(-3.5f, 1, false);
        var wingDoor = MakeDoor(1f, 9, false);                                        // into the rest of the building
        BuildNav(livingHall, kitchenHall, bedHall, bathHall, studyHall, livingKitchen);
        BuildWing(wingDoor);

        BuildLivingRoom();
        BuildKitchen();
        BuildHallway();
        BuildBedroom();
        BuildBathroom();
        BuildStudy();

        if (CatEnabled && !CoopActive) SpawnCat(new Vector3(-1.5f, 0.02f, -3.5f));
    }

    void BuildLivingRoom()
    {
        // Table with things on it
        var table = Group("Living Table", new Vector3(-4.5f, 0, -3.5f), 0);
        Furnish(table, 15f);
        Box(table, new Vector3(0, 0.75f, 0), new Vector3(1.6f, 0.06f, 0.9f));
        foreach (var lx in new[] { -0.72f, 0.72f })
            foreach (var lz in new[] { -0.38f, 0.38f })
                Box(table, new Vector3(lx, 0.36f, lz), new Vector3(0.07f, 0.72f, 0.07f));
        Cyl(table, new Vector3(-0.1f, 0.785f, -0.18f), new Vector3(0.24f, 0.005f, 0.24f)); // plate
        SpawnProp("mug", PrimitiveType.Cylinder, new Vector3(-4.95f, 0.83f, -3.6f), new Vector3(0.09f, 0.05f, 0.09f), 0.3f);
        SpawnRadio(new Vector3(-3.95f, 0.875f, -3.72f), -20f, 0.3f);
        BuildBucket(new Vector3(-6.3f, 0f, -4.6f));
        SpawnProp("book", PrimitiveType.Cube, new Vector3(-4.15f, 0.80f, -3.38f), new Vector3(0.25f, 0.04f, 0.33f), 0.5f, new Vector3(0, 18, 0));
        SpawnProp("candle", PrimitiveType.Cylinder, new Vector3(-4.45f, 0.865f, -3.3f), new Vector3(0.05f, 0.085f, 0.05f), 0.2f);
        SpawnProp("apple", PrimitiveType.Sphere, new Vector3(-4.6f, 0.84f, -3.68f), Vector3.one * 0.09f, 0.15f);

        BuildChair(Group("Chair", new Vector3(-4.5f, 0, -4.15f), 0));
        BuildChair(Group("Chair (fallen)", new Vector3(-3.25f, 0.23f, -2.65f), 120, new Vector3(0, 0, 90)));

        BuildBookshelf(Group("Bookshelf", new Vector3(-8.75f, 0, -3f), 90), 1);

        // Sofa against the south wall
        var sofa = Group("Sofa", new Vector3(-2f, 0, -6.45f), 0);
        Furnish(sofa, 35f, stable: true);
        Box(sofa, new Vector3(0, 0.225f, 0), new Vector3(2.2f, 0.45f, 0.9f));
        Box(sofa, new Vector3(0, 0.7f, -0.38f), new Vector3(2.2f, 0.5f, 0.18f));
        Box(sofa, new Vector3(-1.0f, 0.3f, 0), new Vector3(0.2f, 0.6f, 0.9f));
        Box(sofa, new Vector3(1.0f, 0.3f, 0), new Vector3(0.2f, 0.6f, 0.9f));
        Dress(sofa, "couch");
        SpawnProp("cushion", PrimitiveType.Cube, new Vector3(-2.5f, 0.52f, -6.4f), new Vector3(0.4f, 0.14f, 0.4f), 0.3f);

        // Floor lamp (tips over easily)
        var lamp = Group("Floor Lamp", new Vector3(-8.3f, 0, -6.3f), 0);
        Furnish(lamp, 5f);
        Cyl(lamp, new Vector3(0, 0.02f, 0), new Vector3(0.3f, 0.02f, 0.3f));
        Cyl(lamp, new Vector3(0, 0.84f, 0), new Vector3(0.04f, 0.8f, 0.04f));
        Cyl(lamp, new Vector3(0, 1.69f, 0), new Vector3(0.35f, 0.12f, 0.35f));

        SpawnProp("cardboard box", PrimitiveType.Cube, new Vector3(-7.4f, 0.2f, -5.6f), Vector3.one * 0.4f, 1.2f, new Vector3(0, 25, 0));

        // A dried-out plant in the corner (tips over if you walk into it)
        var plant = Group("Plant", new Vector3(-8.35f, 0, -4.4f), 30);
        Furnish(plant, 6f);
        Cyl(plant, new Vector3(0, 0.4f, 0), new Vector3(0.45f, 0.4f, 0.45f));
        Dress(plant, "vase");
    }

    void BuildKitchen()
    {
        // Counters along the south and east walls, upper cabinets, fridge
        Box(null, new Vector3(5f, 0.45f, -6.64f), new Vector3(7.6f, 0.9f, 0.6f));
        Box(null, new Vector3(8.64f, 0.45f, -4.0f), new Vector3(0.6f, 0.9f, 4.6f));
        Box(null, new Vector3(5f, 1.95f, -6.76f), new Vector3(4f, 0.7f, 0.35f));
        var fridge = Group("Fridge", new Vector3(8.55f, 0, -0.9f), -90);   // stays put (no physics): door faces the room
        Box(fridge, new Vector3(0, 0.95f, 0), new Vector3(0.75f, 1.9f, 0.8f));
        Dress(fridge, "fridge");
        foreach (var dx in new[] { -0.2f, 0.2f })                                          // stove burners
            foreach (var dz in new[] { -0.13f, 0.13f })
                Cyl(null, new Vector3(3.5f + dx, 0.905f, -6.64f + dz), new Vector3(0.16f, 0.005f, 0.16f));

        SpawnProp("pot", PrimitiveType.Cylinder, new Vector3(2.4f, 0.98f, -6.62f), new Vector3(0.28f, 0.08f, 0.28f), 1.0f);
        SpawnProp("bottle", PrimitiveType.Cylinder, new Vector3(6.0f, 1.05f, -6.62f), new Vector3(0.08f, 0.15f, 0.08f), 0.4f);
        SpawnProp("bottle", PrimitiveType.Cylinder, new Vector3(6.2f, 1.05f, -6.55f), new Vector3(0.08f, 0.15f, 0.08f), 0.4f);
        SpawnProp("bottle", PrimitiveType.Cylinder, new Vector3(8.6f, 1.05f, -3.5f), new Vector3(0.08f, 0.15f, 0.08f), 0.4f);

        // Small round table with two chairs
        var ktable = Group("Kitchen Table", new Vector3(4.5f, 0, -3f), 0);
        Furnish(ktable, 12f);
        Cyl(ktable, new Vector3(0, 0.75f, 0), new Vector3(1.1f, 0.015f, 1.1f));
        Cyl(ktable, new Vector3(0, 0.375f, 0), new Vector3(0.08f, 0.375f, 0.08f));
        Cyl(ktable, new Vector3(0, 0.02f, 0), new Vector3(0.5f, 0.02f, 0.5f));
        BuildChair(Group("Kitchen Chair", new Vector3(4.5f, 0, -3.75f), 0));
        BuildChair(Group("Kitchen Chair", new Vector3(4.5f, 0, -2.25f), 180));
        SpawnProp("mug", PrimitiveType.Cylinder, new Vector3(4.3f, 0.82f, -3f), new Vector3(0.09f, 0.05f, 0.09f), 0.3f);
        SpawnProp("apple", PrimitiveType.Sphere, new Vector3(4.7f, 0.815f, -2.9f), Vector3.one * 0.09f, 0.15f);
    }

    void BuildHallway()
    {
        var side = Group("Side Table", new Vector3(2.5f, 0, 1.76f), 0);
        Furnish(side, 8f);
        Box(side, new Vector3(0, 0.4f, 0), new Vector3(0.8f, 0.8f, 0.35f));
        SpawnProp("vase", PrimitiveType.Cylinder, new Vector3(2.5f, 0.925f, 1.76f), new Vector3(0.12f, 0.12f, 0.12f), 0.6f);
        // Coat rack (tall and tippy)
        var rack = Group("Coat Rack", new Vector3(-8.5f, 0, 1f), 0);
        Furnish(rack, 4f);
        Cyl(rack, new Vector3(0, 0.02f, 0), new Vector3(0.4f, 0.02f, 0.4f));
        Cyl(rack, new Vector3(0, 0.94f, 0), new Vector3(0.05f, 0.9f, 0.05f));
        foreach (var a in new[] { 0f, 120f, 240f })
            Prim(PrimitiveType.Sphere, rack, new Vector3(0, 1.69f, 0) + Quaternion.Euler(0, a, 0) * Vector3.forward * 0.14f, Vector3.one * 0.06f);
        // Picture frames
        Box(null, new Vector3(-1.5f, 1.6f, 0.08f), new Vector3(0.6f, 0.45f, 0.03f));
        Box(null, new Vector3(7.5f, 1.6f, 1.92f), new Vector3(0.5f, 0.7f, 0.03f));
    }

    void BuildBedroom()
    {
        var bed = Group("Bed", new Vector3(-6f, 0, 5.9f), 0);
        Furnish(bed, 50f, stable: true);
        Box(bed, new Vector3(0, 0.2f, 0), new Vector3(1.6f, 0.4f, 2.05f));                  // frame
        Box(bed, new Vector3(0, 0.5f, -0.02f), new Vector3(1.5f, 0.2f, 1.95f));             // mattress
        Box(bed, new Vector3(0, 0.7f, 0.99f), new Vector3(1.6f, 1.4f, 0.08f));              // headboard
        Dress(bed, "mattress");
        SpawnProp("pillow", PrimitiveType.Cube, new Vector3(-6f, 0.67f, 6.45f), new Vector3(0.6f, 0.12f, 0.35f), 0.3f);
        var stand = Group("Nightstand", new Vector3(-7.25f, 0, 6.6f), 0);
        Furnish(stand, 8f);
        Box(stand, new Vector3(0, 0.3f, 0), new Vector3(0.5f, 0.6f, 0.45f));
        SpawnProp("alarm clock", PrimitiveType.Cube, new Vector3(-7.25f, 0.66f, 6.6f), new Vector3(0.15f, 0.1f, 0.08f), 0.3f);
        var wardrobe = Group("Wardrobe", new Vector3(-8.64f, 0, 3.7f), 0);
        Furnish(wardrobe, 60f, stable: true);
        Box(wardrobe, new Vector3(0, 1.0f, 0), new Vector3(0.6f, 2.0f, 1.4f));
        Box(wardrobe, new Vector3(0.31f, 1.0f, 0), new Vector3(0.02f, 1.9f, 0.02f));

        // Something standing in the corner... (it wakes up after a while)
        if (MonsterEnabled && !CoopActive) SpawnMonster(new Vector3(-2.6f, 0.02f, 6.4f), 220f);
    }

    void BuildBathroom()
    {
        Box(null, new Vector3(0f, 0.3f, 6.5f), new Vector3(1.7f, 0.6f, 0.8f));            // bathtub
        Cyl(null, new Vector3(1.45f, 0.2f, 4.2f), new Vector3(0.38f, 0.2f, 0.45f));        // toilet bowl
        Box(null, new Vector3(1.82f, 0.55f, 4.2f), new Vector3(0.2f, 0.5f, 0.45f));        // tank
        Box(null, new Vector3(-1.7f, 0.45f, 3.9f), new Vector3(0.5f, 0.9f, 0.6f));         // sink
        Box(null, new Vector3(-1.93f, 1.5f, 3.9f), new Vector3(0.02f, 0.6f, 0.5f));        // mirror
        SpawnProp("cup", PrimitiveType.Cylinder, new Vector3(-1.7f, 0.96f, 3.75f), new Vector3(0.07f, 0.06f, 0.07f), 0.2f);
    }

    void BuildStudy()
    {
        var desk = Group("Desk", new Vector3(6f, 0, 6.55f), 0);
        Furnish(desk, 20f);
        Box(desk, new Vector3(0, 0.75f, 0), new Vector3(1.6f, 0.05f, 0.7f));
        foreach (var lx in new[] { -0.75f, 0.75f })
            foreach (var lz in new[] { -0.3f, 0.3f })
                Box(desk, new Vector3(lx, 0.365f, lz), new Vector3(0.05f, 0.73f, 0.05f));
        BuildChair(Group("Desk Chair", new Vector3(6f, 0, 5.85f), 0));
        SpawnProp("book", PrimitiveType.Cube, new Vector3(5.6f, 0.80f, 6.5f), new Vector3(0.22f, 0.05f, 0.3f), 0.5f);
        SpawnProp("book", PrimitiveType.Cube, new Vector3(6.4f, 0.80f, 6.6f), new Vector3(0.22f, 0.05f, 0.3f), 0.5f, new Vector3(0, -20, 0));
        BuildBookshelf(Group("Bookshelf", new Vector3(8.75f, 0, 4.5f), 90), 2);
        SpawnProp("box", PrimitiveType.Cube, new Vector3(3.0f, 0.2f, 6.5f), Vector3.one * 0.4f, 1.5f);
        SpawnProp("box", PrimitiveType.Cube, new Vector3(3.5f, 0.2f, 6.45f), Vector3.one * 0.4f, 1.5f, new Vector3(0, 10, 0));
        SpawnProp("box", PrimitiveType.Cube, new Vector3(3.25f, 0.61f, 6.48f), Vector3.one * 0.4f, 1.5f, new Vector3(0, -8, 0));
    }

    void Furnish(Transform t, float mass, bool stable = false)
    {
        var f = t.gameObject.AddComponent<Furniture>();
        f.mass = mass;
        f.stable = stable;
    }

    void BuildChair(Transform c)
    {
        Furnish(c, 5f);
        Box(c, new Vector3(0, 0.45f, 0), new Vector3(0.45f, 0.05f, 0.45f));
        foreach (var lx in new[] { -0.2f, 0.2f })
            foreach (var lz in new[] { -0.2f, 0.2f })
                Box(c, new Vector3(lx, 0.22f, lz), new Vector3(0.04f, 0.45f, 0.04f));
        Box(c, new Vector3(0, 0.75f, -0.21f), new Vector3(0.45f, 0.55f, 0.04f));
        Dress(c, "chair");
    }

    void BuildBookshelf(Transform shelf, int seed)
    {
        Furnish(shelf, 35f, stable: true);
        Box(shelf, new Vector3(-0.6f, 1.0f, 0), new Vector3(0.04f, 2.0f, 0.35f));
        Box(shelf, new Vector3(0.6f, 1.0f, 0), new Vector3(0.04f, 2.0f, 0.35f));
        for (int s = 0; s < 5; s++)
            Box(shelf, new Vector3(0, 0.05f + s * 0.48f, 0), new Vector3(1.2f, 0.03f, 0.35f));
        var rng = new System.Random(seed);
        for (int s = 0; s < 4; s++)
        {
            float x = -0.55f;
            while (x < 0.5f)
            {
                float w = 0.04f + (float)rng.NextDouble() * 0.05f;
                float h = 0.22f + (float)rng.NextDouble() * 0.15f;
                if (rng.NextDouble() < 0.8)
                    Box(shelf, new Vector3(x + w / 2, 0.065f + s * 0.48f + h / 2, 0.02f), new Vector3(w, h, 0.25f));
                x += w + 0.01f;
            }
        }
        Dress(shelf, "shelf");
    }

    // ================================================================== player

    void BuildPlayer()
    {
        var p = new GameObject("Player");
        p.layer = 2; // Ignore Raycast
        p.transform.position = new Vector3(-5.5f, 0.05f, -5.3f);
        body = p.AddComponent<CharacterController>();
        body.height = 1.7f;
        body.radius = 0.3f;
        body.center = new Vector3(0, 0.85f, 0);
        body.minMoveDistance = 0f; // default 1 mm swallows slow first steps at high frame rates
        p.AddComponent<BumpRelay>().onHit = OnBump;

        var camGo = Camera.main != null ? Camera.main.gameObject : new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.GetComponent<Camera>();
        if (cam == null) cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.nearClipPlane = 0.05f;
        cam.fieldOfView = 70f;
        if (camGo.GetComponent<AudioListener>() == null) camGo.AddComponent<AudioListener>();
        head = camGo.transform;
        head.SetParent(p.transform, false);
        head.localPosition = new Vector3(0, 1.6f, 0);
        head.localRotation = Quaternion.identity;
    }

    void OnBump(ControllerColliderHit hit)
    {
        if (hit.normal.y > 0.5f) return; // standing on the floor isn't a bump
        lastBumpName = hit.collider.name;

        var walkDir = hit.moveDirection; walkDir.y = 0;

        // Push whatever you walk into. Called once per frame of contact, so scale to the physics step.
        if (hit.rigidbody != null && !hit.rigidbody.isKinematic && hit.rigidbody != held && walkDir.sqrMagnitude > 1e-4f)
        {
            float frames = Time.deltaTime / Time.fixedDeltaTime;
            var pushed = hit.rigidbody.GetComponent<Furniture>();
            if (pushed != null)
            {
                // Heavier things take more effort. Pushing above the centre of mass tips light,
                // top-heavy things (chairs, lamps); "stable" things are pushed at their centre and slide.
                float force = Mathf.Min(PushForceBase + PushForcePerKg * pushed.mass, PushForceMax);
                Vector3 com = hit.rigidbody.worldCenterOfMass;
                float y = pushed.stable ? com.y : Mathf.Min(hit.point.y, com.y + 0.15f);
                hit.rigidbody.AddForceAtPosition(walkDir.normalized * force * frames, new Vector3(hit.point.x, y, hit.point.z), ForceMode.Force);
            }
            else hit.rigidbody.AddForceAtPosition(walkDir.normalized * 8f * frames, hit.point, ForceMode.Force);
        }
        if (walkDir.sqrMagnitude < 1e-4f || Vector3.Dot(walkDir.normalized, -hit.normal) < 0.3f) return; // only if walking into it

        // A bump is a new thing you walk into (sliding along a wall, or pressing on, doesn't repeat it)
        bool newContact = hit.collider != lastContactCollider || Time.time - lastContactTime > 0.3f;
        lastContactTime = Time.time;
        lastContactCollider = hit.collider;
        if (!newContact || Time.time - lastBumpTime < 0.35f) return;

        lastBumpTime = Time.time;
        Vector3 at = hit.point + hit.normal * 0.08f;
        shakeUntil = Time.time + 0.18f;

        if (hit.collider.GetComponentInParent<Prop>() != null)
        {
            Impact(at, 0.18f, hit.rigidbody != null ? hit.rigidbody.mass : 0.5f, PersonalGain);
            return;
        }

        var furniture = hit.collider.GetComponentInParent<Furniture>();
        var cat = hit.collider.GetComponent<Cat>();
        if (cat != null) { cat.Startle(body.transform.position); return; }
        var mon = hit.collider.GetComponent<Monster>();
        if (mon != null) { mon.Touched(); return; }

        // Furniture thuds (and then scrapes by itself as it slides); walls and fixtures thud deeper
        PlaySfx(furniture != null ? SoundFx.FurnitureThud : SoundFx.WallThud, at, 0.9f*PersonalGain);
        PlayerSound(at, BumpVolume*PersonalGain);
    }

    // ================================================================== interaction

    bool listenOnly;
    float blackout, nextFocusCue;
    Component focusTarget, lastFocusTarget;

    void SetListening(bool enabled)
    {
        listenOnly = enabled;
        lastFocusTarget = null;
        PlaySfx(SoundFx.Focus, head.position, .14f, 0f, enabled ? .58f : 1.45f);
    }

    // Mirror the actual interaction ray. These private cues never call PlayerSound,
    // so they cannot create a reveal, alert the monster or travel to a co-op player.
    void FocusCue(Component target, Vector3 point, float pitchScale)
    {
        focusTarget = target;
        if (!listenOnly || target == lastFocusTarget || Time.time < nextFocusCue) return;
        PlaySfx(SoundFx.Focus, point, .26f, 0f, pitchScale);
        nextFocusCue = Time.time + .24f;
        lastFocusTarget = target;
    }

    void UpdateInteraction()
    {
        prompt = "";
        bool ePressed = Input.GetKeyDown(KeyCode.E);

        float scroll = Input.mouseScrollDelta.y;
        int volumeStep = (scroll > 0 || Input.GetKeyDown(KeyCode.RightBracket)) ? 1
                       : (scroll < 0 || Input.GetKeyDown(KeyCode.LeftBracket)) ? -1 : 0;

        if (held != null)
        {
            var heldRadio = held.GetComponent<Radio>();
            if (held == bucketRb) prompt = UpdateBucketHeld();
            else if (heldRadio != null)
            {
                heldRadio.Step(volumeStep);
                prompt = $"{heldRadio.Track}   /   {heldRadio.volume:P0}    Scroll to tune volume    Click to throw    E to drop";
            }
            else prompt = $"Holding {held.name}  —  [Left click] throw   [E] drop";
            if (Input.GetMouseButtonDown(0)) Release(head.forward * ThrowSpeed + Vector3.up * 0.8f);
            else if (ePressed || Input.GetMouseButtonDown(1)) Release(Vector3.zero);
            return;
        }

        if (!Physics.Raycast(head.position, head.forward, out var hit, ReachDistance, ~((1 << 2) | (1 << BallLayer)), QueryTriggerInteraction.Ignore))
            return;

        if (StoryHit(hit, ePressed)) return;
        if (Mode == WeddingMode && WeddingInteraction(hit, ePressed)) return;

        var door = hit.collider.GetComponentInParent<Door>();
        if (door != null)
        {
            FocusCue(door, hit.point, .72f);
            prompt = door.locked ? StoryGoal() : door.IsOpen ? "[E] close door" : "[E] open door";
            if (ePressed)
            {
                var knob = door.transform.position + door.transform.right * (DoorW - 0.1f) + Vector3.up * 1.0f;
                var at = knob + (head.position - knob).normalized * 0.1f;
                if (door.locked)
                {
                    PlaySfx(SoundFx.Rattle, knob, 0.7f*PersonalGain);
                    PlayerSound(at, (DoorVolume + 0.1f)*PersonalGain);
                }
                else
                {
                    door.Toggle(body.transform.position);
                    PlaySfx(SoundFx.Creak, knob, 0.5f*PersonalGain, 0.12f);
                    PlayerSound(at, DoorVolume*PersonalGain);
                }
            }
            return;
        }

        var petCat = hit.collider.GetComponent<Cat>();
        if (petCat != null)
        {
            FocusCue(petCat, hit.point, 1.55f);
            prompt = "[E] pet the cat";
            if (ePressed) petCat.Pet();
            return;
        }

        var prop = hit.collider.GetComponentInParent<Prop>();
        if (prop != null)
        {
            FocusCue(prop, hit.point, 1.1f);
            var radio = prop.GetComponent<Radio>();
            if (radio != null)
            {
                radio.Step(volumeStep);
                prompt = $"Radio   /   {radio.Track}   /   {radio.volume:P0}    Scroll for volume    E to pick up";
            }
            else prompt = $"[E] pick up {prop.displayName}";
            if (ePressed) Grab(prop.GetComponent<Rigidbody>());
        }
    }

    public bool IsHeld(Rigidbody rb) => rb != null && rb == held;

    static void SetLayer(Transform t, int layer) { t.gameObject.layer = layer; foreach (Transform ch in t) SetLayer(ch, layer); }

    void Grab(Rigidbody rb)
    {
        if (rb == null) return;
        held = rb;
        heldCol = rb.GetComponent<Collider>();
        held.useGravity = false;
        SetLayer(held.transform, 2);            // invisible to raycasts and sound occlusion
        Physics.IgnoreCollision(heldCol, body, true);
    }

    void Release(Vector3 velocity)
    {
        pourTilt = 0f;
        held.useGravity = true;
        SetLayer(held.transform, 0);
        held.linearVelocity = velocity;
        held.angularVelocity = Random.insideUnitSphere * (velocity == Vector3.zero ? 0f : 6f);
        // Keep ignoring the player briefly so a throw can't clip you and "land" at your feet
        StartCoroutine(RestoreCollision(heldCol, 0.5f));
        held = null;
        heldCol = null;
    }

    System.Collections.IEnumerator RestoreCollision(Collider c, float delay)
    {
        yield return new WaitForSeconds(delay);
        if (c != null && (held == null || c.attachedRigidbody != held)) Physics.IgnoreCollision(c, body, false);
    }

    void FixedUpdate()
    {
        if (held == null) return;
        Vector3 target = head.position + head.forward * 0.85f - head.up * 0.15f;
        Vector3 delta = target - held.position;
        if (delta.magnitude > 2.5f) { Release(Vector3.zero); return; }  // got snagged
        held.linearVelocity = delta * 12f;
        held.angularVelocity *= 0.85f;
        if (held == bucketRb) FixedUpdateBucket();
    }

    // ================================================================== microphone

    void StartMic()
    {
        if (Microphone.devices.Length == 0) return;
        micName = Microphone.devices[0];
        Microphone.GetDeviceCaps(null, out int minF, out int maxF);
        int freq = maxF == 0 ? 44100 : Mathf.Clamp(44100, minF, maxF);
        micClip = Microphone.Start(null, true, 1, freq);
        micReadPos = 0;
        micOk = micClip != null;
    }

    /// Loudness of everything the mic recorded since the last call: the RMS of the loudest ~6 ms block,
    /// so every sample is looked at (nothing slips between frames) and a sharp click counts at full strength.
    float ReadMicLevel()
    {
        int pos = Microphone.GetPosition(null);
        if (pos < 0 || micClip == null) return 0f;
        int total = micClip.samples;
        int n = (pos - micReadPos + total) % total;
        if (n == 0) return 0f;
        if (n > micChunk.Length) { micReadPos = (pos - micChunk.Length + total) % total; n = micChunk.Length; }   // long hitch: newest samples only
        if (micReadPos + n <= total)
            ReadMicSamples(micReadPos, n, 0);
        else
        {
            int first = total - micReadPos;   // wraps around the end of the looping clip
            ReadMicSamples(micReadPos, first, 0);
            ReadMicSamples(0, n - first, first);
        }
        micReadPos = pos;

        float loudest = 0f;
        for (int b = 0; b < n; b += MicBlock)
        {
            int end = Mathf.Min(n, b + MicBlock);
            float sum = 0f;
            for (int i = b; i < end; i++) sum += micChunk[i] * micChunk[i];
            loudest = Mathf.Max(loudest, Mathf.Sqrt(sum / (end - b)));
        }
        return loudest;
    }

    void ReadMicSamples(int from, int count, int into)
    {
        if (micBuf.Length < count) micBuf = new float[count];
        micClip.GetData(micBuf, from);
        System.Array.Copy(micBuf, 0, micChunk, into, count);
    }

    // ================================================================== loop

    void Update()
    {
        Shader.SetGlobalFloat("_EchoNow", Time.time);

        if (Input.GetKeyDown(KeyCode.Escape) && !selfTesting)
        {
            if (inSettings) { inSettings = false; return; }   // Esc on the settings page goes back to the title menu
            if (inCoopPage) { if (typingAddress) typingAddress = false; else inCoopPage = false; return; }
            Application.Quit();
        }
        if (FollowHost()) return;   // co-op: off to the host's world
        UpdateCoop();
        if (inMenu)
        {
            if (inSettings) { UpdateSettings(); return; }
            if (inCoopPage) { UpdateCoopPage(); return; }
            if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3)) { OpenSettings(); return; }
            if (Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.Keypad4)) { OpenCoopPage(); return; }
            if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) GoTo("house");
            if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) GoTo("meadow");
            if (Input.GetKeyDown(KeyCode.Alpha5) || Input.GetKeyDown(KeyCode.Keypad5)) GoTo(WeddingMode);
            if (Input.GetKeyDown(KeyCode.Alpha6) || Input.GetKeyDown(KeyCode.Keypad6)) GoTo(RainMode);
            return;
        }
        if (Input.GetKeyDown(KeyCode.Tab) && !selfTesting) { GoTo(null); return; }   // back to the title menu
        UpdateScore();
        if (Input.GetKeyDown(KeyCode.V)) SetListening(!listenOnly);
        blackout = Mathf.MoveTowards(blackout, listenOnly ? 1f : 0f, Time.deltaTime * 3f);
        Shader.SetGlobalFloat("_EchoBlackout", blackout);
        if (Input.GetKeyDown(KeyCode.F3)) showMic = !showMic;
        if (UpdateCaught()) return;   // being caught: no control for a moment
        if (UpdateEscape()) return;   // made it outside
        if (Input.GetMouseButtonDown(0) && Cursor.lockState != CursorLockMode.Locked)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        // Look
        yaw += Input.GetAxis("Mouse X") * MouseSensitivity;
        pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * MouseSensitivity, -85f, 85f);
        body.transform.rotation = Quaternion.Euler(0, yaw, 0);

        // Walk — slow, with gentle acceleration
        var input = new Vector3(Input.GetAxisRaw("Horizontal"), 0, Input.GetAxisRaw("Vertical"));
        if (input.sqrMagnitude > 1f) input.Normalize();
        if (!selfTesting) silentWalk = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        var wish = body.transform.TransformDirection(input) * PersonalSpeed;
        planarVel = Vector3.MoveTowards(planarVel, wish, WalkAccel * Time.deltaTime);
        planarVel = Vector3.ClampMagnitude(planarVel,PersonalSpeed);
        fallSpeed = body.isGrounded ? -1f : fallSpeed - 9.81f * Time.deltaTime;
        var before = body.transform.position;
        body.Move((planarVel + Vector3.up * fallSpeed) * Time.deltaTime);
        var moved = body.transform.position - before;
        moved.y = 0;

        // Footsteps: a small sound at alternating feet every stride
        if (body.isGrounded && moved.magnitude > 0.0005f)
        {
            strideDistance += moved.magnitude;
            bobPhase += moved.magnitude / StrideLength * Mathf.PI;
            if (strideDistance >= StrideLength)
            {
                strideDistance -= StrideLength;
                leftFoot = !leftFoot;
                var foot = Feet + body.transform.right * (leftFoot ? -0.12f : 0.12f);
                PlaySfx(StepClip(foot), foot, FootstepGain*PersonalGain, 0.08f);
                PlayerSound(foot, FootstepVolume*PersonalGain);
            }
        }

        // Head: subtle walking bob + bump shake
        float bob = Mathf.Abs(Mathf.Sin(bobPhase)) * 0.03f;
        Vector3 shake = Time.time < shakeUntil ? Random.insideUnitSphere * 0.025f : Vector3.zero;
        head.localPosition = new Vector3(0, 1.6f - bob, 0) + shake;
        head.localRotation = Quaternion.Euler(pitch, 0, 0);

        focusTarget = null;
        manualCall = false;
        UpdateInteraction();
        if (PlayerCaught) return;
        if (Mode == WeddingMode) UpdateWedding();
        UpdateStory();
        if (focusTarget == null) lastFocusTarget = null;
        KickBalls();
        if (Mode == "meadow") UpdateMeadow();
        if (Mode == RainMode) UpdateRainFloor();

        // Mic sensitivity: - / =
        if (Input.GetKeyDown(KeyCode.Minus)) micSensitivity = SavedMicSensitivity = micSensitivity / 1.25f;
        if (Input.GetKeyDown(KeyCode.Equals)) micSensitivity = SavedMicSensitivity = micSensitivity * 1.25f;

        // Voice: no threshold. Whatever the mic hears (scaled by sensitivity) counts, however faint or short.
        shownVolume = Mathf.MoveTowards(shownVolume, 0f, Time.deltaTime * 0.8f);
        bool voicing = false;
        float rawVolume = 0f;
        if (micOk)
        {
            micLevel = ReadMicLevel();
            rawVolume = Mathf.Clamp01(micLevel * micSensitivity / FullVolumeRms);
            voicing = rawVolume > 0f;
            if (voicing) micVoiceFrames++;
            micFrames++;
        }
        if (Time.time < testVoiceUntil) { voicing = true; rawVolume = testVoiceVolume; }
        ProcessVoice(voicing, rawVolume, Time.deltaTime);

    }

    // ================================================================== voice stamina

    float testVoiceUntil, testVoiceVolume;  // self-test only
    int micVoiceFrames, micFrames;          // self-test only
    bool exhausted;

    /// The loudest wave your voice can currently make.
    float VolumeCap => Mathf.Lerp(MinVolumeCap, 1f, stamina);

    void ProcessVoice(bool voicing, float rawVolume, float dt)
    {
        if (exhausted && stamina >= 0.2f) exhausted = false;

        // Stamina: with no threshold the mic always hears something, so it's a balance rather than talk-vs-rest:
        // quiet sounds let it recover, loud ones drain it (shouting empties it in ~3 s, as before).
        float v = voicing ? rawVolume : 0f;
        float rate = StaminaRecoverRate * (1f - v) - (StaminaDrainBase + StaminaDrainPerVolume) * v;
        stamina = Mathf.Clamp01(stamina + rate * dt);
        if (stamina <= 0.01f) exhausted = true;
        if (voicing && !exhausted) voicePeak = Mathf.Max(voicePeak, Mathf.Min(rawVolume, VolumeCap));   // loudest moment since the last pulse

        // A steady pulse: every voicePulseInterval seconds, one wave as loud as the loudest voice since the last one
        // (nothing shows if you were quiet the whole time).
        voiceTimer += dt;
        if (voiceTimer >= voicePulseInterval)
        {
            voiceTimer = 0f;
            if (voicePeak > 0f)
            {
                float level=voicePeak*PersonalGain;
                PlayerSound(Feet,level);
                if (Mode == RainMode) IntercomSignal(head.position,level);
                shownVolume = Mathf.Max(shownVolume,level);
            }
            voicePeak = 0f;
        }
    }

    /// No colour anywhere: on-screen text and bars are grey too (same weighting as the shaders).
    static Color Gray(float r, float g, float b, float a = 1f)
    {
        float l = 0.299f * r + 0.587f * g + 0.114f * b;
        return new Color(l, l, l, a);
    }

    bool showMic;

    void OnGUI()
    {
        if (textStyle == null)
        {
            textStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            smallStyle = new GUIStyle(GUI.skin.label) { fontSize = 13 };
            promptStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.MiddleCenter };
        }
        if (Escaped) { OnGUIEscape(); return; }   // the win screen covers everything
        if (inMenu)
        {
            if (inSettings) OnGUISettings();
            else if (inCoopPage) OnGUICoopPage();
            else { OnGUIMenu(); OnGUICoopHud(); }
            return;
        }
        bool help = Input.GetKey(KeyCode.H);
        if (listenOnly && !help) return;
        if (!listenOnly) OnGUICoopHud();
        if (PlayerCaught) return;
        OnGUIStory(help);
        float a = help ? 1f : Mathf.Clamp01((7f - (Time.time - startTime)) * .6f);
        if (a > 0)
        {
            string cue = StoryGoal();
            string hint = micOk ? "Speak, or look down as you walk to see your footsteps." : "Look down as you walk to see your footsteps.";
            string keys = help
                ? "WASD   walk     /     Hold Shift   silent     /     Mouse   look     /     E   interact     /     Click   throw     /     Scroll   radio\n" +
                  "Q   locate     /     J   replay log     /     V   sound only     /     M   score     /     F3   mic levels     /     -  =   sensitivity     /     Tab   menu     /     Esc   quit"
                : hint + "     Shift   silent     /     V   sound only     /     Q   locate     /     Hold H   case notes";
            textStyle.fontSize = Mathf.Clamp(Screen.width / 65, 13, 22);
            textStyle.normal.textColor = new Color(1,1,1,.85f*a);
            GUI.Label(new Rect(12, Screen.height*.69f, Screen.width-24, 96), cue + "\n" + keys, textStyle);
            textStyle.fontSize = 22;
        }

        if (listenOnly) return;
        if (silentWalk)
        {
            promptStyle.normal.textColor = new Color(1,1,1,.58f);
            GUI.Label(new Rect(0, Screen.height*.88f, Screen.width, 30), "S I L E N T    /    25%",promptStyle);
        }
        if (prompt != "")
        {
            promptStyle.normal.textColor = Gray(0.75f, 0.9f, 1f, 0.55f);
            GUI.Label(new Rect(0, Screen.height * 0.55f, Screen.width, 30), prompt, promptStyle);
        }

        // A breath meter only while speaking or recovering.
        if (micOk && (stamina < .999f || shownVolume > .08f))
        {
            float yMic = Screen.height - 34;
            var oldColor = GUI.color;
            for (int j = -18; j <= 18; ++j)
            {
                float u = Mathf.Abs(j) / 18f;
                float height = 2 + shownVolume * (1-u) * (12 + 9*Mathf.Cos(j*2.4f));
                GUI.color = new Color(1,1,1, u <= stamina ? .68f : .16f);
                GUI.DrawTexture(new Rect(Screen.width*.5f + j*5 - 1, yMic-height*.5f, 2, height), Texture2D.whiteTexture);
            }
            GUI.color = oldColor;
            if (exhausted)
            {
                promptStyle.normal.textColor = Color.white;
                GUI.Label(new Rect(0,yMic-35,Screen.width,24), "Stay quiet to catch your breath.", promptStyle);
            }
        }

        if (!showMic) return;
        float x = 16, y = Screen.height - 34, w = 180, h = 6;
        smallStyle.normal.textColor = Gray(1, 1, 1, 0.35f);
        GUI.Label(new Rect(x, y - 20, 1100, 20), micOk
            ? $"Mic: {micName}   sensitivity x{micSensitivity:0.00} (- / =)   pulse every {voicePulseInterval:0.0} s   voice {shownVolume * 100f:0}%  →  reach {RangeAtFullVolume * shownVolume:0.0} m{(occlusion ? "" : "   [no occlusion]")}"
            : "No microphone found", smallStyle);
        if (micOk)
        {
            float full = FullVolumeRms / micSensitivity;
            var old = GUI.color;
            GUI.color = Gray(1, 1, 1, 0.15f);
            GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
            GUI.color = Gray(0.55f, 0.85f, 1f, 0.6f);
            GUI.DrawTexture(new Rect(x, y, w * Mathf.Clamp01(micLevel / full), h), Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
