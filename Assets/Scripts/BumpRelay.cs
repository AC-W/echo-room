using UnityEngine;

// Sits on the player (next to the CharacterController) and forwards collisions to EchoGame.
public class BumpRelay : MonoBehaviour
{
    public System.Action<ControllerColliderHit> onHit;
    void OnControllerColliderHit(ControllerColliderHit hit) => onHit?.Invoke(hit);
}
