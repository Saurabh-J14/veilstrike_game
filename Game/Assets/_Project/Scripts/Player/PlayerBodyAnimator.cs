using UnityEngine;

namespace Veilstrike.Player
{
    /// <summary>Feeds the player's walking speed into the third-person body's Animator ("Speed").</summary>
    public class PlayerBodyAnimator : MonoBehaviour
    {
        static readonly int SpeedId = Animator.StringToHash("Speed");
        [SerializeField] PlayerController controller;
        [SerializeField] float smoothing = 10f;
        Animator animator;
        float speed;

        void Awake()
        {
            animator = GetComponentInChildren<Animator>();
            if (!controller) controller = GetComponentInParent<PlayerController>();
        }

        void Update()
        {
            if (!animator || !controller) return;
            speed = Mathf.Lerp(speed, controller.GroundSpeed, Time.deltaTime * smoothing);
            animator.SetFloat(SpeedId, speed);
        }
    }
}
