using UnityEngine;

// A hinged door. The GameObject is the hinge (kinematic Rigidbody); the panel is a child.
// Opens away from whoever opens it.
public class Door : MonoBehaviour
{
    public bool locked;
    public float baseYaw;
    const float OpenAngle = 95f;
    const float SwingSpeed = 110f; // degrees per second

    float angle, target;
    Rigidbody rb;

    void Awake() => rb = GetComponent<Rigidbody>();

    public bool IsOpen => Mathf.Abs(target) > 1f;
    public bool IsMoving => !Mathf.Approximately(angle, target);

    public void Toggle(Vector3 from)
    {
        if (locked) return;
        if (IsOpen) { target = 0f; return; }
        float side = Vector3.Dot(from - transform.position, transform.forward);
        target = side >= 0f ? OpenAngle : -OpenAngle;
    }

    void FixedUpdate()
    {
        if (!IsMoving) return;
        angle = Mathf.MoveTowards(angle, target, SwingSpeed * Time.fixedDeltaTime);
        rb.MoveRotation(Quaternion.Euler(0f, baseYaw + angle, 0f));
    }
}
