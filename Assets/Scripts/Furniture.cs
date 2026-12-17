using UnityEngine;

// A free-standing piece of furniture: a physical rigid body built from its child boxes.
// You (or the cat) can push it; light, top-heavy things like chairs and lamps tip over.
// It scrapes when it slides and thuds when it falls or is hit hard.
public class Furniture : MonoBehaviour
{
    public float mass = 10f;
    public bool stable;          // low centre of mass: slides rather than tips (bookshelf, wardrobe, bed, sofa)
    public Rigidbody rb;

    static PhysicsMaterial material;
    float nextScrape, nextThud, quietUntil;

    void Awake()
    {
        if (material == null)
            material = new PhysicsMaterial("furniture") { dynamicFriction = 0.3f, staticFriction = 0.4f, frictionCombine = PhysicsMaterialCombine.Minimum, bounciness = 0f };
    }

    void Start()
    {
        // Cylinder primitives come with capsule colliders (a squashed one is a ball); use boxes so things stand flat
        foreach (var cap in GetComponentsInChildren<CapsuleCollider>())
        {
            var go = cap.gameObject;
            if (go.GetComponent<MeshFilter>() == null) continue;
            DestroyImmediate(cap);
            go.AddComponent<BoxCollider>();
        }
        foreach (var col in GetComponentsInChildren<Collider>()) col.sharedMaterial = material;

        rb = gameObject.AddComponent<Rigidbody>();
        rb.mass = mass;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.linearDamping = 0.1f;
        rb.angularDamping = 0.2f;
        if (stable)
        {
            Physics.SyncTransforms();
            Bounds b = default; bool first = true;
            foreach (var col in GetComponentsInChildren<Collider>())
            {
                if (first) { b = col.bounds; first = false; } else b.Encapsulate(col.bounds);
            }
            rb.centerOfMass = transform.InverseTransformPoint(new Vector3(b.center.x, b.min.y + b.size.y * 0.2f, b.center.z));
        }
        quietUntil = Time.time + 2f;   // settling at startup makes no noise
        startPos = transform.position;
    }

    public Vector3 startPos;
    public float Tilt => Vector3.Angle(Vector3.up, transform.up);
    public float Drift => Vector3.Distance(startPos, transform.position);

    void FixedUpdate()
    {
        if (rb == null || Time.time < quietUntil || rb.IsSleeping()) return;
        var v = rb.linearVelocity; v.y = 0;
        float speed = v.magnitude;
        if (speed > 0.12f && Time.time >= nextScrape)
        {
            nextScrape = Time.time + 0.4f;
            var game = EchoGame.Instance;
            Vector3 foot = new Vector3(rb.worldCenterOfMass.x, transform.position.y + 0.05f, rb.worldCenterOfMass.z);
            game.PlaySfx(SoundFx.Scrape, foot, Mathf.Clamp(0.2f + speed * 0.5f, 0.2f, 0.7f), 0.12f);
            game.MakeSound(foot, Mathf.Clamp(0.08f + speed * 0.12f, 0.08f, 0.3f));
        }
    }

    void OnCollisionEnter(Collision c)
    {
        if (rb == null || Time.time < quietUntil || Time.time < nextThud) return;
        if (c.rigidbody != null && c.rigidbody.mass < 1.5f && c.rigidbody.GetComponent<Furniture>() == null) return; // small things make their own sound
        float v = c.relativeVelocity.magnitude;
        if (v < 0.9f) return;
        nextThud = Time.time + 0.25f;
        Vector3 p = c.contactCount > 0 ? c.GetContact(0).point : transform.position;
        float strength = Mathf.Clamp01(v / 4f) * Mathf.Clamp(mass / 15f, 0.5f, 1.3f);
        EchoGame.Instance.PlaySfx(SoundFx.FurnitureThud, p, Mathf.Clamp(0.35f + strength * 0.6f, 0.35f, 1f), 0.1f);
        EchoGame.Instance.MakeSound(p + Vector3.up * 0.05f, Mathf.Clamp(0.12f + strength * 0.3f, 0.12f, 0.45f));
    }
}
