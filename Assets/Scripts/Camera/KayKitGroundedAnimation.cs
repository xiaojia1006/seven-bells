using UnityEngine;

/// <summary>Updates the imported character's airborne animation after CharacterController movement.</summary>
[RequireComponent(typeof(SimplePlayerController), typeof(CharacterController))]
[DefaultExecutionOrder(50)]
public class KayKitGroundedAnimation : MonoBehaviour
{
    CharacterController capsule;
    SimplePlayerController player;
    static readonly int Grounded = Animator.StringToHash("Grounded");
    void Awake() { capsule = GetComponent<CharacterController>(); player = GetComponent<SimplePlayerController>(); }
    void LateUpdate()
    {
        var animator = player.animator;
        if (animator && animator.isActiveAndEnabled && animator.runtimeAnimatorController)
            animator.SetBool(Grounded, capsule.isGrounded);
    }
}
