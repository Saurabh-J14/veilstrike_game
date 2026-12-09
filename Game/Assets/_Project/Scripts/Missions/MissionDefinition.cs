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
        StayUndetected   // optional bonus: fails the moment any enemy raises the alarm
    }

    [Serializable]
    public class ObjectiveDefinition
    {
        public string objectiveId = "obj_1";
        public string description = "Reach the compound";
        public ObjectiveType type;
        public bool optional;
        [Min(1)] public int requiredCount = 1;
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
