using System;
using UnityEngine;
using Veilstrike.Core;
using Veilstrike.Save;

namespace Veilstrike.World
{
    /// <summary>
    /// Loads/saves every LivingNPC's life progress, and simulates "life went on while you were away":
    /// when the player comes back after N real hours, NPCs gain XP for that time (capped).
    /// Put one in each open-world / hub scene.
    /// </summary>
    public class WorldSimulation : MonoBehaviour
    {
        [SerializeField] int offlineXpPerRealHour = 15;
        [SerializeField] int maxOfflineHours = 48;

        void Start()
        {
            if (!Services.TryGet<PlayerSession>(out var s) || s.World == null) return;
            var w = s.World;

            double hoursAway = w.lastSavedUtcTicks > 0
                ? (DateTime.UtcNow - new DateTime(w.lastSavedUtcTicks, DateTimeKind.Utc)).TotalHours
                : 0;
            int offlineXp = Mathf.RoundToInt((float)Math.Min(hoursAway, maxOfflineHours) * offlineXpPerRealHour);

            foreach (var npc in LivingNPC.All)
            {
                if (!npc.persona) continue;
                var st = w.npcs.Find(n => n.npcId == npc.persona.npcId);
                if (st != null) npc.RestoreState(st.level, st.xp, st.completedGoals, st.outfitId);
                if (offlineXp > 0) npc.AddXp(offlineXp);
            }
        }

        void OnDisable() => Capture();
        void OnApplicationPause(bool paused) { if (paused) Capture(); }

        void Capture()
        {
            if (!Services.TryGet<PlayerSession>(out var s) || s.World == null) return;
            foreach (var npc in LivingNPC.All)
            {
                if (!npc.persona) continue;
                var st = s.World.npcs.Find(n => n.npcId == npc.persona.npcId);
                if (st == null) s.World.npcs.Add(st = new NpcSaveState { npcId = npc.persona.npcId });
                st.level = npc.Level;
                st.xp = npc.Xp;
                st.completedGoals = npc.CompletedGoals;
                st.outfitId = npc.OutfitId;
            }
        }
    }
}
