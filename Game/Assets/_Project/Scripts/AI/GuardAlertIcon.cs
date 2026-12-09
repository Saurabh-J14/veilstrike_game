using TMPro;
using UnityEngine;

namespace Veilstrike.AI
{
    /// <summary>
    /// Floating icon above a guard's head that shows what he knows:
    ///   nothing        - unaware (patrolling)
    ///   yellow "?"     - suspicious / investigating; grows and brightens as his awareness fills
    ///   red "!"        - he has spotted you (combat)
    ///   orange "?"     - searching for you after losing sight
    /// Always faces the camera. Created in code, no art needed.
    /// </summary>
    [RequireComponent(typeof(EnemyAI))]
    public class GuardAlertIcon : MonoBehaviour
    {
        [SerializeField] float height = 2.25f;
        [SerializeField] float size = 0.9f;

        EnemyAI ai;
        TextMeshPro label;
        Camera cam;

        void Awake()
        {
            ai = GetComponent<EnemyAI>();
            var go = new GameObject("AlertIcon");
            go.transform.SetParent(transform, false);
            label = go.AddComponent<TextMeshPro>();
            label.alignment = TextAlignmentOptions.Center;
            label.fontStyle = FontStyles.Bold;
            label.fontSize = 10f;
            label.rectTransform.sizeDelta = new Vector2(2f, 2f);
            label.outlineWidth = 0.25f;
            label.outlineColor = new Color32(0, 0, 0, 200);
            label.text = "";
        }

        void LateUpdate()
        {
            if (!label) return;
            // capsule pivot is 1 m above the feet
            label.transform.position = transform.position + Vector3.up * (height - 1f);
            if (!cam || !cam.isActiveAndEnabled) cam = Camera.main;
            if (cam) label.transform.rotation = Quaternion.LookRotation(label.transform.position - cam.transform.position);

            string text = "";
            Color color = Color.white;
            float scale = 1f;
            switch (ai.State)
            {
                case GuardState.Patrol:
                    if (ai.Awareness > 0.05f) { text = "?"; color = Color.Lerp(new Color(1, 1, 1, 0.4f), Color.yellow, ai.Awareness); scale = Mathf.Lerp(0.5f, 1f, ai.Awareness); }
                    break;
                case GuardState.Suspicious:
                case GuardState.Investigate:
                    text = "?"; color = Color.yellow; scale = Mathf.Lerp(0.8f, 1.2f, ai.Awareness);
                    break;
                case GuardState.Search:
                    text = "?"; color = new Color(1f, 0.55f, 0.1f);
                    break;
                case GuardState.Combat:
                    text = "!"; color = new Color(1f, 0.15f, 0.1f); scale = 1.2f + Mathf.PingPong(Time.time * 2f, 0.15f);
                    break;
            }
            label.text = text;
            label.color = color;
            label.transform.localScale = Vector3.one * size * scale;
        }
    }
}
