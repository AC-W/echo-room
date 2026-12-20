using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public partial class EchoGame
{
    // Zero is ordinary scenery, -1 is the physical object (probe only), and
    // positive values select a single sound that owns a frozen impression.
    static readonly int ScanSlot = Shader.PropertyToID("_ScanSlot");
    readonly List<ScanTarget> scanTargets = new();
    readonly ScanWave[] scans = new ScanWave[MaxSounds];
    CommandBuffer scanDraws;

    class ScanTarget
    {
        public Transform root;
        public MeshRenderer[] parts;
        public float reach;
        public bool stealth;
        public Bounds bounds;
        public bool active;
    }

    struct Impression
    {
        public Mesh mesh;
        public Material material;
        public Matrix4x4 pose;
        public float expires;
    }

    class ScanWave
    {
        public readonly HashSet<ScanTarget> passed = new();
        public readonly List<Impression> impressions = new();
        public readonly MaterialPropertyBlock properties = new();
        public float lastRadius;
    }

    void SetupScans()
    {
        if (LitTest) return;
        scanDraws = new CommandBuffer { name = "Frozen sound impressions" };
        head.GetComponent<Camera>().AddCommandBuffer(CameraEvent.BeforeForwardAlpha, scanDraws);
        // Furniture adds its rigidbody in Start. Include inactive pooled balls as well.
        var roots = new HashSet<Transform>();
        void Collect<T>() where T : Component
        {
            foreach (var item in FindObjectsByType<T>(FindObjectsInactive.Include))
                roots.Add(item.transform);
        }
        Collect<Rigidbody>();
        Collect<Furniture>();
        Collect<Cat>();
        Collect<Bird>();
        Collect<Monster>();
        foreach (var root in roots) TrackScanTarget(root);
        foreach (var face in paperGuests.Values) TrackScanTarget(face);
    }

    void TrackScanTarget(Transform root)
    {
        if (scanDraws == null) return;
        var target = new ScanTarget { root = root, parts = root.GetComponentsInChildren<MeshRenderer>(true) };
        var props = new MaterialPropertyBlock();
        foreach (var part in target.parts)
        {
            var mat = part.sharedMaterial;
            if (!part.enabled || mat == null || !mat.HasProperty(ScanSlot)) continue;
            target.reach = Mathf.Max(target.reach, mat.GetFloat("_EchoReach"));
            target.stealth |= mat.GetFloat("_EchoStealth") > .5f;
            part.GetPropertyBlock(props);
            props.SetFloat(ScanSlot, -1);
            part.SetPropertyBlock(props);
        }
        if (target.reach > 0) scanTargets.Add(target);
    }

    void BeginScan(int slot)
    {
        if (scanDraws == null) return;
        var wave = scans[slot] ??= new ScanWave();
        wave.passed.Clear();
        wave.impressions.Clear();
        wave.lastRadius = 0;
        wave.properties.SetFloat(ScanSlot, slot + 1);
    }

    // Read all the limbs together after animation. A wave can touch each
    // target once, even if the target later overtakes the wave.
    void LateUpdate()
    {
        if (scanDraws == null) return;
        scanDraws.Clear();
        if (PlayerCaught) return;
        for (int i = scanTargets.Count - 1; i >= 0; --i)
        {
            var target = scanTargets[i];
            if (!target.root) { scanTargets.RemoveAt(i); continue; }
            target.active = false;
            if (!target.root.gameObject.activeInHierarchy) continue;
            foreach (var part in target.parts)
            {
                if (!part || !part.enabled || !part.gameObject.activeInHierarchy) continue;
                if (target.active) target.bounds.Encapsulate(part.bounds);
                else target.bounds = part.bounds;
                target.active = true;
            }
        }

        for (int i = 0; i < MaxSounds; ++i)
        {
            int slot = (soundIndex + i) % MaxSounds;
            var wave = scans[slot];
            if (wave == null) continue;
            Vector4 origin = soundPos[slot], p = soundParams[slot];
            float speed = Mathf.Abs(p.z);
            float radius = (Time.time - origin.w) * speed;
            if (wave.lastRadius < p.x * BallReach)
            {
                foreach (var target in scanTargets)
                {
                    if (!target.active || (target.stealth && p.y > 50) || wave.lastRadius >= p.x * target.reach) continue;
                    float limit = Mathf.Min(radius, p.x * target.reach);
                    if (target.bounds.SqrDistance(origin) > limit * limit || !wave.passed.Add(target)) continue;
                    // A newly spawned object entirely behind the crest missed the scan.
                    if (Vector3.Distance(origin, target.bounds.center) + target.bounds.extents.magnitude < wave.lastRadius) continue;
                    float expires = origin.w + p.x * target.reach / speed + p.w * (.5f + .5f * target.reach);
                    foreach (var part in target.parts)
                    {
                        if (!part || !part.enabled || !part.gameObject.activeInHierarchy) continue;
                        if (!part.sharedMaterial.HasProperty(ScanSlot) || !part.TryGetComponent<MeshFilter>(out var filter)) continue;
                        wave.impressions.Add(new Impression { mesh = filter.sharedMesh, material = part.sharedMaterial,
                            pose = part.localToWorldMatrix, expires = expires });
                    }
                }
                wave.lastRadius = radius;
            }
            foreach (var sample in wave.impressions)
            {
                if (Time.time >= sample.expires || !sample.mesh || !sample.material) continue;
                for (int sub = 0; sub < sample.mesh.subMeshCount; ++sub)
                    scanDraws.DrawMesh(sample.mesh, sample.pose, sample.material, sub, 0, wave.properties);
            }
        }
    }
}
