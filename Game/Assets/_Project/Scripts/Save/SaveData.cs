using System;
using System.Collections.Generic;

namespace Veilstrike.Save
{
    // All save data is plain serializable classes so it works with JsonUtility offline
    // and can be uploaded unchanged to Cloud Save when you go online.

    [Serializable]
    public class PlayerProfile
    {
        public int schemaVersion = 1;
        public string playerId;
        public string callsign;
        public long createdUtcTicks;
        public long lastPlayedUtcTicks;

        public int level = 1;
        public int xp;
        public int credits;

        public List<string> completedMissions = new List<string>();
        public List<MissionResult> missionResults = new List<MissionResult>();

        public List<string> ownedOutfits = new List<string> { "outfit_default" };
        public string equippedOutfit = "outfit_default";
        public List<string> ownedWeapons = new List<string> { "wpn_pistol_sd", "wpn_rifle" };
        // this agent's Arsenal loadout (empty = the starter guns)
        public string loadoutPrimary = "";
        public string loadoutSidearm = "";

        public SettingsData settings = new SettingsData();
    }

    [Serializable]
    public class MissionResult
    {
        public string missionId;
        public int bestStars;
        public float bestTimeSeconds;
        public int bestScore;   // 0-100 mission rating (grade S/A/B/C/D)
    }

    [Serializable]
    public class SettingsData
    {
        public float lookSensitivity = 1f;
        public bool invertY;
        public float masterVolume = 1f;
        public int graphicsQuality = 1; // 0 low, 1 medium, 2 high
    }

    /// <summary>State of the living world (NPC lives keep going between sessions).</summary>
    [Serializable]
    public class WorldState
    {
        public float worldTimeHours = 8f;
        public long lastSavedUtcTicks;
        public List<NpcSaveState> npcs = new List<NpcSaveState>();
    }

    [Serializable]
    public class NpcSaveState
    {
        public string npcId;
        public int level = 1;
        public int xp;
        public string outfitId;
        public int completedGoals;
    }
}
