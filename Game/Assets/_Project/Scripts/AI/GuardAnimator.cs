using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using Veilstrike.Combat;

namespace Veilstrike.AI
{
    /// <summary>
    /// Drives the guard's Animator from its movement: "Speed" (m/s) blends idle / walk / run.
    /// On death plays the "Die" trigger if the controller has one, otherwise tips the model over.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class GuardAnimator : MonoBehaviour
    {
        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int DieId = Animator.StringToHash("Die");
        static readonly int AimId = Animator.StringToHash("Aim");

        [SerializeField] float smoothing = 8f;

        NavMeshAgent agent;
        Animator animator;
        Health health;
        float speed;
        bool hasSpeed, hasDie, hasAim;
        EnemyAI ai;

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            animator = GetComponentInChildren<Animator>();
            health = GetComponent<Health>();
            ai = GetComponent<EnemyAI>();
            if (animator && animator.runtimeAnimatorController)
            {
                foreach (var p in animator.parameters)
                {
                    if (p.nameHash == SpeedId) hasSpeed = true;
                    if (p.nameHash == DieId) hasDie = true;
                    if (p.nameHash == AimId) hasAim = true;
                }
            }
        }

        void OnEnable()  { if (health) health.Died += OnDied; }
        void OnDisable() { if (health) health.Died -= OnDied; }

        void Update()
        {
            if (!hasSpeed || (health && health.IsDead)) return;
            float target = agent.enabled ? agent.velocity.magnitude : 0f;
            speed = Mathf.Lerp(speed, target, 1f - Mathf.Exp(-smoothing * Time.deltaTime));
            animator.SetFloat(SpeedId, speed);
            if (hasAim) animator.SetBool(AimId, ai && ai.IsAiming);
        }

        void OnDied(Health h)
        {
            if (hasSpeed) animator.SetFloat(SpeedId, 0f);
            if (hasDie) animator.SetTrigger(DieId);
            else if (animator) StartCoroutine(FallOver(animator.transform));
        }

        IEnumerator FallOver(Transform model)
        {
            if (animator) animator.enabled = false;
            Quaternion from = model.localRotation;
            Quaternion to = Quaternion.Euler(-85f, 0f, 0f) * from;
            for (float t = 0; t < 1f; t += Time.deltaTime / 0.45f)
            {
                model.localRotation = Quaternion.Slerp(from, to, t * t);
                yield return null;
            }
            model.localRotation = to;
        }
    }
}
