using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Veilstrike.Combat;

namespace Veilstrike.World
{
    /// <summary>
    /// A civilian with their own life: follows a daily schedule on the WorldClock, gains XP by doing
    /// activities that train their current life goal, levels up and changes outfit when a goal is reached,
    /// flees from gunfire. Progress is saved (WorldSimulation) so the world evolves between sessions.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class LivingNPC : MonoBehaviour
    {
        public NpcPersona persona;

        [Header("Outfits: child objects named by outfitId (e.g. 'civ_basic', 'chef_uniform')")]
        [SerializeField] Transform outfitRoot;

        [SerializeField] float walkSpeed = 1.4f;
        [SerializeField] float fleeSpeed = 5f;
        [SerializeField] float xpPerActivityHour = 20f;
        [SerializeField] float fleeDuration = 15f;

        public int Level { get; private set; } = 1;
        public int Xp { get; private set; }
        public int CompletedGoals { get; private set; }
        public string OutfitId { get; private set; }
        public NpcActivity CurrentActivity { get; private set; }
        public LifeGoal CurrentGoal =>
            persona && CompletedGoals < persona.goals.Count ? persona.goals[CompletedGoals] : null;

        public event Action<LivingNPC, LifeGoal> GoalAchieved;

        NavMeshAgent agent;
        ScheduleEntry currentEntry;
        float xpBuffer, fleeTimer, wanderTimer;
        bool arrived;

        public static readonly List<LivingNPC> All = new List<LivingNPC>();

        void Awake() => agent = GetComponent<NavMeshAgent>();

        void OnEnable()  { All.Add(this); NoiseSystem.NoiseEmitted += OnNoise; }
        void OnDisable() { All.Remove(this); NoiseSystem.NoiseEmitted -= OnNoise; }

        void Start()
        {
            if (string.IsNullOrEmpty(OutfitId) && persona) ApplyOutfit(persona.startingOutfitId);
        }

        void Update()
        {
            if (!persona || WorldClock.Instance == null) return;

            if (fleeTimer > 0f) { fleeTimer -= Time.deltaTime; return; }

            var entry = persona.GetEntry(WorldClock.Instance.Hours);
            if (entry != currentEntry) BeginActivity(entry);

            if (!arrived && !agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.3f)
                arrived = true;

            if (arrived)
            {
                DoActivity();
                // small idle wandering inside the location so they look alive
                wanderTimer -= Time.deltaTime;
                if (wanderTimer <= 0f && CurrentActivity != NpcActivity.Sleep)
                {
                    wanderTimer = UnityEngine.Random.Range(6f, 15f);
                    if (WorldLocation.TryGetPoint(currentEntry.locationTag, transform.position, out var p))
                        agent.SetDestination(p);
                }
            }
        }

        void BeginActivity(ScheduleEntry e)
        {
            currentEntry = e;
            CurrentActivity = e.activity;
            arrived = false;
            agent.speed = walkSpeed;
            if (WorldLocation.TryGetPoint(e.locationTag, transform.position, out var p)) agent.SetDestination(p);
            else arrived = true;
        }

        void DoActivity()
        {
            var goal = CurrentGoal;
            if (goal == null || goal.trainedBy != CurrentActivity) return;

            // XP per in-game hour spent doing the right activity (ambitious NPCs learn faster)
            float rate = xpPerActivityHour * ((persona.traits & NpcTrait.Ambitious) != 0 ? 1.5f : 1f)
                                           * ((persona.traits & NpcTrait.Lazy) != 0 ? 0.6f : 1f);
            xpBuffer += rate * Time.deltaTime * (2f / 60f); // assumes ~2 game-min per second
            if (xpBuffer >= 1f)
            {
                int add = Mathf.FloorToInt(xpBuffer);
                xpBuffer -= add;
                AddXp(add);
            }
        }

        public void AddXp(int amount)
        {
            Xp += amount;
            Level = 1 + Xp / 200;
            var goal = CurrentGoal;
            if (goal != null && Xp >= goal.xpRequired)
            {
                CompletedGoals++;
                if (!string.IsNullOrEmpty(goal.rewardOutfitId)) ApplyOutfit(goal.rewardOutfitId);
                GoalAchieved?.Invoke(this, goal);
            }
        }

        public void ApplyOutfit(string outfitId)
        {
            OutfitId = outfitId;
            if (!outfitRoot) return;
            foreach (Transform child in outfitRoot) child.gameObject.SetActive(child.name == outfitId);
        }

        public void RestoreState(int level, int xp, int completedGoals, string outfit)
        {
            Level = level; Xp = xp; CompletedGoals = completedGoals;
            if (!string.IsNullOrEmpty(outfit)) ApplyOutfit(outfit);
        }

        void OnNoise(Vector3 pos, float radius, NoiseKind kind, GameObject source)
        {
            if (!persona || !agent.isOnNavMesh) return;
            if (kind != NoiseKind.Gunshot && kind != NoiseKind.Explosion && kind != NoiseKind.Alarm) return;
            if (Vector3.Distance(pos, transform.position) > radius) return;
            if ((persona.traits & NpcTrait.Brave) != 0 && kind == NoiseKind.Alarm) return;

            fleeTimer = fleeDuration;
            agent.speed = fleeSpeed;
            var away = transform.position + (transform.position - pos).normalized * 20f;
            if (NavMesh.SamplePosition(away, out var hit, 8f, NavMesh.AllAreas)) agent.SetDestination(hit.position);
            currentEntry = null; // re-plan after fleeing
        }

        public string GetGreeting()
        {
            if (!persona || persona.greetings.Count == 0) return "...";
            var g = CurrentGoal;
            var line = persona.greetings[UnityEngine.Random.Range(0, persona.greetings.Count)];
            return g != null ? $"{line} I'm working on: {g.description} ({Xp}/{g.xpRequired})" : line;
        }
    }
}
