using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Veilstrike.Combat;
using Veilstrike.Core;
using Veilstrike.Missions;

namespace Veilstrike.UI
{
    /// <summary>
    /// The team running the operation talks to you over the radio.
    ///  - Mission intro: letterbox card "OPERATION BLACK VEIL / MISSION 2 - SILENT BRIDGE / Kessel River crossing, 05:40",
    ///    then HQ's opening words.
    ///  - Radio box (left, under the objectives): callsign, live waveform, text typed out as it is "spoken",
    ///    squelch clicks at the start and end. Lines queue up.
    ///  - Talks by itself when an objective is done (ObjectiveDefinition.radioOnComplete) or the alarm goes off.
    /// Other scripts call <see cref="Say"/>. Lines may start with "Callsign: " to set who is speaking.
    /// </summary>
    public class Broadcast : MonoBehaviour
    {
        public static Broadcast Instance { get; private set; }
        /// <summary>True once the intro card is gone (scene radio lines wait for it).</summary>
        public static bool Ready => !Instance || Instance.introDone;

        const string DefaultCallsign = "OVERWATCH";
        const float CharsPerSecond = 42f;

        readonly Queue<(string who, string text)> queue = new Queue<(string, string)>();
        MissionManager missions;
        RectTransform box;
        CanvasGroup boxGroup;
        TextMeshProUGUI who, body;
        Image[] bars;
        bool talking, introDone;
        float idleSince;

        // intro card
        CanvasGroup intro;
        TextMeshProUGUI introOp, introTitle, introPlace;

        public static void Create(Transform hudRoot)
        {
            if (Instance) return;
            var go = new GameObject("Broadcast", typeof(RectTransform));
            go.transform.SetParent(hudRoot, false);
            UIKit.Stretch((RectTransform)go.transform);
            go.AddComponent<Broadcast>().Build();
        }

        /// <summary>Queue a radio line. "Overwatch: text" sets the callsign; otherwise OVERWATCH speaks.</summary>
        public static void Say(string line)
        {
            if (string.IsNullOrWhiteSpace(line)) return;
            if (!Instance) { HUD.ShowMessage(line, 6f); return; }
            string speaker = DefaultCallsign, text = line.Trim();
            int colon = text.IndexOf(": ");
            if (colon > 0 && colon < 16)
            {
                speaker = text.Substring(0, colon).ToUpperInvariant();
                if (speaker == "HQ") speaker = DefaultCallsign;
                text = text.Substring(colon + 2);
            }
            Instance.queue.Enqueue((speaker, text));
        }

