using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Veilstrike.Combat;

namespace Veilstrike.UI
{
    /// <summary>
    /// ARSENAL (main menu): pick the primary weapon and the sidearm you deploy with.
    /// Left: weapon cards with their side-view picture. Right: the selected weapon large, its stats
    /// (damage, fire rate, range, accuracy, stealth, magazine) and EQUIP. Top: your current loadout.
    /// Weapons can also be found during missions.
    /// </summary>
    public static class ArsenalScreen
    {
        static readonly string[] Blurbs =
        {
            "wpn_pistol_sd", "Quiet sidearm. Guards a few metres away won't hear it. Your best friend for stealth.",
            "wpn_smg", "Compact 9 mm. Very fast fire, easy to control at close range, weak at distance.",
            "wpn_shotgun", "Pump-action 12 gauge. Devastating inside buildings, useless past 30 metres.",
            "wpn_rifle", "Heavy 7.62 rifle with wood furniture. Hits hard, kicks hard, very loud.",
            "wpn_carbine", "Modern 5.56 carbine with rails and a red-dot sight. Accurate, balanced, versatile.",
            "wpn_sniper", "Long marksman rifle with a scope. One shot, one kill - from far away.",
        };

        static string Blurb(string id)
        {
            for (int i = 0; i < Blurbs.Length; i += 2) if (Blurbs[i] == id) return Blurbs[i + 1];
            return "";
        }

        public static void Build(RectTransform s, Action onBack)
        {
            var cat = WeaponCatalog.Instance;
            var back = UIKit.IconButton(s, "Icon_Back", () => onBack(), 90, new Color(1, 1, 1, 0.08f));
            back.gameObject.AddComponent<Controls.BackAction>();   // Android Back presses it
            var brt = (RectTransform)back.transform;
            brt.anchorMin = brt.anchorMax = new Vector2(0, 1);
            brt.anchoredPosition = new Vector2(90, -80);
            UIKit.Label(s, "ARSENAL", 40, new Vector2(0, 1), new Vector2(380, -80), new Vector2(500, 60), UIKit.Text,
                        TextAlignmentOptions.Left, FontStyles.Bold).characterSpacing = 8;
            if (!cat || cat.weapons.Count == 0)
            {
                UIKit.Label(s, "No weapons found. Rebuild the scenes (Veilstrike > Build Starter Scenes).", 30,
                            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1200, 80), UIKit.TextDim, TextAlignmentOptions.Center);
                return;
            }

            var state = new State { cat = cat, root = s };
            state.selected = cat.Get(Loadout.PrimaryId) ?? cat.weapons[0];

            // current loadout strip (top right)
            state.loadoutStrip = UIKit.Rect("Loadout", s, new Vector2(1, 1), new Vector2(-560, -80), new Vector2(960, 110));

            // weapon list (left)
            var listArea = UIKit.Rect("List", s, new Vector2(0, 0.5f), new Vector2(380, -70), new Vector2(640, 820));
            state.list = UIKit.Scroll(listArea, 12, 4);

            // detail (right)
            state.detail = UIKit.Rect("Detail", s, new Vector2(1, 0.5f), new Vector2(-610, -70), new Vector2(1080, 820));
            UIKit.Panel(state.detail);

            Refresh(state);
        }

        class State
        {
            public WeaponCatalog cat;
            public RectTransform root, list, detail, loadoutStrip;
            public WeaponDefinition selected;
        }

