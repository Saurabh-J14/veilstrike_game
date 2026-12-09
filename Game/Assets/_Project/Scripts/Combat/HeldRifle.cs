using UnityEngine;

namespace Veilstrike.Combat
{
    /// <summary>
    /// Keeps a rifle in a humanoid character's hands for any animation: the grip sits in the right hand
    /// and the barrel points toward the left hand (Mixamo rifle animations hold the handguard with it).
    /// When the character dies the rifle drops to the ground.
    /// </summary>
    public class HeldRifle : MonoBehaviour
    {
        [SerializeField] Animator animator;
        [SerializeField] Transform rifle;
        [Tooltip("Rifle origin relative to the right wrist, in rifle space (x right, y up, z forward)")]
        [SerializeField] Vector3 gripOffset = new Vector3(0f, 0.04f, 0.07f);
        [Tooltip("Extra roll / pitch if the gun looks tilted")]
        [SerializeField] Vector3 rotationOffset = Vector3.zero;

        Transform rightHand, leftHand;
        bool dropped;

        public Transform Rifle => rifle;

        [Header("Drop on death")]
        [Tooltip("Weapon the agent gets when picking up this guard's rifle (null = just a prop).")]
        public WeaponDefinition dropWeapon;
        public int dropMagMin = 8, dropMagMax = 30, dropReserveMin = 15, dropReserveMax = 45;

        public void Setup(Animator a, Transform r) { animator = a; rifle = r; }

        void Awake()
        {
            if (!animator) animator = GetComponentInChildren<Animator>();
            if (animator && animator.isHuman)
            {
                rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
                leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            }
            var h = GetComponentInParent<Health>();
            if (h) h.Died += _ => Drop();
        }

        void LateUpdate()
        {
            if (dropped || !rifle || !rightHand || !leftHand) return;
            Vector3 grip = rightHand.position;
            Vector3 fwd = leftHand.position - grip;
            if (fwd.sqrMagnitude < 0.0004f) return;
            // "up" = perpendicular to the barrel, leaning toward the sky (keeps the gun upright)
            Vector3 up = Vector3.ProjectOnPlane(Vector3.up, fwd.normalized);
            if (up.sqrMagnitude < 0.0001f) up = animator.transform.up;
            var rot = Quaternion.LookRotation(fwd.normalized, up.normalized) * Quaternion.Euler(rotationOffset);
            rifle.SetPositionAndRotation(grip + rot * gripOffset, rot);
        }

        void Drop()
        {
            if (dropped || !rifle) return;
            dropped = true;
            rifle.SetParent(null, true);
            var box = rifle.gameObject.AddComponent<BoxCollider>();
            box.size = new Vector3(0.06f, 0.15f, 0.8f);
            box.center = new Vector3(0f, 0f, 0.12f);
            var rb = rifle.gameObject.AddComponent<Rigidbody>();
            rb.mass = 3.5f;
            rb.AddForce(animator ? animator.transform.forward * 1.5f : Vector3.zero, ForceMode.VelocityChange);
            if (dropWeapon)
                Pickup.SpawnWeapon(dropWeapon, Random.Range(dropMagMin, dropMagMax + 1),
                                   Random.Range(dropReserveMin, dropReserveMax + 1), rifle.position, rifle.gameObject);
            else
                Destroy(rifle.gameObject, 30f);
        }
    }
}
