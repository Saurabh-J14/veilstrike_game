using System;
using System.Collections;
using UnityEngine;
using Veilstrike.Combat;
using Veilstrike.UI;
using Veilstrike.World;

namespace Veilstrike.Missions
{
    /// <summary>
    /// Helicopter extraction, put on the Extract objective trigger:
    ///   1. called in -> flies in from far away (you hear it), slows, flares, hovers, lands on the pad
    ///   2. agent walks to the open door
    ///   3. cutscene camera: agent aboard, lift-off, turn, fly away -> objective reported (mission complete)
    /// The helicopter waits (inactive) at its landing pose; this script flies it in and out of there.
    /// </summary>
    public class ExtractionSequence : MonoBehaviour
    {
        [SerializeField] Transform helicopter;          // root, placed at the landing pose
        [SerializeField] Transform door;                // where the agent boards
        [SerializeField] HelicopterRotors rotors;
        [SerializeField] float approachDistance = 260f;
        [SerializeField] float approachHeight = 60f;
        [SerializeField] float flyInSeconds = 14f;
        [SerializeField] float boardDistance = 4f;

        Vector3 landPos;
        Quaternion landRot;
        bool running;

        void Awake()
        {
            if (helicopter)
            {
                landPos = helicopter.position;
                landRot = helicopter.rotation;
                helicopter.gameObject.SetActive(false);
            }
        }

        public void Begin(Action onAboard)
        {
            if (running || !helicopter) { onAboard?.Invoke(); return; }
            running = true;
            StartCoroutine(Run(onAboard));
        }

