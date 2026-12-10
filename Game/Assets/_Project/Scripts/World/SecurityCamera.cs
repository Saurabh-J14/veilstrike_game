using UnityEngine;
using Veilstrike.Combat;
using Veilstrike.Core;
using Veilstrike.Missions;
using Veilstrike.UI;

namespace Veilstrike.World
{
    /// <summary>
    /// Pole-mounted security camera. It pans across its arc with a faint red cone you can see at dusk. If it watches
    /// the agent for <see cref="spotSeconds"/> (in range, in its field of view, line of sight clear) it sounds the
    /// alarm and tracks them. When <see cref="controlPanel"/> is granted (the signal box) every camera goes dark.
    /// </summary>
    public class SecurityCamera : MonoBehaviour
    {
        public Transform head;
        public Light cone;
        public AccessPanel controlPanel;
        public float centerYaw, sweepAngle = 40f, sweepSeconds = 7f, pitch = 24f;
        public float range = 19f, fieldOfView = 46f, spotSeconds = 1.0f;
        public LayerMask blockers = ~0;

        float seen, phase, alarmCooldown;
        bool off;

        void Start() => phase = Random.value * Mathf.PI * 2f;

        void Update()
        {
            if (!head || off) return;
            if (controlPanel && controlPanel.Granted) { Shutdown(); return; }
            alarmCooldown -= Time.deltaTime;

            var player = AccessTerminalUI.Player;
            Vector3 chest = player ? player.position + Vector3.up * 1.2f : Vector3.zero;
            bool lit = player && CanSee(chest);
            seen = lit ? seen + Time.deltaTime : Mathf.Max(0f, seen - Time.deltaTime * 0.6f);

            if (lit && seen > 0.25f)   // lock on and follow the agent
            {
                var look = Quaternion.LookRotation(chest - head.position);
                head.rotation = Quaternion.RotateTowards(head.rotation, look, 90f * Time.deltaTime);
            }
            else
            {
                float yaw = centerYaw + Mathf.Sin(phase + Time.time * Mathf.PI * 2f / sweepSeconds) * sweepAngle;
                head.rotation = Quaternion.RotateTowards(head.rotation, Quaternion.Euler(pitch, yaw, 0f), 60f * Time.deltaTime);
            }
            if (cone) cone.color = Color.Lerp(new Color(1f, 0.35f, 0.3f), new Color(1f, 0.05f, 0.02f), seen / spotSeconds);

            if (seen >= spotSeconds && alarmCooldown <= 0f)
            {
                alarmCooldown = 25f;
                if (Services.TryGet<MissionManager>(out var m)) m.ReportAlarm();
                NoiseSystem.Emit(player.position, 55f, NoiseKind.Alarm, gameObject);
                Broadcast.Say("Overwatch: A camera has you - the yard knows you're there!");
            }
        }

        bool CanSee(Vector3 chest)
        {
            Vector3 to = chest - head.position;
            if (to.magnitude > range || Vector3.Angle(head.forward, to) > fieldOfView * 0.5f) return false;
            return !Physics.Raycast(head.position + to.normalized * 0.5f, to.normalized, to.magnitude - 1.0f, blockers,
                                    QueryTriggerInteraction.Ignore);
        }

        void Shutdown()
        {
            off = true;
            if (cone) cone.enabled = false;
            head.rotation = Quaternion.Euler(70f, head.eulerAngles.y, 0f);   // droops, dead
        }
    }
}
