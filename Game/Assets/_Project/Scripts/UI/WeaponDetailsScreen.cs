using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Veilstrike.Combat;
using Veilstrike.Controls;

namespace Veilstrike.UI
{
    /// <summary>
    /// Details of one carried gun: picture, class and calibre, ammo, stat bars (damage, fire rate, range, accuracy,
    /// stability, reload), a short description and its attachment slots (scope, muzzle, grip, magazine, stock - fitted
    /// parts are shown, empty slots say so). Opened by tapping the gun in hand on the loadout bar, or a gun in the bag.
    /// Like the bag, the game keeps running behind it.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class WeaponDetailsScreen : MonoBehaviour
    {
        public static bool IsOpen => instance && instance.gameObject.activeSelf;
        static WeaponDetailsScreen instance;

        public static void Open(PlayerWeapons weapons, int slot)
        {
            if (!weapons || slot >= weapons.WeaponCount || PauseMenu.IsOpen) return;
            if (instance) Destroy(instance.gameObject);
            var canvas = UIKit.Canvas("WeaponDetailsUI", 23);
            instance = canvas.gameObject.AddComponent<WeaponDetailsScreen>();
            weapons.GetSlot(slot, out var def, out int mag, out int reserve, out bool selected);
            instance.Build(def, mag, reserve, selected);
            GameInput.ResetAll();
            if (TouchControlsHUD.Instance) TouchControlsHUD.Instance.SetVisible(false);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public static void Close()
        {
            if (!instance) return;
            Destroy(instance.gameObject);
            instance = null;
            if (TouchControlsHUD.Instance && !InventoryScreen.IsOpen) TouchControlsHUD.Instance.SetVisible(true);
        }

        void Update()
        {
            if (GameInput.ConsumeInventory()) Close();
            GameInput.ResetAll();   // no moving / firing while reading the card
        }

        void Build(WeaponDefinition d, int mag, int reserve, bool selected)
        {
            var root = (RectTransform)transform;
            var dim = UIKit.Image(UIKit.Stretch(UIKit.Rect("Dim", root)), new Color(0, 0, 0, 0.6f), null, true);
            dim.gameObject.AddComponent<Button>().onClick.AddListener(Close);

            var panel = UIKit.Rect("Panel", root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400, 800));
            UIKit.Panel(panel, new Color(0.06f, 0.08f, 0.1f, 0.97f));
            var close = UIKit.IconButton(panel, "Icon_Back", Close, 80, new Color(1, 1, 1, 0.08f));
            close.gameObject.AddComponent<Controls.BackAction>();   // Android Back presses it
            var crt = (RectTransform)close.transform;
            crt.anchorMin = crt.anchorMax = new Vector2(1, 1);
            crt.anchoredPosition = new Vector2(-56, -52);

            // title block
            UIKit.Label(panel, d.displayName.ToUpperInvariant(), 40, new Vector2(0, 1), new Vector2(380, -56), new Vector2(680, 50),
                        UIKit.Accent, TextAlignmentOptions.Left, FontStyles.Bold).characterSpacing = 3;
            UIKit.Label(panel, $"{d.ClassName.ToUpperInvariant()}   <color=#FFFFFF>{d.caliber}</color>   {d.FireMode}" +
                               (selected ? "   <color=#5BCB73>EQUIPPED</color>" : ""),
                        22, new Vector2(0, 1), new Vector2(380, -100), new Vector2(680, 30), UIKit.TextDim, TextAlignmentOptions.Left, FontStyles.Bold);

            // picture
            var picBg = UIKit.Rect("PictureBg", panel, new Vector2(0, 1), new Vector2(380, -290), new Vector2(680, 300));
            UIKit.Panel(picBg, new Color(1, 1, 1, 0.04f), false);
            var pic = UIKit.Rect("Picture", picBg, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640, 260));
            var img = UIKit.Image(pic, Color.white, "Weapon_" + d.weaponId);
            img.preserveAspect = true;
            UIKit.Label(picBg, $"{mag}<size=60%><color=#9AA6B0> / {reserve}  ROUNDS</color></size>", 34, new Vector2(1, 0),
                        new Vector2(-170, 30), new Vector2(320, 44), UIKit.Text, TextAlignmentOptions.Right, FontStyles.Bold);

            // description
            UIKit.Label(panel, d.description, 21, new Vector2(0, 1), new Vector2(380, -490), new Vector2(680, 80), UIKit.TextDim,
                        TextAlignmentOptions.TopLeft);

            // stats
            var stats = UIKit.Rect("Stats", panel, new Vector2(1, 1), new Vector2(-330, -300), new Vector2(560, 380));
            float y = 160;
            float dmgShown = d.damage * Mathf.Max(1, d.pelletsPerShot);
            StatRow(stats, "DAMAGE", dmgShown / 120f, d.pelletsPerShot > 1 ? $"{d.damage:0} x{d.pelletsPerShot}" : $"{d.damage:0}", ref y);
            StatRow(stats, "FIRE RATE", d.fireRateRpm / 1000f, $"{d.fireRateRpm:0} RPM", ref y);
            StatRow(stats, "RANGE", d.range / 400f, $"{d.range:0} m", ref y);
            StatRow(stats, "ACCURACY", 1f - Mathf.Clamp01(d.aimSpread / 3.5f), d.aimSpread <= 0.1f ? "PINPOINT" : $"{d.aimSpread:0.0}°", ref y);
            StatRow(stats, "STABILITY", 1f - Mathf.Clamp01(d.hipSpread / 6f), $"{d.hipSpread:0.0}°", ref y);
            StatRow(stats, "RELOAD", 1f - Mathf.Clamp01((d.reloadSeconds - 1f) / 3f), $"{d.reloadSeconds:0.0} s", ref y);
            StatRow(stats, "MAGAZINE", d.magazineSize / 40f, $"{d.magazineSize}", ref y);
            UIKit.Label(stats, "Hits: head x2  -  chest x1  -  arms x0.9  -  legs x0.8", 17, new Vector2(0.5f, 0), new Vector2(0, -6),
                        new Vector2(560, 24), UIKit.TextDim, TextAlignmentOptions.Left);

            // attachments
            UIKit.Label(panel, "ATTACHMENTS", 22, new Vector2(0, 0), new Vector2(240, 190), new Vector2(400, 30), UIKit.Accent,
                        TextAlignmentOptions.Left, FontStyles.Bold).characterSpacing = 5;
            var slots = AttachmentInfo.For(d);
            for (int i = 0; i < slots.Length; i++)
            {
                var (slotName, fitted) = slots[i];
                var tile = UIKit.Rect("Slot_" + slotName, panel, new Vector2(0, 0), new Vector2(130 + i * 230, 100), new Vector2(210, 130));
                bool none = fitted == null;
                bool na = fitted == "-";
                UIKit.Panel(tile, !none && !na ? new Color(UIKit.Accent.r, UIKit.Accent.g, UIKit.Accent.b, 0.18f) : new Color(1, 1, 1, 0.05f), false);
                UIKit.Label(tile, slotName.ToUpperInvariant(), 17, new Vector2(0.5f, 1), new Vector2(0, -20), new Vector2(190, 24),
                            UIKit.TextDim, TextAlignmentOptions.Center, FontStyles.Bold);
                UIKit.Label(tile, na ? "N/A" : none ? "EMPTY" : fitted.ToUpperInvariant(), 20, new Vector2(0.5f, 0.5f), new Vector2(0, -12),
                            new Vector2(190, 50), na || none ? new Color(1, 1, 1, 0.3f) : UIKit.Text, TextAlignmentOptions.Center, FontStyles.Bold);
            }
        }

