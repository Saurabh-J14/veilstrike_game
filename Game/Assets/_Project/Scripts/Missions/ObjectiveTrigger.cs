using UnityEngine;
using Veilstrike.Combat;
using Veilstrike.Core;

namespace Veilstrike.Missions
{
    /// <summary>
    /// Put this in a mission scene to drive an objective:
    ///  - ReachLocation / Extract / CollectIntel / HackTerminal: add a trigger Collider; player enters it.
    ///    (HackTerminal: stay inside for holdSeconds. Progress is shown on screen and is kept if you step
    ///    away - walk back in to resume.)
    ///  - EliminateTarget: assign the target's Health; progress is reported when it dies.
    /// </summary>
    public class ObjectiveTrigger : MonoBehaviour
    {
        public string objectiveId = "obj_1";
        public ObjectiveType type = ObjectiveType.ReachLocation;
        public Health target;
        public float holdSeconds = 3f;
        public bool destroyOnCollect = true;
        [Tooltip("Optional: a child model that slowly spins and bobs so the player notices it.")]
        public Transform spinVisual;
        Vector3 spinBase;

        float holdTimer, nextHackMessage;
        bool done;
        [Tooltip("HackTerminal: shown when the hack finishes.")]
        public string completeMessage = "Terminal hacked. Data downloaded.";

        MissionManager Missions => Services.TryGet<MissionManager>(out var m) ? m : null;

        void Awake()
        {
            if (spinVisual) spinBase = spinVisual.localPosition;
            // Trigger events are only reliable when one side has a Rigidbody.
            if (TryGetComponent<Collider>(out var c) && c.isTrigger && !TryGetComponent<Rigidbody>(out _))
            {
                var rb = gameObject.AddComponent<Rigidbody>();
                rb.isKinematic = true;
                rb.useGravity = false;
            }
        }

        void Update()
        {
            if (!spinVisual) return;
            spinVisual.Rotate(0f, 90f * Time.deltaTime, 0f, Space.World);
            spinVisual.localPosition = spinBase + Vector3.up * (Mathf.Sin(Time.time * 2f) * 0.08f);
        }

        void OnEnable()  { if (target) target.Died += OnTargetDied; }
        void OnDisable() { if (target) target.Died -= OnTargetDied; }

        void OnTargetDied(Health h)
        {
            if (type == ObjectiveType.EliminateTarget) Report();
        }

        void OnTriggerEnter(Collider other)
        {
            if (done || !other.CompareTag("Player")) return;
            // a prisoner to bring out (Mission 3): no extraction without him
            if (type == ObjectiveType.Extract && !World.Hostage.AllWithAgent(other.transform.position, 18f))
            {
                var name = World.Hostage.All.Count > 0 ? World.Hostage.All[0].displayName : "the prisoner";
                UI.HUD.ShowMessage($"Bring {name} with you before calling extraction.", 3f);
                return;
            }
            // Extraction with a helicopter: call it in, the sequence reports the objective when the agent is aboard.
            if (type == ObjectiveType.Extract && TryGetComponent<ExtractionSequence>(out var heli))
            {
                var m = Missions;
                if (m != null && !m.CanExtract(objectiveId))
                {
                    UI.HUD.ShowMessage("Complete your objectives before calling extraction.", 3f);
                    return;
                }
                done = true;
                heli.Begin(() => { done = false; Report(); });
                return;
            }
            if (type == ObjectiveType.Extract && Missions != null && !Missions.CanExtract(objectiveId))
            {
                UI.HUD.ShowMessage("Complete your objectives before extraction.", 3f);
                return;
            }
            if (type == ObjectiveType.ReachLocation || type == ObjectiveType.CollectIntel || type == ObjectiveType.Extract)
            {
                Report();
                if (type == ObjectiveType.CollectIntel && destroyOnCollect) gameObject.SetActive(false);
            }
        }

        void OnTriggerStay(Collider other)
        {
            if (done || type != ObjectiveType.HackTerminal || !other.CompareTag("Player")) return;
            holdTimer += Time.deltaTime;
            if (holdTimer >= holdSeconds)
            {
                UI.HUD.ShowMessage(completeMessage, 4f);
                Report();
                return;
            }
            if (Time.time >= nextHackMessage)
            {
                nextHackMessage = Time.time + 0.2f;
                int pct = Mathf.FloorToInt(holdTimer / holdSeconds * 100f);
                int bars = pct / 10;
                UI.HUD.ShowMessage($"HACKING TERMINAL  [{new string('|', bars * 2)}{new string('.', (10 - bars) * 2)}]  {pct}%", 0.5f);
            }
        }

        void OnTriggerExit(Collider other)
        {
            if (!other.CompareTag("Player")) return;
            if (type == ObjectiveType.HackTerminal)
            {
                if (!done && holdTimer > 0f) UI.HUD.ShowMessage("Hack paused - get back to the terminal to finish it.", 3f);
            }
            else holdTimer = 0f;
        }

        void Report()
        {
            var m = Missions;
            if (m == null) { Debug.LogWarning($"[Objective] {name}: no MissionManager (start from Boot or a mission scene with GameBootstrap)."); return; }
            Debug.Log($"[Objective] Player reached {name} ({objectiveId})");
            m.ReportProgress(objectiveId);
            // Extract can be refused until other objectives are done, so only lock other types.
            if (type != ObjectiveType.Extract) done = true;
        }
    }
}
