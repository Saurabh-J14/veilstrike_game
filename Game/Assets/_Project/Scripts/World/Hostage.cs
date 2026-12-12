using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Veilstrike.Combat;
using Veilstrike.Core;
using Veilstrike.Missions;
using Veilstrike.UI;

namespace Veilstrike.World
{
    /// <summary>
    /// A prisoner the agent has to bring out alive (Mission 3: Kestrel).
    ///   Captive   - kneeling, hands tied. Walk up to him: "[E] FREE KESTREL" cuts the ties (reports the
    ///               Rescue objective).
    ///   Following - stays a couple of metres behind the agent, runs to catch up, waits when you stop.
    ///               He has little health: stray fire kills him and the mission fails.
    ///   Boarding  - the extraction helicopter has landed: he runs to the door and gets in.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class Hostage : MonoBehaviour
    {
        public static readonly List<Hostage> All = new List<Hostage>();

        public enum State { Captive, Following, Boarding, Aboard, Dead }

        public string displayName = "KESTREL";
        [Tooltip("Rescue objective reported when he is freed.")]
        public string objectiveId = "obj_3";
        public float useRadius = 1.8f;
        public float followDistance = 2.4f;
        public float walkSpeed = 1.7f, runSpeed = 4.6f;
        [Tooltip("Spoken on the radio when freed.")]
        public string freedLine = "Kestrel: About time. They were moving me at dawn - get me out of here.";

        public State Current { get; private set; } = State.Captive;
        public bool IsAlive => Current != State.Dead;

        NavMeshAgent agent;
        Animator animator;
        Health health;
        Vector3 boardPoint;
        float repath, hurtLineCooldown;
        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int CaptiveId = Animator.StringToHash("Captive");
        static readonly int DieId = Animator.StringToHash("Die");

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            animator = GetComponentInChildren<Animator>();
            health = GetComponent<Health>();
            if (agent.isOnNavMesh) agent.isStopped = true;
            agent.speed = walkSpeed;
            agent.stoppingDistance = 0.4f;
        }

        void OnEnable()
        {
            All.Add(this);
            if (health) { health.Died += OnDied; health.Damaged += OnHurt; }
        }

        void OnDisable()
        {
            All.Remove(this);
            if (health) { health.Died -= OnDied; health.Damaged -= OnHurt; }
            AccessTerminalUI.WithdrawAction(this);
        }

        void Start() => SetAnim(0f, captive: true);

        void Update()
        {
            var player = AccessTerminalUI.Player;
            switch (Current)
            {
                case State.Captive:
                    if (!player) return;
                    Vector3 d = player.position - transform.position; d.y = 0;
                    if (d.sqrMagnitude <= useRadius * useRadius) AccessTerminalUI.OfferAction(this, $"FREE  {displayName}", Free);
                    else AccessTerminalUI.WithdrawAction(this);
                    break;

                case State.Following:
                    if (!player) return;
                    float dist = Vector3.Distance(Flat(player.position), Flat(transform.position));
                    if (!agent.isOnNavMesh)
                    {
                        if (NavMesh.SamplePosition(transform.position, out var back, 3f, NavMesh.AllAreas)) agent.Warp(back.position);
                        break;
                    }
                    if ((repath -= Time.deltaTime) <= 0f)
                    {
                        repath = 0.25f;
                        if (dist > followDistance)
                        {
                            // aim for a spot just behind the agent, not on top of him
                            Vector3 behind = player.position - player.forward * (followDistance * 0.8f);
                            agent.isStopped = false;
                            agent.SetDestination(NavMesh.SamplePosition(behind, out var hit, 3f, NavMesh.AllAreas) ? hit.position : player.position);
                        }
                        else agent.isStopped = true;
                    }
                    agent.speed = dist > 7f ? runSpeed : walkSpeed;
                    SetAnim(agent.isStopped ? 0f : agent.velocity.magnitude, captive: false);
                    break;

                case State.Boarding:
                    agent.speed = runSpeed;
                    SetAnim(agent.velocity.magnitude, captive: false);
                    break;
            }
        }

