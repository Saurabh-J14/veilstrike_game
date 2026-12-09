using System;
using System.Collections.Generic;
using UnityEngine;

namespace Veilstrike.World
{
    public enum NpcActivity { Sleep, Work, Eat, Shop, Socialize, Train, Wander, Guard }

    [Flags]
    public enum NpcTrait { None = 0, Brave = 1, Coward = 2, Chatty = 4, Ambitious = 8, Lazy = 16, Curious = 32 }

    [Serializable]
    public class ScheduleEntry
    {
        [Range(0, 24)] public float startHour = 8f;
        public NpcActivity activity = NpcActivity.Work;
        [Tooltip("Matches a WorldLocation's locationTag in the scene, e.g. 'cafe', 'gym', 'home_12'")]
        public string locationTag = "work";
    }

    [Serializable]
    public class LifeGoal
    {
        public string description = "Become head chef";
        [Tooltip("Doing this activity earns XP toward the goal")]
        public NpcActivity trainedBy = NpcActivity.Work;
        public int xpRequired = 500;
        [Tooltip("Outfit the NPC wears after reaching this goal (their 'dress upgrade')")]
        public string rewardOutfitId;
    }

    /// <summary>
    /// A "living" NPC's personality, daily routine and life goals - like background
    /// characters with their own lives. Create via Assets > Create > Veilstrike > NPC Persona.
    /// </summary>
    [CreateAssetMenu(menuName = "Veilstrike/NPC Persona", fileName = "NPC_")]
    public class NpcPersona : ScriptableObject
    {
        public string npcId = "npc_new";
        public string displayName = "Citizen";
        public NpcTrait traits = NpcTrait.Curious;
        [TextArea] public string bio;

        [Header("Daily schedule (sorted by start hour, wraps at midnight)")]
        public List<ScheduleEntry> schedule = new List<ScheduleEntry>
        {
            new ScheduleEntry { startHour = 0,  activity = NpcActivity.Sleep,     locationTag = "home" },
            new ScheduleEntry { startHour = 7,  activity = NpcActivity.Eat,       locationTag = "cafe" },
            new ScheduleEntry { startHour = 9,  activity = NpcActivity.Work,      locationTag = "work" },
            new ScheduleEntry { startHour = 18, activity = NpcActivity.Train,     locationTag = "gym" },
            new ScheduleEntry { startHour = 20, activity = NpcActivity.Socialize, locationTag = "plaza" },
            new ScheduleEntry { startHour = 23, activity = NpcActivity.Sleep,     locationTag = "home" },
        };

        [Header("Life goals - completed in order, each upgrades their outfit")]
        public List<LifeGoal> goals = new List<LifeGoal>();

        [Header("Look")]
        public string startingOutfitId = "civ_basic";

        [Header("Talk")]
        public List<string> greetings = new List<string> { "Morning, agent.", "Busy day, huh?" };

        public ScheduleEntry GetEntry(float hour)
        {
            if (schedule.Count == 0) return null;
            ScheduleEntry best = schedule[schedule.Count - 1]; // wrap from yesterday
            foreach (var e in schedule) if (e.startHour <= hour) best = e;
            return best;
        }
    }
}
