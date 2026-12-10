using UnityEngine;
using Veilstrike.Combat;
using Veilstrike.Controls;

namespace Veilstrike.Player
{
    /// <summary>
    /// Switches between first person (gun view model) and third person (over-the-shoulder, full body).
    /// V key / VIEW touch button. The camera is pushed in when a wall is behind the player.
    /// In first person the body still casts a shadow.
    /// </summary>
    public class CameraViewToggle : MonoBehaviour
    {
        [SerializeField] Transform cameraPivot;
        [SerializeField] Transform cameraTransform;
        [SerializeField] GameObject viewModelSocket;
        [SerializeField] GameObject body;
        [SerializeField] Transform bodyMuzzle;
        [SerializeField] PlayerWeapons weapons;
        [SerializeField] bool startInThirdPerson;
        [SerializeField] Vector3 shoulderOffset = new Vector3(0.45f, 0.15f, -2.3f);
        [SerializeField] Vector3 aimShoulderOffset = new Vector3(0.55f, 0.05f, -1.1f);
        [SerializeField] float cameraRadius = 0.2f;
        [SerializeField] LayerMask collisionMask = ~0;
        [SerializeField] float lerpSpeed = 12f;

        public bool ThirdPerson { get; private set; }
        Renderer[] bodyRenderers;
        PlayerBodyWeapon bodyWeapon;

        void Start()
        {
            if (body) bodyRenderers = body.GetComponentsInChildren<Renderer>(true);
            if (body) bodyWeapon = body.GetComponent<PlayerBodyWeapon>();
            Apply(startInThirdPerson);
            if (cameraTransform) cameraTransform.localPosition = ThirdPerson ? shoulderOffset : Vector3.zero;
        }

        void Apply(bool third)
        {
            ThirdPerson = third;
            if (viewModelSocket) viewModelSocket.SetActive(!third);
            if (bodyRenderers != null)
                foreach (var r in bodyRenderers)
                    r.shadowCastingMode = third ? UnityEngine.Rendering.ShadowCastingMode.On
                                                : UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            if (weapons) weapons.OverrideMuzzle = third ? bodyMuzzle : null;
        }

        void LateUpdate()
        {
            if (GameInput.ConsumeToggleView()) Apply(!ThirdPerson);
            // third person: flash from the gun the body is actually holding
            if (weapons && ThirdPerson && bodyWeapon) weapons.OverrideMuzzle = bodyWeapon.Muzzle ? bodyWeapon.Muzzle : bodyMuzzle;
            if (!cameraPivot || !cameraTransform) return;

            Vector3 target = Vector3.zero;
            if (ThirdPerson)
            {
                target = weapons && weapons.IsAiming ? aimShoulderOffset : shoulderOffset;
                // keep the camera out of walls
                Vector3 desired = cameraPivot.TransformPoint(target);
                Vector3 dir = desired - cameraPivot.position;
                if (Physics.SphereCast(cameraPivot.position, cameraRadius, dir.normalized, out var hit, dir.magnitude,
                                       collisionMask, QueryTriggerInteraction.Ignore)
                    && !hit.collider.transform.IsChildOf(transform))
                    target *= Mathf.Max(0.1f, (hit.distance - 0.05f) / dir.magnitude);
            }
            cameraTransform.localPosition = Vector3.Lerp(cameraTransform.localPosition, target, Time.deltaTime * lerpSpeed);

            // aim ray starts level with the player, so it never hits our own body
            if (weapons)
                weapons.AimRayStartOffset = ThirdPerson
                    ? Mathf.Max(0f, Vector3.Dot(cameraPivot.position - cameraTransform.position, cameraTransform.forward) + 0.4f)
                    : 0f;
        }
    }
}