        /// <summary>Cut the ties: he stands up and follows the agent.</summary>
        public void Free()
        {
            if (Current != State.Captive) return;
            Current = State.Following;
            AccessTerminalUI.WithdrawAction(this);
            SetAnim(0f, captive: false);
            // kneeling in a tight cell he can start just off the walkable area: put him on it before he moves
            if (!agent.isOnNavMesh && NavMesh.SamplePosition(transform.position, out var navHit, 3f, NavMesh.AllAreas))
                agent.Warp(navHit.position);
            if (agent.isOnNavMesh) agent.isStopped = false;
            Debug.Log($"[Hostage] {displayName} freed");
            if (!string.IsNullOrEmpty(freedLine)) Broadcast.Say(freedLine);
            if (!string.IsNullOrEmpty(objectiveId) && Services.TryGet<MissionManager>(out var m)) m.ReportProgress(objectiveId);
        }

        /// <summary>True if every living hostage has been freed and is within <paramref name="radius"/> of <paramref name="point"/>.</summary>
        public static bool AllWithAgent(Vector3 point, float radius)
        {
            foreach (var h in All)
            {
                if (!h.IsAlive || h.Current == State.Aboard) continue;
                if (h.Current == State.Captive) return false;
                if (Vector3.Distance(Flat(h.transform.position), Flat(point)) > radius) return false;
            }
            return true;
        }

        /// <summary>The helicopter is down: everyone following runs for the door.</summary>
        public static void BoardAll(Vector3 door)
        {
            foreach (var h in All)
            {
                if (h.Current != State.Following) continue;
                h.Current = State.Boarding;
                h.boardPoint = door;
                if (!h.agent.isOnNavMesh && NavMesh.SamplePosition(h.transform.position, out var near, 4f, NavMesh.AllAreas)) h.agent.Warp(near.position);
                if (!h.agent.isOnNavMesh) { h.transform.position = door; continue; }   // last resort: he's at the door
                h.agent.isStopped = false;
                h.agent.SetDestination(NavMesh.SamplePosition(door, out var hit, 4f, NavMesh.AllAreas) ? hit.position : door);
            }
        }

        public static bool AllAtDoor(Vector3 door, float radius)
        {
            foreach (var h in All)
                if (h.Current == State.Boarding && Vector3.Distance(Flat(h.transform.position), Flat(door)) > radius) return false;
            return true;
        }

        /// <summary>Lift-off: whoever reached the door is aboard.</summary>
        public static void HideAboard()
        {
            foreach (var h in All.ToArray())
            {
                if (h.Current != State.Boarding && h.Current != State.Following) continue;
                h.Current = State.Aboard;
                if (h.health) h.health.Invulnerable = true;
                h.gameObject.SetActive(false);
            }
        }

        void OnHurt(float amount, GameObject source)
        {
            if (Current == State.Dead || hurtLineCooldown > Time.time) return;
            hurtLineCooldown = Time.time + 12f;
            Broadcast.Say(Current == State.Captive ? "Overwatch: Watch your fire - Kestrel is in that cell!"
                                                   : "Kestrel: I'm hit! Keep them off me!");
        }

        void OnDied(Health h)
        {
            if (Current == State.Dead) return;
            Current = State.Dead;
            AccessTerminalUI.WithdrawAction(this);
            agent.isStopped = true;
            agent.enabled = false;
            if (animator && animator.runtimeAnimatorController) animator.SetTrigger(DieId);
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            Broadcast.Say("Overwatch: Kestrel is down. We've lost him... Mission failed.");
            if (Services.TryGet<MissionManager>(out var m)) m.Fail($"{displayName} was killed.");
        }

        void SetAnim(float speed, bool captive)
        {
            if (!animator || !animator.runtimeAnimatorController) return;
            animator.SetFloat(SpeedId, speed, 0.1f, Time.deltaTime);
            animator.SetBool(CaptiveId, captive);
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
