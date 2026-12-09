using UnityEngine;
using Veilstrike.Combat;

namespace Veilstrike.AI
{
    /// <summary>
    /// While a guard is aiming, bends his spine (after the animation, before HeldRifle places the gun)
    /// so the rifle - the line from the right hand to the left hand - points at the player's chest.
    /// Works with any humanoid rifle animation; the bend is spread over spine, chest and upper chest.
    /// </summary>
    [DefaultExecutionOrder(-50)]   // before HeldRifle.LateUpdate (order 0)
    public class GuardAimIK : MonoBehaviour
    {
        [SerializeField, Range(0, 90)] float maxBend = 70f;
        [SerializeField] float blendSpeed = 6f;

        EnemyAI ai;
        Health health;
        Animator animator;
        Transform rightHand, leftHand;
        Transform[] spine;
        float weight;

        void Awake()
        {
            ai = GetComponent<EnemyAI>();
            health = GetComponent<Health>();
            animator = GetComponentInChildren<Animator>();
            if (!animator || !animator.isHuman) { enabled = false; return; }
            rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            var list = new System.Collections.Generic.List<Transform>();
            foreach (var b in new[] { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest })
            {
                var t = animator.GetBoneTransform(b);
                if (t) list.Add(t);
            }
            spine = list.ToArray();
            if (!rightHand || !leftHand || spine.Length == 0) enabled = false;
        }

        void LateUpdate()
        {
            bool aiming = ai && ai.IsAiming && !(health && health.IsDead);
            weight = Mathf.MoveTowards(weight, aiming ? 1f : 0f, blendSpeed * Time.deltaTime);
            if (weight <= 0.001f) return;

            // two passes: the first bend moves the hands, the second removes what is left
            for (int pass = 0; pass < 2; pass++)
            {
                Vector3 barrel = leftHand.position - rightHand.position;
                Vector3 wanted = ai.AimPoint - rightHand.position;
                if (barrel.sqrMagnitude < 0.0004f || wanted.sqrMagnitude < 0.01f) return;
                var delta = Quaternion.FromToRotation(barrel.normalized, wanted.normalized);
                delta.ToAngleAxis(out float angle, out Vector3 axis);
                if (angle > 180f) angle -= 360f;
                angle = Mathf.Clamp(angle, -maxBend, maxBend) * weight;
                if (Mathf.Abs(angle) < 0.2f || float.IsNaN(axis.x)) return;
                var part = Quaternion.AngleAxis(angle / spine.Length, axis);
                foreach (var bone in spine) bone.rotation = part * bone.rotation;
            }
        }
    }
}
