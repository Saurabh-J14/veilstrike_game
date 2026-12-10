using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Veilstrike.Combat;

namespace Veilstrike.UI
{
    /// <summary>
    /// Loadout bar, bottom centre: one card per carried gun (white silhouette, name, fire mode, magazine / spare rounds)
    /// with the health bar underneath.
    ///   - The gun in hand has a lit frame. Tap another card (or press 1-3) to switch to it.
    ///   - Tap the gun already in hand to open its details (stats, calibre, attachment slots - WeaponDetailsScreen).
    ///   - Holstered: the cards dim and a HOLSTERED tag shows; tap a card (or press H / fire) to draw.
    /// </summary>
    public class WeaponBar : MonoBehaviour
    {
        const int Slots = PlayerWeapons.MaxWeapons;
        const float W = 220f, H = 80f, Gap = 10f, BarH = 12f, Bottom = 22f;
        static readonly Color CardBg = new Color(0.03f, 0.04f, 0.05f, 0.5f), CardBgOn = new Color(0.12f, 0.1f, 0.06f, 0.72f);
        static readonly Color HealthGood = new Color(0.92f, 0.94f, 0.95f), HealthMid = new Color(0.95f, 0.66f, 0.2f), HealthLow = new Color(0.9f, 0.16f, 0.12f);

        PlayerWeapons weapons;
        Health health;
        readonly Image[] bg = new Image[Slots], frame = new Image[Slots], icon = new Image[Slots], tab = new Image[Slots];
        readonly TMP_Text[] nameText = new TMP_Text[Slots], ammoText = new TMP_Text[Slots], modeText = new TMP_Text[Slots], keyText = new TMP_Text[Slots];
        readonly GameObject[] cards = new GameObject[Slots];
        TMP_Text holsterTag, hpText;
        Image hpFill, hpLag;
        GameObject crosshair;
        float lagValue = 1f;

        public static float RowWidth => Slots * (W + Gap) - Gap;
        /// <summary>Top edge of the bar (reference pixels from the bottom of the screen) - other HUD bits sit above it.</summary>
        public static float TopEdge => Bottom + BarH + 10f + H;

        public static WeaponBar Create(Transform hudRoot, PlayerWeapons weapons)
        {
            if (!weapons) return null;
            var rt = UIKit.Rect("WeaponBar", hudRoot, new Vector2(0.5f, 0), new Vector2(0, Bottom + (BarH + 10f + H) / 2f),
                                new Vector2(RowWidth, BarH + 10f + H));
            var bar = rt.gameObject.AddComponent<WeaponBar>();
            bar.weapons = weapons;
            bar.health = weapons.GetComponent<Health>();
            bar.Build(rt);
            var cross = hudRoot.Find("Crosshair");
            if (cross) bar.crosshair = cross.gameObject;
            return bar;
        }

        void Build(RectTransform root)
        {
            bool touch = Application.isMobilePlatform;
            float cardY = root.sizeDelta.y / 2f - H / 2f;
            for (int i = 0; i < Slots; i++)
            {
                int slot = i;
                float x = -RowWidth / 2f + W / 2f + i * (W + Gap);
                var card = UIKit.Rect($"Slot{i + 1}", root, new Vector2(0.5f, 0.5f), new Vector2(x, cardY), new Vector2(W, H));
                cards[i] = card.gameObject;
                bg[i] = UIKit.Image(card, CardBg, "Panel", raycast: true);
                bg[i].type = Image.Type.Sliced;
                bg[i].pixelsPerUnitMultiplier = 2.6f;
                var btn = card.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() => Tapped(slot));
                card.gameObject.AddComponent<PressScale>();

                var fr = UIKit.Stretch(UIKit.Rect("Frame", card));
                frame[i] = UIKit.Image(fr, UIKit.Accent, "Panel");
                frame[i].type = Image.Type.Sliced;
                frame[i].pixelsPerUnitMultiplier = 2.6f;
                frame[i].fillCenter = false;
                // little lit tab on top of the selected card
                var tb = UIKit.Rect("Tab", card, new Vector2(0.5f, 1), new Vector2(0, 2), new Vector2(46, 4));
                tab[i] = UIKit.Image(tb, UIKit.Accent, null);

                var ic = UIKit.Rect("Silhouette", card, new Vector2(0.5f, 0.5f), new Vector2(-18, 2), new Vector2(150, 50));
                icon[i] = UIKit.Image(ic, Color.white, null);
                icon[i].preserveAspect = true;

                nameText[i] = UIKit.Label(card, "", 13, new Vector2(0, 1), new Vector2(W / 2f, -11), new Vector2(W - 20, 16),
                                          UIKit.TextDim, TextAlignmentOptions.Left, FontStyles.Bold);
                modeText[i] = UIKit.Label(card, "", 11, new Vector2(1, 1), new Vector2(-30, -11), new Vector2(50, 16),
                                          UIKit.TextDim, TextAlignmentOptions.Right, FontStyles.Bold);
                ammoText[i] = UIKit.Label(card, "", 22, new Vector2(1, 0), new Vector2(-46, 15), new Vector2(84, 28),
                                          UIKit.Text, TextAlignmentOptions.Right, FontStyles.Bold);
                keyText[i] = UIKit.Label(card, touch ? "" : (i + 1).ToString(), 13, new Vector2(0, 0), new Vector2(13, 12),
                                         new Vector2(18, 18), UIKit.TextDim, TextAlignmentOptions.Center, FontStyles.Bold);
                foreach (var t in new[] { nameText[i], ammoText[i], keyText[i], modeText[i] })
                {
                    t.raycastTarget = false;
                    t.outlineWidth = 0.15f;
                    t.outlineColor = new Color32(0, 0, 0, 160);
                }
            }