        static void StatRow(RectTransform parent, string label, float value, string text, ref float y)
        {
            UIKit.Label(parent, label, 19, new Vector2(0, 0.5f), new Vector2(75, y), new Vector2(150, 28), UIKit.TextDim,
                        TextAlignmentOptions.Left, FontStyles.Bold);
            var bar = UIKit.Rect("Bar_" + label, parent, new Vector2(0, 0.5f), new Vector2(305, y), new Vector2(250, 10));
            var f = UIKit.ProgressBar(bar, Color.Lerp(UIKit.TextDim, UIKit.Accent, value));
            f.fillAmount = Mathf.Clamp01(value);
            UIKit.Label(parent, text, 19, new Vector2(1, 0.5f), new Vector2(-60, y), new Vector2(120, 28), UIKit.Text,
                        TextAlignmentOptions.Right, FontStyles.Bold);
            y -= 46;
        }
    }

    /// <summary>
    /// Attachment slots and what each gun has fitted from the factory. Loose attachments to find and swap come later;
    /// for now a slot is fitted, empty, or "-" when that gun can't take one.
    /// </summary>
    public static class AttachmentInfo
    {
        public static readonly string[] SlotNames = { "Scope", "Muzzle", "Grip", "Magazine", "Stock" };

        public static (string slot, string fitted)[] For(WeaponDefinition d)
        {
            string scope = d.aimFov <= 20 ? "Fixed scope" : d.weaponId == "wpn_carbine" ? "Red dot" : null;
            string muzzle = d.suppressed ? "Suppressor" : d.weaponClass == WeaponClass.Shotgun ? null : d.weaponId == "wpn_rifle" ? "Muzzle brake" : null;
            string grip = d.weaponClass == WeaponClass.Pistol || d.weaponClass == WeaponClass.Shotgun ? "-" : d.weaponId == "wpn_carbine" ? "Vertical grip" : null;
            string magazine = d.magazineSize > 0 ? $"Standard {d.magazineSize}" : null;
            string stock = d.weaponClass == WeaponClass.Pistol ? "-" : d.weaponClass == WeaponClass.SMG ? "Retractable" : "Fixed";
            if (d.weaponClass == WeaponClass.Pistol && scope == null) scope = "-";
            return new[] { ("Scope", scope), ("Muzzle", muzzle), ("Grip", grip), ("Magazine", magazine), ("Stock", stock) };
        }
    }
}
