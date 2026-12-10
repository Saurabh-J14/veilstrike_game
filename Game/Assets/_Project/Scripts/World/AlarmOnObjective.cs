using UnityEngine;
using Veilstrike.Combat;
using Veilstrike.Core;
using Veilstrike.Missions;
using Veilstrike.UI;

namespace Veilstrike.World
{
    /// <summary>
    /// When the objective <see cref="objectiveId"/> completes, the base sirens go off: every guard within
    /// <see cref="radius"/> hears it and comes looking. Used in the finale: lift the warhead and the whole site
    /// wakes up. This does not count as being detected (the stealth bonus is kept).
    /// </summary>
    public class AlarmOnObjective : MonoBehaviour
    {
        public string objectiveId = "obj_3";
        public float radius = 160f;
        [TextArea] public string line = "Overwatch: They know the warhead's gone - the whole base is waking up. Move!";
        public AudioClip siren;

        MissionManager missions;

        void Start()
        {
            if (Services.TryGet(out missions)) missions.ObjectiveCompleted += OnCompleted;
        }

        void OnDestroy()
        {
            if (missions != null) missions.ObjectiveCompleted -= OnCompleted;
        }

        void OnCompleted(ObjectiveDefinition o)
        {
            if (o == null || o.objectiveId != objectiveId) return;
            NoiseSystem.Emit(transform.position, radius, NoiseKind.Alarm, gameObject);
            if (!string.IsNullOrEmpty(line)) Broadcast.Say(line);
            if (siren)
            {
                var a = gameObject.AddComponent<AudioSource>();
                a.clip = siren;
                a.loop = true;
                a.spatialBlend = 0.6f;
                a.maxDistance = 300f;
                a.volume = 0.7f;
                a.Play();
            }
        }
    }
}
