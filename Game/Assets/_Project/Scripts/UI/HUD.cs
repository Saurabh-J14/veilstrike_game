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
            if (!instance) return;
            foreach (Transform child in instance.transform)
            {
                if (child.name.StartsWith("Btn_") || child.name == "Joystick" || child.name == "TouchLookArea"
                    || child.name == "Crosshair" || child.name == "Ammo" || child.name == "AmmoPanel" || child.name == "Minimap")
                    child.gameObject.SetActive(visible);
            }
            if (TouchControlsHUD.Instance) TouchControlsHUD.Instance.SetVisible(visible);
            if (InventoryScreen.Instance) InventoryScreen.Instance.SetVisible(visible);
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
            if (playerHealth) InventoryScreen.Create(playerHealth.GetComponent<Player.PlayerInventory>());
            if (healthBar && healthBar.fillRect) healthFill = healthBar.fillRect.GetComponent<Image>();
            BuildWeaponIcon();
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

        void OnObjectiveProgressed(ObjectiveDefinition o, int n) => RefreshObjectives();
        void OnObjectiveCompleted(ObjectiveDefinition o) => RefreshObjectives();
        void OnAlarm() { if (alarmBanner) alarmBanner.SetActive(true); RefreshObjectives(); }
        void OnMissionCompleted(MissionDefinition m, int stars) => ShowResult("MISSION COMPLETE", m.title, stars, UIKit.Success);
        void OnMissionFailed(MissionDefinition m, string reason) => ShowResult("MISSION FAILED", reason, -1, UIKit.Danger);
        void OnPlayerDied(Health h) => missions.Fail("You were killed.");

        void Update()
        {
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
            ammoText.text = weapons.IsReloading ? "<size=70%>RELOADING</size>" : $"{weapons.Mag}<size=55%><color=#9AA6B0> / {weapons.Reserve}</color></size>";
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
            foreach (var o in missions.Active.objectives)
            {
                bool done = missions.IsDone(o), failed = missions.IsFailed(o);
                string mark = failed ? "<color=#E04A3A>X</color>" : done ? "<color=#5BCC73>+</color>" : "<color=#E8A33D>></color>";
                string count = o.requiredCount > 1 ? $" ({missions.GetProgress(o)}/{o.requiredCount})" : "";
                string text = $"{o.description}{count}{(o.optional ? " <color=#9AA6B0>(optional)</color>" : "")}";
                if (done) text = $"<color=#9AA6B0><s>{text}</s></color>";
                if (failed) text = $"<color=#9AA6B0>{text}</color>";
                sb.AppendLine($"{mark}  {text}");
            }
            objectivesText.text = sb.ToString();
        }

        void ShowResult(string title, string sub, int stars, Color color)
        {
            if (PauseMenu.IsOpen) PauseMenu.Toggle();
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

        public void BackToMenuButton() => missions.Abort();

        public void RetryButton()
        {
            if (missions.LastPlayed == null || !missions.StartMission(missions.LastPlayed)) missions.Abort();
        }
    }
}
