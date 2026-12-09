using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Veilstrike.World
{
    /// <summary>A place NPCs go to (cafe, gym, office, home). Uses a box area for random spots.</summary>
    public class WorldLocation : MonoBehaviour
    {
        public string locationTag = "cafe";
        public Vector3 areaSize = new Vector3(6, 0, 6);

        static readonly Dictionary<string, List<WorldLocation>> registry = new Dictionary<string, List<WorldLocation>>();

        void OnEnable()
        {
            if (!registry.TryGetValue(locationTag, out var list)) registry[locationTag] = list = new List<WorldLocation>();
            list.Add(this);
        }

        void OnDisable()
        {
            if (registry.TryGetValue(locationTag, out var list)) list.Remove(this);
        }

        public static bool TryGetPoint(string tag, Vector3 near, out Vector3 point)
        {
            point = near;
            if (!registry.TryGetValue(tag, out var list) || list.Count == 0) return false;
            var loc = list[Random.Range(0, list.Count)];
            var p = loc.transform.position + loc.transform.rotation * new Vector3(
                Random.Range(-loc.areaSize.x, loc.areaSize.x) * 0.5f, 0, Random.Range(-loc.areaSize.z, loc.areaSize.z) * 0.5f);
            if (NavMesh.SamplePosition(p, out var hit, 3f, NavMesh.AllAreas)) { point = hit.position; return true; }
            return false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => registry.Clear();

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0, 0.8f, 1f, 0.25f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawCube(Vector3.zero, new Vector3(areaSize.x, 0.1f, areaSize.z));
        }
    }
}
