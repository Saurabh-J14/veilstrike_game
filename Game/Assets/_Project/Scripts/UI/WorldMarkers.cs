using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Veilstrike.AI;

namespace Veilstrike.UI
{
    /// <summary>
    /// Markers drawn over the 3D view:
    ///   - LAST KNOWN: once the hunting guards lose sight of the agent, a ghost marker stays where they last saw him,
    ///     so the player knows where they will search (and can flank). Off screen it sticks to the screen edge.
    ///   - tagged guards (binoculars): a small red diamond over each one, visible through walls.
    /// Created by the HUD.
    /// </summary>
    public class WorldMarkers : MonoBehaviour
    {
        const float LostAfter = 1.2f;   // seconds without a sighting before the ghost appears
        const float EdgeMargin = 70f;

        RectTransform root, ghost;
        Image ghostRing, ghostIcon;
        TMP_Text ghostLabel;
        float ghostAlpha;
        readonly List<Image> tags = new List<Image>();
        Camera cam;

        public static WorldMarkers Create(Transform hudRoot)
        {
            var rt = UIKit.Stretch(UIKit.Rect("WorldMarkers", hudRoot));
            rt.SetSiblingIndex(1);   // above the damage flash, below every button
            var wm = rt.gameObject.AddComponent<WorldMarkers>();
            wm.root = rt;
            wm.Build();
            return wm;
        }

        void Build()
        {
            ghost = UIKit.Rect("LastKnown", root);
            ghost.anchorMin = ghost.anchorMax = new Vector2(0.5f, 0.5f);
            ghost.sizeDelta = new Vector2(70, 70);
            ghostRing = UIKit.Image(ghost, new Color(1, 1, 1, 0), "Ring");
            ghostRing.raycastTarget = false;
            var icon = UIKit.Rect("Eye", ghost, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(38, 38));
            ghostIcon = UIKit.Image(icon, new Color(1, 1, 1, 0), "Icon_Eye");
            ghostIcon.raycastTarget = false;
            ghostLabel = UIKit.Label(ghost, "LAST KNOWN", 17, new Vector2(0.5f, 0f), new Vector2(0, -16), new Vector2(220, 26),
                                     new Color(1, 1, 1, 0), TextAlignmentOptions.Center, FontStyles.Bold);
            ghostLabel.characterSpacing = 5;
            ghostLabel.raycastTarget = false;
        }

        void LateUpdate()
        {
            if (!cam || !cam.isActiveAndEnabled) cam = Camera.main;
            if (!cam) return;
            UpdateGhost();
            UpdateTags();
        }

        void UpdateGhost()
        {
            bool show = EnemyAI.AnyHunting && Time.time - EnemyAI.HuntSeenAt > LostAfter;
            ghostAlpha = Mathf.MoveTowards(ghostAlpha, show ? 1f : 0f, Time.deltaTime * (show ? 3f : 6f));
            if (ghostAlpha <= 0f) { if (ghost.gameObject.activeSelf) ghost.gameObject.SetActive(false); return; }
            if (!ghost.gameObject.activeSelf) ghost.gameObject.SetActive(true);

            Place(ghost, EnemyAI.HuntLastSeen + Vector3.up * 1.2f, clampToEdge: true, out bool onScreen);
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 5f);
            var c = new Color(1f, 0.82f, 0.3f, ghostAlpha * pulse);
            ghostRing.color = c;
            ghostIcon.color = c;
            ghostLabel.color = new Color(c.r, c.g, c.b, onScreen ? ghostAlpha : 0f);   // only the ring at the edge
            ghost.localScale = Vector3.one * (onScreen ? 1f : 0.7f);
        }

        void UpdateTags()
        {
            int n = 0;
            foreach (var g in EnemyAI.All)
            {
                if (!g || !g.Tagged) continue;
                if (n == tags.Count)
                {
                    var rt = UIKit.Rect("Tag", root);
                    rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                    rt.sizeDelta = new Vector2(26, 26);
                    rt.localRotation = Quaternion.Euler(0, 0, 45);
                    var img = UIKit.Image(rt, new Color(1f, 0.2f, 0.15f, 0.9f), null);
                    img.raycastTarget = false;
                    var inner = UIKit.Rect("Hole", rt, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(14, 14));
                    UIKit.Image(inner, new Color(0, 0, 0, 0.55f), null).raycastTarget = false;
                    tags.Add(img);
                }
                var tag = tags[n++];
                Place(tag.rectTransform, g.transform.position + Vector3.up * 2.3f, clampToEdge: false, out bool vis);
                tag.gameObject.SetActive(vis);
                float left = g.TaggedUntil - Time.time;   // blink in the last 3 seconds
                tag.color = new Color(1f, 0.2f, 0.15f, left < 3f && Mathf.Repeat(Time.time * 4f, 1f) < 0.4f ? 0.25f : 0.9f);
            }
            for (int i = n; i < tags.Count; i++) if (tags[i].gameObject.activeSelf) tags[i].gameObject.SetActive(false);
        }

        /// <summary>World point to the marker's place on the canvas. Behind the camera / off screen: on the edge or hidden.</summary>
        void Place(RectTransform rt, Vector3 world, bool clampToEdge, out bool onScreen)
        {
            var sp = cam.WorldToScreenPoint(world);
            bool behind = sp.z < 0f;
            if (behind) { sp.x = Screen.width - sp.x; sp.y = Screen.height - sp.y; }
            onScreen = !behind && sp.x >= 0 && sp.x <= Screen.width && sp.y >= 0 && sp.y <= Screen.height;
            if (!onScreen && clampToEdge)
            {
                if (behind) sp.y = Mathf.Min(sp.y, Screen.height * 0.5f);   // behind you: show it low
                sp.x = Mathf.Clamp(sp.x, EdgeMargin, Screen.width - EdgeMargin);
                sp.y = Mathf.Clamp(sp.y, EdgeMargin, Screen.height - EdgeMargin);
            }
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, sp, null, out var local);
            rt.anchoredPosition = local;
        }
    }
}
