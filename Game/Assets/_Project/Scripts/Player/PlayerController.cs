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

        [Header("Ladders")]
        [SerializeField] float climbSpeed = 1.8f;      // metres per second up / down a ladder
        World.Ladder nearLadder, climbing;
        float nearLadderUntil, climbT, rungTimer, regrabBlockedUntil;
        bool climbFromTop;   // started at the top: pushing toward the gap means "go down" until the stick is let go
        Combat.PlayerWeapons weaponsRef;
        /// <summary>Aiming with a gun in hand (holding AIM with the gun holstered does nothing).</summary>
        bool Aiming => GameInput.AimHeld && (!weaponsRef || !weaponsRef.Holstered);
        /// <summary>On a ladder right now. Out in the open, so guards spot you faster.</summary>
        public bool IsClimbing => climbing != null;

        /// <summary>Called every physics step while the agent stands in a ladder's zone.</summary>
        public void NearLadder(World.Ladder l) { nearLadder = l; nearLadderUntil = Time.time + 0.2f; }

        void Awake() { cc = GetComponent<CharacterController>(); weaponsRef = GetComponent<Combat.PlayerWeapons>(); }

        void Update()
        {
            Look();
            Move();
        }

        bool TryStartClimb(Vector2 input)
        {
            if (!nearLadder || Time.time > nearLadderUntil || Time.time < regrabBlockedUntil || input.y < 0.3f || Aiming) return false;
            var l = nearLadder;
            float y = transform.position.y;
            bool atBottom = y < l.Top.y - 0.8f && Vector3.Dot(transform.forward, l.Facing) > 0.35f;
            bool atTop = y > l.Top.y - 0.4f && Vector3.Dot(transform.forward, -l.Facing) > 0.35f;   // walking off the edge, through the gap
            if (!atBottom && !atTop) return false;
            climbing = l;
            climbT = atTop ? 1f : l.Progress(transform.position);
            climbFromTop = atTop;
            IsCrouching = false;
            IsSprinting = false;
            GameInput.SprintLocked = false;
            verticalVel = 0f;
            cc.enabled = false;            // the ladder moves the agent; no collisions with the tower on the way
            return true;
        }

        void Climb(Vector2 input)
        {
            var l = climbing;
            IsCrouching = false;
            float length = Mathf.Max(0.5f, Vector3.Distance(l.Bottom, l.Top));
            // face the ladder
            var face = Quaternion.LookRotation(l.Facing);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, face, 360f * Time.deltaTime);
            if (climbFromTop && Mathf.Abs(input.y) < 0.1f) climbFromTop = false;   // stick released: normal controls again
            if (climbFromTop) input.y = -input.y;                                   // still pushing toward the gap: climb down
            climbT = Mathf.Clamp01(climbT + input.y * climbSpeed / length * Time.deltaTime);
            transform.position = Vector3.MoveTowards(transform.position, l.PointAt(climbT), 4f * Time.deltaTime);
            cc.height = Mathf.Lerp(cc.height, standHeight, Time.deltaTime * 10f);

            if (Mathf.Abs(input.y) > 0.1f)
            {
                rungTimer -= Time.deltaTime;
                if (rungTimer <= 0f) { rungTimer = 0.32f; PlayFootstep(); }
            }
            if (climbT >= 1f && input.y > 0.1f && !climbFromTop) LeaveLadder(l.exit.position);                 // step onto the platform
            else if (climbT <= 0f && input.y < -0.1f) LeaveLadder(l.Bottom - l.Facing * 0.5f);   // back on the ground
            else if (GameInput.ConsumeJump()) LeaveLadder(transform.position - l.Facing * 0.6f); // let go
        }

        void LeaveLadder(Vector3 at)
        {
            climbing = null;
            transform.position = at;
            cc.enabled = true;
            verticalVel = -2f;
            regrabBlockedUntil = Time.time + 0.8f;   // don't grab it again straight away
            climbFromTop = false;
            nearLadder = null;
        }

        float recoilPitch;

        /// <summary>Extra speed factor (carrying a body: about half).</summary>
        public float SpeedMultiplier { get; set; } = 1f;

        /// <summary>Gun kick from a shot: the view jumps up (and a little sideways) and mostly settles back.</summary>
        public void AddRecoil(float upDegrees, float sideDegrees)
        {
            pitch = Mathf.Clamp(pitch - upDegrees, minPitch, maxPitch);
            recoilPitch += upDegrees * 0.7f;   // 70% comes back down by itself
            transform.Rotate(0f, sideDegrees, 0f);
        }

        void Look()
        {
            if (recoilPitch > 0f)
            {
                float back = Mathf.Min(recoilPitch, recoilPitch * 10f * Time.deltaTime + 0.02f);
                recoilPitch -= back;
                pitch = Mathf.Clamp(pitch + back, minPitch, maxPitch);
            }
            var settings = GameSettings.V;
            float sens = lookSpeed * settings.lookSensitivity * (Aiming ? settings.aimSensitivity : 1f) * GameInput.ZoomLookScale;
            bool invert = settings.invertY;
            var d = GameInput.ConsumeLook() * sens;
            d += GameInput.ConsumeGyro();   // phone tilt (Settings > Controls > Gyroscope), already in degrees
            if (GameInput.FreeLookHeld && !Aiming)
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
            if (climbing) { Climb(input); return; }
            if (TryStartClimb(input)) return;
            // sprint lock: keep running forward (steer with the stick); aiming, crouching or pulling back cancels it
            if (GameInput.SprintLocked && (IsCrouching || Aiming || input.y < -0.4f)) GameInput.SprintLocked = false;
            if (GameInput.SprintLocked) input = new Vector2(input.x * 0.6f, 1f);
            IsSprinting = (GameInput.SprintHeld || GameInput.SprintLocked) && !IsCrouching && !Aiming && input.y > 0.3f;
            float speed = IsCrouching ? crouchSpeed : IsSprinting ? sprintSpeed : walkSpeed;
            speed *= Core.RemoteTuning.Float("player_speed_multiplier", 1f);   // Firebase tuning
            if (Aiming) speed *= aimSpeedMultiplier;
            speed *= SpeedMultiplier;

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
