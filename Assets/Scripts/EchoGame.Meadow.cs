using System.Collections.Generic;
using UnityEngine;

// The Meadow: a quiet summer night outside. Rolling grass, trees full of songbirds, a pond with a frog,
// a stepping-stone path that loops around it, lanterns along the way, and a little cabin with a fire
// and wind chimes on the porch. A faint moonlight shows the shapes of things; sounds still light them up.
// Every so often a soft rain passes over (the patter lights the grass), then the birds start up again.
public partial class EchoGame
{
    // ---- Look ----
    const float MeadowAmbient = 0f;            // no moonlight: pitch black until a sound lights things up
    const bool MeadowPitchBlack = true;        // hides the always-on glows (stars, moon, lanterns, windows, fire, fireflies)
    static readonly Color SkyColor = Color.black;

    // ---- Layout ----
    const float MeadowHalf = 75f, MeadowStep = 1.5f, MeadowWall = 68f;
    static readonly Vector2 PondXZ = new Vector2(2f, -22f), CabinXZ = new Vector2(2f, 8f);
    const float PondRadius = 7.5f;
    const int TreeCount = 95, EdgeTreeCount = 70, BirdCount = 16;
    const int BushCount = 60;
    const string PixelTreeRoot = "ThirdParty/PSXTrees/";   // Retro PSX Style Tree Pack (Elegant Crow, CC0), in Resources
    const int PixelTreeModels = 36, PixelBushModels = 8;
    const string PixelNatureRoot = "ThirdParty/PSXNature/";   // Retro PSX Nature Pack (Elegant Crow, CC0), summer versions
    const int NatureTreeModels = 8, NatureBushModels = 8, NatureGrassModels = 9;
    const float GrassRadius = 56f, TuftsPerM2 = 0.6f;

    // ---- Weather ----
    const float ClearMin = 80f, ClearMax = 160f, RainMin = 50f, RainMax = 100f;
    const float RainFade = 9f;                 // seconds for the rain to come and go
    const float RainDropsPerSecond = 400f;     // drops falling around you at full rain; each one lights the spot it lands on
    const float RainRadius = 12f;              // ...within this many metres of you
    const float DropLightRadius = 0.45f, DropLightIntensity = 0.9f, DropLightLife = 0.6f;
    const int MaxDrops = 256;                  // must match MAX_DROPS in EchoSurface.shader
    const float FireflyRate = MeadowPitchBlack ? 0f : 7f;

    // ---- Which world ----
    public static string Mode;                 // Active world, or null for the title menu (survives scene reloads)
    static bool launchHandled;
    bool inMenu;

    // ---- State ----
    System.Random mrng;
    float MR(float a, float b) => a + (float)mrng.NextDouble() * (b - a);
    readonly List<Vector3> pathPts = new List<Vector3>();
    readonly List<Vector3> perches = new List<Vector3>();
    readonly List<Bird> birds = new List<Bird>();
    Material particleMat;
    readonly Vector4[] dropLights = new Vector4[MaxDrops];
    readonly List<Vector4> fallingDrops = new List<Vector4>();   // xyz = where it will land, w = when
    int dropIndex;
    float waterY, rain, weatherUntil, dropAcc, nextRainGlow, nextCricket, nextFrog, nextChime, nextFireGlow;
    bool raining, wasRaining;
    AudioSource rainSrc, windSrc;
    ParticleSystem rainPS, firefliesPS;
    Transform sky, fireGlow;
    Mesh starMesh; Color[] starColors; float starsAppliedFor = -1f;
    Vector3 chimePos, firePos;

    public int meadowTrees, meadowBlades, meadowFlowers, birdSongs, rainDrops, crickets, chimeRings, frogCroaks;
    public float PathLength { get; private set; }
    public bool Raining => rain > 0.25f;
    public float RainLevel => rain;

    // ================================================================== ground

    static float RawH(float x, float z) =>
        0.9f * Mathf.Sin(x * 0.045f + 0.7f) * Mathf.Cos(z * 0.038f)
      + 0.5f * Mathf.Sin(x * 0.11f + 1.3f) * Mathf.Sin(z * 0.09f + 0.4f)
      + 0.2f * Mathf.Sin((x + z) * 0.21f)
      + 0.00024f * (x * x + z * z);            // rises gently toward the edges, like a valley

