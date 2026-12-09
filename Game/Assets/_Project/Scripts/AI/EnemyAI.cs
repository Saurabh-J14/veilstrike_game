using UnityEngine;
using UnityEngine.AI;
using Veilstrike.Combat;
using Veilstrike.Core;
using Veilstrike.Missions;

namespace Veilstrike.AI
{
    public enum GuardState { Patrol, Suspicious, Investigate, Combat, Search, Dead }

    /// <summary>
    /// Stealth guard: patrols, sees with a vision cone (awareness meter fills faster when
    /// close / player standing), hears noises, investigates, calls nearby guards, fights.
    /// Raising the alarm tells the MissionManager (fails "Stay undetected").
    /// Needs: NavMeshAgent, Health, a baked NavMesh (AI Navigation > NavMeshSurface).
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent), typeof(Health))]
    public class EnemyAI : MonoBehaviour
    {
        [Header("Refs")]
        [SerializeField] PatrolRoute route;
        [SerializeField] Transform eyes;
        [SerializeField] Transform muzzle;
        [SerializeField] LayerMask sightBlockers = ~0;
        [SerializeField] AudioSource audioSource;
        [SerializeField] AudioClip shotSound;

        [Header("Senses")]
        [SerializeField] float viewDistance = 25f;
        [SerializeField, Range(10, 180)] float viewAngle = 110f;
        [SerializeField] float awarenessGainPerSecond = 1.2f;
        [SerializeField] float awarenessDecayPerSecond = 0.3f;
        [SerializeField] float hearingMultiplier = 1f;
        [SerializeField] float callForHelpRadius = 20f;

        [Header("Combat")]
        [SerializeField] float damagePerShot = 5f;
        [SerializeField] float shotsPerSecond = 1.5f;
        [SerializeField, Range(0, 1)] float accuracy = 0.35f;
        [SerializeField] float attackRange = 22f;
        [SerializeField] float searchDuration = 12f;

        [Header("Speeds")]
        [SerializeField] float patrolSpeed = 1.6f;
        [SerializeField] float runSpeed = 4.5f;

        public GuardState State { get; private set; } = GuardState.Patrol;
        public float Awareness { get; private set; } // 0..1, UI can show a detection arc
        /// <summary>Standing and shooting at the player (the animator plays the aiming pose).</summary>
        public bool IsAiming { get; private set; }
        HeldRifle heldRifle;

        NavMeshAgent agent;
        Health health;
        Transform player;
        Health playerHealth;
        int waypoint;
        float waitTimer, nextShot, stateTimer;
        Vector3 lastKnownPos;

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            health = GetComponent<Health>();
            if (!eyes) eyes = transform;
            if (!muzzle) muzzle = eyes;
            heldRifle = GetComponent<HeldRifle>();
        }

        void OnEnable()
        {
            NoiseSystem.NoiseEmitted += OnNoise;
            health.Damaged += OnDamaged;
            health.Died += OnDied;
        }

        void OnDisable()
        {
            NoiseSystem.NoiseEmitted -= OnNoise;
            health.Damaged -= OnDamaged;
            health.Died -= OnDied;
        }

        void Start()
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p) { player = p.transform; playerHealth = p.GetComponent<Health>(); }
            agent.speed = patrolSpeed;
        }

        void Update()
        {
            if (State == GuardState.Dead) return;
            bool sees = CanSeePlayer(out float closeness);

            if (sees)
            {
                lastKnownPos = player.position;
                Awareness = Mathf.Min(1f, Awareness + awarenessGainPerSecond * (0.4f + closeness) * Time.deltaTime);
                if (Awareness >= 1f) EnterCombat();
                else if (State == GuardState.Patrol && Awareness > 0.35f) SetState(GuardState.Suspicious);
            }
            else if (State != GuardState.Combat)
            {
                Awareness = Mathf.Max(0f, Awareness - awarenessDecayPerSecond * Time.deltaTime);
            }

            switch (State)
            {
                case GuardState.Patrol: Patrol(); break;
                case GuardState.Suspicious: Suspicious(); break;
                case GuardState.Investigate: Investigate(); break;
                case GuardState.Combat: Combat(sees); break;
                case GuardState.Search: Search(); break;
            }
        }

        // ---------------- senses ----------------
        bool CanSeePlayer(out float closeness)
        {
            closeness = 0f;
            if (!player || (playerHealth && playerHealth.IsDead)) return false;
            var target = player.position + Vector3.up * 1.2f;
            var to = target - eyes.position;
            float dist = to.magnitude;
            if (dist > viewDistance) return false;
            if (Vector3.Angle(eyes.forward, to) > viewAngle * 0.5f && dist > 2f) return false;
            if (Physics.Raycast(eyes.position, to.normalized, out var hit, dist, sightBlockers, QueryTriggerInteraction.Ignore)
                && !hit.transform.IsChildOf(player))
                return false;
            closeness = 1f - dist / viewDistance;
            var pc = player.GetComponent<Player.PlayerController>();
            if (pc && pc.IsCrouching) closeness *= 0.5f; // crouching is harder to spot
            return true;
        }

        void OnNoise(Vector3 pos, float radius, NoiseKind kind, GameObject source)
        {
            if (State == GuardState.Dead || source == gameObject) return;
            if (Vector3.Distance(pos, transform.position) > radius * hearingMultiplier) return;

            if (kind == NoiseKind.Alarm) { lastKnownPos = pos; EnterCombat(); return; }
            if (State == GuardState.Combat) return;
            lastKnownPos = pos;
            if (kind == NoiseKind.Gunshot || kind == NoiseKind.Explosion) EnterCombat();
            else SetState(GuardState.Investigate);
        }

        void OnDamaged(float amount, GameObject source)
        {
            if (source) lastKnownPos = source.transform.position;
            EnterCombat();
        }

        void OnDied(Health h)
        {
            SetState(GuardState.Dead);
            agent.isStopped = true;
            agent.enabled = false;
            // TODO: enable ragdoll / play death animation here
        }

        // ---------------- states ----------------
        void SetState(GuardState s)
        {
            State = s;
            stateTimer = 0f;
            if (s != GuardState.Combat)
            {
                IsAiming = false;
                if (agent && agent.enabled) agent.updateRotation = true;
            }
        }

        void EnterCombat()
        {
            if (State == GuardState.Combat || State == GuardState.Dead) return;
            Awareness = 1f;
            SetState(GuardState.Combat);
            agent.speed = runSpeed;
            if (Services.TryGet<MissionManager>(out var m)) m.ReportAlarm();
            // shout to nearby guards
            NoiseSystem.Emit(transform.position, callForHelpRadius, NoiseKind.Alarm, gameObject);
        }

        void Patrol()
        {
            agent.speed = patrolSpeed;
            agent.isStopped = false;
            if (!route) return;
            var pts = route.Points;
            if (pts.Count == 0) return;
            if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.1f)
            {
                waitTimer += Time.deltaTime;
                if (waitTimer >= route.waitAtPoint)
                {
                    waitTimer = 0f;
                    waypoint = route.loop ? (waypoint + 1) % pts.Count : Mathf.Min(waypoint + 1, pts.Count - 1);
                    agent.SetDestination(pts[waypoint].position);
                }
            }
        }

        void Suspicious()
        {
            agent.isStopped = true;
            FaceTowards(lastKnownPos);
            stateTimer += Time.deltaTime;
            if (stateTimer > 1.5f) { agent.isStopped = false; SetState(GuardState.Investigate); }
        }

        void Investigate()
        {
            agent.isStopped = false;
            agent.speed = patrolSpeed * 1.4f;
            agent.SetDestination(lastKnownPos);
            if (!agent.pathPending && agent.remainingDistance < 1.5f)
            {
                stateTimer += Time.deltaTime;
                transform.Rotate(0, 60f * Time.deltaTime, 0); // look around
                if (stateTimer > 5f) { SetState(GuardState.Patrol); Awareness = 0f; }
            }
        }

        void Combat(bool sees)
        {
            if (playerHealth && playerHealth.IsDead) { SetState(GuardState.Patrol); return; }
            float dist = player ? Vector3.Distance(transform.position, player.position) : float.MaxValue;

            if (sees && dist <= attackRange)
            {
                agent.isStopped = true;
                agent.velocity = Vector3.zero;
                agent.updateRotation = false;   // we turn the guard ourselves so the rifle points at the player
                IsAiming = true;
                AimAt(player.position);
                if (Time.time >= nextShot) { nextShot = Time.time + 1f / shotsPerSecond; ShootAtPlayer(dist); }
                stateTimer = 0f;
            }
            else
            {
                IsAiming = false;
                agent.updateRotation = true;
                agent.isStopped = false;
                agent.SetDestination(lastKnownPos);
                stateTimer += Time.deltaTime;
                if (stateTimer > 4f && !sees) SetState(GuardState.Search);
            }
        }

        void Search()
        {
            agent.isStopped = false;
            stateTimer += Time.deltaTime;
            if (!agent.pathPending && agent.remainingDistance < 1f)
            {
                var random = lastKnownPos + new Vector3(Random.Range(-8f, 8f), 0, Random.Range(-8f, 8f));
                if (NavMesh.SamplePosition(random, out var hit, 4f, NavMesh.AllAreas)) agent.SetDestination(hit.position);
            }
            if (stateTimer > searchDuration) { SetState(GuardState.Patrol); Awareness = 0.3f; }
        }

        void ShootAtPlayer(float dist)
        {
            if (audioSource && shotSound) audioSource.PlayOneShot(shotSound);
            NoiseSystem.Emit(transform.position, 35f, NoiseKind.Gunshot, gameObject);
            float hitChance = accuracy * Mathf.Lerp(1.2f, 0.5f, dist / attackRange);
            var pc = player.GetComponent<Player.PlayerController>();
            if (pc && pc.IsCrouching) hitChance *= 0.8f;
            bool hits = Random.value < hitChance && playerHealth;
            var target = player.position + Vector3.up * 1.3f;
            ShotFX.Flash(muzzle, target - muzzle.position, 0.25f);
            if (hits)
            {
                playerHealth.TakeDamage(damagePerShot, gameObject, player.position);
                if (Random.value < 0.25f) ShotFX.Tracer(muzzle.position, target);
            }
            else
            {
                // near miss: the bullet passes the player and kicks up dirt behind / beside them
                var dir = (target + Random.insideUnitSphere * 1.5f - muzzle.position).normalized;
                Vector3 end = muzzle.position + dir * 80f;
                if (Physics.Raycast(muzzle.position + dir * 0.5f, dir, out var hit, 80f, sightBlockers, QueryTriggerInteraction.Ignore)
                    && !hit.collider.transform.IsChildOf(player))
                {
                    end = hit.point;
                    ShotFX.Impact(hit.point, hit.normal);
                }
                if (Random.value < 0.35f) ShotFX.Tracer(muzzle.position, end);
            }
        }

        /// <summary>
        /// Turn so the RIFLE (not the body) points at the target. Rifle stances hold the gun at an angle
        /// to the body (~27 degrees for the Mixamo rifle pack), measured live from the held rifle.
        /// </summary>
        void AimAt(Vector3 pos)
        {
            var dir = pos - transform.position; dir.y = 0;
            if (dir.sqrMagnitude < 0.01f) return;
            float offset = 0f;
            if (heldRifle && heldRifle.Rifle)
            {
                var rf = Vector3.ProjectOnPlane(heldRifle.Rifle.forward, Vector3.up);
                if (rf.sqrMagnitude > 0.01f) offset = Vector3.SignedAngle(rf, transform.forward, Vector3.up);
            }
            var target = Quaternion.LookRotation(dir) * Quaternion.Euler(0f, offset, 0f);
            transform.rotation = Quaternion.Slerp(transform.rotation, target, Time.deltaTime * 8f);
        }

        void FaceTowards(Vector3 pos)
        {
            var dir = pos - transform.position; dir.y = 0;
            if (dir.sqrMagnitude < 0.01f) return;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), Time.deltaTime * 6f);
        }

        void OnDrawGizmosSelected()
        {
            var e = eyes ? eyes : transform;
            Gizmos.color = new Color(1, 0, 0, 0.4f);
            var l = Quaternion.Euler(0, -viewAngle / 2, 0) * e.forward * viewDistance;
            var r = Quaternion.Euler(0, viewAngle / 2, 0) * e.forward * viewDistance;
            Gizmos.DrawLine(e.position, e.position + l);
            Gizmos.DrawLine(e.position, e.position + r);
        }
    }
}
