using System;
using UnityEngine;
using Veilstrike.Core;
using Veilstrike.Save;

namespace Veilstrike.World
{
    /// <summary>In-game time of day. NPC daily schedules run on this clock.</summary>
    public class WorldClock : MonoBehaviour
    {
        [Tooltip("How many in-game minutes pass per real second (2 = one in-game day every 12 real minutes)")]
        [SerializeField] float gameMinutesPerSecond = 2f;
        [SerializeField] Light sun;

        public float Hours { get; private set; } = 8f; // 0..24
        public int Day { get; private set; } = 1;
        public event Action<int> HourChanged;

        public static WorldClock Instance { get; private set; }

        void Awake()
        {
            Instance = this;
            if (Services.TryGet<PlayerSession>(out var s) && s.World != null) Hours = s.World.worldTimeHours;
        }

        void Update()
        {
            int before = Mathf.FloorToInt(Hours);
            Hours += gameMinutesPerSecond * Time.deltaTime / 60f;
            if (Hours >= 24f) { Hours -= 24f; Day++; }
            int after = Mathf.FloorToInt(Hours);
            if (after != before) HourChanged?.Invoke(after);

            if (sun) sun.transform.rotation = Quaternion.Euler(Hours / 24f * 360f - 90f, 170f, 0f);
        }

        void OnDisable()
        {
            if (Services.TryGet<PlayerSession>(out var s) && s.World != null) s.World.worldTimeHours = Hours;
        }

        public bool IsBetween(float from, float to) =>
            from <= to ? Hours >= from && Hours < to : Hours >= from || Hours < to; // handles overnight
    }
}
