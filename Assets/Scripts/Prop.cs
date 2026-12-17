using UnityEngine;

// An object you can pick up and throw. When it lands or hits something it knocks,
// and the reveal starts from where it hit — gently, unless it hit hard.
public class Prop : MonoBehaviour
{
    public string displayName = "object";
    float lastSound = -10f;

    void OnCollisionEnter(Collision c)
    {
        if (Time.timeSinceLevelLoad < 2f) return; // ignore things settling at startup
        var game = EchoGame.Instance;
        var rb = GetComponent<Rigidbody>();
        if (game == null || game.IsHeld(rb)) return; // bumping things while carried is silent

        float v = c.relativeVelocity.magnitude;
        if (v < 0.7f || Time.time - lastSound < 0.12f) return;
        lastSound = Time.time;

        Vector3 p = c.contactCount > 0 ? c.GetContact(0).point : transform.position;
        // Nudge the sound's origin off the surface, toward this object's centre
        Vector3 away = transform.position - p;
        Vector3 origin = p + (away.sqrMagnitude > 1e-6f ? away.normalized * 0.08f : Vector3.up * 0.08f);

        game.Impact(origin, Mathf.Clamp(v / 14f, 0.06f, 0.45f), rb != null ? rb.mass : 0.5f);
    }
}
