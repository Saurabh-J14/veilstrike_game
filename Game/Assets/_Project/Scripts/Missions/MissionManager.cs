using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using Veilstrike.Progression;
using Veilstrike.Save;

namespace Veilstrike.Missions
{
    public enum MissionStatus { Locked, Unlocked, Completed }

    /// <summary>
    /// Story progression: which missions are unlocked (all prerequisites completed),
    /// runs the active mission, tracks objectives, gives rewards and saves.
    /// </summary>
    public class MissionManager
    {
        readonly MissionDatabase db;
        readonly PlayerSession session;
        readonly ProgressionService progression;

        public MissionDefinition Active { get; private set; }
        /// <summary>The last mission started (still set after it ends) - used by Retry.</summary>
        public MissionDefinition LastPlayed { get; private set; }
        public bool AlarmRaised { get; private set; }
        /// <summary>Rating of the mission just completed (for the debrief card).</summary>
        public MissionStats LastStats { get; private set; }
        float startTime;
        readonly Dictionary<string, int> progress = new Dictionary<string, int>();
        readonly HashSet<string> failedObjectives = new HashSet<string>();

        public event Action<MissionDefinition> MissionStarted;
        public event Action<ObjectiveDefinition, int> ObjectiveProgressed;
        public event Action<ObjectiveDefinition> ObjectiveCompleted;
        public event Action<MissionDefinition, int> MissionCompleted; // stars 1-3
        public event Action<MissionDefinition, string> MissionFailed;
        public event Action AlarmTriggered;

        public string MenuSceneName = "MainMenu";

        public MissionManager(MissionDatabase db, PlayerSession session, ProgressionService progression)
        {
            this.db = db;
            this.session = session;
            this.progression = progression;
        }

        public MissionDatabase Database => db;

        // ---------- Unlocking ----------
        public MissionStatus GetStatus(MissionDefinition m)
        {
            var p = session.Profile;
            if (p == null) return MissionStatus.Locked;
            if (p.completedMissions.Contains(m.missionId)) return MissionStatus.Completed;
            bool prereqsDone = m.prerequisites.All(pr => pr == null || p.completedMissions.Contains(pr.missionId));
            return prereqsDone && p.level >= m.requiredPlayerLevel ? MissionStatus.Unlocked : MissionStatus.Locked;
        }

        /// <summary>Intel from every completed mission (codes, locations) - what the agent knows now.</summary>
        public IEnumerable<(MissionDefinition from, IntelEntry intel)> KnownIntel()
        {
            foreach (var m in db.Ordered)
                if (GetStatus(m) == MissionStatus.Completed && m.intelGained != null)
                    foreach (var i in m.intelGained) yield return (m, i);
        }

        /// <summary>The intel entry with this id if the agent has it (null otherwise).</summary>
        public (MissionDefinition from, IntelEntry intel) FindIntel(string intelId) =>
            KnownIntel().FirstOrDefault(x => x.intel.intelId == intelId);

        /// <summary>The mission after this one in the story (null for the last).</summary>
        public MissionDefinition NextAfter(MissionDefinition m) =>
            m == null ? null : db.Ordered.FirstOrDefault(x => x.prerequisites.Contains(m));

        public int GetBestStars(MissionDefinition m) =>
            session.Profile?.missionResults.FirstOrDefault(r => r.missionId == m.missionId)?.bestStars ?? 0;

        public MissionDefinition NextStoryMission() =>
            db.Ordered.FirstOrDefault(m => GetStatus(m) == MissionStatus.Unlocked);

        // ---------- Running ----------
        /// <summary>Starts a mission and loads its scene (used by the mission select menu).</summary>
        public bool StartMission(MissionDefinition m) => Begin(m, loadScene: true);

        /// <summary>Starts a mission in the scene that is already open (Editor quick-test). force = ignore the lock.</summary>
        public bool BeginInCurrentScene(MissionDefinition m, bool force = false) => Begin(m, loadScene: false, force);

        bool Begin(MissionDefinition m, bool loadScene, bool force = false)
        {
            if (m == null || (!force && GetStatus(m) == MissionStatus.Locked)) return false;
            Active = m;
            LastPlayed = m;
            AlarmRaised = false;
            progress.Clear();
            failedObjectives.Clear();
            foreach (var o in m.objectives) progress[o.objectiveId] = 0;
            startTime = Time.time;
            MissionStats.Reset();
            if (loadScene && !string.IsNullOrEmpty(m.sceneName)) UI.SceneLoader.Load(m.sceneName, m.title);
            MissionStarted?.Invoke(m);
            return true;
        }

