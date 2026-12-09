using UnityEngine;
using UnityEngine.UI;
using Veilstrike.UI;

namespace Veilstrike.AI
{
    /// <summary>
    /// Badge above a guard's head showing what he knows (world-space canvas, faces the camera):
    ///   unaware        - hidden
    ///   noticing you   - eye icon; the ring fills as his awareness grows
    ///   investigating  - yellow eye, ring at least half full
    ///   searching      - orange eye
    ///   spotted you    - red badge with "!" that pulses
    /// Stays readable at any distance and hides beyond maxDistance (except in combat).
    /// </summary>
    [RequireComponent(typeof(EnemyAI))]
    public class GuardAlertIcon : MonoBehaviour
    {
        [SerializeField] float height = 2.35f;
        [SerializeField] float maxDistance = 45f;

        static readonly Color Suspicious = new Color(1f, 0.82f, 0.2f);
        static readonly Color Searching = new Color(1f, 0.55f, 0.12f);
        static readonly Color Alarmed = new Color(0.9f, 0.14f, 0.1f);
        static readonly Color DiscDark = new Color(0.05f, 0.06f, 0.08f, 0.78f);

        EnemyAI ai;
        Camera cam;
        RectTransform root;
        CanvasGroup group;
        Image disc, ring, icon;
        Sprite eye, bang;
        float shown, punch;
        GuardState last;

        void Awake()
        {
            ai = GetComponent<EnemyAI>();
            var go = new GameObject("AlertBadge", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            go.transform.SetParent(transform, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 50;
            root = (RectTransform)go.transform;
            root.sizeDelta = new Vector2(100, 100);
            group = go.GetComponent<CanvasGroup>();
            group.alpha = 0;
            group.interactable = group.blocksRaycasts = false;

            eye = UIKit.Sprite("Icon_Eye");
            bang = UIKit.Sprite("Icon_Bang");
            disc = Child("Disc", UIKit.Sprite("Circle"), 84, DiscDark);
            ring = Child("Ring", UIKit.Sprite("Ring"), 100, Suspicious);
            ring.type = Image.Type.Filled;
            ring.fillMethod = Image.FillMethod.Radial360;
            ring.fillOrigin = (int)Image.Origin360.Top;
            ring.fillClockwise = true;
            icon = Child("Icon", eye, 50, Suspicious);
        }

        Image Child(string name, Sprite sprite, float size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(root, false);
            ((RectTransform)go.transform).sizeDelta = new Vector2(size, size);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            img.preserveAspect = true;
            return img;
        }

        void LateUpdate()
        {
            if (!root) return;
            if (!cam || !cam.isActiveAndEnabled) cam = Camera.main;
            root.position = transform.position + Vector3.up * (height - 1f);   // capsule pivot is 1 m above the feet
            float dist = cam ? Vector3.Distance(cam.transform.position, root.position) : 10f;
            if (cam) root.rotation = Quaternion.LookRotation(root.position - cam.transform.position, cam.transform.up);

            var state = ai.State;
            bool visible = dist < maxDistance || state == GuardState.Combat;
            float fill = 1f;
            Color color = Suspicious;
            Sprite sprite = eye;
            switch (state)
            {
                case GuardState.Patrol:
                    visible &= ai.Awareness > 0.04f;
                    fill = ai.Awareness;
                    color = Color.Lerp(new Color(1f, 1f, 1f, 0.85f), Suspicious, ai.Awareness);
                    break;
                case GuardState.Suspicious:
                case GuardState.Investigate:
                    fill = Mathf.Max(ai.Awareness, 0.5f);
                    break;
                case GuardState.Search:
                    color = Searching;
                    break;
                case GuardState.Combat:
                    color = Alarmed; sprite = bang;
                    break;
                default:
                    visible = false;
                    break;
            }
            if (state != last)
            {
                if (state == GuardState.Combat || state == GuardState.Suspicious) punch = 1f;   // pop when he notices / spots you
                last = state;
            }
            punch = Mathf.MoveTowards(punch, 0f, Time.deltaTime * 3f);
            shown = Mathf.MoveTowards(shown, visible ? 1f : 0f, Time.deltaTime * 5f);
            group.alpha = shown;
            if (shown <= 0f) return;

            ring.fillAmount = fill;
            ring.color = color;
            icon.sprite = sprite;
            icon.color = state == GuardState.Combat ? Color.white : color;
            disc.color = state == GuardState.Combat ? new Color(Alarmed.r, Alarmed.g, Alarmed.b, 0.92f) : DiscDark;

            // ~0.4 m across up close, grows with distance so far guards stay readable
            float worldSize = Mathf.Clamp(dist * 0.045f, 0.32f, 1.6f);
            float pulse = state == GuardState.Combat ? 1f + 0.08f * Mathf.Sin(Time.time * 10f) : 1f;
            root.localScale = Vector3.one * (worldSize / 100f * pulse * (1f + punch * 0.5f) * Mathf.Lerp(0.6f, 1f, shown));
        }
    }
}
