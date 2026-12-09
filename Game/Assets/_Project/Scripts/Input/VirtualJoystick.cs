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

        RectTransform rect;

        void Awake() => rect = (RectTransform)transform;

        /// <summary>Used when the controls are created in code.</summary>
        public void Init(RectTransform knobRect, float knobTravel)
        {
            knob = knobRect;
            radius = knobTravel;
        }

        void OnDisable() => OnPointerUp(null);

        public void OnPointerDown(PointerEventData e) => OnDrag(e);

        public void OnDrag(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, e.position, e.pressEventCamera, out var local);
            var v = Vector2.ClampMagnitude(local / radius, 1f);
            if (knob) knob.anchoredPosition = v * radius;
            GameInput.Move = v.magnitude < deadZone ? Vector2.zero : v;
            GameInput.SprintHeld = v.magnitude >= autoSprintThreshold;
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (!rect) return;
            if (knob) knob.anchoredPosition = Vector2.zero;
            GameInput.Move = Vector2.zero;
            GameInput.SprintHeld = false;
        }
    }
}
