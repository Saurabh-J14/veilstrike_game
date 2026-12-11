#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace Veilstrike.EditorTools
{
    /// <summary>
    /// Photo-scanned surfaces for the world, from Poly Haven (CC0, https://polyhaven.com), in Art/Textures/PolyHaven
    /// (1K colour + OpenGL normal map each). Used three ways:
    ///   - Blender models (Art/Models/Meshy/*, not guns or characters): their flat-colour materials get a texture picked
    ///     by material name when the FBX is imported. The models carry metre-scale UVs (vs_common.join).
    ///   - Scene boxes (walls, floors, roads, containers built by StarterSceneBuilder): Mat() calls Apply(), and Box()
    ///     gives every box metre-scale UVs (WorldUv) so the texture keeps its real size on any wall.
    ///   - Terrain layers (TerrainBuilder) use the ground sets directly.
    /// Painted metal uses a grey copy of rusty_painted_metal (made once, MakeGreyMetal) tinted by the paint colour,
    /// so a blue container stays blue, with real wear and rust streaks.
    /// </summary>
    public class EnvTextures : AssetPostprocessor
    {
        public const string Dir = "Assets/_Project/Art/Textures/PolyHaven/";
        const string ModelDir = "Assets/_Project/Art/Models/Meshy/";
        public const string GreyMetal = "painted_metal_grey";

        public struct Set
        {
            public string id;
            public float metres;     // size of one texture repeat in the world
            public bool paint;       // keep the object's own colour strongly (painted surfaces)
            public float smooth;
            public Set(string id, float metres, bool paint = false, float smooth = 0.15f) { this.id = id; this.metres = metres; this.paint = paint; this.smooth = smooth; }
        }

        static readonly string[] Skip =
        {
            "glass", "lens", "lamp", "led", "screen", "light", "glow", "beacon", "paper", "sign", "stencil", "stamp",
            "leaves", "bush", "pine", "needle", "rubber", "plastic", "camo", "canvas", "tarp", "blanket", "mattress",
            "wire", "warhead", "panel_key", "intel", "extract", "enemy", "gun", "water", "sea", "reservoir", "heli",
            "strap", "hazard", "stain", "road_white", "lever", "insulator", "wheel", "tyre", "black", "manila", "sandbag", "bark",
        };

        /// <summary>Which texture a material gets, from its name (null = leave it a flat colour).</summary>
        public static Set? ForName(string materialName)
        {
            string n = materialName.ToLowerInvariant();
            if (Skip.Any(n.Contains)) return null;
            if (n.Contains("asphalt") || n.Contains("road")) return new Set("asphalt_02", 5f);
            if (n.Contains("ballast") || n.Contains("gravel")) return new Set("gravel_ground_01", 2.5f);
            if (n.Contains("dirt")) return new Set("rocky_trail", 3f);
            if (n.Contains("rock")) return new Set("rock_face", 4f);
            if (n.Contains("floor")) return new Set("concrete_floor_worn_001", 3f);
            if (n.Contains("concrete") || n.Contains("dam") || n.Contains("quay") || n.Contains("bunker") || n.Contains("cladding")
                || n.Contains("tunnel") || n.Contains("brick")) return new Set("concrete_wall_008", 3f);
            if (n.Contains("corrugated") || n.Contains("roof") || n.Contains("shed")) return new Set("rusty_corrugated_iron", 2f, true);
            if (n.Contains("wood") || n.Contains("plank") || n.Contains("sleeper") || n.Contains("crate")) return new Set("weathered_planks", 2f, true);
            if (n.Contains("rust")) return new Set("rusty_painted_metal", 2f);
            if (n.Contains("metal") || n.Contains("steel") || n.Contains("container") || n.Contains("hull") || n.Contains("door")
                || n.Contains("gate") || n.Contains("vault") || n.Contains("galvanised") || n.Contains("loco") || n.Contains("crane")
                || n.Contains("bollard") || n.Contains("underframe") || n.Contains("penstock") || n.Contains("hoist") || n.Contains("wagon")
                || n.Contains("paint") || n.Contains("olive") || n.Contains("deck") || n.Contains("transformer") || n.Contains("locker")
                || n.Contains("tank") || n.Contains("drum") || n.Contains("funnel") || n.Contains("superstructure") || n.Contains("cradle"))
                return new Set(GreyMetal, 2f, true, 0.3f);
            return null;
        }

        public static Texture2D Albedo(string id) =>
            AssetDatabase.LoadAssetAtPath<Texture2D>(id == GreyMetal ? Dir + GreyMetal + ".png" : $"{Dir}{id}_diff_1k.jpg");
        public static Texture2D Normal(string id) =>
            AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}{(id == GreyMetal ? "rusty_painted_metal" : id)}_nor_gl_1k.jpg");

        /// <summary>Puts the texture on a material whose UVs are in metres. Returns false if the name isn't mapped.</summary>
        public static bool Apply(Material m, Color color, string matchName)
        {
            var set = ForName(matchName);
            if (set == null) return false;
            var s = set.Value;
            var albedo = Albedo(s.id);
            if (!albedo) return false;
            var normal = Normal(s.id);
            // photos already carry their own colour: natural surfaces get only a hint of the old flat colour
            var tint = s.paint ? Brighten(color) : Color.Lerp(Color.white, color / Mathf.Max(0.35f, color.maxColorComponent), 0.25f);
            tint.a = 1f;
            m.SetColor("_BaseColor", tint);
            m.SetTexture("_BaseMap", albedo);
            m.SetTextureScale("_BaseMap", Vector2.one / s.metres);
            if (m.HasProperty("_MainTex")) { m.SetTexture("_MainTex", albedo); m.SetTextureScale("_MainTex", Vector2.one / s.metres); }
            if (normal)
            {
                m.SetTexture("_BumpMap", normal);
                m.SetFloat("_BumpScale", 1f);
                m.EnableKeyword("_NORMALMAP");
            }
            m.SetFloat("_Smoothness", s.smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            return true;
        }

        static Color Brighten(Color c)
        {
            // the grey texture averages ~0.75, so lift the paint colour to keep its brightness
            var b = c * 1.3f;
            return new Color(Mathf.Min(1, b.r), Mathf.Min(1, b.g), Mathf.Min(1, b.b), 1);
        }

        // ------------------------------------------------------------------ import settings
        void OnPreprocessTexture()
        {
            string p = assetPath.Replace('\\', '/');
            if (!p.StartsWith(Dir)) return;
            var ti = (TextureImporter)assetImporter;
            string n = Path.GetFileNameWithoutExtension(p);
            bool hdr = p.EndsWith(".hdr");
            ti.textureType = n.Contains("_nor_") ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = !n.Contains("_nor_");
            ti.wrapMode = hdr ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            if (hdr) ti.wrapModeU = TextureWrapMode.Repeat;   // wraps around horizontally
            ti.mipmapEnabled = true;
            ti.anisoLevel = hdr ? 0 : 4;
            ti.maxTextureSize = hdr ? 2048 : 1024;
            ti.isReadable = n.StartsWith("rusty_painted_metal_diff");   // MakeGreyMetal reads it
            var android = ti.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = hdr ? 1024 : 1024;
            android.format = hdr ? TextureImporterFormat.ASTC_HDR_6x6 : TextureImporterFormat.ASTC_6x6;
            ti.SetPlatformTextureSettings(android);
        }

        void OnPreprocessMaterialDescription(MaterialDescription description, Material material, AnimationClip[] clips)
        {
            string p = assetPath.Replace('\\', '/');
            if (!p.StartsWith(ModelDir) || p.Contains("/Weapons/") || p.Contains("/Characters/")) return;
            string name = description.materialName ?? material.name;
            var set = ForName(name);
            if (set == null) return;
            string id = set.Value.id;
            context.DependsOnArtifact(id == GreyMetal ? Dir + GreyMetal + ".png" : $"{Dir}{id}_diff_1k.jpg");
            context.DependsOnArtifact($"{Dir}{(id == GreyMetal ? "rusty_painted_metal" : id)}_nor_gl_1k.jpg");
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            Color c = material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : material.color;
            if (description.TryGetProperty("DiffuseColor", out Vector4 diffuse)) c = new Color(diffuse.x, diffuse.y, diffuse.z, 1f);
            if (lit && material.shader != lit) material.shader = lit;
            Apply(material, c, name);
        }

        // ------------------------------------------------------------------ one-time setup
        /// <summary>Grey copy of rusty_painted_metal so it can be tinted to any paint colour.</summary>
        public static void MakeGreyMetal()
        {
            string outPath = Dir + GreyMetal + ".png";
            if (File.Exists(outPath)) return;
            string src = Dir + "rusty_painted_metal_diff_1k.jpg";
            if (!File.Exists(src)) return;
            var tex = new Texture2D(2, 2, TextureFormat.RGB24, false);
            tex.LoadImage(File.ReadAllBytes(src));
            var px = tex.GetPixels();
            float mean = 0;
            for (int i = 0; i < px.Length; i++) mean += px[i].grayscale;
            mean /= px.Length;
            for (int i = 0; i < px.Length; i++)
            {
                var c = px[i];
                float g = Mathf.Clamp01(c.grayscale / mean * 0.75f);
                // keep rust and grime a little warm so wear still reads as rust
                float rust = Mathf.Clamp01((0.6f - g) * 1.5f);
                px[i] = Color.Lerp(new Color(g, g, g), new Color(g * 1.15f, g * 0.9f, g * 0.7f), rust);
            }
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(outPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(outPath);
        }

        /// <summary>Before building scenes: make the grey metal, and re-import the models once if they missed the textures.</summary>
        public static void EnsureReady()
        {
            MakeGreyMetal();
            var sample = AssetDatabase.LoadAllAssetsAtPath(ModelDir + "Buildings/Barracks.fbx").OfType<Material>().ToList();
            if (sample.Count == 0 || sample.Any(m => m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap"))) return;
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { ModelDir.TrimEnd('/') }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.Contains("/Weapons/") || path.Contains("/Characters/")) continue;
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
            Debug.Log("[EnvTextures] World models re-imported with Poly Haven surfaces.");
        }

        /// <summary>
        /// Replaces a box's mesh with a copy whose UVs are in metres (each face projected on its own plane), so a 40 m
        /// wall shows 40 m of texture instead of one stretched tile.
        /// </summary>
        public static void WorldUv(GameObject box)
        {
            var mf = box.GetComponent<MeshFilter>();
            if (!mf || !mf.sharedMesh) return;
            var src = mf.sharedMesh;
            var mesh = Object.Instantiate(src);
            mesh.name = box.name + "_UV";
            var s = box.transform.lossyScale;
            var v = mesh.vertices;
            var nrm = mesh.normals;
            var uv = new Vector2[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                var p = Vector3.Scale(v[i], s);
                var n = nrm[i];
                float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
                uv[i] = ax >= ay && ax >= az ? new Vector2(p.z, p.y) : ay >= az ? new Vector2(p.x, p.z) : new Vector2(p.x, p.y);
            }
            mesh.uv = uv;
            mesh.RecalculateTangents();
            mf.sharedMesh = mesh;
        }
    }
}
#endif