    /// Ground height: rolling hills, flat around the cabin (at 0), a hollow for the pond.
    public float GroundH(float x, float z)
    {
        float h = RawH(x, z) - RawH(CabinXZ.x, CabinXZ.y);
        float dc = Vector2.Distance(new Vector2(x, z), CabinXZ);
        h = Mathf.Lerp(h, 0f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(13f, 7f, dc)));
        float dp = Vector2.Distance(new Vector2(x, z), PondXZ);
        h -= 1.3f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(PondRadius + 2.5f, PondRadius - 3.5f, dp));
        return h;
    }

    Vector3 OnGround(float x, float z, float up = 0f) => new Vector3(x, GroundH(x, z) + up, z);

    // The stepping-stone path: a wobbly loop around the pond, passing the cabin at the top
    static Vector3 PathAt(float t) => new Vector3(
        PondXZ.x + (27f + 3f * Mathf.Sin(3f * t)) * Mathf.Cos(t), 0,
        PondXZ.y + (25f + 3f * Mathf.Cos(2f * t)) * Mathf.Sin(t));

    float DistToPath(Vector3 p)
    {
        float best = float.MaxValue;
        foreach (var q in pathPts) { float dx = p.x - q.x, dz = p.z - q.z; best = Mathf.Min(best, dx * dx + dz * dz); }
        return Mathf.Sqrt(best);
    }

    bool InCabin(Vector3 p) => Mathf.Abs(p.x - CabinXZ.x) < 3.3f && Mathf.Abs(p.z - CabinXZ.y) < 2.8f;
    bool OnStones(Vector3 p) => DistToPath(p) < 0.7f;

    /// Footstep sound for where you are: soft grass, or stone / wood.
    AudioClip StepClip(Vector3 foot)
    {
        if (Mode == RainMode && foot.z > 0) return wetSteps[Random.Range(0,wetSteps.Length)];
        if (Mode == "meadow" && !OnStones(foot) && !InCabin(foot))
            return MeadowSounds.GrassSteps[Random.Range(0, MeadowSounds.GrassSteps.Length)];
        return SoundFx.Footsteps[Random.Range(0, SoundFx.Footsteps.Length)];
    }

    // ================================================================== build

    void BuildMeadow()
    {
        mrng = new System.Random(77);
        MeadowSounds.Build();
        particleMat = Resources.Load<Material>("EchoParticle");
        Shader.SetGlobalFloat("_EchoAmbient", LitTest ? 1.5f : MeadowAmbient);
        Shader.SetGlobalFloat("_EchoCozy", 1f);

        for (int i = 0; i < 400; i++) pathPts.Add(PathAt(i * Mathf.PI * 2f / 400));
        PathLength = 0f;
        for (int i = 0; i < pathPts.Count; i++) PathLength += Vector3.Distance(pathPts[i], pathPts[(i + 1) % pathPts.Count]);

        BuildTerrain();
        BuildPond();
        BuildPath();
        BuildCabin();
        BuildTrees();
        BuildGrassAndFlowers();
        BuildBushesAndRocks();
        BuildSky();
        BuildWeather();
        InitRainDrops();

        // A big flat-ish "room" for the cat to roam, around the cabin
        AddRoom("meadow by the cabin", -5f, -5f, 9f, 3.2f);   // the lawn in front of the porch
        if (CatEnabled && !CoopActive) SpawnCat(OnGround(4.5f, 1.5f, 0.05f));

        meadowStartPos = OnGround(2f, 1.2f, 0.1f);
        meadowStartYaw = 180f;
        var stand = Group("Trail radio",OnGround(1.13f,.24f),0);
        Cyl(stand,new Vector3(0,.29f,0),new Vector3(.56f,.32f,.56f));
        SpawnRadio(stand.position+Vector3.up*.714f,24,.3f);
    }

    Vector3 meadowStartPos; float meadowStartYaw;

    void BuildTerrain()
    {
        int n = Mathf.RoundToInt(MeadowHalf * 2 / MeadowStep) + 1;
        var verts = new Vector3[n * n];
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                float x = -MeadowHalf + i * MeadowStep, z = -MeadowHalf + j * MeadowStep;
                verts[j * n + i] = new Vector3(x, GroundH(x, z), z);
            }
        var tris = new int[(n - 1) * (n - 1) * 6];
        int k = 0;
        for (int j = 0; j < n - 1; j++)
            for (int i = 0; i < n - 1; i++)
            {
                int a = j * n + i, b = a + 1, c = a + n, d = c + 1;
                tris[k++] = a; tris[k++] = c; tris[k++] = b;
                tris[k++] = b; tris[k++] = c; tris[k++] = d;
            }
        var mesh = new Mesh { name = "meadow ground", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.vertices = verts;
        mesh.uv = Const(verts.Length);
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        var go = new GameObject("Ground");
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = Tinted(new Color(0.5f, 0.78f, 0.42f));
        go.AddComponent<MeshCollider>().sharedMesh = mesh;

        // Invisible fence at the edge of the world (behind a ring of trees)
        foreach (var (pos, size) in new[] {
            (new Vector3(0, 3, MeadowWall), new Vector3(MeadowWall * 2, 8, 1)), (new Vector3(0, 3, -MeadowWall), new Vector3(MeadowWall * 2, 8, 1)),
            (new Vector3(MeadowWall, 3, 0), new Vector3(1, 8, MeadowWall * 2)), (new Vector3(-MeadowWall, 3, 0), new Vector3(1, 8, MeadowWall * 2)) })
        {
            var w = new GameObject("edge");
            w.transform.position = pos;
            w.AddComponent<BoxCollider>().size = size;
        }
    }

    static Vector2[] Const(int n)
    {
        var uv = new Vector2[n];
        for (int i = 0; i < n; i++) uv[i] = new Vector2(0.5f, 0.5f);
        return uv;
    }

    void BuildPond()
    {
        waterY = float.MaxValue;
        for (int i = 0; i < 32; i++)
        {
            float a = i * Mathf.PI * 2 / 32;
            waterY = Mathf.Min(waterY, GroundH(PondXZ.x + Mathf.Cos(a) * (PondRadius + 1.2f), PondXZ.y + Mathf.Sin(a) * (PondRadius + 1.2f)));
        }
        waterY -= 0.06f;
        // A flat disc of water (you can wade right up to it; it holds you up like a shallow pond would)
        int ring = 48;
        var v = new Vector3[ring + 1];
        var t = new int[ring * 3];
        v[0] = new Vector3(PondXZ.x, waterY, PondXZ.y);
        for (int i = 0; i < ring; i++)
        {
            float a = -i * Mathf.PI * 2 / ring;
            v[i + 1] = new Vector3(PondXZ.x + Mathf.Cos(a) * (PondRadius + 1.3f), waterY, PondXZ.y + Mathf.Sin(a) * (PondRadius + 1.3f));
            t[i * 3] = 0; t[i * 3 + 1] = i + 1; t[i * 3 + 2] = (i + 1) % ring + 1;
        }
        var m = new Mesh { name = "pond", vertices = v, uv = Const(v.Length), triangles = t };
        m.RecalculateNormals(); m.RecalculateBounds();
        var go = new GameObject("Pond");
        go.AddComponent<MeshFilter>().sharedMesh = m;
        var water = Tinted(new Color(0.45f, 0.65f, 1f));
        water.SetFloat("_EchoReach", 1.4f);
        go.AddComponent<MeshRenderer>().sharedMaterial = water;
        go.AddComponent<MeshCollider>().sharedMesh = m;

        // Lily pads
        var pad = Tinted(new Color(0.55f, 0.9f, 0.5f));
        pad.SetFloat("_EchoGlow", 0.25f);
        for (int i = 0; i < 9; i++)
        {
            float a = MR(0, Mathf.PI * 2), r = MR(1.5f, PondRadius - 0.5f);
            var p = ProcMesh.Show("lily pad", null, Blob, pad, 1, new Vector3(PondXZ.x + Mathf.Cos(a) * r, waterY + 0.01f, PondXZ.y + Mathf.Sin(a) * r));
            p.localScale = new Vector3(MR(0.25f, 0.4f), 0.012f, MR(0.25f, 0.4f));
            p.localRotation = Quaternion.Euler(0, MR(0, 360), 0);
        }

        // A bench looking over the water
        var bench = Group("Bench", OnGround(PondXZ.x, PondXZ.y + PondRadius + 3.2f), 180f);
        Box(bench, new Vector3(0, 0.45f, 0), new Vector3(1.6f, 0.06f, 0.45f));
        Box(bench, new Vector3(0, 0.75f, 0.22f), new Vector3(1.6f, 0.4f, 0.05f), new Vector3(-10, 0, 0));
        foreach (var lx in new[] { -0.7f, 0.7f }) Box(bench, new Vector3(lx, 0.22f, 0), new Vector3(0.08f, 0.44f, 0.4f));
    }

    static Mesh blobMesh, coneMesh;
    static Mesh Blob => blobMesh != null ? blobMesh : blobMesh = ProcMesh.SmoothLoft(
        new[] { new Vector3(0, -1, 0), new Vector3(0, -0.55f, 0), new Vector3(0, 0.15f, 0), new Vector3(0, 0.7f, 0), new Vector3(0, 1, 0) },
        new[] { new Vector2(0.25f, 0.25f), new Vector2(0.85f, 0.85f), new Vector2(1f, 1f), new Vector2(0.75f, 0.75f), new Vector2(0.2f, 0.2f) }, 3, 12);
    static Mesh Cone => coneMesh != null ? coneMesh : coneMesh = ProcMesh.SmoothLoft(
        new[] { new Vector3(0, 0, 0), new Vector3(0, 0.12f, 0), new Vector3(0, 0.55f, 0), new Vector3(0, 1, 0) },
        new[] { new Vector2(1f, 1f), new Vector2(0.95f, 0.95f), new Vector2(0.5f, 0.5f), new Vector2(0.03f, 0.03f) }, 3, 12);

    void BuildPath()
    {
        // Flat stepping stones, a little over a step apart, combined into one mesh
        var stones = new List<CombineInstance>();
        float along = 0f;
        for (int i = 0; i < pathPts.Count; i++)
        {
            Vector3 a = pathPts[i], b = pathPts[(i + 1) % pathPts.Count];
            along += Vector3.Distance(a, b);
            if (along < 1.15f) continue;
            along = 0f;
            Vector3 side = Vector3.Cross(Vector3.up, (b - a).normalized) * MR(-0.25f, 0.25f);
            Vector3 p = OnGround(a.x + side.x, a.z + side.z, 0.02f);
            stones.Add(new CombineInstance
            {
                mesh = Blob,
                transform = Matrix4x4.TRS(p, Quaternion.Euler(0, MR(0, 180), 0), new Vector3(MR(0.3f, 0.42f), 0.05f, MR(0.24f, 0.34f)))
            });
        }
        var m = new Mesh { name = "stepping stones", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        m.CombineMeshes(stones.ToArray(), true, true);
        var go = new GameObject("Stepping stones");
        go.AddComponent<MeshFilter>().sharedMesh = m;
        go.AddComponent<MeshRenderer>().sharedMaterial = Tinted(new Color(0.85f, 0.8f, 0.72f));

        // Lanterns along the way: a warm glow you can see without making a sound
        var glows = new GlowBuilder();
        for (int i = 0; i < 9; i++)
        {
            float t = i * Mathf.PI * 2f / 9 + 0.2f;
            Vector3 p = PathAt(t), outward = (p - new Vector3(PondXZ.x, 0, PondXZ.y)).normalized;
            Vector3 b = OnGround(p.x + outward.x * 1.1f, p.z + outward.z * 1.1f);
            var post = Group("Lantern", b, 0);
            Box(post, new Vector3(0, 0.55f, 0), new Vector3(0.08f, 1.1f, 0.08f));
            Box(post, new Vector3(0, 1.2f, 0), new Vector3(0.2f, 0.22f, 0.2f));
            glows.Cross(b + Vector3.up * 1.2f, 0.18f, new Color(1f, 0.72f, 0.38f, 0.9f));
            glows.Cross(b + Vector3.up * 1.2f, 0.7f, new Color(1f, 0.6f, 0.3f, 0.18f));
        }
        glows.Show("lantern glow", particleMat);
    }

    void BuildCabin()
    {
        float cx = CabinXZ.x, cz = CabinXZ.y, w = 6.4f, d = 5f, h = 2.6f, t = 0.15f;
        float x0 = cx - w / 2, x1 = cx + w / 2, z0 = cz - d / 2, z1 = cz + d / 2;
        var cabin = new GameObject("Cabin").transform;
        var wood = Tinted(new Color(1f, 0.78f, 0.55f));
        Transform B(Vector3 p, Vector3 s, Vector3 e = default) { var b = Box(cabin, p, s, e); b.GetComponent<Renderer>().sharedMaterial = wood; return b; }

        B(new Vector3(cx, 0.05f, cz), new Vector3(w, 0.1f, d));                                         // floor
        B(new Vector3(cx, h / 2, z1), new Vector3(w, h, t));                                            // back wall
        B(new Vector3(x0, h / 2, cz), new Vector3(t, h, d));
        B(new Vector3(x1, h / 2, cz), new Vector3(t, h, d));
        float door = 1.1f;                                                                              // front wall with a doorway
        B(new Vector3((x0 + cx - door / 2) / 2, h / 2, z0), new Vector3(cx - door / 2 - x0, h, t));
        B(new Vector3((x1 + cx + door / 2) / 2, h / 2, z0), new Vector3(x1 - cx - door / 2, h, t));
        B(new Vector3(cx, (h + 2.15f) / 2, z0), new Vector3(door, h - 2.15f, t));
        // Pitched roof and chimney
        B(new Vector3(cx, h + 0.75f, cz - 1.3f), new Vector3(w + 0.6f, 0.12f, 3.2f), new Vector3(-30, 0, 0));
        B(new Vector3(cx, h + 0.75f, cz + 1.3f), new Vector3(w + 0.6f, 0.12f, 3.2f), new Vector3(30, 0, 0));
        B(new Vector3(cx + 1.6f, h + 1.2f, cz + 1.7f), new Vector3(0.6f, 2.2f, 0.6f));
        // Porch
        B(new Vector3(cx, 0.06f, z0 - 0.9f), new Vector3(w, 0.12f, 1.8f));

        // Inside: fireplace, rug, a little table with a teacup, two chairs
        firePos = new Vector3(cx + 1.6f, 0.35f, z1 - 0.45f);
        B(new Vector3(cx + 1.6f, 0.55f, z1 - 0.3f), new Vector3(1.4f, 1.1f, 0.45f));
        var rug = Box(cabin, new Vector3(cx - 0.4f, 0.11f, cz), new Vector3(2.4f, 0.02f, 1.7f));
        rug.GetComponent<Renderer>().sharedMaterial = Tinted(new Color(1f, 0.55f, 0.5f));
        var table = Group("Cabin Table", new Vector3(cx - 1.4f, 0.1f, cz + 0.6f), 0);
        Furnish(table, 10f);
        Box(table, new Vector3(0, 0.72f, 0), new Vector3(0.9f, 0.05f, 0.9f));
        foreach (var lx in new[] { -0.38f, 0.38f }) foreach (var lz in new[] { -0.38f, 0.38f }) Box(table, new Vector3(lx, 0.35f, lz), new Vector3(0.05f, 0.7f, 0.05f));
        BuildChair(Group("Chair", new Vector3(cx - 1.4f, 0.1f, cz - 0.15f), 0));
        BuildChair(Group("Chair", new Vector3(cx - 0.65f, 0.1f, cz + 0.6f), -90));
        SpawnProp("teacup", PrimitiveType.Cylinder, new Vector3(cx - 1.3f, 0.82f, cz + 0.55f), new Vector3(0.08f, 0.045f, 0.08f), 0.2f);

        // Warm windows, porch lantern, fire
        var glows = new GlowBuilder();
        foreach (var wx in new[] { cx - 1.9f, cx + 1.9f })
        {
            glows.Quad(new Vector3(wx, 1.45f, z0 - 0.09f), new Vector3(0.45f, 0, 0), new Vector3(0, 0.38f, 0), new Color(1f, 0.72f, 0.38f, 0.85f));
            glows.Quad(new Vector3(wx, 1.45f, z0 - 0.3f), new Vector3(1.1f, 0, 0), new Vector3(0, 0.9f, 0), new Color(1f, 0.6f, 0.3f, 0.15f));
        }
        glows.Cross(new Vector3(cx + 0.85f, 2.0f, z0 - 0.25f), 0.15f, new Color(1f, 0.75f, 0.4f, 1f));
        glows.Cross(new Vector3(cx + 0.85f, 2.0f, z0 - 0.25f), 0.8f, new Color(1f, 0.6f, 0.3f, 0.2f));
        glows.Show("cabin glow", particleMat);
        var fire = new GlowBuilder();
        fire.Cross(Vector3.zero, 0.3f, new Color(1f, 0.55f, 0.2f, 1f));
        fire.Cross(Vector3.zero, 1.1f, new Color(1f, 0.45f, 0.15f, 0.3f));
        fireGlow = fire.Show("fire", particleMat);
        fireGlow.position = firePos;
        var fireSrc = fireGlow.gameObject.AddComponent<AudioSource>();
        fireSrc.clip = MeadowSounds.FireLoop; fireSrc.loop = true; fireSrc.volume = 0.5f;
        fireSrc.spatialBlend = 1f; fireSrc.minDistance = 1f; fireSrc.maxDistance = 14f; fireSrc.rolloffMode = AudioRolloffMode.Logarithmic;
        fireSrc.Play();

        // Wind chimes on the porch
        chimePos = new Vector3(cx + 2.6f, 2.15f, z0 - 1.5f);
        for (int i = 0; i < 5; i++)
        {
            var tube = Prim(PrimitiveType.Cylinder, null, chimePos + new Vector3((i - 2) * 0.06f, -0.12f - i * 0.03f, 0), new Vector3(0.02f, 0.12f + i * 0.03f, 0.02f));
            Destroy(tube.GetComponent<Collider>());
        }
    }

    void BuildTrees()
    {
        var trunkMat = Tinted(new Color(0.95f, 0.7f, 0.5f));
        var leafMats = new[] { Tinted(new Color(0.55f, 0.9f, 0.5f)), Tinted(new Color(0.45f, 0.8f, 0.55f)), Tinted(new Color(0.7f, 0.92f, 0.45f)) };
        var pineMat = Tinted(new Color(0.4f, 0.75f, 0.6f));
        var placed = new List<Vector3>();
        Vector3 start = new Vector3(2f, 0, 1.2f);

        bool Free(Vector3 p, float spacing)
        {
            if (DistToPath(p) < 3.5f) return false;
            if (Vector2.Distance(new Vector2(p.x, p.z), PondXZ) < PondRadius + 4f) return false;
            if (Vector2.Distance(new Vector2(p.x, p.z), CabinXZ) < 9f) return false;
            if (Vector3.Distance(p, start) < 6f) return false;
            foreach (var q in placed) if ((q - p).sqrMagnitude < spacing * spacing) return false;
            return true;
        }

        for (int i = 0, tries = 0; i < TreeCount + EdgeTreeCount && tries < 4000; tries++)
        {
            bool edge = i >= TreeCount;
            float a = MR(0, Mathf.PI * 2), r = edge ? MR(58f, 70f) : Mathf.Sqrt(MR(0f, 1f)) * 57f;
            var p = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
            if (!Free(p, edge ? 3.5f : 5f)) continue;
            placed.Add(p);
            p.y = GroundH(p.x, p.z);
            float s = MR(0.85f, 1.3f);
            int model = mrng.Next(PixelTreeModels + NatureTreeModels);   // both packs' trees, mixed
            bool nature = model >= PixelTreeModels;
            if (!PixelTree(p, s, nature ? PixelNatureRoot : PixelTreeRoot, "tree" + ((nature ? model - PixelTreeModels : model) + 1).ToString("00")))   // (falls back to the hand-built trees if the pack is missing)
            {
                if (mrng.NextDouble() < 0.62) RoundTree(p, s, trunkMat, leafMats[mrng.Next(leafMats.Length)]);
                else PineTree(p, s, trunkMat, pineMat);
            }
            i++;
            meadowTrees++;
        }

        // Bushes scattered between the trees (no collision: you push through them)
        for (int i = 0, tries = 0; i < BushCount && tries < 3000; tries++)
        {
            float a = MR(0, Mathf.PI * 2), r = Mathf.Sqrt(MR(0.02f, 1f)) * 56f;
            var p = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
            if (!Free(p, 2.2f)) continue;
            placed.Add(p);
            p.y = GroundH(p.x, p.z);
            int model = mrng.Next(PixelBushModels + NatureBushModels);
            bool nature = model >= PixelBushModels;
            PixelModel(nature ? PixelNatureRoot : PixelTreeRoot, "bush" + ((nature ? model - PixelBushModels : model) + 1).ToString("00"), p, MR(0.7f, 1.4f), MR(0, 360), true);
            i++;
        }

        // Songbirds, perched around the treetops near the path
        var birdColors = new[] { new Color(1f, 0.6f, 0.4f), new Color(0.55f, 0.7f, 1f), new Color(1f, 0.9f, 0.4f), new Color(0.9f, 0.75f, 0.6f), new Color(0.92f, 0.9f, 1f) };
        var birdMats = new Material[5];
        for (int s = 0; s < 5; s++) { birdMats[s] = Tinted(birdColors[s]); birdMats[s].SetFloat("_EchoGlow", 0.5f); }
        for (int i = 0; i < BirdCount; i++)
        {
            var go = new GameObject("Bird " + MeadowSounds.SpeciesNames[i % 5]);
            var b = go.AddComponent<Bird>();
            b.Init(this, i % 5, birdMats[i % 5], RandomPerch(new Vector3(PondXZ.x, 0, PondXZ.y), 40f));
            birds.Add(b);
        }
    }

    // ------------------------------------------------------------------ pixel-art models (imported)

    readonly Dictionary<string, Material> pixelMats = new Dictionary<string, Material>();

    /// One of the pack's trees, `s` times a natural height, with a trunk to bump into and two perches in its crown.
    bool PixelTree(Vector3 p, float s, string pack, string name)
    {
        float height = 5.5f * s;
        var root = PixelModel(pack, name, p, height, MR(0, 360), true);
        if (root == null) return false;
        var col = root.gameObject.AddComponent<CapsuleCollider>();
        float k = 1f / root.localScale.y;   // the collider lives in the model's (scaled) space
        col.center = new Vector3(0, 1.5f * s * k, 0); col.radius = 0.25f * s * k; col.height = 3f * s * k;
        var b = Bounds(root);
        for (int i = 0; i < 2; i++)
            perches.Add(new Vector3(b.center.x + MR(-0.4f, 0.4f) * b.extents.x, b.max.y - MR(0.2f, 0.6f), b.center.z + MR(-0.4f, 0.4f) * b.extents.z));
        return true;
    }

    /// Places a model from the pack: `size` is its height in metres (trees) or a scale factor (bushes, `byHeight` false).
    Transform PixelModel(string pack, string name, Vector3 p, float size, float yawDeg, bool byHeight)
    {
        var prefab = Resources.Load<GameObject>(pack + "models/" + name);
        if (prefab == null) return null;
        // A parent of our own, so the model keeps whatever rotation it was exported with (Blender's -90° etc.)
        var root = new GameObject(name).transform;
        root.position = p;
        root.rotation = Quaternion.Euler(0, yawDeg, 0);
        var go = Instantiate(prefab, root, false);
        var mat = PixelMat(pack, name);
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            var mats = new Material[r.sharedMaterials.Length == 0 ? 1 : r.sharedMaterials.Length];
            for (int m = 0; m < mats.Length; m++) mats[m] = mat;
            r.sharedMaterials = mats;
            r.gameObject.layer = 0;
        }
        foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
        var b = Bounds(root);
        float scale = byHeight ? size / Mathf.Max(0.01f, b.size.y) : size;
        root.localScale = root.localScale * scale;
        // sit on the ground
        b = Bounds(root);
        root.position += Vector3.up * (p.y - b.min.y - 0.05f);
        return root;
    }

    Material PixelMat(string root, string name)
    {
        if (pixelMats.TryGetValue(root + name, out var m)) return m;
        m = new Material(surfaceMat);
        m.SetColor("_EchoColor", Color.white);
        var tex = Resources.Load<Texture2D>(root + "textures/" + name);
        if (tex != null)
        {
            m.SetTexture("_MainTex", tex);
            m.SetFloat("_UseTex", 1f);
            m.SetFloat("_Cull", 0f);
        }
        pixelMats[root + name] = m;
        return m;
    }

    const string PixelFurnitureRoot = "ThirdParty/PSXFurniture/";   // PSX Derelict Furniture (Daniel Jurys, CC0), in Resources

    /// Replaces the look of a box-built piece of furniture with a model from the pack: the model is turned to match
    /// the boxes' footprint (chairs and sofas with their back toward local -z, like the boxes), scaled to fit inside
    /// them and stood on their bottom; the boxes are hidden and one collider around the model takes over.
    void Dress(Transform group, string name)
    {
        var prefab = Resources.Load<GameObject>(PixelFurnitureRoot + "models/" + name);
        if (prefab == null) return;
        var toGroup = group.worldToLocalMatrix;

        // the boxes' extent in the group's own space
        var boxes = new List<GameObject>();
        Bounds box = default; bool any = false;
        foreach (var mf in group.GetComponentsInChildren<MeshFilter>())
        {
            boxes.Add(mf.gameObject);
            Encapsulate(ref box, ref any, mf.sharedMesh, toGroup * mf.transform.localToWorldMatrix);
        }
        if (!any) return;

        var holder = new GameObject(name + " (model)").transform;
        holder.SetParent(group, false);
        var model = Instantiate(prefab, holder, false);
        var mat = PixelMat(PixelFurnitureRoot, name);
        foreach (var r in model.GetComponentsInChildren<Renderer>())
        {
            var mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
            for (int m = 0; m < mats.Length; m++) mats[m] = mat;
            r.sharedMaterials = mats;
        }
        foreach (var c in model.GetComponentsInChildren<Collider>()) Destroy(c);

        // the model's points in the holder's space (unrotated, unscaled)
        var pts = new List<Vector3>();
        var toHolder = holder.worldToLocalMatrix;
        foreach (var mf in model.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
            var m = toHolder * mf.transform.localToWorldMatrix;
            foreach (var v in mf.sharedMesh.vertices) pts.Add(m.MultiplyPoint3x4(v));
        }
        if (pts.Count == 0) { Destroy(holder.gameObject); return; }

        // pick the quarter turn whose footprint matches the boxes best; for seats, the one with its back at -z
        bool seat = name == "chair" || name == "couch";
        float bestScore = float.MaxValue, bestYaw = 0; Bounds best = default;
        for (int q = 0; q < 4; q++)
        {
            var rot = Quaternion.Euler(0, q * 90f, 0);
            Bounds b = new Bounds(rot * pts[0], Vector3.zero);
            foreach (var p in pts) b.Encapsulate(rot * p);
            float aspect = Mathf.Abs(Mathf.Log((b.size.x / Mathf.Max(b.size.z, 1e-3f)) / (box.size.x / Mathf.Max(box.size.z, 1e-3f))));
            float score = Mathf.Round(aspect * 4f);   // (near ties go to the back test)
            if (seat)
            {
                float backTop = float.MinValue, frontTop = float.MinValue;
                foreach (var p in pts)
                {
                    var r = rot * p;
                    if (r.z < b.center.z) backTop = Mathf.Max(backTop, r.y); else frontTop = Mathf.Max(frontTop, r.y);
                }
                if (frontTop > backTop) score += 0.5f;
            }
            if (score < bestScore) { bestScore = score; bestYaw = q * 90f; best = b; }
        }

        float s = Mathf.Min(box.size.x / best.size.x, Mathf.Min(box.size.y / best.size.y, box.size.z / best.size.z));
        holder.localRotation = Quaternion.Euler(0, bestYaw, 0);
        holder.localScale = Vector3.one * s;
        holder.localPosition = new Vector3(box.center.x - s * best.center.x, box.min.y - s * best.min.y, box.center.z - s * best.center.z);

        // the boxes go; one collider around the model takes their place (Furniture's rigid body picks it up)
        foreach (var go in boxes)
        {
            go.GetComponent<Renderer>().enabled = false;
            foreach (var c in go.GetComponents<Collider>()) Destroy(c);
        }
        var col = group.gameObject.AddComponent<BoxCollider>();
        col.center = new Vector3(box.center.x, box.min.y + s * best.size.y / 2, box.center.z);
        col.size = best.size * s;
        if (!dressLogged.Contains(name)) { dressLogged.Add(name); Debug.Log($"[Dress] {name}: turned {bestYaw}°, scale {s:0.00}, size {best.size * s} in boxes {box.size}"); }
    }
    readonly HashSet<string> dressLogged = new HashSet<string>();

    static void Encapsulate(ref Bounds b, ref bool any, Mesh mesh, Matrix4x4 m)
    {
        var mb = mesh.bounds;
        for (int i = 0; i < 8; i++)
        {
            var c = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
            if (!any) { b = new Bounds(c, Vector3.zero); any = true; } else b.Encapsulate(c);
        }
    }

    static Bounds Bounds(Transform root)
    {
        var rs = root.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(root.position, Vector3.zero);
        var b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    void RoundTree(Vector3 p, float s, Material trunkMat, Material leafMat)
    {
        var root = new GameObject("Tree").transform;
        root.position = p;
        float lx = MR(-0.5f, 0.5f), lz = MR(-0.5f, 0.5f);
        Vector3 top = new Vector3(lx * 0.6f, 3.3f * s, lz * 0.6f);
        ProcMesh.Show("trunk", root, ProcMesh.SmoothLoft(
            new[] { new Vector3(0, -0.3f, 0), new Vector3(lx * 0.2f, 1.3f * s, lz * 0.2f), new Vector3(lx * 0.45f, 2.6f * s, lz * 0.45f), top },
            new[] { new Vector2(0.3f, 0.3f) * s, new Vector2(0.19f, 0.19f) * s, new Vector2(0.13f, 0.13f) * s, new Vector2(0.08f, 0.08f) * s }, 3, 10), trunkMat, 0);
        var col = root.gameObject.AddComponent<CapsuleCollider>();
        col.center = new Vector3(0, 1.5f * s, 0); col.radius = 0.24f * s; col.height = 3f * s;

        int blobs = mrng.Next(5, 8);
        for (int i = 0; i < blobs; i++)
        {
            float r = MR(1.0f, 1.6f) * s;
            Vector3 c = top + new Vector3(MR(-1.3f, 1.3f) * s, MR(-0.2f, 1.3f) * s, MR(-1.3f, 1.3f) * s);
            var b = ProcMesh.Show("leaves", root, Blob, leafMat, 0, c);
            b.localScale = new Vector3(r, r * MR(0.75f, 0.95f), r);
            b.localRotation = Quaternion.Euler(0, MR(0, 360), 0);
            if (i < 2) perches.Add(p + c + Vector3.up * r * 0.85f);
        }
    }

    void PineTree(Vector3 p, float s, Material trunkMat, Material needles)
    {
        var root = new GameObject("Pine").transform;
        root.position = p;
        ProcMesh.Show("trunk", root, ProcMesh.SmoothLoft(
            new[] { new Vector3(0, -0.3f, 0), new Vector3(0, 2.5f * s, 0), new Vector3(0, 5.2f * s, 0) },
            new[] { new Vector2(0.26f, 0.26f) * s, new Vector2(0.15f, 0.15f) * s, new Vector2(0.05f, 0.05f) * s }, 3, 10), trunkMat, 0);
        var col = root.gameObject.AddComponent<CapsuleCollider>();
        col.center = new Vector3(0, 1.5f * s, 0); col.radius = 0.2f * s; col.height = 3f * s;
        for (int i = 0; i < 4; i++)
        {
            float y = (1.5f + i * 1.0f) * s, r = (2.1f - i * 0.42f) * s;
            var c = ProcMesh.Show("needles", root, Cone, needles, 0, new Vector3(0, y, 0));
            c.localScale = new Vector3(r, 1.7f * s, r);
            c.localRotation = Quaternion.Euler(0, MR(0, 360), 0);
        }
        perches.Add(p + new Vector3(0, (1.5f + 3 * 1.0f) * s + 1.7f * s * 0.95f, 0));
    }

    /// A treetop perch within `radius` of `near` (any perch if none is that close).
    public Vector3 RandomPerch(Vector3 near, float radius)
    {
        var close = new List<Vector3>();
        foreach (var q in perches) if (Vector2.Distance(new Vector2(q.x, q.z), new Vector2(near.x, near.z)) < radius) close.Add(q);
        var list = close.Count > 0 ? close : perches;
        return list[Random.Range(0, list.Count)];
    }

    void BuildGrassAndFlowers()
    {
        var grassMat = Tinted(new Color(0.55f, 0.92f, 0.45f));
        const float chunk = 14f;
        if (!PixelGrass(chunk))   // (the hand-built blades if the pack is missing)
        for (float cx0 = -GrassRadius; cx0 < GrassRadius; cx0 += chunk)
            for (float cz0 = -GrassRadius; cz0 < GrassRadius; cz0 += chunk)
            {
                var v = new List<Vector3>(); var nrm = new List<Vector3>(); var tri = new List<int>();
                int tufts = Mathf.RoundToInt(chunk * chunk * TuftsPerM2);
                for (int k = 0; k < tufts; k++)
                {
                    float x = cx0 + MR(0, chunk), z = cz0 + MR(0, chunk);
                    if (x * x + z * z > GrassRadius * GrassRadius) continue;
                    var p = new Vector3(x, 0, z);
                    if (Vector2.Distance(new Vector2(x, z), PondXZ) < PondRadius + 0.6f || InCabin(p) || DistToPath(p) < 0.55f) continue;
                    for (int b = 0, nb = mrng.Next(4, 7); b < nb; b++)
                        Blade(v, nrm, tri, OnGround(x + MR(-0.15f, 0.15f), z + MR(-0.15f, 0.15f), -0.02f), MR(0.2f, 0.5f), MR(0.02f, 0.035f));
                }
                if (v.Count == 0) continue;
                MeshObject("grass", v, nrm, tri, grassMat);
            }

        // Reeds around the pond, and flower stems
        var rv = new List<Vector3>(); var rn = new List<Vector3>(); var rt = new List<int>();
        for (int i = 0; i < 90; i++)
        {
            float a = MR(0, Mathf.PI * 2), r = PondRadius + MR(0.6f, 1.6f);
            Blade(rv, rn, rt, OnGround(PondXZ.x + Mathf.Cos(a) * r, PondXZ.y + Mathf.Sin(a) * r, -0.05f), MR(0.7f, 1.3f), 0.03f);
        }

        // Flowers in little patches, one mesh per colour (they glow a little when sound touches them)
        var colors = new[] { new Color(1f, 0.55f, 0.75f), new Color(1f, 0.9f, 0.4f), new Color(1f, 1f, 0.95f), new Color(0.75f, 0.6f, 1f), new Color(1f, 0.65f, 0.35f) };
        var heads = new List<CombineInstance>[colors.Length];
        for (int c = 0; c < colors.Length; c++) heads[c] = new List<CombineInstance>();
        for (int patch = 0; patch < 90; patch++)
        {
            float a = MR(0, Mathf.PI * 2), r = Mathf.Sqrt(MR(0.01f, 1f)) * 50f;
            float px = PondXZ.x * 0.3f + Mathf.Cos(a) * r, pz = Mathf.Sin(a) * r - 8f;
            int c = mrng.Next(colors.Length);
            for (int i = 0, n = mrng.Next(4, 10); i < n; i++)
            {
                float x = px + MR(-0.9f, 0.9f), z = pz + MR(-0.9f, 0.9f);
                var p = new Vector3(x, 0, z);
                if (Vector2.Distance(new Vector2(x, z), PondXZ) < PondRadius + 0.5f || InCabin(p) || DistToPath(p) < 0.6f) continue;
                float hgt = MR(0.18f, 0.38f);
                Vector3 g = OnGround(x, z);
                Blade(rv, rn, rt, g, hgt, 0.012f);
                heads[c].Add(new CombineInstance { mesh = Blob, transform = Matrix4x4.TRS(g + Vector3.up * hgt, Quaternion.identity, new Vector3(0.045f, 0.03f, 0.045f)) });
                meadowFlowers++;
            }
        }
        MeshObject("reeds and stems", rv, rn, rt, grassMat);
        for (int c = 0; c < colors.Length; c++)
        {
            if (heads[c].Count == 0) continue;
            var m = new Mesh { name = "flowers", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.CombineMeshes(heads[c].ToArray(), true, true);
            var mat = Tinted(colors[c]);
            mat.SetFloat("_EchoGlow", 0.6f);
            var go = new GameObject("flowers");
            go.layer = 1;
            go.AddComponent<MeshFilter>().sharedMesh = m;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }
    }

    // One blade: a thin leaning triangle, both sides, normals mostly up (soft fill, no hard edges)
    void Blade(List<Vector3> v, List<Vector3> n, List<int> t, Vector3 basePos, float height, float width)
    {
        float a = MR(0, Mathf.PI * 2);
        Vector3 across = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * width;
        Vector3 lean = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a)) * MR(-0.35f, 0.35f) * height;
        Vector3 tip = basePos + Vector3.up * height + lean;
        Vector3 face = Vector3.Cross(across, tip - basePos).normalized;
        foreach (float side in new[] { 1f, -1f })
        {
            int i = v.Count;
            v.Add(basePos - across); v.Add(basePos + across); v.Add(tip);
            Vector3 nn = (Vector3.up + face * side * 0.5f).normalized;
            n.Add(nn); n.Add(nn); n.Add(nn);
            if (side > 0) { t.Add(i); t.Add(i + 2); t.Add(i + 1); } else { t.Add(i); t.Add(i + 1); t.Add(i + 2); }
        }
        meadowBlades++;
    }

    /// Grass from the nature pack: a clump wherever the blades would have had a tuft, merged into one mesh per chunk.
    bool PixelGrass(float chunk)
    {
        // each clump model's mesh, relative to its own root, scaled to 1 m tall
        var meshes = new List<Mesh>(); var fits = new List<Matrix4x4>();
        for (int g = 1; g <= NatureGrassModels; g++)
        {
            var prefab = Resources.Load<GameObject>(PixelNatureRoot + "models/grass" + g.ToString("00"));
            var mf = prefab != null ? prefab.GetComponentInChildren<MeshFilter>() : null;
            if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
            var m = prefab.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            Bounds b = default; bool any = false;
            Encapsulate(ref b, ref any, mf.sharedMesh, m);
            var fit = Matrix4x4.Scale(Vector3.one / Mathf.Max(0.01f, b.size.y)) * Matrix4x4.Translate(new Vector3(-b.center.x, -b.min.y, -b.center.z)) * m;
            meshes.Add(mf.sharedMesh); fits.Add(fit);
        }
        if (meshes.Count == 0) return false;
        var mat = PixelMat(PixelNatureRoot, "grass01");   // (they all share one texture)

        int clumps = 0, verts = 0;
        for (float cx0 = -GrassRadius; cx0 < GrassRadius; cx0 += chunk)
            for (float cz0 = -GrassRadius; cz0 < GrassRadius; cz0 += chunk)
            {
                var parts = new List<CombineInstance>();
                int tufts = Mathf.RoundToInt(chunk * chunk * TuftsPerM2 * 2f);   // (clumps are cheap: twice the tufts)
                for (int k = 0; k < tufts; k++)
                {
                    float x = cx0 + MR(0, chunk), z = cz0 + MR(0, chunk);
                    if (x * x + z * z > GrassRadius * GrassRadius) continue;
                    var p = new Vector3(x, 0, z);
                    if (Vector2.Distance(new Vector2(x, z), PondXZ) < PondRadius + 0.6f || InCabin(p) || DistToPath(p) < 0.55f) continue;
                    int g = mrng.Next(meshes.Count);
                    float h = MR(0.25f, 0.55f);
                    var at = Matrix4x4.TRS(OnGround(x, z, -0.02f), Quaternion.Euler(0, MR(0, 360), 0), new Vector3(h * MR(0.8f, 1.3f), h, h * MR(0.8f, 1.3f)));
                    parts.Add(new CombineInstance { mesh = meshes[g], transform = at * fits[g] });
                    verts += meshes[g].vertexCount;
                }
                if (parts.Count == 0) continue;
                clumps += parts.Count;
                var mesh = new Mesh { name = "grass", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.CombineMeshes(parts.ToArray(), true, true);
                var go = new GameObject("grass");
                go.layer = 1;   // no collisions, and not part of the occlusion maps (too fine to matter)
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            }
        Debug.Log($"[Meadow] pixel grass: {clumps} clumps, {verts} vertices");
        return true;
    }

    void MeshObject(string name, List<Vector3> v, List<Vector3> n, List<int> t, Material mat)
    {
        var m = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        m.SetVertices(v); m.SetNormals(n); m.uv = Const(v.Count); m.SetTriangles(t, 0);
        m.RecalculateBounds();
        var go = new GameObject(name);
        go.layer = 1;   // no collisions, and not part of the occlusion maps (too fine to matter)
        go.AddComponent<MeshFilter>().sharedMesh = m;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
    }

    void BuildBushesAndRocks()
    {
        var bushMat = Tinted(new Color(0.45f, 0.8f, 0.45f));
        var rockMat = Tinted(new Color(0.8f, 0.78f, 0.75f));
        for (int i = 0, tries = 0; i < 45 && tries < 500; tries++)
        {
            float a = MR(0, Mathf.PI * 2), r = Mathf.Sqrt(MR(0.02f, 1f)) * 60f;
            var p = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
            if (DistToPath(p) < 1.8f || InCabin(p) || Vector2.Distance(new Vector2(p.x, p.z), PondXZ) < PondRadius + 1.5f || Vector2.Distance(new Vector2(p.x, p.z), CabinXZ) < 5f) continue;
            float s = MR(0.5f, 1.0f);
            var b = ProcMesh.Show("bush", null, Blob, bushMat, 0, OnGround(p.x, p.z, s * 0.45f));
            b.localScale = new Vector3(s * MR(1f, 1.4f), s * 0.7f, s * MR(1f, 1.4f));
            i++;
        }
        for (int i = 0, tries = 0; i < 20 && tries < 300; tries++)
        {
            float a = MR(0, Mathf.PI * 2), r = Mathf.Sqrt(MR(0.02f, 1f)) * 60f;
            var p = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
            if (DistToPath(p) < 1.5f || Vector2.Distance(new Vector2(p.x, p.z), CabinXZ) < 6f) continue;
            var rock = ProcMesh.Show("rock", null, Blob, rockMat, 0, OnGround(p.x, p.z, 0.05f));
            rock.localScale = new Vector3(MR(0.4f, 0.9f), MR(0.25f, 0.5f), MR(0.4f, 0.9f));
            rock.localRotation = Quaternion.Euler(MR(-10, 10), MR(0, 360), MR(-10, 10));
            var mc = rock.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = Blob; mc.convex = true;
            i++;
        }
    }

    // ================================================================== sky

    void BuildSky()
    {
        var stars = new GlowBuilder();
        var srng = new System.Random(5);
        for (int i = 0; i < 1400; i++)
        {
            Vector3 dir;
            do dir = new Vector3((float)srng.NextDouble() * 2 - 1, (float)srng.NextDouble(), (float)srng.NextDouble() * 2 - 1);
            while (dir.sqrMagnitude > 1f || dir.y < 0.06f);
            dir.Normalize();
            float size = 0.7f + (float)srng.NextDouble() * 1.4f;
            float warm = (float)srng.NextDouble();
            var c = Color.Lerp(new Color(0.75f, 0.85f, 1f), new Color(1f, 0.92f, 0.8f), warm);
            c.a = 0.35f + 0.65f * (float)(srng.NextDouble() * srng.NextDouble());
            stars.Facing(dir * 400f, -dir, size, c);
        }
        // The moon, with a soft halo
        Vector3 moon = new Vector3(0.45f, 0.42f, -0.62f).normalized;
        stars.Facing(moon * 380f, -moon, 9f, new Color(1f, 0.97f, 0.88f, 1f));
        stars.Facing(moon * 380f, -moon, 40f, new Color(0.9f, 0.85f, 0.7f, 0.22f));
        sky = stars.Show("sky", particleMat);
        starMesh = sky.GetComponent<MeshFilter>().sharedMesh;
        starColors = starMesh.colors;
    }

    // ================================================================== weather

    void BuildWeather()
    {
        weatherUntil = Time.time + MR(ClearMin * 0.6f, ClearMax * 0.6f);
        rainSrc = head.gameObject.AddComponent<AudioSource>();
        rainSrc.clip = MeadowSounds.RainLoop; rainSrc.loop = true; rainSrc.volume = 0f; rainSrc.spatialBlend = 0f; rainSrc.Play();
        windSrc = head.gameObject.AddComponent<AudioSource>();
        windSrc.clip = MeadowSounds.WindLoop; windSrc.loop = true; windSrc.volume = 0.18f; windSrc.spatialBlend = 0f; windSrc.Play();

        // Rain streaks (faint), falling around you
        var rgo = new GameObject("Rain");
        rgo.layer = 1;
        rgo.transform.rotation = Quaternion.Euler(84, 15, 0);   // local +Z points (almost) straight down
        rainPS = rgo.AddComponent<ParticleSystem>();
        rainPS.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = rainPS.main;
        main.loop = true; main.startLifetime = 1.0f; main.startSpeed = new ParticleSystem.MinMaxCurve(10f, 12f);
        main.startSize = 0.03f; main.startColor = new Color(0.65f, 0.75f, 0.95f, 0.35f);
        main.maxParticles = 3000; main.simulationSpace = ParticleSystemSimulationSpace.World;
        var shape = rainPS.shape;
        shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(30f, 30f, 0.1f);
        var em = rainPS.emission; em.rateOverTime = 0f;
        var rr = rgo.GetComponent<ParticleSystemRenderer>();
        rr.sharedMaterial = particleMat; rr.renderMode = ParticleSystemRenderMode.Stretch; rr.velocityScale = 0.04f; rr.lengthScale = 1f;
        rainPS.Play();

        // Fireflies drifting about (only when it's dry)
        var fgo = new GameObject("Fireflies");
        fgo.layer = 1;
        firefliesPS = fgo.AddComponent<ParticleSystem>();
        firefliesPS.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var fm = firefliesPS.main;
        fm.loop = true; fm.startLifetime = new ParticleSystem.MinMaxCurve(5f, 9f); fm.startSpeed = 0.12f;
        fm.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.09f); fm.startColor = new Color(0.85f, 1f, 0.45f, 1f);
        fm.maxParticles = 80; fm.simulationSpace = ParticleSystemSimulationSpace.World;
        var fs = firefliesPS.shape; fs.shapeType = ParticleSystemShapeType.Sphere; fs.radius = 13f;
        var noise = firefliesPS.noise; noise.enabled = true; noise.strength = 0.4f; noise.frequency = 0.35f; noise.scrollSpeed = 0.2f;
        var col = firefliesPS.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0.1f, 0.25f), new GradientAlphaKey(1f, 0.42f),
                          new GradientAlphaKey(0.1f, 0.6f), new GradientAlphaKey(1f, 0.78f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var fem = firefliesPS.emission; fem.rateOverTime = FireflyRate;
        fgo.GetComponent<ParticleSystemRenderer>().sharedMaterial = particleMat;
        firefliesPS.Play();
    }

    /// For tests (and maybe a key later): start or stop the rain.
    /// Rain, drop by drop: each drop is emitted here, we work out where it will land (grass, a roof, a stone),
    /// and when it gets there it lights a small patch of whatever it hit.
    void UpdateRainDrops(Vector3 me, float dt)
    {
        var rot = rainPS.transform.rotation;
        dropAcc += dt * RainDropsPerSecond * rain;
        var ep = new ParticleSystem.EmitParams();
        while (dropAcc >= 1f)
        {
            dropAcc -= 1f;
            float speed = Random.Range(10f, 12f);
            Vector3 vel = rot * Vector3.forward * speed;
            Vector2 o = Random.insideUnitCircle * RainRadius;
            Vector3 land0 = OnGround(me.x + o.x, me.z + o.y);
            Vector3 start = land0 - vel.normalized * 12f;           // ~1 s of fall above the ground
            float dist = 13f;
            if (Physics.Raycast(start, vel.normalized, out var hit, 30f, ~((1 << 1) | (1 << 2) | (1 << Cat.Layer)), QueryTriggerInteraction.Ignore))
                dist = hit.distance;
            Vector3 land = start + vel.normalized * dist;
            float flight = dist / speed;
            ep.position = start; ep.velocity = vel; ep.startLifetime = flight;
            rainPS.Emit(ep, 1);
            fallingDrops.Add(new Vector4(land.x, land.y + 0.02f, land.z, Time.time + flight));
            rainDrops++;
        }

        bool changed = false;
        for (int i = fallingDrops.Count - 1; i >= 0; i--)
        {
            if (fallingDrops[i].w > Time.time) continue;
            dropLights[dropIndex] = fallingDrops[i];
            dropIndex = (dropIndex + 1) % MaxDrops;
            fallingDrops.RemoveAt(i);
            changed = true;
        }
        if (changed) Shader.SetGlobalVectorArray("_RainDrops", dropLights);
        Shader.SetGlobalFloat("_RainActive", rain > 0.001f || fallingDrops.Count > 0 ? 1f : 0f);
    }

    void InitRainDrops()
    {
        for (int i = 0; i < MaxDrops; i++) dropLights[i] = new Vector4(0, -1000f, 0, -1000f);
        Shader.SetGlobalVectorArray("_RainDrops", dropLights);
        Shader.SetGlobalVector("_RainDropParams", new Vector4(DropLightRadius, DropLightIntensity, DropLightLife, 0));
        Shader.SetGlobalFloat("_RainActive", 0f);
    }

    public void SetRain(bool on, bool instant)
    {
        raining = on;
        weatherUntil = Time.time + (on ? MR(RainMin, RainMax) : MR(ClearMin, ClearMax));
        if (instant) rain = on ? 1f : 0f;
    }

    // ================================================================== every frame

    void UpdateMeadow()
    {
        float dt = Time.deltaTime;
        Vector3 me = body.transform.position;
        sky.position = head.position;

        // Weather: clear for a few minutes, then a soft rain for a minute or two
        if (Time.time >= weatherUntil) SetRain(!raining, false);
        rain = Mathf.MoveTowards(rain, raining ? 1f : 0f, dt / RainFade);
        if (wasRaining && rain <= 0.02f) { foreach (var b in birds) b.Chorus(); }   // the birds come back out
        wasRaining = rain > 0.02f;

        rainSrc.volume = rain * 0.55f;
        windSrc.volume = 0.16f + 0.12f * rain;
        rainPS.transform.position = me + Vector3.up * 10f;
        firefliesPS.transform.position = me + Vector3.up * 1.6f;
        var fem = firefliesPS.emission; fem.rateOverTime = FireflyRate * (1f - rain);
        Shader.SetGlobalFloat("_EchoAmbient", LitTest ? 1.5f : MeadowAmbient * (1f - 0.35f * rain));   // clouds dim the moon
        if (Mathf.Abs(starsAppliedFor - rain) > 0.02f)
        {
            starsAppliedFor = rain;
            var c = new Color[starColors.Length];
            for (int i = 0; i < c.Length; i++) { c[i] = starColors[i]; c[i].a *= 1f - 0.9f * rain; }
            starMesh.colors = c;
        }

        // Each raindrop that lands near you makes a tiny splash of light; the whole patter softly lights things up
        UpdateRainDrops(me, dt);

        // Crickets in the grass (they go quiet in the rain)
        if (Time.time >= nextCricket)
        {
            nextCricket = Time.time + Random.Range(0.6f, 1.8f) / Mathf.Max(0.15f, 1f - rain);
            if (rain < 0.5f)
            {
                Vector2 o = Random.insideUnitCircle.normalized * Random.Range(4f, 14f);
                Vector3 p = OnGround(me.x + o.x, me.z + o.y, 0.05f);
                PlaySfx(MeadowSounds.Cricket, p, 0.12f, 0.05f, Random.Range(0.95f, 1.08f), false);
                MakeSound(p, 0.035f, 0.8f, 1.2f, false, false);
                crickets++;
            }
        }

        // A frog at the pond, now and then
        if (Time.time >= nextFrog)
        {
            nextFrog = Time.time + Random.Range(7f, 16f);
            float a = Random.Range(0f, Mathf.PI * 2);
            Vector3 p = new Vector3(PondXZ.x + Mathf.Cos(a) * PondRadius, waterY + 0.05f, PondXZ.y + Mathf.Sin(a) * PondRadius);
            float d = Vector3.Distance(p, head.position);
            if (d < 35f)
            {
                PlaySfx(MeadowSounds.Frog, p, 0.35f, 0.08f, 1f, d < 6f);
                MakeSound(p, 0.14f, 0.8f, -1f, false, false);
                frogCroaks++;
            }
        }

        // Wind chimes on the porch (more often when the rain brings wind)
        if (Time.time >= nextChime && !LineBusy && reedIndex==0)
        {
            nextChime = Time.time + Random.Range(2.5f, 8f) * (1f - 0.5f * rain);
            float d = Vector3.Distance(chimePos, head.position);
            if (d < 30f)
            {
                PlaySfx(MeadowSounds.Chimes[Random.Range(0, MeadowSounds.Chimes.Length)], chimePos, 0.28f, 0f, 1f, d < 5f);
                MakeSound(chimePos, 0.28f, 0.6f, -1f, true, false);
                chimeRings++;
            }
        }

        // The fire flickers, and softly lights the room
        float flick = 0.85f + 0.3f * Mathf.PerlinNoise(Time.time * 3f, 0.3f);
        fireGlow.localScale = new Vector3(flick, 0.8f + 0.4f * Mathf.PerlinNoise(0.7f, Time.time * 4f), flick);
        if (Time.time >= nextFireGlow && Vector3.Distance(firePos, head.position) < 16f)
        {
            nextFireGlow = Time.time + 0.7f;
            MakeSound(firePos + Vector3.up * 0.2f, 0.18f, 0.6f, 1.6f, true, false);
        }
    }

    // ================================================================== glow quads

    /// Builds one mesh of soft additive glows (stars, lanterns, windows) for the Echo/Particle shader.
    class GlowBuilder
    {
        readonly List<Vector3> v = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<Color> c = new List<Color>();
        readonly List<int> t = new List<int>();

        public void Quad(Vector3 center, Vector3 right, Vector3 up, Color col)
        {
            int i = v.Count;
            v.Add(center - right - up); v.Add(center + right - up); v.Add(center + right + up); v.Add(center - right + up);
            uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(0, 1));
            for (int k = 0; k < 4; k++) c.Add(col);
            t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
        }

        /// A quad facing along `normal`.
        public void Facing(Vector3 center, Vector3 normal, float size, Color col)
        {
            Vector3 right = Vector3.Cross(Mathf.Abs(normal.y) > 0.95f ? Vector3.forward : Vector3.up, normal).normalized * size;
            Vector3 up = Vector3.Cross(normal, right).normalized * size;
            Quad(center, right, up, col);
        }

        /// Three crossed quads: a glow that looks round from any side.
        public void Cross(Vector3 center, float size, Color col)
        {
            Quad(center, Vector3.right * size, Vector3.up * size, col);
            Quad(center, Vector3.forward * size, Vector3.up * size, col);
            Quad(center, Vector3.right * size, Vector3.forward * size, col);
        }

        public Transform Show(string name, Material mat)
        {
            var m = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetColors(c); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            m.bounds = new Bounds(m.bounds.center, m.bounds.size + Vector3.one * 2000f);   // never culled (the sky follows you)
            var go = new GameObject(name);
            go.layer = 1;
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.enabled = !MeadowPitchBlack;
            return go.transform;
        }
    }
}