        static void Refresh(State st)
        {
            foreach (Transform c in st.list) UnityEngine.Object.Destroy(c.gameObject);
            foreach (Transform c in st.detail) UnityEngine.Object.Destroy(c.gameObject);
            foreach (Transform c in st.loadoutStrip) UnityEngine.Object.Destroy(c.gameObject);

            // ---- loadout strip
            var h = UIKit.HList(st.loadoutStrip, 16);
            h.childAlignment = TextAnchor.MiddleRight;
            LoadoutChip(st.loadoutStrip, "PRIMARY", st.cat.Get(Loadout.PrimaryId));
            LoadoutChip(st.loadoutStrip, "SIDEARM", st.cat.Get(Loadout.SidearmId));

            // ---- list: primaries then sidearms
            Section(st.list, "PRIMARY WEAPONS");
            foreach (var w in st.cat.Primaries) Card(st, w);
            Section(st.list, "SIDEARMS");
            foreach (var w in st.cat.Sidearms) Card(st, w);

            // ---- detail
            var sel = st.selected;
            if (!sel) return;
            bool side = st.cat.IsSidearm(sel);
            UIKit.Label(st.detail, sel.displayName.ToUpper(), 46, new Vector2(0, 1), new Vector2(380, -60), new Vector2(680, 60),
                        UIKit.Text, TextAlignmentOptions.Left, FontStyles.Bold).characterSpacing = 4;
            UIKit.Label(st.detail, side ? "SIDEARM" : "PRIMARY", 22, new Vector2(1, 1), new Vector2(-130, -60), new Vector2(200, 40),
                        UIKit.Accent, TextAlignmentOptions.Right, FontStyles.Bold).characterSpacing = 6;

            var pic = UIKit.Rect("Picture", st.detail, new Vector2(0.5f, 1), new Vector2(0, -250), new Vector2(940, 300));
            UIKit.Image(pic, new Color(1, 1, 1, 0.035f), "Panel");
            var img = UIKit.Rect("Gun", pic, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(880, 280));
            var gi = UIKit.Image(img, Color.white, null);
            gi.sprite = UIKit.Sprite("Weapon_" + sel.weaponId);
            gi.preserveAspect = true;
            gi.enabled = gi.sprite;

            UIKit.Label(st.detail, Blurb(sel.weaponId), 24, new Vector2(0.5f, 1), new Vector2(0, -445), new Vector2(940, 60),
                        UIKit.TextDim, TextAlignmentOptions.Center);

            var stats = UIKit.Rect("Stats", st.detail, new Vector2(0.5f, 0), new Vector2(-10, 235), new Vector2(940, 250));
            UIKit.VList(stats, 10);
            Stat(stats, "DAMAGE", Loadout.Damage(sel), sel.pelletsPerShot > 1 ? $"{sel.damage:0} x{sel.pelletsPerShot}" : $"{sel.damage:0}");
            Stat(stats, "FIRE RATE", Loadout.FireRate(sel), $"{sel.fireRateRpm:0} RPM{(sel.automatic ? "" : "  SEMI")}");
            Stat(stats, "RANGE", Loadout.Range(sel), $"{sel.range:0} M");
            Stat(stats, "ACCURACY", Loadout.Accuracy(sel), "");
            Stat(stats, "STEALTH", Loadout.Stealth(sel), sel.suppressed ? "SUPPRESSED" : "LOUD");
            UIKit.Label(st.detail, $"MAGAZINE  <color=#FFFFFF>{sel.magazineSize}</color>     RELOAD  <color=#FFFFFF>{sel.reloadSeconds:0.0} S</color>",
                        24, new Vector2(0, 0), new Vector2(330, 70), new Vector2(560, 40), UIKit.TextDim, TextAlignmentOptions.Left, FontStyles.Bold);

            bool equipped = side ? Loadout.SidearmId == sel.weaponId : Loadout.PrimaryId == sel.weaponId;
            bool owned = Loadout.IsOwned(sel.weaponId);
            if (!owned)
            {
                var by = Loadout.UnlockedBy(sel.weaponId);
                UIKit.Label(st.detail, by ? $"LOCKED  -  complete  <color=#FFFFFF>{by.title.ToUpper()}</color>  to unlock" : "LOCKED",
                            24, new Vector2(0, 0), new Vector2(330, 30), new Vector2(560, 40), UIKit.Danger, TextAlignmentOptions.Left, FontStyles.Bold);
            }
            var equip = UIKit.Button(st.detail, !owned ? "LOCKED" : equipped ? "EQUIPPED" : "EQUIP", () =>
            {
                if (!Loadout.IsOwned(sel.weaponId)) return;
                if (side) Loadout.SidearmId = sel.weaponId; else Loadout.PrimaryId = sel.weaponId;
                Refresh(st);
            }, equipped || !owned ? UIKit.Style.Ghost : UIKit.Style.Primary, !owned ? "Icon_Lock" : equipped ? "Icon_Star" : "Icon_Weapon", 32);
            var ert = (RectTransform)equip.transform;
            ert.anchorMin = ert.anchorMax = new Vector2(1, 0);
            ert.anchoredPosition = new Vector2(-190, 70);
            ert.sizeDelta = new Vector2(300, 96);
            equip.interactable = !equipped && owned;
        }

