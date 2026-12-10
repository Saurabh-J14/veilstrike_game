#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.AI;
using Veilstrike.World;

namespace Veilstrike.EditorTools
{
    /// <summary>Locked gates and their access panels (models from Tools/Blender/build_security.py).</summary>
    public static partial class StarterSceneBuilder
    {
        /// <summary>
        /// An 8 m motorised sliding gate closing an opening centred on <paramref name="pos"/>. Local X of the gate runs
        /// along the opening (yaw turns it); opening slides the leaf <paramref name="slide"/> metres along local X.
        /// Kept OUT of the Environment so the NavMesh is baked through the opening; a carving obstacle on the leaf
        /// blocks guards until it opens.
        /// </summary>
        /// <param name="width">Leaf length; make it wider than the opening so it overlaps the wall ends (no gap).</param>
        static LockedGate SlidingGate(string name, Vector3 pos, float yaw, float slide = -8.3f, float width = 8.5f)
        {
            var root = new GameObject(name).transform;
            root.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            var gate = root.gameObject.AddComponent<LockedGate>();

            var leaf = CampBuilder.Place("SlidingGate", root, pos, yaw, 1, CampBuilder.Col.Box, "Security");
            if (!leaf)
            {
                leaf = GameObject.CreatePrimitive(PrimitiveType.Cube);
                leaf.name = "SlidingGate_Placeholder";
                leaf.transform.SetParent(root, false);
                leaf.transform.localPosition = new Vector3(0, 1.3f, 0);
                leaf.transform.localScale = new Vector3(8, 2.6f, 0.2f);
            }
            var ls = leaf.transform.localScale;
            leaf.transform.localScale = new Vector3(ls.x * width / 8f, ls.y, ls.z);   // model is 8 m long
            foreach (var t in leaf.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false;   // it moves
            var bc = leaf.GetComponent<BoxCollider>();
            var obstacle = leaf.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = bc ? bc.center : Vector3.zero;
            obstacle.size = bc ? bc.size : Vector3.one;
            obstacle.carving = true;
            obstacle.carveOnlyStationary = false;
            gate.leaf = leaf.transform;
            gate.openOffset = new Vector3(slide, 0, 0);

            // ground rail under the whole run, motor post at the far end of the travel
            CampBuilder.Place("GateTrack", root, root.TransformPoint(new Vector3(slide / 2f, 0, 0)), yaw, 1, CampBuilder.Col.None, "Security");
            CampBuilder.Place("GateMotorPost", root, root.TransformPoint(new Vector3(-Mathf.Sign(slide) * (width / 2f + 0.4f), 0, 0.35f)), yaw, 1,
                                         CampBuilder.Col.Box, "Security");
            var beacon = new GameObject("Beacon").AddComponent<Light>();
            beacon.type = LightType.Point;
            beacon.color = new Color(1f, 0.55f, 0.1f);
            beacon.range = 7f;
            beacon.intensity = 2.5f;
            beacon.transform.SetParent(root, false);
            beacon.transform.localPosition = new Vector3(-Mathf.Sign(slide) * (width / 2f + 0.4f), 2.9f, 0.35f);
            gate.beacon = beacon;
            return gate;
        }

        /// <summary>
        /// Road boom barrier. Solid: a collider along the boom (ground to just above it - nobody walks or ducks
        /// through) and one around the motor cabinet. People get past by going round it, like a real checkpoint.
        /// </summary>
        static GameObject BoomBarrier(Transform parent, Vector3 pos, float yaw)
        {
            var go = CampBuilder.Place("BoomBarrier", parent, pos, yaw, 1, CampBuilder.Col.None, "Security");
            if (!go) return null;
            Transform start = null, end = null, cabinet = null;
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "BoomStart") start = t;
                else if (t.name == "BoomEnd") end = t;
                else if (t.name == "Cabinet") cabinet = t;
            }
            if (start && end)
            {
                Vector3 a = start.position, b = end.position;
                Vector3 run = b - a; run.y = 0;
                var col = new GameObject("BoomCollider");
                col.transform.SetParent(go.transform, true);
                col.transform.SetPositionAndRotation(new Vector3((a.x + b.x) / 2f, pos.y + 0.6f, (a.z + b.z) / 2f), Quaternion.LookRotation(run.normalized));
                col.AddComponent<BoxCollider>().size = new Vector3(0.25f, 1.2f, run.magnitude);
                col.isStatic = true;
            }
            if (cabinet)
            {
                var col = new GameObject("CabinetCollider");
                col.transform.SetParent(go.transform, false);
                col.transform.position = new Vector3(cabinet.position.x, pos.y + 0.65f, cabinet.position.z);
                col.AddComponent<BoxCollider>().size = new Vector3(0.8f, 1.3f, 0.8f);
                col.isStatic = true;
            }
            return go;
        }

        /// <summary>A post-mounted access panel facing <paramref name="face"/> (the side the agent stands on).</summary>
        static AccessPanel AccessPanelAt(string name, Vector3 pos, Vector3 face, LockedGate gate, string panelName,
                                         string code = "", string intelId = "", string objectiveId = "", float bypassSeconds = 10f)
        {
            var go = CampBuilder.PlaceFacing("AccessPanel", null, pos, face, 1, CampBuilder.Col.Box, "Security");
            if (!go)
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.transform.position = pos + Vector3.up * 0.75f;
                go.transform.localScale = new Vector3(0.4f, 1.5f, 0.2f);
            }
            go.name = name;
            var p = go.AddComponent<AccessPanel>();
            p.gate = gate;
            p.panelName = panelName;
            p.code = code;
            p.intelId = intelId;
            p.objectiveId = objectiveId;
            p.bypassSeconds = bypassSeconds;
            return p;
        }
    }
}
#endif
