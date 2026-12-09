using UnityEngine;

namespace Veilstrike.World
{
    /// <summary>
    /// The level's top-down map picture (baked by the scene builder) and the world area it covers.
    /// The minimap and the full map screen read this.
    /// </summary>
    public class MapData : MonoBehaviour
    {
        public Texture2D mapTexture;
        public Vector2 worldMin = new Vector2(-70, -70);   // x, z of the bottom-left corner
        public Vector2 worldSize = new Vector2(140, 140);  // metres covered by the texture
        public string areaName = "Radar Outpost";

        public static MapData Current { get; private set; }
        void OnEnable() => Current = this;
        void OnDisable() { if (Current == this) Current = null; }

        /// <summary>0..1 position on the map picture.</summary>
        public Vector2 ToUV(Vector3 world) =>
            new Vector2((world.x - worldMin.x) / worldSize.x, (world.z - worldMin.y) / worldSize.y);
    }
}