        void Build()
        {
            Instance = this;
            var root = (RectTransform)transform;

            box = UIKit.Rect("RadioBox", root, new Vector2(0, 1), new Vector2(590, -400), new Vector2(500, 170));   // right of the minimap
            UIKit.Panel(box, new Color(0.03f, 0.05f, 0.06f, 0.82f), false);
            boxGroup = box.gameObject.AddComponent<CanvasGroup>();
            boxGroup.alpha = 0;
            boxGroup.blocksRaycasts = false;
            var edge = UIKit.Rect("Edge", box, new Vector2(0, 0.5f), new Vector2(3, 0), new Vector2(6, 170));
            UIKit.Image(edge, UIKit.Accent, null);
            // waveform
            bars = new Image[7];
            for (int i = 0; i < bars.Length; i++)
            {
                var b = UIKit.Rect("Bar" + i, box, new Vector2(0, 1), new Vector2(30 + i * 9, -32), new Vector2(5, 20));
                bars[i] = UIKit.Image(b, UIKit.Accent, null);
            }
            who = UIKit.Label(box, DefaultCallsign, 20, new Vector2(0, 1), new Vector2(250, -32), new Vector2(330, 30),
                              UIKit.Accent, TextAlignmentOptions.Left, FontStyles.Bold);
            who.characterSpacing = 5;
            UIKit.Label(box, "SECURE CHANNEL", 15, new Vector2(1, 1), new Vector2(-80, -32), new Vector2(150, 24),
                        UIKit.TextDim, TextAlignmentOptions.Right, FontStyles.Bold).characterSpacing = 3;
            body = UIKit.Label(box, "", 23, new Vector2(0.5f, 0.5f), new Vector2(4, -16), new Vector2(456, 110),
                               UIKit.Text, TextAlignmentOptions.TopLeft);
            body.textWrappingMode = TextWrappingModes.Normal;

            // letterbox intro card
            var card = UIKit.Rect("Intro", root, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            UIKit.Stretch(card);
            intro = card.gameObject.AddComponent<CanvasGroup>();
            intro.blocksRaycasts = false;
            foreach (var top in new[] { true, false })
            {
                var bar = UIKit.Rect(top ? "BarTop" : "BarBottom", card, new Vector2(0.5f, top ? 1 : 0), Vector2.zero, new Vector2(4000, 150));
                bar.pivot = new Vector2(0.5f, top ? 1 : 0);
                UIKit.Image(bar, Color.black, null);
            }
            var shade = UIKit.Rect("Shade", card, new Vector2(0.5f, 0.5f), new Vector2(0, -20), new Vector2(4000, 260));
            UIKit.Image(shade, new Color(0, 0, 0, 0.55f), null);
            introOp = UIKit.Label(card, "", 26, new Vector2(0.5f, 0.5f), new Vector2(0, 70), new Vector2(1400, 40),
                                  UIKit.Accent, TextAlignmentOptions.Center, FontStyles.Bold);
            introOp.characterSpacing = 14;
            introTitle = UIKit.Label(card, "", 64, new Vector2(0.5f, 0.5f), new Vector2(0, 0), new Vector2(1600, 90),
                                     UIKit.Text, TextAlignmentOptions.Center, FontStyles.Bold);
            introTitle.characterSpacing = 6;
            introPlace = UIKit.Label(card, "", 28, new Vector2(0.5f, 0.5f), new Vector2(0, -70), new Vector2(1400, 40),
                                     UIKit.TextDim, TextAlignmentOptions.Center, FontStyles.Bold);
            introPlace.characterSpacing = 4;
            intro.alpha = 0;
        }

        IEnumerator Start()
        {
            Services.TryGet(out missions);
            // the mission may begin a frame after the scene loads
            for (float t = 0; t < 2f && (missions == null || missions.Active == null); t += Time.unscaledDeltaTime) yield return null;
            var m = missions?.Active;
            if (missions != null)
            {
                missions.ObjectiveCompleted += OnObjective;
                missions.AlarmTriggered += OnAlarm;
            }
            if (m != null) yield return Intro(m);
            introDone = true;
            if (m != null && !string.IsNullOrEmpty(m.openingRadio)) Say(m.openingRadio);
            StartCoroutine(Talk());
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (missions == null) return;
            missions.ObjectiveCompleted -= OnObjective;
            missions.AlarmTriggered -= OnAlarm;
        }

        void OnObjective(ObjectiveDefinition o)
        {
            if (!string.IsNullOrEmpty(o.radioOnComplete)) Say(o.radioOnComplete);
        }

        void OnAlarm() => Say("Overwatch: You've been made! Break contact or finish it fast - more of them will come.");

        IEnumerator Intro(MissionDefinition m)
        {
            introOp.text = string.IsNullOrEmpty(m.operation) ? "" : m.operation.ToUpperInvariant();
            introTitle.text = $"MISSION {m.order}  -  {m.title.ToUpperInvariant()}";
            string place = m.location ?? "";
            if (!string.IsNullOrEmpty(m.localTime)) place += (place.Length > 0 ? "   |   " : "") + m.localTime;
            introPlace.text = "";
            for (float t = 0; t < 0.6f; t += Time.deltaTime) { intro.alpha = t / 0.6f; yield return null; }
            intro.alpha = 1;
            CombatAudio.Instance?.PlayUI(CombatAudio.Instance.radioSquelch, 0.6f);
            // place and time typed like a teleprinter
            for (int i = 1; i <= place.Length; i++)
            {
                introPlace.text = place.Substring(0, i);
                if (i % 2 == 0) CombatAudio.Instance?.PlayUI(CombatAudio.Instance.keypadBeep, 0.08f);
                yield return new WaitForSeconds(0.035f);
            }
            yield return new WaitForSeconds(2.6f);
            for (float t = 0; t < 0.8f; t += Time.deltaTime) { intro.alpha = 1 - t / 0.8f; yield return null; }
            intro.alpha = 0;
            intro.gameObject.SetActive(false);
        }

        IEnumerator Talk()
        {
            while (true)
            {
                if (queue.Count == 0) { talking = false; yield return null; continue; }
                var (speaker, text) = queue.Dequeue();
                talking = true;
                who.text = speaker;
                body.text = text;
                body.maxVisibleCharacters = 0;
                CombatAudio.Instance?.PlayUI(CombatAudio.Instance.radioSquelch, 0.7f);
                for (float t = 0; t < 0.2f; t += Time.deltaTime) { boxGroup.alpha = Mathf.Max(boxGroup.alpha, t / 0.2f); yield return null; }
                boxGroup.alpha = 1;
                for (float shown = 0; shown < text.Length; shown += CharsPerSecond * Time.deltaTime)
                {
                    body.maxVisibleCharacters = Mathf.CeilToInt(shown);
                    yield return null;
                }
                body.maxVisibleCharacters = text.Length;
                talking = false;
                yield return new WaitForSeconds(Mathf.Clamp(text.Length / 30f, 2.5f, 6f));
                CombatAudio.Instance?.PlayUI(CombatAudio.Instance.radioSquelch, 0.35f);
                if (queue.Count == 0)
                {
                    for (float t = 0; t < 0.4f && queue.Count == 0; t += Time.deltaTime) { boxGroup.alpha = 1 - t / 0.4f; yield return null; }
                    if (queue.Count == 0) boxGroup.alpha = 0;
                }
            }
        }

        void Update()
        {
            if (bars == null) return;
            for (int i = 0; i < bars.Length; i++)
            {
                float h = talking ? 6f + Mathf.Abs(Mathf.PerlinNoise(Time.time * 9f, i * 1.7f) - 0.3f) * 34f : 4f;
                var rt = bars[i].rectTransform;
                rt.sizeDelta = new Vector2(5, Mathf.Lerp(rt.sizeDelta.y, h, Time.deltaTime * 18f));
            }
        }
    }
}
