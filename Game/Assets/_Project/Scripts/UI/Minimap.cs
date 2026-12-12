using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Veilstrike.AI;
using Veilstrike.Combat;
using Veilstrike.Core;
using Veilstrike.Missions;
using Veilstrike.World;

namespace Veilstrike.UI
{
    /// <summary>
    /// Map markers shared by the minimap and the full map: player, guards, pickups, objectives, helipad.
    /// </summary>
    public static class MapMarkers
    {
        public struct Marker
        {
            public Vector3 position;
            public string icon;
            public Color color;
            public float size;       // reference pixels on the minimap
            public float rotation;   // degrees, world yaw (only the player arrow uses it)
            public bool rotates;
        }

        public static readonly Color GuardCalm = new Color(0.9f, 0.25f, 0.2f, 0.85f);
        public static readonly Color GuardSuspicious = new Color(1f, 0.85f, 0.2f);
        public static readonly Color GuardCombat = new Color(1f, 0.12f, 0.08f);
        public static readonly Color WeaponColor = new Color(0.95f, 0.7f, 0.25f);
        public static readonly Color HealthColor = new Color(0.35f, 0.9f, 0.45f);
        public static readonly Color ObjectiveColor = new Color(1f, 0.85f, 0.25f);

        static EnemyAI[] guards;
        static ObjectiveTrigger[] objectives;
        static MapData cachedFor;

        static void Cache()
        {
            // re-scan once per level (the MapData object is new in every mission scene)
            if (guards != null && cachedFor == MapData.Current) return;
            cachedFor = MapData.Current;
            guards = Object.FindObjectsByType<EnemyAI>(FindObjectsSortMode.None);
            objectives = Object.FindObjectsByType<ObjectiveTrigger>(FindObjectsSortMode.None);
        }

        /// <summary>Collect markers. guardRange: only guards closer than this to the player (0 = all).</summary>
        public static void Collect(List<Marker> into, Transform player, float guardRange)
        {
            into.Clear();
            Cache();
            Services.TryGet<MissionManager>(out var mm);

            foreach (var o in objectives)
            {
                if (!o) continue;
                var def = mm?.Active?.objectives.FirstOrDefault(x => x.objectiveId == o.objectiveId);
                if (def == null || mm.IsDone(def) || mm.IsFailed(def)) continue;
                bool extract = o.type == ObjectiveType.Extract;
                bool ready = !extract || mm.CanExtract(o.objectiveId);
                into.Add(new Marker
                {
                    position = o.transform.position,
                    icon = extract ? "Icon_Helipad" : "Icon_Objective",
                    color = extract ? (ready ? UIKit.Success : new Color(0.5f, 0.75f, 0.55f, 0.6f)) : ObjectiveColor,
                    size = extract ? 40 : 36,
                });
            }

            foreach (var p in Pickup.All)
            {
                if (!p) continue;
                into.Add(new Marker
                {
                    position = p.Position,
                    icon = p.kind switch
                    {
                        PickupKind.Health => "Icon_Medkit",
                        PickupKind.Ammo => "Icon_Ammo",
                        PickupKind.Item => ItemInfo.Icon(p.item),
                        PickupKind.Gear => GearInfo.Icon(p.gear),
                        _ => "Icon_Weapon",
                    },
                    color = p.kind == PickupKind.Gear ? GearInfo.LevelColor(p.gearLevel)
                          : p.kind == PickupKind.Health || p.kind == PickupKind.Item ? HealthColor : WeaponColor,
                    size = 30,
                });
            }

            foreach (var g in guards)
            {
                if (!g || g.State == GuardState.Dead) continue;
                if (guardRange > 0 && player && (g.transform.position - player.position).sqrMagnitude > guardRange * guardRange
                    && g.State != GuardState.Combat && !g.Tagged) continue;   // tagged guards show at any range
                var c = g.State == GuardState.Combat ? GuardCombat
                      : g.State == GuardState.Patrol ? GuardCalm : GuardSuspicious;
                if (g.Tagged) into.Add(new Marker { position = g.transform.position, icon = "Ring", color = new Color(1f, 0.2f, 0.15f, 0.8f), size = 40 });
                into.Add(new Marker
                {
                    position = g.transform.position, icon = "Icon_Arrow", color = c, size = 26,
                    rotation = g.transform.eulerAngles.y, rotates = true,
                });
            }

            // where the hunting guards last saw you (they search around it)
            if (EnemyAI.AnyHunting && Time.time - EnemyAI.HuntSeenAt > 1.2f)
                into.Add(new Marker { position = EnemyAI.HuntLastSeen, icon = "Icon_Eye", color = new Color(1f, 0.82f, 0.3f, 0.9f), size = 30 });

            if (player)
                into.Add(new Marker
                {
                    position = player.position, icon = "Icon_Arrow", color = Color.white, size = 34,
                    rotation = player.eulerAngles.y, rotates = true,
                });
        }
    }

