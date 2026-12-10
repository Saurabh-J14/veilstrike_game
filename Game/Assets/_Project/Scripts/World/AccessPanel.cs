using System.Collections.Generic;
using UnityEngine;
using Veilstrike.Core;
using Veilstrike.Missions;
using Veilstrike.UI;

namespace Veilstrike.World
{
    /// <summary>
    /// Control panel the agent operates (gate locks, camera systems...). Walk up to it: an OPERATE button appears
    /// (E on PC) and the access terminal screen opens. Three ways it can work:
    ///  - <see cref="code"/> set: type the code on the keypad. Later missions get the code from earlier intel
    ///    (<see cref="intelId"/>), which the screen shows. Three wrong codes lock the panel and raise the alarm.
    ///    BYPASS hacks it instead - slower, and you stand there exposed.
    ///  - no code: a release panel (inside a compound) - one button, a short wait.
    /// When access is granted it opens <see cref="gate"/> and reports <see cref="objectiveId"/>.
    /// </summary>
    public class AccessPanel : MonoBehaviour
    {
        public static readonly List<AccessPanel> All = new List<AccessPanel>();

        [Header("What it controls")]
        public string panelName = "MAIN GATE";
        public LockedGate gate;
        [Tooltip("Objective reported when access is granted (empty = none).")]
        public string objectiveId;

        [Header("Security")]
        [Tooltip("Keypad code. Empty = release panel (no code needed).")]
        public string code = "";
        [Tooltip("Intel from an earlier mission that contains the code (shown on the screen if the agent has it).")]
        public string intelId;
        public float bypassSeconds = 10f;
        public int maxAttempts = 3;

        [Header("Use")]
        public float useRadius = 1.9f;

        public bool Granted { get; private set; }
        public bool LockedOut { get; set; }
        public int FailedAttempts { get; set; }
        public bool NeedsCode => !string.IsNullOrEmpty(code);

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        /// <summary>Called by the terminal screen when the right code was entered or the bypass finished.</summary>
        public void Grant()
        {
            if (Granted) return;
            Granted = true;
            if (gate) gate.Open();
            if (!string.IsNullOrEmpty(objectiveId) && Services.TryGet<MissionManager>(out var m)) m.ReportProgress(objectiveId);
        }

        /// <summary>The intel entry that holds this panel's code, if the agent already has it.</summary>
        public IntelEntry KnownIntel()
        {
            if (string.IsNullOrEmpty(intelId) || !Services.TryGet<MissionManager>(out var m)) return null;
            return m.FindIntel(intelId).intel;
        }

        void Update()
        {
            if (Granted) return;
            var player = AccessTerminalUI.Player;
            if (!player) return;
            Vector3 d = player.position - transform.position;
            d.y = 0;
            if (d.sqrMagnitude <= useRadius * useRadius) AccessTerminalUI.Offer(this);
            else AccessTerminalUI.Withdraw(this);
        }
    }
}