            // health bar across the bottom of the cards
            var hb = UIKit.Rect("Health", root, new Vector2(0.5f, 0), new Vector2(0, BarH / 2f), new Vector2(RowWidth, BarH));
            UIKit.Image(hb, new Color(0, 0, 0, 0.55f), null);
            var lag = UIKit.Stretch(UIKit.Rect("Lag", hb));
            hpLag = UIKit.Image(lag, new Color(0.9f, 0.2f, 0.15f, 0.85f), null);
            hpLag.type = Image.Type.Filled;
            hpLag.fillMethod = Image.FillMethod.Horizontal;
            hpLag.sprite = UIKit.Sprite("Panel");
            var fill = UIKit.Stretch(UIKit.Rect("Fill", hb));
            hpFill = UIKit.Image(fill, HealthGood, null);
            hpFill.type = Image.Type.Filled;
            hpFill.fillMethod = Image.FillMethod.Horizontal;
            hpFill.sprite = UIKit.Sprite("Panel");
            hpText = UIKit.Label(root, "", 14, new Vector2(0, 0), new Vector2(-30, BarH / 2f), new Vector2(50, 20),
                                 UIKit.Text, TextAlignmentOptions.Right, FontStyles.Bold);
            hpText.raycastTarget = false;

            holsterTag = UIKit.Label(root, Application.isMobilePlatform ? "HOLSTERED  -  TAP A WEAPON TO DRAW" : "HOLSTERED  -  [H] TO DRAW", 16,
                                     new Vector2(0.5f, 1), new Vector2(0, 14), new Vector2(RowWidth, 22),
                                     UIKit.Accent, TextAlignmentOptions.Center, FontStyles.Bold);
            holsterTag.raycastTarget = false;
            holsterTag.characterSpacing = 3;
        }

        void Tapped(int slot)
        {
            if (slot == weapons.CurrentIndex && !weapons.Holstered) WeaponDetailsScreen.Open(weapons, slot);
            else weapons.SelectSlot(slot);
        }

        void Start()
        {
            weapons.AmmoChanged += Refresh;
            weapons.WeaponChanged += Refresh;
            Refresh();
        }

        void OnDestroy()
        {
            if (!weapons) return;
            weapons.AmmoChanged -= Refresh;
            weapons.WeaponChanged -= Refresh;
        }

        void Update()
        {
            if (!health) return;
            float hp = Mathf.Clamp01(health.Current / health.Max);
            hpFill.fillAmount = hp;
            // the red "lost" part drains after the white bar, so a hit reads clearly
            lagValue = hp > lagValue ? hp : Mathf.MoveTowards(lagValue, hp, Time.deltaTime * 0.35f);
            hpLag.fillAmount = lagValue;
            var c = hp > 0.6f ? HealthGood : hp > 0.3f ? Color.Lerp(HealthLow, HealthMid, (hp - 0.3f) / 0.3f) : HealthLow;
            if (hp < 0.2f) c = Color.Lerp(c, Color.white, 0.35f * (0.5f + 0.5f * Mathf.Sin(Time.time * 12f)));
            hpFill.color = c;
            hpText.text = Mathf.CeilToInt(health.Current).ToString();
        }

        void Refresh()
        {
            if (!weapons) return;
            bool holstered = weapons.Holstered;
            for (int i = 0; i < Slots; i++)
            {
                bool has = i < weapons.WeaponCount;
                cards[i].SetActive(has);
                if (!has) continue;
                weapons.GetSlot(i, out var def, out int mag, out int reserve, out bool selected);
                bool active = selected && !holstered;
                frame[i].enabled = active;
                tab[i].enabled = active;
                bg[i].color = active ? CardBgOn : new Color(CardBg.r, CardBg.g, CardBg.b, holstered ? 0.32f : CardBg.a);
                icon[i].sprite = UIKit.Sprite("WeaponSil_" + def.weaponId) ?? UIKit.Sprite("Weapon_" + def.weaponId);
                icon[i].enabled = icon[i].sprite;
                icon[i].color = new Color(1, 1, 1, active ? 1f : 0.5f);
                nameText[i].text = def.displayName.ToUpperInvariant();
                nameText[i].color = active ? UIKit.Accent : UIKit.TextDim;
                modeText[i].text = def.FireMode;
                bool empty = mag == 0 && reserve == 0;
                ammoText[i].text = $"{mag}<size=62%><color=#9AA6B0>/{reserve}</color></size>";
                ammoText[i].color = empty ? UIKit.Danger : mag == 0 ? HealthMid : active ? UIKit.Text : UIKit.TextDim;
            }
            holsterTag.gameObject.SetActive(holstered);
            if (crosshair) crosshair.SetActive(!holstered);
        }
    }
}
