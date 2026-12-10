using System;
using System.Collections.Generic;
using UnityEngine;

namespace Veilstrike.Missions
{
    public enum ObjectiveType
    {
        ReachLocation,
        EliminateTarget,
        CollectIntel,
        HackTerminal,
        Extract,         // completes the mission once all required objectives are done
        StayUndetected,  // optional bonus: fails the moment any enemy raises the alarm
        OperateSystem,   // use a control panel: unlock a gate, disable cameras...
        Rescue           // free a prisoner
    }

    /// <summary>Information the agent brings home from a mission; later missions use it (codes, locations).</summary>
    [Serializable]
    public class IntelEntry
    {
        public string intelId = "intel_";
        public string title = "Intel";
        [TextArea(2, 6)] public string body;
        [Tooltip("Optional access code found in this intel (used by gate panels in later missions).")]
        public string code;
    }

    [Serializable]
    public class ObjectiveDefinition
    {
        public string objectiveId = "obj_1";
        public string description = "Reach the compound";
        public ObjectiveType type;
        public bool optional;
        [Min(1)] public int requiredCount = 1;
        [Tooltip("What HQ says on the radio when this objective is done.")]
        [TextArea(1, 4)] public string radioOnComplete;
    }

    /// <summary>One story mission. Create via Assets > Create > Veilstrike > Mission.</summary>
    [CreateAssetMenu(menuName = "Veilstrike/Mission", fileName = "Mission_")]
    public class MissionDefinition : ScriptableObject
    {
        [Header("Identity")]
        public string missionId = "m01";
        public int chapter = 1;
        public int order = 1;
        public string title = "New Mission";
        [TextArea(4, 12)] public string briefing;
        public Sprite thumbnail;

        [Header("Story")]
        public string operation = "OPERATION BLACK VEIL";
        [Tooltip("Shown on the intro card, e.g. 'Radar outpost, Varkon Ridge'.")]
        public string location;
        [Tooltip("Local time on the intro card, e.g. '23:10'.")]
        public string localTime;
        [Tooltip("HQ's first words when the mission starts.")]
        [TextArea(2, 6)] public string openingRadio;
        [Tooltip("Shown on the mission complete screen.")]
        [TextArea(2, 6)] public string debrief;
        [Tooltip("Intel the agent brings back - available to every later mission.")]
        public List<IntelEntry> intelGained = new List<IntelEntry>();

        [Header("Scene")]
        public string sceneName;

        [Header("Unlocking - ALL of these must be completed first")]
        public List<MissionDefinition> prerequisites = new List<MissionDefinition>();
        public int requiredPlayerLevel = 1;

        [Header("Objectives")]
        public List<ObjectiveDefinition> objectives = new List<ObjectiveDefinition>();
        public float parTimeSeconds = 600f;

        [Header("Rewards (first completion)")]
        public int rewardXp = 150;
        public int rewardCredits = 100;
        public List<string> unlockOutfitIds = new List<string>();
        public List<string> unlockWeaponIds = new List<string>();

        [Header("Multiplayer")]
        public bool coopEnabled;
        [Range(1, 4)] public int maxPlayers = 1;
    }
}
