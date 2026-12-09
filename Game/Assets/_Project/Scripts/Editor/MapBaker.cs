using System.IO;
using UnityEditor;
using UnityEngine;
using Veilstrike.World;

namespace Veilstrike.EditorTools
{
    /// <summary>
    /// Takes a top-down picture of the level (orthographic camera, no fog) and saves it as the map texture
    /// used by the minimap and the full map. Call it after the environment is built, before guards/player.
    /// </summary>
    public static class MapBaker
    {
        const string MapDir = "Assets/_Project/Art/Maps";

        public static MapData Bake(string sceneName, Vector2 worldMin, Vector2 worldSize, string areaName, int resolution = 1024)
        {
            Directory.CreateDirectory(MapDir);
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;

            var camGo = new GameObject("MapBakeCamera");
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            float aspect = worldSize.x / worldSize.y;
            cam.orthographicSize = worldSize.y * 0.5f;
            cam.aspect = aspect;
            cam.transform.position = new Vector3(worldMin.x + worldSize.x * 0.5f, 120f, worldMin.y + worldSize.y * 0.5f);
            cam.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // looking down, +Z (north) at the top
            cam.nearClipPlane = 1f;
            cam.farClipPlane = 300f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.2f, 0.24f, 0.18f);

            int w = Mathf.RoundToInt(resolution * Mathf.Max(1f, aspect)), h = Mathf.RoundToInt(resolution / Mathf.Min(1f, aspect));
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();

            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(camGo);
            RenderSettings.fog = fog;

            string path = $"{MapDir}/{sceneName}_Map.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(path) is TextureImporter ti)
            {
                ti.mipmapEnabled = false;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.maxTextureSize = 1024;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.SaveAndReimport();
            }

            var data = new GameObject("MapData").AddComponent<MapData>();
            data.mapTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            data.worldMin = worldMin;
            data.worldSize = worldSize;
            data.areaName = areaName;
            return data;
        }
    }
}
