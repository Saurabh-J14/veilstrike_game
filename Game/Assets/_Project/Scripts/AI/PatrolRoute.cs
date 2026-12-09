using System.Collections.Generic;
using UnityEngine;

namespace Veilstrike.AI
{
    /// <summary>Guard patrol path: child transforms are waypoints (in order).</summary>
    public class PatrolRoute : MonoBehaviour
    {
        public bool loop = true;
        public float waitAtPoint = 2f;

        public List<Transform> Points
        {
            get
            {
                var list = new List<Transform>();
                foreach (Transform c in transform) list.Add(c);
                return list;
            }
        }

        void OnDrawGizmos()
        {
            var pts = Points;
            Gizmos.color = Color.yellow;
            for (int i = 0; i < pts.Count; i++)
            {
                Gizmos.DrawSphere(pts[i].position, 0.25f);
                if (i + 1 < pts.Count) Gizmos.DrawLine(pts[i].position, pts[i + 1].position);
                else if (loop && pts.Count > 1) Gizmos.DrawLine(pts[i].position, pts[0].position);
            }
        }
    }
}