        static void Section(RectTransform list, string text)
        {
            var t = UIKit.Label(list, text, 22, UIKit.Accent, TextAlignmentOptions.BottomLeft, FontStyles.Bold);
            t.characterSpacing = 6;
            UIKit.Layout(t, 44);
        }

        static void Card(State st, WeaponDefinition w)
        {
            bool sel = st.selected == w;
            bool equipped = Loadout.PrimaryId == w.weaponId || Loadout.SidearmId == w.weaponId;
            var b = UIKit.Button(st.list, "", () => { st.selected = w; Refresh(st); }, UIKit.Style.Secondary);
            UIKit.Layout(b, 150);
            if (sel) b.targetGraphic.color = new Color(UIKit.Accent.r, UIKit.Accent.g, UIKit.Accent.b, 0.35f);
            var pic = UIKit.Rect("Gun", b.transform, new Vector2(0, 0.5f), new Vector2(170, 0), new Vector2(300, 120));
            var gi = UIKit.Image(pic, Color.white, null);
            gi.sprite = UIKit.Sprite("Weapon_" + w.weaponId);
            gi.preserveAspect = true;
            gi.enabled = gi.sprite;
            UIKit.Label(b.transform, w.displayName.ToUpper(), 26, new Vector2(1, 0.5f), new Vector2(-150, 14), new Vector2(260, 40),
                        UIKit.Text, TextAlignmentOptions.Right, FontStyles.Bold);
            if (equipped)
                UIKit.Label(b.transform, "EQUIPPED", 18, new Vector2(1, 0.5f), new Vector2(-150, -24), new Vector2(260, 30),
                            UIKit.Success, TextAlignmentOptions.Right, FontStyles.Bold).characterSpacing = 4;
            else if (!Loadout.IsOwned(w.weaponId))
            {
                UIKit.Label(b.transform, "LOCKED", 18, new Vector2(1, 0.5f), new Vector2(-150, -24), new Vector2(260, 30),
                            UIKit.Danger, TextAlignmentOptions.Right, FontStyles.Bold).characterSpacing = 4;
                gi.color = new Color(1, 1, 1, 0.3f);   // greyed-out picture
            }
        }

        static void Stat(RectTransform parent, string name, float value, string note)
        {
            var row = UIKit.Rect("Stat_" + name, parent);
            UIKit.Layout(row, 40);
            UIKit.Label(row, name, 22, new Vector2(0, 0.5f), new Vector2(110, 0), new Vector2(220, 36), UIKit.TextDim,
                        TextAlignmentOptions.Left, FontStyles.Bold).characterSpacing = 3;
            var bar = UIKit.Rect("Bar", row, new Vector2(0, 0.5f), new Vector2(475, 0), new Vector2(480, 14));
            UIKit.ProgressBar(bar, UIKit.Accent).fillAmount = Mathf.Max(0.04f, value);
            UIKit.Label(row, note, 20, new Vector2(1, 0.5f), new Vector2(-100, 0), new Vector2(200, 36), UIKit.Text,
                        TextAlignmentOptions.Right, FontStyles.Bold);
        }

        static void LoadoutChip(RectTransform parent, string slot, WeaponDefinition w)
        {
            var chip = UIKit.Rect("Chip_" + slot, parent);
            UIKit.Layout(chip, 110, 440);
            UIKit.Panel(chip, new Color(1, 1, 1, 0.06f), false);
            UIKit.Label(chip, slot, 18, new Vector2(0, 1), new Vector2(80, -22), new Vector2(140, 26), UIKit.Accent,
                        TextAlignmentOptions.Left, FontStyles.Bold).characterSpacing = 4;
            UIKit.Label(chip, w ? w.displayName.ToUpper() : "-", 22, new Vector2(0, 0), new Vector2(110, 26), new Vector2(200, 32),
                        UIKit.Text, TextAlignmentOptions.Left, FontStyles.Bold);
            var pic = UIKit.Rect("Gun", chip, new Vector2(1, 0.5f), new Vector2(-115, 0), new Vector2(210, 90));
            var gi = UIKit.Image(pic, Color.white, null);
            gi.sprite = w ? UIKit.Sprite("Weapon_" + w.weaponId) : null;
            gi.preserveAspect = true;
            gi.enabled = gi.sprite;
        }
    }
}
