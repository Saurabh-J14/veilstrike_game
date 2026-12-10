using UnityEngine;

namespace Veilstrike.Player
{
    /// <summary>Feeds the player's walking speed ("Speed") and crouch ("Crouch") into the third-person body's Animator.</summary>
    public class PlayerBodyAnimator : MonoBehaviour
    {
        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int CrouchId = Animator.StringToHash("Crouch");
        bool hasCrouch;
        [SerializeField] PlayerController controller;
        [SerializeField] float smoothing = 10f;
        Animator animator;
        float speed;

        void Awake()
        {
            animator = GetComponentInChildren<Animator>();
            if (!controller) controller = GetComponentInParent<PlayerController>();
            if (animator)
                foreach (var p in animator.parameters)
                    if (p.nameHash == CrouchId) hasCrouch = true;
        }

        void Update()
        {
            if (!animator || !controller) return;
            speed = Mathf.Lerp(speed, controller.GroundSpeed, Time.deltaTime * smoothing);
            animator.SetFloat(SpeedId, speed);
            if (hasCrouch) animator.SetBool(CrouchId, controller.IsCrouching);
        }
    }
}
