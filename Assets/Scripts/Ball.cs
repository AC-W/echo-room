using UnityEngine;

// One of the little balls from the bucket. Bouncing makes a tiny tick (and a tiny reveal).
public class Ball : MonoBehaviour
{
    void OnCollisionEnter(Collision c)
    {
        float v = c.relativeVelocity.magnitude;
        if (v < 0.35f || EchoGame.Instance == null) return;
        Vector3 p = c.contactCount > 0 ? c.GetContact(0).point : transform.position;
        EchoGame.Instance.BallTick(p, v);
    }
}