        public int GetProgress(ObjectiveDefinition o) => progress.TryGetValue(o.objectiveId, out var v) ? v : 0;
        public bool IsDone(ObjectiveDefinition o) =>
            !failedObjectives.Contains(o.objectiveId) && GetProgress(o) >= o.requiredCount;
        public bool IsFailed(ObjectiveDefinition o) => failedObjectives.Contains(o.objectiveId);

        /// <summary>True when every required objective except this extraction is done.</summary>
        public bool CanExtract(string extractObjectiveId)
        {
            if (Active == null) return false;
            var o = Active.objectives.FirstOrDefault(x => x.objectiveId == extractObjectiveId);
            return o != null && AllRequiredDone(except: o);
        }

        public void ReportProgress(string objectiveId, int amount = 1)
        {
            if (Active == null) return;
            var o = Active.objectives.FirstOrDefault(x => x.objectiveId == objectiveId);
            if (o == null || IsDone(o) || IsFailed(o)) return;

            if (o.type == ObjectiveType.Extract && !AllRequiredDone(except: o))
                return; // can't extract yet

            progress[objectiveId] = Mathf.Min(o.requiredCount, GetProgress(o) + amount);
            ObjectiveProgressed?.Invoke(o, progress[objectiveId]);
            if (IsDone(o))
            {
                ObjectiveCompleted?.Invoke(o);
                if (o.type == ObjectiveType.Extract) Complete();
            }
        }

        /// <summary>Called by enemy AI when the player is spotted / alarm goes off.</summary>
        public void ReportAlarm()
        {
            if (Active == null || AlarmRaised) return;
            AlarmRaised = true;
            foreach (var o in Active.objectives.Where(x => x.type == ObjectiveType.StayUndetected))
                failedObjectives.Add(o.objectiveId);
            AlarmTriggered?.Invoke();
        }

        public void Fail(string reason)
        {
            if (Active == null) return;
            var m = Active;
            Active = null;
            MissionFailed?.Invoke(m, reason);
        }

        public void Abort() { Active = null; UI.SceneLoader.Load(MenuSceneName, "Headquarters"); }

        /// <summary>Drop the running mission without loading anything (restart from the pause menu).</summary>
        public void Abandon() { Active = null; }

        bool AllRequiredDone(ObjectiveDefinition except) =>
            Active.objectives.Where(o => !o.optional && o != except && o.type != ObjectiveType.StayUndetected)
                             .All(IsDone);

        void Complete()
        {
            var m = Active;
            float time = Time.time - startTime;

            // stealth bonus objectives complete themselves at the end if never failed
            foreach (var o in m.objectives.Where(x => x.type == ObjectiveType.StayUndetected && !IsFailed(x)))
                progress[o.objectiveId] = o.requiredCount;

            int stars = 1;
            bool bonus = m.objectives.Where(o => o.optional).All(IsDone);
            if (bonus) stars++;
            if (time <= m.parTimeSeconds && !AlarmRaised) stars++;
            var stats = MissionStats.Current;
            stats.Rate(time, m.parTimeSeconds, AlarmRaised, bonus);
            LastStats = stats;

            var p = session.Profile;
            bool firstTime = !p.completedMissions.Contains(m.missionId);
            if (firstTime)
            {
                p.completedMissions.Add(m.missionId);
                progression.AddXp(m.rewardXp);
                progression.AddCredits(m.rewardCredits);
                foreach (var id in m.unlockOutfitIds) progression.Unlock(id, false);
                foreach (var id in m.unlockWeaponIds) progression.Unlock(id, true);
            }
            else
            {
                progression.AddXp(m.rewardXp / 4);      // replay reward
                progression.AddCredits(m.rewardCredits / 4);
            }

            var r = p.missionResults.FirstOrDefault(x => x.missionId == m.missionId);
            if (r == null) p.missionResults.Add(r = new MissionResult { missionId = m.missionId, bestTimeSeconds = time });
            r.bestStars = Mathf.Max(r.bestStars, stars);
            r.bestTimeSeconds = Mathf.Min(r.bestTimeSeconds, time);
            stats.newBest = stats.score > r.bestScore;
            r.bestScore = Mathf.Max(r.bestScore, stats.score);

            session.SaveAll();
            Active = null;
            MissionCompleted?.Invoke(m, stars);
        }
    }
}
