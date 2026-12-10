using UnityEngine;
using Veilstrike.Combat;
using Veilstrike.Core;
using Veilstrike.Missions;
using Veilstrike.UI;

namespace Veilstrike.World
{
    /// <summary>
    /// Tower searchlight: sweeps back and forth across its arc. If the agent stands in the beam (in range, inside
    /// the cone, nothing in between) for <see cref="spotSeconds"/>, the tower raises the alarm and every guard
    /// in earshot comes running. Duck behind cover or keep moving through the edge of the beam.
    /// With a <see cref="controlPanel"/> set, granting that panel switches it off.
    /// </summary>
    public class Searchlight : MonoBehaviour
    {
        [Tooltip("The part that turns (the lamp head). The spot Light is a child of it.")]
        public Transform head;
        public Light beam;
        [Tooltip("Centre of the sweep (world yaw, degrees) and how far it swings either side.")]
        public float centerYaw, sweepAngle = 50f;
        public float sweepSeconds = 9f;
        [Tooltip("Downward tilt of the beam (degrees).")]
        public float pitch = 22f;
        public float spotSeconds = 1.2f;
        public LayerMask blockers = ~0;
        [Tooltip("Optional: when this panel is granted (perimeter control) the searchlight goes dark.")]
        public AccessPanel controlPanel;

        float seen, phase;
        bool alarmed;

        void Start() => phase = Random.value * Mathf.PI * 2f;   // towers don't sweep in step

        void Update()
        {
            if (!head) return;
            if (controlPanel && controlPanel.Granted)
            {
                if (beam && beam.enabled) beam.enabled = false;
                return;
            }
            float yaw = centerYaw + Mathf.Sin(phase + Time.time * Mathf.PI * 2f / sweepSeconds) * sweepAngle;
            head.rotation = Quaternion.Euler(pitch, yaw, 0f);
            if (!beam || alarmed) return;

            var player = AccessTerminalUI.Player;
            if (!player) return;
            Vector3 chest = player.position + Vector3.up * 1.2f;
            Vector3 to = chest - beam.transform.position;
            bool lit = to.magnitude < beam.range
                       && Vector3.Angle(beam.transform.forward, to) < beam.spotAngle * 0.42f
                       && !Physics.Raycast(beam.transform.position, to.normalized, out var hit, to.magnitude - 0.6f, blockers,
                                           QueryTriggerInteraction.Ignore);
            seen = lit ? seen + Time.deltaTime : Mathf.Max(0f, seen - Time.deltaTime * 0.5f);
            if (seen < spotSeconds) return;

            alarmed = true;
            beam.color = new Color(1f, 0.35f, 0.25f);
            if (Services.TryGet<MissionManager>(out var m)) m.ReportAlarm();
            NoiseSystem.Emit(player.position, 60f, NoiseKind.Alarm, gameObject);
            Broadcast.Say("Overwatch: The searchlight's on you - they've seen you! Move!");
        }
    }
}
