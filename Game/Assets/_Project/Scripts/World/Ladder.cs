using UnityEngine;
using Veilstrike.Player;

namespace Veilstrike.World
{
    /// <summary>
    /// A climbable ladder between <see cref="bottom"/> and <see cref="top"/>. Walk into it and push forward to climb;
    /// pull back at the bottom (or jump) to let go; at the top you step off onto the platform behind it.
    /// Built by the scene builder on every watch tower (from the tower model's LadderBottom / LadderTop markers).
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class Ladder : MonoBehaviour
    {
        public Transform bottom, top;
        /// <summary>Where you end up when you climb off the top (on the platform).</summary>
        public Transform exit;

        public Vector3 Bottom => bottom.position;
        public Vector3 Top => top.position;
        /// <summary>Horizontal direction from the ladder towards the tower (the way you face while climbing).</summary>
        public Vector3 Facing
        {
            get
            {
                var d = exit.position - top.position;
                d.y = 0;
                return d.sqrMagnitude > 0.001f ? d.normalized : transform.forward;
            }
        }

        /// <summary>0 at the bottom, 1 at the top, for a point on (or near) the ladder.</summary>
        public float Progress(Vector3 p) => Mathf.Clamp01(Mathf.InverseLerp(Bottom.y, Top.y, p.y));
        public Vector3 PointAt(float t) => Vector3.Lerp(Bottom, Top, t);

        void OnTriggerStay(Collider other)
        {
            var pc = other.GetComponent<PlayerController>();
            if (pc) pc.NearLadder(this);
        }

        /// <summary>Builds the trigger zone between two points (editor / scene builder).</summary>
        public static Ladder Create(Transform parent, Vector3 bottomPos, Vector3 topPos, Vector3 exitPos)
        {
            var go = new GameObject("Ladder");
            go.transform.SetParent(parent, true);
            var mid = (bottomPos + topPos) / 2f;
            var facing = exitPos - topPos;
            facing.y = 0;
            go.transform.position = mid;
            go.transform.rotation = Quaternion.LookRotation(facing.sqrMagnitude > 0.001f ? facing.normalized : Vector3.forward);
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            // reaches out in front (to start at the bottom) and back onto the platform edge (to climb down)
            box.size = new Vector3(1.2f, Mathf.Abs(topPos.y - bottomPos.y) + 2.2f, 2.0f);
            box.center = new Vector3(0, 0.4f, 0f);
            var l = go.AddComponent<Ladder>();
            l.bottom = Marker("Bottom", go.transform, bottomPos);
            l.top = Marker("Top", go.transform, topPos);
            l.exit = Marker("Exit", go.transform, exitPos);
            return l;
        }

        static Transform Marker(string name, Transform parent, Vector3 pos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, true);
            t.position = pos;
            return t;
        }
    }
}