        IEnumerator Run(Action onAboard)
        {
            Broadcast.Say("Overwatch: Extraction inbound. Hold the landing zone.");
            yield return new WaitForSeconds(1.5f);

            // ---- 1. fly in along a curve that ends 14 m above the pad, facing the landing direction
            Vector3 back = -(landRot * Vector3.forward);
            Vector3 start = landPos + back * approachDistance + Vector3.up * approachHeight
                            + (landRot * Vector3.right) * approachDistance * 0.25f;
            Vector3 hover = landPos + Vector3.up * 14f;
            Vector3 control = landPos + back * 70f + Vector3.up * 30f;
            helicopter.SetPositionAndRotation(start, Quaternion.LookRotation(hover - start));
            helicopter.gameObject.SetActive(true);
            if (rotors) rotors.power = 1f;

            Vector3 prev = start;
            for (float t = 0; t < flyInSeconds; t += Time.deltaTime)
            {
                float u = 1f - Mathf.Pow(1f - t / flyInSeconds, 2.2f);   // fast at first, slows near the pad
                Vector3 p = Bezier(start, control, hover, u);
                Vector3 vel = (p - prev) / Mathf.Max(Time.deltaTime, 0.0001f);
                prev = p;
                float speed = vel.magnitude;
                Vector3 flat = Vector3.ProjectOnPlane(vel, Vector3.up);
                Quaternion yaw = flat.sqrMagnitude > 0.5f ? Quaternion.LookRotation(flat) : helicopter.rotation;
                // blend toward the landing heading over the last part
                yaw = Quaternion.Slerp(yaw, landRot, Mathf.InverseLerp(0.75f, 1f, u));
                float pitch = Mathf.Clamp(speed * 0.35f, 0f, 14f);           // nose down when fast
                if (u > 0.85f) pitch = Mathf.Lerp(pitch, -8f, Mathf.InverseLerp(0.85f, 1f, u)); // flare
                float bank = Mathf.Clamp(Vector3.SignedAngle(helicopter.forward, flat, Vector3.up) * 0.6f, -18f, 18f);
                helicopter.SetPositionAndRotation(p, yaw * Quaternion.Euler(pitch, 0f, -bank));
                yield return null;
            }

            // ---- 2. hover, then settle onto the pad
            Quaternion hoverRot = helicopter.rotation;
            for (float t = 0; t < 4.5f; t += Time.deltaTime)
            {
                float u = Mathf.SmoothStep(0f, 1f, t / 4.5f);
                Vector3 wobble = new Vector3(Mathf.Sin(Time.time * 1.3f), 0f, Mathf.Cos(Time.time * 1.1f)) * 0.15f * (1f - u);
                helicopter.SetPositionAndRotation(Vector3.Lerp(hover, landPos, u) + wobble,
                                                  Quaternion.Slerp(hoverRot, landRot, Mathf.Min(1f, u * 2f)));
                yield return null;
            }
            helicopter.SetPositionAndRotation(landPos, landRot);
            if (rotors) rotors.power = 0.75f;
            Broadcast.Say("Pilot: We're down. Get in!");

            // ---- 3. wait for the agent at the door
            var player = GameObject.FindGameObjectWithTag("Player");
            Vector3 boardAt = door ? door.position : landPos;
            Hostage.BoardAll(boardAt);   // a freed prisoner runs for the door too
            while ((player && Vector3.Distance(Flat(player.transform.position), Flat(boardAt)) > boardDistance)
                   || !Hostage.AllAtDoor(boardAt, boardDistance + 1.5f))
            {
                yield return null;
                if (UnityEngine.Random.value < 0.004f) HUD.ShowMessage("Pilot: Move it, agent! Get to the door!", 3f);
            }

            // ---- 4. cutscene: agent aboard, lift-off, fly away
            if (player)
            {
                if (player.TryGetComponent<Health>(out var h)) h.Invulnerable = true;
                player.SetActive(false);
            }
            Hostage.HideAboard();
            HUD.SetControlsVisible(false);
            Controls.GameInput.ResetAll();
            HUD.ShowMessage("Agent aboard. Lifting off.", 4f);

            var camGo = new GameObject("CutsceneCamera", typeof(Camera), typeof(AudioListener));
            var cam = camGo.GetComponent<Camera>();
            cam.fieldOfView = 50f;
            cam.farClipPlane = 600f;
            Vector3 camPos = landPos + (landRot * new Vector3(-16f, 0f, -10f)) + Vector3.up * 3.5f;
            camGo.transform.SetPositionAndRotation(camPos, Quaternion.LookRotation(landPos + Vector3.up * 1.5f - camPos));

            if (rotors) rotors.power = 1f;
            float total = 11f;
            Vector3 liftTop = landPos + Vector3.up * 12f;
            for (float t = 0; t < total; t += Time.deltaTime)
            {
                if (t < 1.5f) { }                                                         // spool up on the ground
                else if (t < 4.5f)                                                        // lift straight up
                {
                    float u = Mathf.SmoothStep(0f, 1f, (t - 1.5f) / 3f);
                    helicopter.SetPositionAndRotation(Vector3.Lerp(landPos, liftTop, u),
                        landRot * Quaternion.Euler(0f, 30f * u, Mathf.Sin(t * 2f) * 2f));
                }
                else                                                                      // nose down, accelerate away
                {
                    float k = t - 4.5f;
                    Quaternion yaw = landRot * Quaternion.Euler(0f, 30f + k * 4f, 0f);
                    float speed = Mathf.Min(45f, k * k * 3f + k * 4f);
                    helicopter.position += (yaw * Vector3.forward * speed + Vector3.up * (4f + k)) * Time.deltaTime;
                    helicopter.rotation = yaw * Quaternion.Euler(Mathf.Min(15f, k * 5f), 0f, 0f);
                }
                // camera: stays near the pad, follows the helicopter, slowly zooms in as it leaves
                Vector3 look = helicopter.position + Vector3.up * 1.5f;
                camGo.transform.rotation = Quaternion.Slerp(camGo.transform.rotation,
                    Quaternion.LookRotation(look - camGo.transform.position), Time.deltaTime * 4f);
                cam.fieldOfView = Mathf.Lerp(50f, 32f, t / total);
                yield return null;
            }
            running = false;
            onAboard?.Invoke();   // -> objective done -> MISSION COMPLETE panel
        }

        static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, float t) =>
            Vector3.Lerp(Vector3.Lerp(a, b, t), Vector3.Lerp(b, c, t), t);

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
