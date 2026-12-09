using UnityEngine;
using UnityEngine.EventSystems;

namespace Veilstrike.Controls
{
    /// <summary>Right side of the screen: drag to look around. Transparent full-height UI Image.</summary>
    public class TouchLookArea : MonoBehaviour, IDragHandler
    {
        [SerializeField] float sensitivity = 0.15f;
        public void OnDrag(PointerEventData e) => GameInput.AddLook(e.delta * sensitivity);
    }

}
