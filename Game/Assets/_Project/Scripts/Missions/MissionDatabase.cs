using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Veilstrike.Missions
{
    [CreateAssetMenu(menuName = "Veilstrike/Mission Database", fileName = "MissionDatabase")]
    public class MissionDatabase : ScriptableObject
    {
        public List<MissionDefinition> missions = new List<MissionDefinition>();

        public IEnumerable<MissionDefinition> Ordered =>
            missions.Where(m => m != null).OrderBy(m => m.chapter).ThenBy(m => m.order);

        public MissionDefinition Find(string id) => missions.FirstOrDefault(m => m != null && m.missionId == id);

#if UNITY_EDITOR
        void OnValidate()
        {
            var dupes = missions.Where(m => m != null).GroupBy(m => m.missionId).Where(g => g.Count() > 1);
            foreach (var g in dupes) Debug.LogError($"[MissionDatabase] Duplicate missionId '{g.Key}'", this);
        }
#endif
    }
}
