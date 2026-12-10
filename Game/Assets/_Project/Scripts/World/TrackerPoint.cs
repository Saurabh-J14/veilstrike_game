using System.Collections.Generic;
using UnityEngine;
using Veilstrike.Core;
using Veilstrike.Missions;
using Veilstrike.UI;

namespace Veilstrike.World
{
    /// <summary>
    /// A spot on a wagon where the agent plants a tracker: walk up, [E] PLANT TRACKER, stay close for
    /// <see cref="plantSeconds"/>. Walking away cancels it. When planted a small red light blinks on the wagon and
    /// the objective advances by one.
    /// </summary>
    public class TrackerPoint : MonoBehaviour
    {
        public static readonly List<TrackerPoint> All = new List<TrackerPoint>();

        public string objectiveId = "obj_3";
        public string wagonName = "WAGON";
        public float useRadius = 2.3f, plantSeconds = 2.5f;
        [Tooltip("Blinking light shown once the tracker is planted.")]
        public GameObject beacon;

        public bool Planted { get; private set; }
        bool planting;
        float timer;

        void OnEnable() => All.Add(this);
        void OnDisable() { All.Remove(this); AccessTerminalUI.WithdrawAction(this); }

        void Start() { if (beacon) beacon.SetActive(false); }

        void Update()
        {
            if (Planted)
            {
                if (beacon) beacon.SetActive(Mathf.Repeat(Time.time, 1.2f) < 0.25f);
                return;
            }
            var player = AccessTerminalUI.Player;
            if (!player) return;
            Vector3 d = player.position - transform.position;
            d.y = 0;
            bool near = d.sqrMagnitude <= useRadius * useRadius;

            if (planting)
            {
                if (!near)
                {
                    planting = false;
                    HUD.ShowMessage("Tracker not planted - stay close to the wagon.", 2.5f);
                    return;
                }
                timer += Time.deltaTime;
                HUD.ShowMessage($"Planting tracker on {wagonName}...  {Mathf.Min(100, Mathf.RoundToInt(timer / plantSeconds * 100))}%", 0.3f);
                if (timer >= plantSeconds) Plant();
                return;
            }
            if (near) AccessTerminalUI.OfferAction(this, $"PLANT TRACKER  -  {wagonName}", Begin);
            else AccessTerminalUI.WithdrawAction(this);
        }

        void Begin()
        {
            if (Planted || planting) return;
            planting = true;
            timer = 0f;
            AccessTerminalUI.WithdrawAction(this);
        }

        void Plant()
        {
            planting = false;
            Planted = true;
            AccessTerminalUI.WithdrawAction(this);
            int count = 0;
            foreach (var t in All) if (t.Planted) count++;
            HUD.ShowMessage($"Tracker planted on {wagonName}.", 3f);
            if (count < All.Count) Broadcast.Say($"Overwatch: Tracker {count} is live. {All.Count - count} to go.");
            if (Services.TryGet<MissionManager>(out var m)) m.ReportProgress(objectiveId);
        }
    }
}
