using System.Text;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Veilstrike.Combat;
using Veilstrike.Core;
using Veilstrike.Missions;

namespace Veilstrike.UI
{
    /// <summary>In-mission HUD: health, ammo, objectives, alarm, end-of-mission panels.</summary>
    public class HUD : MonoBehaviour
    {
        [SerializeField] Health playerHealth;
        [SerializeField] PlayerWeapons weapons;
        [SerializeField] Slider healthBar;
        [SerializeField] TMP_Text ammoText;
        [SerializeField] TMP_Text objectivesText;
        [SerializeField] GameObject alarmBanner;
        [SerializeField] GameObject resultPanel;
        [SerializeField] TMP_Text resultText;
        [SerializeField] TMP_Text messageText;
        [SerializeField] TMP_Text resultSubText;
        [SerializeField] Image[] resultStars;
        [SerializeField] TMP_Text weaponText;

        MissionManager missions;
        static HUD instance;
        float messageUntil;
        Image healthFill;
        static readonly Color HealthGood = new Color(0.36f, 0.8f, 0.45f), HealthMid = new Color(0.95f, 0.66f, 0.2f), HealthLow = new Color(0.9f, 0.16f, 0.12f);

        void Awake() => instance = this;

        /// <summary>Radio / info line in the middle-top of the screen ("Extraction inbound...").</summary>
        public static void ShowMessage(string text, float seconds = 4f)
        {
            if (!instance || !instance.messageText) { Debug.Log("[HUD] " + text); return; }
            instance.messageText.text = text;
            instance.messageText.gameObject.SetActive(true);
            instance.messageUntil = Time.time + seconds;
        }

        /// <summary>Hide / show the touch controls and crosshair (cutscenes).</summary>
        public static void SetControlsVisible(bool visible)
        {
            if (!visible) Controls.GameInput.BinocularsOn = Controls.GameInput.NightVisionOn = false;   // cutscene / result card: put them away
            if (!instance) return;
            foreach (Transform child in instance.transform)
            {
                if (child.name.StartsWith("Btn_") || child.name == "Joystick" || child.name == "TouchLookArea"
                    || child.name == "Crosshair" || child.name == "Minimap" || child.name == "WeaponBar")
                    child.gameObject.SetActive(visible);
            }
            if (InventoryScreen.Instance) InventoryScreen.Instance.SetVisible(visible);
            if (TouchControlsHUD.Instance) TouchControlsHUD.Instance.SetHiddenByHud(!visible);   // last: closing the bag can't undo it
        }

        void Start()
        {
            missions = Services.Get<MissionManager>();
            missions.ObjectiveProgressed += OnObjectiveProgressed;
            missions.ObjectiveCompleted += OnObjectiveCompleted;
            missions.AlarmTriggered += OnAlarm;
            missions.MissionCompleted += OnMissionCompleted;
            missions.MissionFailed += OnMissionFailed;
            if (weapons) weapons.AmmoChanged += RefreshAmmo;
            if (playerHealth) playerHealth.Died += OnPlayerDied;
            if (alarmBanner) alarmBanner.SetActive(false);
            if (resultPanel) resultPanel.SetActive(false);
            if (messageText) messageText.gameObject.SetActive(false);
            RefreshObjectives();
            RefreshAmmo();
            FpsCounter.Create(transform);
            Minimap.Create(transform);
            DamageFeedback.Create(transform, playerHealth);
            HitMarker.Create(transform);
            WorldMarkers.Create(transform);
            Broadcast.Create(transform);
            if (playerHealth) InventoryScreen.Create(playerHealth.GetComponent<Player.PlayerInventory>());
            if (healthBar && healthBar.fillRect) healthFill = healthBar.fillRect.GetComponent<Image>();
            BuildWeaponIcon();
            WeaponBar.Create(transform, weapons);
            ScopeOverlay.Create(transform, weapons);
            BinocularsView.Create();
            NightVision.Create();
            if (playerHealth)
            {
                VisibilityMeter.Create(transform, playerHealth.transform);
                if (!playerHealth.GetComponent<Player.StealthActions>()) playerHealth.gameObject.AddComponent<Player.StealthActions>();
            }
            // the loadout bar (bottom centre) now carries health and ammo: retire the old top corner panels
            if (healthBar && healthBar.transform.parent != transform) healthBar.transform.parent.gameObject.SetActive(false);
            if (ammoText && ammoText.transform.parent != transform) ammoText.transform.parent.gameObject.SetActive(false);
            CompactObjectives(transform.Find("ObjectivesPanel") as RectTransform);
            RefreshAmmo();
        }