    /// <summary>
    /// Round minimap (top-right, under the ammo panel). Rotates with the player so "up" is where you face.
    /// Shows guards near you (all guards that are hunting you), pickups and objectives. Tap it for the full map.
    /// </summary>
    public class Minimap : MonoBehaviour, IPointerClickHandler
    {
        [SerializeField] float size = 260f;
        [SerializeField] float metresAcross = 70f;   // zoom: how much of the world fits in the circle
        [SerializeField] float guardRange = 35f;

        RectTransform rotor, content, iconRoot;
        RawImage mapImage;
        readonly List<MapMarkers.Marker> markers = new List<MapMarkers.Marker>();
        readonly List<Image> icons = new List<Image>();
        Transform player;
        MapData map;
        float ppm;

        public static void Create(Transform hudRoot)
        {
            var rt = UIKit.Rect("Minimap", hudRoot, new Vector2(0, 1), new Vector2(180, -480), new Vector2(260, 260));
            rt.gameObject.AddComponent<Minimap>();
        }

        void Start()
        {
            map = MapData.Current;
            var p = GameObject.FindGameObjectWithTag("Player");
            player = p ? p.transform : null;
            if (!map || !player) { gameObject.SetActive(false); return; }

            var root = (RectTransform)transform;
            root.sizeDelta = new Vector2(size, size);
            // frame
            var frame = UIKit.Stretch(UIKit.Rect("Frame", root, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero), -8, -8, -8, -8);
            UIKit.Image(frame, new Color(0.03f, 0.05f, 0.07f, 0.85f), "Circle", true);
            // masked area
            var mask = UIKit.Stretch(UIKit.Rect("Mask", root));
            var mimg = UIKit.Image(mask, Color.white, "Circle", true);
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            rotor = UIKit.Rect("Rotor", mask, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            content = UIKit.Rect("Content", rotor, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            ppm = size / metresAcross;

            var imgRt = UIKit.Rect("Map", content, new Vector2(0.5f, 0.5f), Vector2.zero, map.worldSize * ppm);
            imgRt.pivot = Vector2.zero;
            imgRt.anchoredPosition = map.worldMin * ppm;
            mapImage = imgRt.gameObject.AddComponent<RawImage>();
            mapImage.texture = map.mapTexture;
            mapImage.color = new Color(0.75f, 0.85f, 0.8f, 0.95f);
            mapImage.raycastTarget = false;
            iconRoot = UIKit.Rect("Icons", content, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            // ring + north marker + map hint
            var ring = UIKit.Stretch(UIKit.Rect("Ring", root));
            UIKit.Image(ring, new Color(1, 1, 1, 0.35f), "Ring");
            var hint = UIKit.Rect("MapIcon", root, new Vector2(1, 0), new Vector2(-24, 24), new Vector2(64, 64));
            UIKit.Image(hint, new Color(0.03f, 0.05f, 0.07f, 0.9f), "Circle");
            var hi = UIKit.Rect("Glyph", hint, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(36, 36));
            UIKit.Image(hi, UIKit.Accent, "Icon_Map");
        }

        void LateUpdate()
        {
            if (!player || !map) return;
            float yaw = player.eulerAngles.y;
            rotor.localRotation = Quaternion.Euler(0, 0, yaw);
            content.anchoredPosition = -new Vector2(player.position.x, player.position.z) * ppm;

            MapMarkers.Collect(markers, player, guardRange);
            while (icons.Count < markers.Count)
            {
                var r = UIKit.Rect("Marker", iconRoot, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * 30);
                icons.Add(UIKit.Image(r, Color.white, "Icon_Dot"));
            }
            float half = size * 0.5f - 14f;
            for (int i = 0; i < icons.Count; i++)
            {
                bool on = i < markers.Count;
                icons[i].gameObject.SetActive(on);
                if (!on) continue;
                var m = markers[i];
                var img = icons[i];
                img.sprite = UIKit.Sprite(m.icon);
                img.color = m.color;
                var rt = img.rectTransform;
                rt.sizeDelta = Vector2.one * m.size;
                Vector2 local = new Vector2(m.position.x, m.position.z) * ppm;
                // objectives / helipad stick to the rim when off the minimap so you always know the direction
                if (m.icon == "Icon_Objective" || m.icon == "Icon_Helipad")
                {
                    var rel = local - new Vector2(player.position.x, player.position.z) * ppm;
                    if (rel.magnitude > half) local = new Vector2(player.position.x, player.position.z) * ppm + rel.normalized * half;
                }
                rt.anchoredPosition = local;
                // keep icons upright on screen; arrows point where that character faces
                rt.localRotation = Quaternion.Euler(0, 0, m.rotates ? -m.rotation : -yaw);
            }
        }

        public void OnPointerClick(PointerEventData e) => FullMap.Open();
    }

    /// <summary>Full-screen tactical map: whole area, every guard, pickups, objectives, legend.</summary>
    public class FullMap : MonoBehaviour
    {
        static FullMap instance;
        RectTransform iconRoot;
        readonly List<MapMarkers.Marker> markers = new List<MapMarkers.Marker>();
        readonly List<Image> icons = new List<Image>();
        Transform player;
        MapData map;
        float mapPx = 900f;

        public static void Open()
        {
            if (instance || !MapData.Current) return;
            var canvas = UIKit.Canvas("FullMap", 120);
            instance = canvas.gameObject.AddComponent<FullMap>();
            instance.Build();
        }

        void Build()
        {
            map = MapData.Current;
            var p = GameObject.FindGameObjectWithTag("Player");
            player = p ? p.transform : null;
            var root = (RectTransform)transform;
            var dim = UIKit.Stretch(UIKit.Rect("Dim", root));
            UIKit.Image(dim, new Color(0.01f, 0.02f, 0.03f, 0.88f), null, true);

            var title = UIKit.Label(root, (map.areaName ?? "MAP").ToUpper(), 40, new Vector2(0.5f, 1), new Vector2(-300, -60),
                                    new Vector2(900, 60), UIKit.Text, TextAlignmentOptions.Left, FontStyles.Bold);
            title.characterSpacing = 8;
            var close = UIKit.IconButton(root, "Icon_Back", Close, 90, new Color(1, 1, 1, 0.08f));
            close.gameObject.AddComponent<Controls.BackAction>();   // Android Back presses it
            var crt = (RectTransform)close.transform;
            crt.anchorMin = crt.anchorMax = new Vector2(0, 1);
            crt.anchoredPosition = new Vector2(80, -70);

            float aspect = map.worldSize.x / map.worldSize.y;
            var frame = UIKit.Rect("MapFrame", root, new Vector2(0.5f, 0.5f), new Vector2(-170, -40),
                                   new Vector2(mapPx * aspect + 16, mapPx + 16));
            UIKit.Panel(frame, new Color(0.08f, 0.1f, 0.12f, 1f));
            var img = UIKit.Rect("Map", frame, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(mapPx * aspect, mapPx));
            var raw = img.gameObject.AddComponent<RawImage>();
            raw.texture = map.mapTexture;
            raw.color = new Color(0.8f, 0.9f, 0.85f, 1f);
            iconRoot = UIKit.Rect("Icons", img, Vector2.zero, Vector2.zero, Vector2.zero);
            iconRoot.anchorMin = Vector2.zero; iconRoot.anchorMax = Vector2.zero;

            // legend
            var legend = UIKit.Rect("Legend", root, new Vector2(1, 0.5f), new Vector2(-260, -40), new Vector2(440, 680));
            UIKit.Panel(legend);
            var list = UIKit.Stretch(UIKit.Rect("List", legend), 30, 30, 30, 30);
            UIKit.VList(list, 14);
            UIKit.Header(list, "Legend");
            Legend(list, "Icon_Arrow", Color.white, "You");
            Legend(list, "Icon_Arrow", MapMarkers.GuardCalm, "Guard (unaware)");
            Legend(list, "Icon_Arrow", MapMarkers.GuardSuspicious, "Guard (suspicious)");
            Legend(list, "Icon_Arrow", MapMarkers.GuardCombat, "Guard (hunting you)");
            Legend(list, "Icon_Objective", MapMarkers.ObjectiveColor, "Objective");
            Legend(list, "Icon_Helipad", UIKit.Success, "Extraction");
            Legend(list, "Icon_Weapon", MapMarkers.WeaponColor, "Weapon / ammo");
            Legend(list, "Icon_Medkit", MapMarkers.HealthColor, "Medkit / bandage");
            Legend(list, "Icon_Vest", Combat.GearInfo.LevelColor(2), "Gear (grey/blue/purple = Lv.1/2/3)");
        }

        static void Legend(Transform list, string icon, Color c, string text)
        {
            var row = UIKit.Rect("Row", list);
            UIKit.Layout(row, 48);
            var ic = UIKit.Rect("Icon", row, new Vector2(0, 0.5f), new Vector2(24, 0), new Vector2(38, 38));
            UIKit.Image(ic, c, icon);
            var t = UIKit.Label(row, text, 26, UIKit.Text);
            UIKit.Stretch(t.rectTransform, 64, 0, 0, 0);
        }

        void LateUpdate()
        {
            if (!map) return;
            MapMarkers.Collect(markers, player, 0f);
            float aspect = map.worldSize.x / map.worldSize.y;
            var px = new Vector2(mapPx * aspect, mapPx);
            while (icons.Count < markers.Count)
            {
                var r = UIKit.Rect("Marker", iconRoot, Vector2.zero, Vector2.zero, Vector2.one * 30);
                icons.Add(UIKit.Image(r, Color.white, "Icon_Dot"));
            }
            for (int i = 0; i < icons.Count; i++)
            {
                bool on = i < markers.Count;
                icons[i].gameObject.SetActive(on);
                if (!on) continue;
                var m = markers[i];
                icons[i].sprite = UIKit.Sprite(m.icon);
                icons[i].color = m.color;
                var rt = icons[i].rectTransform;
                rt.sizeDelta = Vector2.one * m.size * 1.15f;
                rt.anchoredPosition = Vector2.Scale(map.ToUV(m.position), px);
                rt.localRotation = Quaternion.Euler(0, 0, m.rotates ? -m.rotation : 0);
            }
        }

        void Close()
        {
            instance = null;
            Destroy(gameObject);
        }

        void OnDestroy() { if (instance == this) instance = null; }
    }
}
