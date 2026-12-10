using UnityEngine;
using UnityEngine.EventSystems;

namespace Veilstrike.Controls
{
    /// <summary>Left-thumb movement stick. Put on a UI Image (background); assign the knob.</summary>
    public class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [SerializeField] RectTransform knob;
        [SerializeField] float radius = 110f;
        [SerializeField, Range(0f, 0.5f)] float deadZone = 0.1f;
        [Tooltip("Push the stick past this to sprint automatically.")]
        [SerializeField, Range(0.5f, 1f)] float autoSprintThreshold = 0.95f;

        [Tooltip("Padlock above the stick: slide up onto it and let go to lock sprint on.")]
        [SerializeField] RectTransform sprintLock;

        RectTransform rect;
        bool lockArmed;

        void Awake() => rect = (RectTransform)transform;

        /// <summary>Used when the controls are created in code.</summary>
        public void Init(RectTransform knobRect, float knobTravel, RectTransform lockIcon = null)
        {
            knob = knobRect;
            radius = knobTravel;
            sprintLock = lockIcon;
        }

        void OnDisable() => OnPointerUp(null);

        public void OnPointerDown(PointerEventData e) => OnDrag(e);

        public void OnDrag(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, e.position, e.pressEventCamera, out var local);
            var raw = local / radius;
            var v = Vector2.ClampMagnitude(raw, 1f);
            if (knob) knob.anchoredPosition = v * radius;
            GameInput.Move = v.magnitude < deadZone ? Vector2.zero : v;
            GameInput.SprintHeld = v.magnitude >= autoSprintThreshold;
            // finger pushed well past the top of the stick, onto the padlock
            lockArmed = sprintLock && raw.y > 1.6f && Mathf.Abs(raw.x) < 0.8f;
            if (GameInput.SprintLocked && v.y < -0.4f) GameInput.SprintLocked = false;   // pull back to stop running
        }

        void Update()
        {
            if (!sprintLock) return;
            // the padlock shows up while sprinting (and stays while locked); it grows when the finger is on it
            bool show = GameInput.SprintHeld || GameInput.SprintLocked || lockArmed;
            float target = !show ? 0.55f : lockArmed ? 1.25f : 1f;
            float s = Mathf.MoveTowards(sprintLock.localScale.x, target, Time.unscaledDeltaTime * 4f);
            sprintLock.localScale = new Vector3(s, s, 1);
            var g = sprintLock.GetComponent<CanvasGroup>() ?? sprintLock.gameObject.AddComponent<CanvasGroup>();
            g.alpha = Mathf.MoveTowards(g.alpha, show ? 1f : 0.35f, Time.unscaledDeltaTime * 4f);
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (!rect) return;
            if (knob) knob.anchoredPosition = Vector2.zero;
            if (lockArmed) GameInput.SprintLocked = true;
            lockArmed = false;
            GameInput.Move = Vector2.zero;
            GameInput.SprintHeld = false;
        }
    }
}
