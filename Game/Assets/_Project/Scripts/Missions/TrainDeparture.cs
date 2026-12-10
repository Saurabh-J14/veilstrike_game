using TMPro;
using UnityEngine;
using Veilstrike.Core;
using Veilstrike.UI;

namespace Veilstrike.Missions
{
    /// <summary>
    /// Mission 4 clock: the train leaves at a fixed time. A countdown sits at the top of the screen, and Overwatch
    /// warns at 10, 5, 2 and 1 minutes. If the trackers aren't all planted when it leaves, the mission fails.
    /// Once they are, the countdown goes and the train pulls out soon after: it accelerates along
    /// <see cref="direction"/> and disappears down the line.
    /// </summary>
    public class TrainDeparture : MonoBehaviour
    {
        public Transform train;
        public string trackerObjectiveId = "obj_3";
        public float departSeconds = 1200f;
        public Vector3 direction = Vector3.right;
        public float topSpeed = 14f, acceleration = 0.9f, travel = 420f;
        public AudioClip hornClip;

        float left, speed, moved;
        bool departed, trackersDone, gone;
        int nextWarning;
        static readonly int[] Warnings = { 600, 300, 120, 60 };
        TextMeshProUGUI label;
        AudioSource horn;

        void Start()
        {
            left = departSeconds;
            var canvas = UIKit.Canvas("TrainClock", 6);
            label = UIKit.Label(canvas.transform, "", 34, new Vector2(0.5f, 1f), new Vector2(0, -150), new Vector2(700, 60),
                                UIKit.Text, TextAlignmentOptions.Center, FontStyles.Bold);
            label.outlineWidth = 0.2f;
            label.outlineColor = new Color(0, 0, 0, 0.85f);
            label.raycastTarget = false;
            while (nextWarning < Warnings.Length && Warnings[nextWarning] >= departSeconds) nextWarning++;
            if (train && hornClip)
            {
                horn = train.gameObject.AddComponent<AudioSource>();
                horn.clip = hornClip;
                horn.spatialBlend = 1f;
                horn.minDistance = 15f;
                horn.maxDistance = 250f;
            }
        }

        void Update()
        {
            if (departed) { Roll(); return; }

            if (!trackersDone && TrackersPlanted())
            {
                trackersDone = true;
                left = Mathf.Min(left, 40f);   // the crew is ready - she leaves early
                if (label) label.gameObject.SetActive(false);
            }

            left -= Time.deltaTime;
            if (label && !trackersDone)
            {
                int s = Mathf.Max(0, Mathf.CeilToInt(left));
                label.text = $"TRAIN DEPARTS IN  {s / 60:00}:{s % 60:00}";
                label.color = s <= 60 ? UIKit.Danger : s <= 300 ? UIKit.Accent : UIKit.Text;
            }
            if (!trackersDone && nextWarning < Warnings.Length && left <= Warnings[nextWarning])
            {
                int min = Warnings[nextWarning] / 60;
                Broadcast.Say(min == 1 ? "Overwatch: One minute until that train leaves!"
                                       : $"Overwatch: {min} minutes until the train leaves.");
                nextWarning++;
            }
            if (left > 0f) return;

            departed = true;
            if (label) label.gameObject.SetActive(false);
            if (horn) horn.Play();
            if (trackersDone)
            {
                Broadcast.Say("Overwatch: The train is moving out. Trackers are transmitting - get to extraction.");
                return;
            }
            Broadcast.Say("Overwatch: The train's gone... and we don't know where it's going.");
            if (Services.TryGet<MissionManager>(out var m)) m.Fail("The train left before all three trackers were planted.");
        }

        bool TrackersPlanted()
        {
            if (!Services.TryGet<MissionManager>(out var m) || m.Active == null) return false;
            var o = m.Active.objectives.Find(x => x.objectiveId == trackerObjectiveId);
            return o != null && m.IsDone(o);
        }

        void Roll()
        {
            if (!train || gone) return;
            speed = Mathf.Min(topSpeed, speed + acceleration * Time.deltaTime);
            float step = speed * Time.deltaTime;
            train.position += direction.normalized * step;
            moved += step;
            if (moved >= travel) { gone = true; train.gameObject.SetActive(false); }
        }
    }
}
