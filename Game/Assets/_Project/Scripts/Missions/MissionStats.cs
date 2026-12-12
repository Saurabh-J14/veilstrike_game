using UnityEngine;
using Veilstrike.Combat;

namespace Veilstrike.Missions
{
    /// <summary>
    /// What the agent did in the current mission (shots, hits, headshots, kills) and the end-of-mission rating:
    /// a 0-100 score and a grade S / A / B / C / D, shown on the debrief card and kept as the mission's best.
    /// </summary>
    public class MissionStats
    {
        public int shots, hits, headshots, kills, takedowns;
        public float timeSeconds, parSeconds;
        public bool alarm, bonusDone;
        public int score;
        public string grade = "-";
        public bool newBest;

        public float Accuracy => shots > 0 ? Mathf.Clamp01(hits / (float)shots) : 0f;

        /// <summary>The run in progress (reset when a mission starts).</summary>
        public static MissionStats Current { get; private set; } = new MissionStats();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Init()
        {
            Current = new MissionStats();
            PlayerWeapons.PlayerFired -= OnFired;
            PlayerWeapons.PlayerHit -= OnHit;
            PlayerWeapons.PlayerFired += OnFired;
            PlayerWeapons.PlayerHit += OnHit;
        }

        static void OnFired(WeaponDefinition w) => Current.shots++;

        static void OnHit(bool headshot, bool killed)
        {
            Current.hits++;
            if (headshot) Current.headshots++;
            if (killed) Current.kills++;
        }

        public static void Reset() => Current = new MissionStats();

        /// <summary>
        /// Score out of 100:  40 for finishing,  +25 never detected,  +15 under par time (+8 within 1.5x par),
        /// +10 accuracy (a full 10 if you never fired: a ghost run),  +10 bonus objectives.
        /// </summary>
        public void Rate(float time, float par, bool alarmRaised, bool bonusObjectivesDone)
        {
            timeSeconds = time;
            parSeconds = par;
            alarm = alarmRaised;
            bonusDone = bonusObjectivesDone;
            float s = 40f;
            if (!alarm) s += 25f;
            if (par > 0 && time <= par) s += 15f;
            else if (par > 0 && time <= par * 1.5f) s += 8f;
            s += shots == 0 ? 10f : 10f * Accuracy;
            if (bonusDone) s += 10f;
            score = Mathf.Clamp(Mathf.RoundToInt(s), 0, 100);
            grade = GradeFor(score);
        }

        public static string GradeFor(int score) =>
            score >= 90 ? "S" : score >= 75 ? "A" : score >= 60 ? "B" : score >= 45 ? "C" : "D";

        public static Color GradeColor(string g) => g switch
        {
            "S" => new Color(1f, 0.78f, 0.2f),
            "A" => new Color(0.4f, 0.9f, 0.5f),
            "B" => new Color(0.45f, 0.75f, 1f),
            "C" => new Color(0.85f, 0.85f, 0.85f),
            _ => new Color(0.85f, 0.45f, 0.4f),
        };
    }
}
