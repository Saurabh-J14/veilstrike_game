using UnityEngine;
using Veilstrike.Combat;
using Veilstrike.Controls;
using Veilstrike.Core;
using Veilstrike.Save;

namespace Veilstrike.Player
{
    /// <summary>
    /// First-person movement for mobile: walk / sprint / crouch, look with touch,
    /// footsteps make noise (none while crouched) for the stealth system.
    /// Setup: Player root (tag "Player") with CharacterController + this,
    /// child "CameraPivot" at eye height with the Camera inside.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] Transform cameraPivot;

        [Header("Movement")]
        [SerializeField] float walkSpeed = 3.5f;
        [SerializeField] float sprintSpeed = 6f;
        [SerializeField] float crouchSpeed = 1.8f;
        [SerializeField] float aimSpeedMultiplier = 0.6f;
        [SerializeField] float gravity = -20f;
        [SerializeField] float jumpHeight = 1.0f;

        [Header("Crouch")]
        [SerializeField] float standHeight = 1.8f;
        [SerializeField] float crouchHeight = 1.1f;
        [SerializeField] float standEye = 1.65f;
        [SerializeField] float crouchEye = 0.95f;

        [Header("Look")]
        [SerializeField] float lookSpeed = 1f;
        [SerializeField] float minPitch = -80f, maxPitch = 80f;

        [Header("Noise")]
        [SerializeField] float walkNoiseRadius = 4f;
        [SerializeField] float sprintNoiseRadius = 12f;
        [SerializeField] float stepInterval = 0.5f;

        [Header("Footstep audio")]
        [SerializeField] AudioSource footstepSource;
        [SerializeField] AudioClip[] footstepClips;
        [SerializeField] float footstepVolume = 0.35f;

        CharacterController cc;
        float pitch, verticalVel, stepTimer;
        float freeYaw, freePitch;   // free look (Left Alt / LOOK button): camera offset from the body
        public bool IsCrouching { get; private set; }
        public bool IsSprinting { get; private set; }
        public float NoiseMultiplier { get; set; } = 1f; // from outfit

        void Awake() => cc = GetComponent<CharacterController>();

        void Update()
        {
            Look();
            Move();
        }

        void Look()
        {
            var settings = GameSettings.V;
            float sens = lookSpeed * settings.lookSensitivity * (GameInput.AimHeld ? settings.aimSensitivity : 1f);
            bool invert = settings.invertY;
            var d = GameInput.ConsumeLook() * sens;
            if (GameInput.FreeLookHeld && !GameInput.AimHeld)
            {
                // free look: the camera orbits round the agent (all the way round in third person); the body keeps its heading
                freeYaw = Mathf.Repeat(freeYaw + d.x + 180f, 360f) - 180f;
                freePitch = Mathf.Clamp(freePitch + (invert ? d.y : -d.y), minPitch, maxPitch);
            }
            else
            {
                transform.Rotate(0f, d.x, 0f);
                pitch = Mathf.Clamp(pitch + (invert ? d.y : -d.y), minPitch, maxPitch);
                // let go: swing back behind the agent
                freeYaw = Mathf.MoveTowardsAngle(freeYaw, 0f, 540f * Time.deltaTime);
                freePitch = Mathf.MoveTowards(freePitch, pitch, 300f * Time.deltaTime);
            }
            bool freeLooking = GameInput.FreeLookHeld || Mathf.Abs(freeYaw) > 0.01f;
            if (!freeLooking) freePitch = pitch;
            if (cameraPivot) cameraPivot.localRotation = Quaternion.Euler(freeLooking ? freePitch : pitch, freeYaw, 0f);
        }

        void Move()
        {
            if (GameInput.ConsumeCrouch()) IsCrouching = !IsCrouching;
            float h = IsCrouching ? crouchHeight : standHeight;
            cc.height = Mathf.Lerp(cc.height, h, Time.deltaTime * 10f);
            cc.center = new Vector3(0, cc.height / 2f, 0);
            if (cameraPivot)
            {
                var p = cameraPivot.localPosition;
                p.y = Mathf.Lerp(p.y, IsCrouching ? crouchEye : standEye, Time.deltaTime * 10f);
                cameraPivot.localPosition = p;
            }

            var input = Vector2.ClampMagnitude(GameInput.Move, 1f);
            // sprint lock: keep running forward (steer with the stick); aiming, crouching or pulling back cancels it
            if (GameInput.SprintLocked && (IsCrouching || GameInput.AimHeld || input.y < -0.4f)) GameInput.SprintLocked = false;
            if (GameInput.SprintLocked) input = new Vector2(input.x * 0.6f, 1f);
            IsSprinting = (GameInput.SprintHeld || GameInput.SprintLocked) && !IsCrouching && !GameInput.AimHeld && input.y > 0.3f;
            float speed = IsCrouching ? crouchSpeed : IsSprinting ? sprintSpeed : walkSpeed;
            if (GameInput.AimHeld) speed *= aimSpeedMultiplier;

            var move = (transform.right * input.x + transform.forward * input.y) * speed;
            if (cc.isGrounded && verticalVel < 0) verticalVel = -2f;
            if (GameInput.ConsumeJump())
            {
                if (IsCrouching) IsCrouching = false;                 // jump while crouched = stand up
                else if (cc.isGrounded) verticalVel = Mathf.Sqrt(2f * -gravity * jumpHeight);
            }
            verticalVel += gravity * Time.deltaTime;
            move.y = verticalVel;
            cc.Move(move * Time.deltaTime);

            // footsteps
            if (cc.isGrounded && input.sqrMagnitude > 0.01f)
            {
                stepTimer -= Time.deltaTime * (IsSprinting ? 1.6f : 1f);
                if (stepTimer <= 0f)
                {
                    stepTimer = stepInterval;
                    PlayFootstep();
                    if (!IsCrouching)
                        NoiseSystem.Emit(transform.position,
                            (IsSprinting ? sprintNoiseRadius : walkNoiseRadius) * NoiseMultiplier,
                            NoiseKind.Footstep, gameObject);
                }
            }
        }

        /// <summary>Horizontal speed in m/s, for the third-person body animation.</summary>
        public float GroundSpeed { get; private set; }

        void LateUpdate()
        {
            var v = cc.velocity; v.y = 0;
            GroundSpeed = v.magnitude;
        }

        void PlayFootstep()
        {
            if (!footstepSource || footstepClips == null || footstepClips.Length == 0) return;
            var clip = footstepClips[Random.Range(0, footstepClips.Length)];
            float vol = footstepVolume * (IsCrouching ? 0.35f : IsSprinting ? 1.4f : 1f);
            footstepSource.pitch = Random.Range(0.9f, 1.1f);
            footstepSource.PlayOneShot(clip, vol);
        }
    }
}