        void OnDestroy()
        {
            // MissionManager outlives scenes, so always unsubscribe.
            if (missions == null) return;
            missions.ObjectiveProgressed -= OnObjectiveProgressed;
            missions.ObjectiveCompleted -= OnObjectiveCompleted;
            missions.AlarmTriggered -= OnAlarm;
            missions.MissionCompleted -= OnMissionCompleted;
            missions.MissionFailed -= OnMissionFailed;
        }

        void OnObjectiveProgressed(ObjectiveDefinition o, int n) { objExpandUntil = Time.time + 4f; RefreshObjectives(); }
        void OnObjectiveCompleted(ObjectiveDefinition o) { objExpandUntil = Time.time + 4f; RefreshObjectives(); }

        // ---- objectives: one small line (the current task) in the top-left corner; tap it for the full list.
        //      It opens by itself for a few seconds when an objective changes, then folds back.
        RectTransform objPanel;
        TMP_Text objTitle;
        bool objPinned;
        float objExpandUntil;

        void CompactObjectives(RectTransform panel)
        {
            if (!panel || !objectivesText) return;
            objPanel = panel;
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0, 1);
            panel.anchoredPosition = new Vector2(24, -20);
            var bg = panel.GetComponent<Image>();
            if (bg) { bg.raycastTarget = true; bg.color = new Color(0.03f, 0.05f, 0.07f, 0.5f); }
            var btn = panel.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() =>
            {
                bool wasOpen = objPinned || Time.time < objExpandUntil;
                objPinned = !wasOpen;
                objExpandUntil = 0;
                RefreshObjectives();
            });
            var title = panel.Find("Title");
            objTitle = title ? title.GetComponent<TMP_Text>() : null;
            if (objTitle) objTitle.gameObject.SetActive(false);
            var t = (RectTransform)objectivesText.transform;
            t.anchorMin = Vector2.zero; t.anchorMax = Vector2.one; t.pivot = new Vector2(0, 1);
            t.offsetMin = new Vector2(16, 8); t.offsetMax = new Vector2(-16, -8);
            objectivesText.fontSize = 20;
            objectivesText.textWrappingMode = TextWrappingModes.Normal;
            objExpandUntil = Time.time + 6f;   // show the whole briefing list at the start
            RefreshObjectives();
        }

        void SizeObjectives(int lines)
        {
            if (!objPanel) return;
            objPanel.sizeDelta = new Vector2(420, Mathf.Max(48, objectivesText.GetPreferredValues(objectivesText.text, 388, 0).y + 18));
        }
        void OnAlarm() { if (alarmBanner) alarmBanner.SetActive(true); RefreshObjectives(); }
        void OnMissionCompleted(MissionDefinition m, int stars)
        {
            ShowResult("MISSION COMPLETE", m.title, stars, UIKit.Success);
            ShowDebrief(m);
        }
        void OnMissionFailed(MissionDefinition m, string reason) => ShowResult("MISSION FAILED", reason, -1, UIKit.Danger);
        void OnPlayerDied(Health h) => missions.Fail("You were killed.");

        void Update()
        {
            if (objExpandUntil > 0 && Time.time >= objExpandUntil) { objExpandUntil = 0; RefreshObjectives(); }   // fold back
            if (healthBar && playerHealth)
            {
                float hp = playerHealth.Current / playerHealth.Max;
                healthBar.value = hp;
                if (healthFill)
                {
                    // green -> amber -> red; flashes when nearly dead
                    var c = hp > 0.6f ? HealthGood : hp > 0.3f ? Color.Lerp(HealthLow, HealthMid, (hp - 0.3f) / 0.3f) : HealthLow;
                    if (hp < 0.2f) c = Color.Lerp(c, Color.white, 0.35f * (0.5f + 0.5f * Mathf.Sin(Time.time * 12f)));
                    healthFill.color = c;
                }
            }
            if (messageText && messageText.gameObject.activeSelf && Time.time > messageUntil)
                messageText.gameObject.SetActive(false);
        }

        Image weaponIcon;

        /// <summary>Picture of the gun in hand, left of the ammo counter (widens the ammo panel).</summary>
        void BuildWeaponIcon()
        {
            if (!ammoText) return;
            var panel = ammoText.transform.parent as RectTransform;
            if (!panel || panel == transform) return;
            panel.sizeDelta += new Vector2(240, 0);
            panel.anchoredPosition -= new Vector2(120, 0);
            foreach (var t in panel.GetComponentsInChildren<TMP_Text>(true))   // keep the numbers on the right side
                t.rectTransform.anchoredPosition += new Vector2(120, 0);
            var rt = UIKit.Rect("WeaponIcon", panel, new Vector2(0, 0.5f), new Vector2(135, 0), new Vector2(230, 90));
            weaponIcon = UIKit.Image(rt, new Color(1, 1, 1, 0.92f), null);
            weaponIcon.preserveAspect = true;
        }

        void RefreshAmmo()
        {
            if (!ammoText || !weapons || weapons.Current == null) return;
            ammoText.text = weapons.Holstered ? "<size=60%>HOLSTERED</size>" : weapons.IsReloading ? "<size=70%>RELOADING</size>" : $"{weapons.Mag}<size=55%><color=#9AA6B0> / {weapons.Reserve}</color></size>";
            if (weaponText) weaponText.text = weapons.Current.displayName.ToUpper();
            if (weaponIcon)
            {
                weaponIcon.sprite = UIKit.Sprite("Weapon_" + weapons.Current.weaponId);
                weaponIcon.enabled = weaponIcon.sprite;
            }
        }

        void RefreshObjectives()
        {
            if (!objectivesText || missions.Active == null) return;
            var sb = new StringBuilder();
            bool expanded = !objPanel || objPinned || Time.time < objExpandUntil;
            string current = null;
            int lines = 0;
            foreach (var o in missions.Active.objectives)
            {
                if (!expanded)
                {
                    // folded: only the first open, required objective
                    if (current != null || o.optional || missions.IsDone(o) || missions.IsFailed(o)) continue;
                    string c = o.requiredCount > 1 ? $" ({missions.GetProgress(o)}/{o.requiredCount})" : "";
                    current = $"<color=#E8A33D>></color>  {o.description}{c}";
                    continue;
                }
                lines++;
                bool done = missions.IsDone(o), failed = missions.IsFailed(o);
                string mark = failed ? "<color=#E04A3A>X</color>" : done ? "<color=#5BCC73>+</color>" : "<color=#E8A33D>></color>";
                string count = o.requiredCount > 1 ? $" ({missions.GetProgress(o)}/{o.requiredCount})" : "";
                string text = $"{o.description}{count}{(o.optional ? " <color=#9AA6B0>(optional)</color>" : "")}";
                if (done) text = $"<color=#9AA6B0><s>{text}</s></color>";
                if (failed) text = $"<color=#9AA6B0>{text}</color>";
                sb.AppendLine($"{mark}  {text}");
            }
            objectivesText.text = expanded ? sb.ToString().TrimEnd() : (current ?? "<color=#5BCC73>+</color>  All objectives complete") + "  <color=#9AA6B0><size=80%>[+]</size></color>";
            SizeObjectives(lines);
        }

        void ShowResult(string title, string sub, int stars, Color color)
        {
            if (PauseMenu.IsOpen) PauseMenu.Toggle();
            AccessTerminalUI.Close();
            WeaponDetailsScreen.Close();
            SetControlsVisible(false);
            if (resultPanel) resultPanel.SetActive(true);
            if (resultText) { resultText.text = title; resultText.color = color; }
            if (resultSubText) resultSubText.text = sub;
            if (resultStars != null)
                for (int i = 0; i < resultStars.Length; i++)
                {
                    if (!resultStars[i]) continue;
                    resultStars[i].gameObject.SetActive(stars >= 0);
                    resultStars[i].color = i < stars ? UIKit.Accent : new Color(1, 1, 1, 0.15f);
                }
            Controls.GameInput.ResetAll();
            // Free the mouse so the Retry / Back buttons can be clicked in the Editor.
            if (playerHealth && playerHealth.TryGetComponent<Controls.KeyboardMouseInput>(out var kb)) kb.enabled = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        // ------------------------------------------------------------------ debrief + next mission countdown
        const float NextMissionCountdown = 10f;
        Coroutine countdown;

        /// <summary>
        /// After a win the result card grows into a debrief: what HQ makes of it, the intel you brought back,
        /// and the next mission - which deploys by itself when the countdown runs out (CONTINUE to go now).
        /// </summary>
        void ShowDebrief(MissionDefinition m)
        {
            var card = resultPanel ? resultPanel.transform.Find("Card") as RectTransform : null;
            if (!card) return;
            card.sizeDelta = new Vector2(1180, 960);
            for (int k = 0; k < 3; k++)
            {
                var st = card.Find("Star" + k) as RectTransform;
                if (st) st.anchoredPosition = new Vector2((k - 1) * 140, 250 + (k == 1 ? 20 : 0));
            }
            TMP_Text Text(string name, string text, float size, float y, float h, Color c, FontStyles style = FontStyles.Normal)
            {
                var t = UIKit.Label(card, text, size, new Vector2(0.5f, 0.5f), new Vector2(0, y), new Vector2(1060, h), c, TextAlignmentOptions.Center, style);
                t.name = name;
                t.textWrappingMode = TextWrappingModes.Normal;
                return t;
            }
            Text("Debrief", m.debrief ?? "", 26, 95, 90, UIKit.TextDim);
            Rating(card, missions.LastStats);
            if (m.intelGained != null && m.intelGained.Count > 0)
            {
                Text("IntelHeader", "INTEL ACQUIRED", 22, 30, 34, UIKit.Accent, FontStyles.Bold).characterSpacing = 6;
                var sb = new StringBuilder();
                foreach (var i in m.intelGained)
                    sb.AppendLine(string.IsNullOrEmpty(i.code) ? i.title : $"{i.title}   <color=#E8A33D>CODE {i.code}</color>");
                Text("Intel", sb.ToString().TrimEnd(), 25, -35, 90, UIKit.Text, FontStyles.Bold);
            }

            var next = missions.NextAfter(m);
            bool playable = next != null && missions.GetStatus(next) != MissionStatus.Locked
                            && !string.IsNullOrEmpty(next.sceneName) && Application.CanStreamedLevelBeLoaded(next.sceneName);
            string nextText = next == null ? "CHAPTER COMPLETE"
                : $"NEXT MISSION:  {next.title.ToUpperInvariant()}" + (string.IsNullOrEmpty(next.location) ? "" : $"   <color=#9AA6B0>|  {next.location}</color>");
            Text("Next", nextText, 28, -130, 44, UIKit.Text, FontStyles.Bold).characterSpacing = 3;
            var timer = Text("Countdown", next != null && !playable ? "This level is still being built - coming in a future update." : "", 24, -178, 36, UIKit.TextDim);

            // buttons: RETRY | MAIN MENU | CONTINUE
            var retry = card.Find("BtnRETRY") as RectTransform;
            var menu = card.Find("BtnMAIN MENU") as RectTransform;
            if (retry) retry.anchoredPosition = new Vector2(playable ? -390 : -210, 90);
            if (menu) menu.anchoredPosition = new Vector2(playable ? 0 : 210, 90);
            if (!playable) return;
            var go = UIKit.Button(card, "CONTINUE", () => DeployNext(next), UIKit.Style.Primary, "Icon_Play", 32);
            var grt = (RectTransform)go.transform;
            grt.anchorMin = grt.anchorMax = new Vector2(0.5f, 0);
            grt.anchoredPosition = new Vector2(390, 90);
            grt.sizeDelta = new Vector2(360, 100);
            var bar = UIKit.Rect("CountdownBar", card, new Vector2(0.5f, 0.5f), new Vector2(0, -215), new Vector2(700, 10));
            var fill = UIKit.ProgressBar(bar, UIKit.Accent);
            countdown = StartCoroutine(Countdown(next, timer, fill));
        }

        /// <summary>Grade badge beside the stars and one line of numbers under them.</summary>
        void Rating(RectTransform card, MissionStats st)
        {
            if (st == null) return;
            var col = MissionStats.GradeColor(st.grade);
            var badge = UIKit.Rect("Grade", card, new Vector2(0.5f, 0.5f), new Vector2(-430, 255), new Vector2(150, 150));
            UIKit.Image(badge, new Color(col.r, col.g, col.b, 0.9f), "Ring").raycastTarget = false;
            var letter = UIKit.Label(badge, st.grade, 92, new Vector2(0.5f, 0.5f), new Vector2(0, 4), new Vector2(150, 120),
                                     col, TextAlignmentOptions.Center, FontStyles.Bold);
            letter.raycastTarget = false;
            StartCoroutine(PopIn(badge));
            // score on the other side of the stars, balancing the grade
            var score = UIKit.Label(card, $"<size=22><color=#9AA6B0>SCORE</color></size>\n{st.score}" + (st.newBest ? "\n<size=20><color=#E8A33D>NEW BEST</color></size>" : ""),
                                    64, new Vector2(0.5f, 0.5f), new Vector2(430, 255), new Vector2(240, 170), col, TextAlignmentOptions.Center, FontStyles.Bold);
            score.name = "Score";
            score.characterSpacing = 3;
            score.raycastTarget = false;

            string Clock(float s) => $"{(int)s / 60}:{(int)s % 60:00}";
            string Tick(bool ok) => ok ? "<color=#6FE08A>YES</color>" : "<color=#E06A5A>NO</color>";
            var line = $"TIME {Clock(st.timeSeconds)} <color=#9AA6B0>/ par {Clock(st.parSeconds)}</color>     " +
                       $"ACCURACY {Mathf.RoundToInt(st.Accuracy * 100)}%     HEADSHOTS {st.headshots}     KILLS {st.kills}     TAKEDOWNS {st.takedowns}     " +
                       $"UNDETECTED {Tick(!st.alarm)}";
            var t = UIKit.Label(card, line, 22, new Vector2(0.5f, 0.5f), new Vector2(0, 172), new Vector2(1100, 34),
                                UIKit.Text, TextAlignmentOptions.Center, FontStyles.Bold);
            t.name = "Stats";
            t.characterSpacing = 2;
        }

        static System.Collections.IEnumerator PopIn(RectTransform rt)
        {
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / 0.45f)
            {
                float s = t < 0.7f ? Mathf.Lerp(2.2f, 0.9f, t / 0.7f) : Mathf.Lerp(0.9f, 1f, (t - 0.7f) / 0.3f);
                rt.localScale = Vector3.one * s;
                yield return null;
            }
            rt.localScale = Vector3.one;
        }

        System.Collections.IEnumerator Countdown(MissionDefinition next, TMP_Text label, Image fill)
        {
            for (float left = NextMissionCountdown; left > 0; left -= Time.unscaledDeltaTime)
            {
                label.text = $"Deploying in <color=#E8A33D><b>{Mathf.CeilToInt(left)}</b></color>";
                fill.fillAmount = left / NextMissionCountdown;
                yield return null;
            }
            DeployNext(next);
        }

        void DeployNext(MissionDefinition next)
        {
            if (countdown != null) StopCoroutine(countdown);
            countdown = null;
            if (!missions.StartMission(next)) missions.Abort();
        }

        public void BackToMenuButton()
        {
            if (countdown != null) StopCoroutine(countdown);
            countdown = null;
            missions.Abort();
        }

        public void RetryButton()
        {
            if (countdown != null) StopCoroutine(countdown);
            countdown = null;
            if (missions.LastPlayed == null || !missions.StartMission(missions.LastPlayed)) missions.Abort();
        }
    }
}
