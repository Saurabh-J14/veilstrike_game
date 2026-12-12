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
        [SerializeField] float viewDistance = 28f;
        [Tooltip("In combat the guard knows roughly where you are: no vision cone, and it sees this much further.")]
        [SerializeField] float combatSightMultiplier = 1.5f;
        [SerializeField, Range(10, 180)] float viewAngle = 110f;
        [SerializeField] float awarenessGainPerSecond = 1.2f;
        [SerializeField] float awarenessDecayPerSecond = 0.3f;
        [SerializeField] float hearingMultiplier = 1f;
        [SerializeField] float callForHelpRadius = 20f;

        [Header("Combat")]
        [SerializeField] float damagePerShot = 7f;
        [SerializeField] float shotsPerSecond = 1.5f;     // average, fired as short bursts
        [SerializeField] int burstMin = 2, burstMax = 4;
        [SerializeField] float burstInterval = 0.11f;
        [SerializeField, Range(0, 1)] float accuracy = 0.45f;
        [Tooltip("Seconds of steady aim until the guard reaches full accuracy (the first shots are hurried).")]
        [SerializeField] float settleSeconds = 2.5f;
        [SerializeField] float attackRange = 30f;
        [SerializeField] float searchDuration = 12f;

        [Header("Speeds")]
        [SerializeField] float patrolSpeed = 1.6f;
        [SerializeField] float runSpeed = 4.5f;

        public GuardState State { get; private set; } = GuardState.Patrol;
        public float Awareness { get; private set; } // 0..1, UI can show a detection arc
        /// <summary>Standing and shooting at the player (the animator plays the aiming pose).</summary>
        public bool IsAiming { get; private set; }
        /// <summary>Where the guard is aiming (the player's chest) - used by GuardAimIK.</summary>
        public Vector3 AimPoint => player ? player.position + Vector3.up * 1.3f : transform.position + transform.forward * 10f;

        NavMeshAgent agent;
        Health health;
        Transform player;
        Health playerHealth;
        int waypoint;
        float waitTimer, nextShot, stateTimer, aimStart;
        int burstLeft;
        Vector3 lastKnownPos;
        float threatUntil;     // just shot at / hit: turn and find the shooter, ignoring the vision cone

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            health = GetComponent<Health>();
            if (!eyes) eyes = transform;
            if (!muzzle) muzzle = eyes;
        }

        // ---------------- takedowns and bodies ----------------
        bool silentDeath, bodySearch;   // bodySearch: searching around a body, not hunting the agent
        float nextBodyScan;

        /// <summary>This body has been seen by a guard (it won't start another search).</summary>
        public bool BodyFound { get; set; }
        /// <summary>The agent is dragging this body.</summary>
        public bool Carried { get; set; }

        /// <summary>Unaware, close, and the agent is behind him.</summary>
        public bool CanBeTakenDownBy(Transform agentT)
        {
            if (State == GuardState.Dead || State == GuardState.Combat || !agentT) return false;
            var to = agentT.position - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 1.7f * 1.7f || Mathf.Abs(agentT.position.y - transform.position.y) > 1f) return false;
            return Vector3.Angle(transform.forward, to) > 110f;
        }

        /// <summary>Silent melee kill: no scream, no alarm, no blood pool - only a soft thud.</summary>
        public void Takedown(GameObject by)
        {
            if (State == GuardState.Dead) return;
            silentDeath = true;
            if (health) health.TakeDamage(1e6f, by, transform.position + Vector3.up * 1.5f);
        }

        /// <summary>A calm guard notices a body: he goes to it and searches the area (no full alarm).</summary>
        void LookForBodies()
        {
            if (Time.time < nextBodyScan) return;
            nextBodyScan = Time.time + 0.3f;
            foreach (var b in All)
            {
                if (!b || b == this || b.State != GuardState.Dead || b.BodyFound || b.Carried) continue;
                var at = b.transform.position + Vector3.up * 0.4f;
                var to = at - eyes.position;
                float d = to.magnitude;
                if (d > viewDistance * 0.6f || (d > 2f && Vector3.Angle(eyes.forward, to) > viewAngle * 0.5f)) continue;
                if (d > 4f && StealthLight.LevelAt(at, b.transform) < 0.25f) continue;   // dark corner: only found up close
                if (Physics.Raycast(eyes.position, to / d, out var hit, d - 0.3f, sightBlockers, QueryTriggerInteraction.Ignore)
                    && !hit.transform.IsChildOf(b.transform) && !hit.transform.IsChildOf(transform)) continue;
                b.BodyFound = true;
                BodyDiscovered?.Invoke(b);
                lastKnownPos = b.transform.position;
                Awareness = Mathf.Max(Awareness, 0.7f);
                SetState(GuardState.Search);
                bodySearch = true;
                agent.speed = Mathf.Lerp(patrolSpeed, runSpeed, 0.5f);
                agent.isStopped = false;
                agent.SetDestination(b.transform.position);
                if (CombatAudio.Instance)
                    CombatAudio.PlayAt(CombatAudio.Pick(CombatAudio.Instance.guardAlert), transform.position + Vector3.up * 0.7f, 0.8f, 1f, 40f, 0.15f);
                // the guards close by come to look as well (a footstep-type noise: investigate, not alarm)
                NoiseSystem.Emit(b.transform.position, 14f, NoiseKind.Footstep, gameObject);
                return;
            }
        }

        /// <summary>A guard found a body (HUD message, mission stats).</summary>
        public static event System.Action<EnemyAI> BodyDiscovered;

        /// <summary>Every live guard in the loaded scenes (for the hunt marker, binoculars, maps).</summary>
        public static readonly System.Collections.Generic.List<EnemyAI> All = new System.Collections.Generic.List<EnemyAI>();

        /// <summary>Where a hunting guard last saw the agent, and when (Time.time). The "last known position" marker.</summary>
        public static Vector3 HuntLastSeen { get; private set; }
        public static float HuntSeenAt { get; private set; } = -100f;

        /// <summary>Is any guard hunting (combat or searching)?</summary>
        public static bool AnyHunting
        {
            get
            {
                foreach (var g in All)
                    if (g && (g.State == GuardState.Combat || (g.State == GuardState.Search && !g.bodySearch))) return true;
                return false;
            }
        }

        /// <summary>Tagged through the binoculars: shown on the minimap and through walls until this time.</summary>
        public float TaggedUntil { get; set; } = -1f;
        public bool Tagged => Time.time < TaggedUntil && State != GuardState.Dead;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { All.Clear(); HuntSeenAt = -100f; }

        void OnEnable()
        {
            if (!All.Contains(this)) All.Add(this);
            NoiseSystem.NoiseEmitted += OnNoise;
            health.Damaged += OnDamaged;
            health.Died += OnDied;
        }

        void OnDisable()
        {
            All.Remove(this);
            NoiseSystem.NoiseEmitted -= OnNoise;
            health.Damaged -= OnDamaged;
            health.Died -= OnDied;
        }

        void Start()
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p) { player = p.transform; playerHealth = p.GetComponent<Health>(); }
            agent.speed = patrolSpeed;
            ApplyTuning();
            if (route && route.Points.Count > 0 && agent.isOnNavMesh) agent.SetDestination(route.Points[0].position);
        }

        /// <summary>Guard difficulty from Firebase Remote Config (multipliers; 1 = as built).</summary>
        void ApplyTuning()
        {
            float F(string k) => Core.RemoteTuning.Float(k, 1f);
            damagePerShot *= F("guard_damage_multiplier");
            accuracy = Mathf.Clamp01(accuracy * F("guard_accuracy_multiplier"));
            viewDistance *= F("guard_view_distance_multiplier");
            awarenessGainPerSecond *= F("guard_reaction_multiplier");
            hearingMultiplier *= F("guard_hearing_multiplier");
            shotsPerSecond *= F("guard_fire_rate_multiplier");
            patrolSpeed *= F("guard_speed_multiplier");
            runSpeed *= F("guard_speed_multiplier");
            agent.speed = patrolSpeed;
            if (health) health.SetMax(health.Max * F("guard_health_multiplier"));
        }

        void Update()
        {
            if (State == GuardState.Dead) return;
            bool sees = CanSeePlayer(out float closeness);

            if (sees)
            {
                lastKnownPos = player.position;
                if (State == GuardState.Combat) { HuntLastSeen = player.position; HuntSeenAt = Time.time; }
                Awareness = Mathf.Min(1f, Awareness + awarenessGainPerSecond * (0.4f + closeness) * Time.deltaTime);
                if (Awareness >= 1f) EnterCombat();
                else if (State == GuardState.Patrol && Awareness > 0.35f) SetState(GuardState.Suspicious);
            }
            else if (State != GuardState.Combat)
            {
                Awareness = Mathf.Max(0f, Awareness - awarenessDecayPerSecond * Time.deltaTime);
            }
            if (State == GuardState.Patrol || State == GuardState.Suspicious || State == GuardState.Investigate) LookForBodies();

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
            if (!player || !player.gameObject.activeInHierarchy || (playerHealth && playerHealth.IsDead)) return false;
            var target = player.position + Vector3.up * 1.2f;
            var to = target - eyes.position;
            float dist = to.magnitude;
            bool alert = State == GuardState.Combat || Time.time < threatUntil;
            float range = alert ? viewDistance * combatSightMultiplier : viewDistance;
            float light = StealthLight.Level;
            if (!alert) range = Mathf.Max(3f, range * Mathf.Lerp(0.4f, 1f, light));   // in the dark they need to be close
            if (dist > range) return false;
            if (!alert && Vector3.Angle(eyes.forward, to) > viewAngle * 0.5f && dist > 2f) return false;
            if (Physics.Raycast(eyes.position, to.normalized, out var hit, dist, sightBlockers, QueryTriggerInteraction.Ignore)
                && !hit.transform.IsChildOf(player))
                return false;
            closeness = Mathf.Clamp01(1f - dist / range);
            if (alert) closeness = 1f;
            var pc = player.GetComponent<Player.PlayerController>();
            if (pc && pc.IsCrouching) closeness *= 0.5f; // crouching is harder to spot
            if (!alert) closeness *= Mathf.Lerp(0.35f, 1f, light);   // shadows slow them down, lamps speed them up
            if (pc && pc.IsClimbing) closeness *= 1.7f;  // on a ladder against the sky: very easy to spot
            return true;
        }

        void OnNoise(Vector3 pos, float radius, NoiseKind kind, GameObject source)
        {
            if (State == GuardState.Dead || source == gameObject) return;
            if (Vector3.Distance(pos, transform.position) > radius * hearingMultiplier) return;

            if (kind == NoiseKind.Alarm) { lastKnownPos = pos; EnterCombat(report: false); return; }
            if (State == GuardState.Combat) return;
            lastKnownPos = pos;
            if (kind == NoiseKind.Gunshot || kind == NoiseKind.Explosion) { threatUntil = Time.time + 3f; EnterCombat(); }
            else SetState(GuardState.Investigate);
        }

        float nextPain;

        void OnDamaged(float amount, GameObject source)
        {
            if (health && health.Current <= 0f) return;   // the killing shot: a silent kill raises no alarm
            var ca = CombatAudio.Instance;
            if (ca && !health.IsDead && Time.time >= nextPain)
            {
                nextPain = Time.time + 0.6f;
                CombatAudio.PlayAt(CombatAudio.Pick(ca.pain), transform.position + Vector3.up * 0.6f, 1f, 1f, 45f, 0.1f);
            }
            if (source) lastKnownPos = source.transform.position;
            threatUntil = Time.time + 4f;   // whip round toward whoever shot him
            bool wasCalm = State != GuardState.Combat;
            EnterCombat();
            if (wasCalm) nextShot = Mathf.Max(nextShot, Time.time + 0.45f);
        }

        void OnDied(Health h)
        {
            SetState(GuardState.Dead);
            agent.isStopped = true;
            agent.enabled = false;
            var ca = CombatAudio.Instance;
            if (silentDeath)
            {
                if (ca) CombatAudio.PlayAt(ca.bodyFall, transform.position, 0.35f, 1f, 10f);   // just a soft thud nearby
            }
            else ShotFX.BloodPool(transform.position + transform.forward * 0.6f);
            if (ca && !silentDeath)
            {
                CombatAudio.PlayAt(CombatAudio.Pick(ca.death), transform.position + Vector3.up * 0.6f, 1f, 1f, 50f, 0.08f);
                CombatAudio.PlayAt(ca.bodyFall, transform.position, 0.9f, 1f, 35f);
            }
            // guards sometimes carry first aid
            float r = Random.value;
            var dropAt = transform.position - Vector3.up * 0.95f + transform.right * 0.6f;
            if (r < 0.15f) Pickup.SpawnItem(ItemType.Medkit, 1, dropAt);
            else if (r < 0.5f) Pickup.SpawnItem(ItemType.Bandage, Random.Range(1, 3), dropAt);
        }

        // ---------------- states ----------------
        void SetState(GuardState s)
        {
            State = s;
            bodySearch = false;
            stateTimer = 0f;
            if (s != GuardState.Combat)
            {
                IsAiming = false;
                if (agent && agent.enabled) agent.updateRotation = true;
            }
        }

        void EnterCombat(bool report = true)
        {
            if (State == GuardState.Combat || State == GuardState.Dead) return;
            Awareness = 1f;
            SetState(GuardState.Combat);
            agent.speed = runSpeed;
            if (player && CanSeePlayer(out _)) { HuntLastSeen = player.position; HuntSeenAt = Time.time; }
            else if (HuntSeenAt < Time.time - 30f) { HuntLastSeen = lastKnownPos; HuntSeenAt = Time.time; }
            if (report && Services.TryGet<MissionManager>(out var m)) m.ReportAlarm();
            if (CombatAudio.Instance)   // shout: "Hey!"
                CombatAudio.PlayAt(CombatAudio.Pick(CombatAudio.Instance.guardAlert), transform.position + Vector3.up * 0.7f, 1f, 1f, 70f, 0.1f);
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
                if (!IsAiming) { aimStart = Time.time; nextShot = Mathf.Max(nextShot, Time.time + 0.35f); } // raise the rifle first
                IsAiming = true;
                AimAt(player.position);
                if (Time.time >= nextShot)
                {
                    if (burstLeft <= 0) burstLeft = Random.Range(burstMin, burstMax + 1);
                    ShootAtPlayer(dist);
                    burstLeft--;
                    float avgBurst = (burstMin + burstMax) * 0.5f;
                    nextShot = Time.time + (burstLeft > 0 ? burstInterval
                                                          : Mathf.Max(0.2f, avgBurst / shotsPerSecond - avgBurst * burstInterval) * Random.Range(0.7f, 1.3f));
                }
                stateTimer = 0f;
            }
            else if (Time.time < threatUntil - 2.5f)
            {
                // the first moment after being shot at: stop, turn toward the shooter, rifle up
                agent.isStopped = true;
                agent.velocity = Vector3.zero;
                agent.updateRotation = false;
                if (!IsAiming) aimStart = Time.time;
                IsAiming = true;
                AimAt(lastKnownPos);
            }
            else
            {
                IsAiming = false;
                agent.updateRotation = true;
                agent.isStopped = false;
                agent.SetDestination(lastKnownPos);
                if (dist < 6f) { agent.updateRotation = false; AimAt(lastKnownPos); }   // close: keep facing where you were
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
            float settle = Mathf.Lerp(0.6f, 1.35f, Mathf.Clamp01((Time.time - aimStart) / settleSeconds));
            float hitChance = accuracy * Mathf.Lerp(1.25f, 0.5f, dist / attackRange) * settle;
            var pc = player.GetComponent<Player.PlayerController>();
            if (pc && pc.IsCrouching) hitChance *= 0.8f;
            if (pc && pc.IsSprinting) hitChance *= 0.7f;    // a running target is harder to hit
            bool hits = Random.value < hitChance && playerHealth;
            var target = player.position + Vector3.up * 1.3f;
            ShotFX.Flash(muzzle, target - muzzle.position, 0.25f);
            if (hits)
            {
                playerHealth.TakeDamage(damagePerShot, gameObject, player.position);
                ShotFX.Blood(target - Vector3.up * Random.Range(0f, 0.4f), target - muzzle.position, 0.6f);
                if (CombatAudio.Instance) CombatAudio.PlayAt(CombatAudio.Instance.hitFlesh, target, 0.8f, 0f);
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
                // the bullet cracks past your head
                if (CombatAudio.Instance && Random.value < 0.6f)
                    CombatAudio.PlayAt(CombatAudio.Instance.bulletWhiz, target + Random.insideUnitSphere * 1.2f, 0.8f, 0.8f, 20f, 0.15f);
            }
        }

        /// <summary>
        /// Turn the body to face the target. The upper body / rifle is lined up exactly by GuardAimIK
        /// (spine bend), so the body itself only needs to look straight at the player.
        /// </summary>
        void AimAt(Vector3 pos)
        {
            var dir = pos - transform.position; dir.y = 0;
            if (dir.sqrMagnitude < 0.01f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), 540f * Time.deltaTime);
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
