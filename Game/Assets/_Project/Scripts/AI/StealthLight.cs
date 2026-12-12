using System.Collections.Generic;
using UnityEngine;

namespace Veilstrike.AI
{
    /// <summary>
    /// How lit a spot is, 0 (pitch dark) to 1 (bright), for light-and-shadow stealth.
    ///   Day: 1 in the sun, 0.6 in the shade of a building.
    ///   Night: about 0.12 in the dark, more under moonlight, much more under lamps and searchlights
    ///   (point and spot lights, with falloff, spot cone and walls in between).
    /// Guards see a lit agent from further away and faster; in the dark they need to be close.
    /// Level is the agent's own value (updated a few times a second); LevelAt works for any point (bodies).
    /// </summary>
    public static class StealthLight
    {
        public static float Level { get; private set; } = 1f;
        public static bool IsNight { get; private set; }

        static readonly List<Light> lamps = new List<Light>();
        static Light sun;
        static float nextRefresh, nextUpdate;
        static bool dirty = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            lamps.Clear(); sun = null; Level = 1f; dirty = true; nextRefresh = nextUpdate = 0f;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) { dirty = true; Level = 1f; }

        /// <summary>Called every frame by the HUD's visibility meter; cheap - real work a few times a second.</summary>
        public static void Tick(Transform player)
        {
            if (!player || Time.time < nextUpdate) return;
            nextUpdate = Time.time + 0.15f;
            Refresh();
            Level = LevelAt(player.position + Vector3.up * 1.2f, player);
        }

        static void Refresh()
        {
            if (!dirty && Time.time < nextRefresh) return;
            dirty = false;
            nextRefresh = Time.time + 5f;
            var fog = RenderSettings.fogColor;
            IsNight = fog.r * 0.3f + fog.g * 0.59f + fog.b * 0.11f < 0.3f;   // same test as the music
            lamps.Clear();
            sun = RenderSettings.sun;
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l.type == LightType.Directional) { if (!sun) sun = l; continue; }
                if (l.type == LightType.Point || l.type == LightType.Spot) lamps.Add(l);
            }
        }

        public static float LevelAt(Vector3 point, Transform ignore = null)
        {
            Refresh();
            float level;
            bool skyClear = !sun || !Blocked(point, point - sun.transform.forward * 80f, ignore);
            if (!IsNight) return skyClear ? 1f : 0.6f;

            level = skyClear ? 0.25f : 0.12f;   // moonlight / darkness
            foreach (var l in lamps)
            {
                if (!l || !l.isActiveAndEnabled || l.intensity <= 0.01f) continue;
                var to = point - l.transform.position;
                float d = to.magnitude;
                if (d > l.range) continue;
                if (l.type == LightType.Spot && Vector3.Angle(l.transform.forward, to) > l.spotAngle * 0.5f) continue;
                float falloff = 1f - d / l.range;
                float add = falloff * falloff * Mathf.Min(1.2f, l.intensity / 2f) * (l.type == LightType.Spot ? 1.4f : 1f);
                if (add < 0.03f) continue;
                if (Blocked(l.transform.position, point, ignore)) continue;
                level += add;
                if (level >= 1f) return 1f;
            }
            return Mathf.Clamp01(level);
        }

        static bool Blocked(Vector3 from, Vector3 to, Transform ignore)
        {
            var dir = to - from;
            float len = dir.magnitude;
            if (len < 0.3f) return false;
            if (!Physics.Raycast(from, dir / len, out var hit, len - 0.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return false;
            if (ignore && hit.transform.IsChildOf(ignore)) return false;   // the agent / the body itself
            if (hit.collider.GetComponentInParent<Light>() || hit.collider.GetComponentInChildren<Light>()) return false;   // the lamp's own fitting
            return true;
        }
    }
}
