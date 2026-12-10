using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Veilstrike.Combat;
using Veilstrike.Controls;

namespace Veilstrike.UI
{
    /// <summary>
    /// The guns the agent carries, under the ammo counter (top right): one card per weapon with its picture, name and
    /// magazine / spare rounds. The gun in hand is highlighted; tap a card (or press 1-3) to switch to it. When the gun
    /// is holstered the cards dim and a HOLSTERED tag shows - tap one (or press H / fire) to draw.
    /// </summary>
    public class WeaponBar : MonoBehaviour
    {
        const int Slots = PlayerWeapons.MaxWeapons;
        const float W = 178f, H = 82f, Gap = 8f;

        PlayerWeapons weapons;
        readonly Image[] bg = new Image[Slots], frame = new Image[Slots], icon = new Image[Slots];
        readonly TMP_Text[] nameText = new TMP_Text[Slots], ammoText = new TMP_Text[Slots], keyText = new TMP_Text[Slots];
        readonly GameObject[] cards = new GameObject[Slots];
        TMP_Text holsterTag;
        GameObject crosshair;

        public static WeaponBar Create(Transform hudRoot, PlayerWeapons weapons)
        {
            if (!weapons) return null;
            var rt = UIKit.Rect("WeaponBar", hudRoot, new Vector2(1, 1), new Vector2(-24 - (Slots * (W + Gap) - Gap) / 2f, -176),
                                new Vector2(Slots * (W + Gap) - Gap, H));
            var bar = rt.gameObject.AddComponent<WeaponBar>();
            bar.weapons = weapons;
            bar.Build(rt);
            var cross = hudRoot.Find("Crosshair");
            if (cross) bar.crosshair = cross.gameObject;
            return bar;
        }

        void Build(RectTransform root)
        {
            bool touch = Application.isMobilePlatform;
            for (int i = 0; i < Slots; i++)
            {
                int slot = i;
                float x = -root.sizeDelta.x / 2f + W / 2f + i * (W + Gap);
                var card = UIKit.Rect($"Slot{i + 1}", root, new Vector2(0.5f, 0.5f), new Vector2(x, 0), new Vector2(W, H));
                cards[i] = card.gameObject;
                bg[i] = UIKit.Image(card, new Color(0.04f, 0.06f, 0.08f, 0.62f), "Panel", raycast: true);
                bg[i].type = Image.Type.Sliced;
                bg[i].pixelsPerUnitMultiplier = 2.2f;
                var btn = card.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() => weapons.SelectSlot(slot));

                var fr = UIKit.Stretch(UIKit.Rect("Frame", card));
                frame[i] = UIKit.Image(fr, UIKit.Accent, "Panel");
                frame[i].type = Image.Type.Sliced;
                frame[i].pixelsPerUnitMultiplier = 2.2f;
                frame[i].fillCenter = false;

                var ic = UIKit.Rect("Icon", card, new Vector2(0, 0.5f), new Vector2(52, 6), new Vector2(92, 46));
                icon[i] = UIKit.Image(ic, Color.white, null);
                icon[i].preserveAspect = true;

                nameText[i] = UIKit.Label(card, "", 15, new Vector2(0, 0), new Vector2(W / 2f, 15), new Vector2(W - 16, 20),
                                          UIKit.TextDim, TextAlignmentOptions.Center, FontStyles.Bold);
                ammoText[i] = UIKit.Label(card, "", 24, new Vector2(1, 0.5f), new Vector2(-40, 10), new Vector2(76, 34),
                                          UIKit.Text, TextAlignmentOptions.Right, FontStyles.Bold);
                keyText[i] = UIKit.Label(card, touch ? "" : (i + 1).ToString(), 15, new Vector2(0, 1), new Vector2(14, -13),
                                         new Vector2(20, 20), UIKit.TextDim, TextAlignmentOptions.Center, FontStyles.Bold);
                foreach (var t in new[] { nameText[i], ammoText[i], keyText[i] }) t.raycastTarget = false;
            }
            holsterTag = UIKit.Label(root, touch ? "HOLSTERED  -  TAP A WEAPON TO DRAW" : "HOLSTERED  -  [H] TO DRAW", 17,
                                     new Vector2(0.5f, 0), new Vector2(0, -16), new Vector2(root.sizeDelta.x, 24),
                                     UIKit.Accent, TextAlignmentOptions.Right, FontStyles.Bold);
            holsterTag.raycastTarget = false;
            holsterTag.characterSpacing = 3;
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
                bg[i].color = active ? new Color(0.1f, 0.08f, 0.04f, 0.78f) : new Color(0.04f, 0.06f, 0.08f, holstered ? 0.4f : 0.6f);
                icon[i].sprite = UIKit.Sprite("Weapon_" + def.weaponId);
                icon[i].enabled = icon[i].sprite;
                icon[i].color = new Color(1, 1, 1, active ? 1f : 0.55f);
                nameText[i].text = def.displayName.ToUpperInvariant();
                nameText[i].color = active ? UIKit.Accent : UIKit.TextDim;
                ammoText[i].text = $"{mag}<size=60%><color=#9AA6B0>/{reserve}</color></size>";
                ammoText[i].color = mag == 0 ? UIKit.Danger : active ? UIKit.Text : UIKit.TextDim;
            }
            holsterTag.gameObject.SetActive(holstered);
            if (crosshair) crosshair.SetActive(!holstered);
        }
    }
}
