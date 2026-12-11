using System.IO;
using UnityEditor;
using UnityEngine;

namespace Veilstrike.EditorTools
{
    /// <summary>
    /// Builds a Unity Terrain around a mission area: flat where the mission is played (so the NavMesh, map
    /// and buildings stay simple), rolling hills from the edge of that area, and a ring of rocky mountains
    /// further out. Painted with generated textures - grass, dry grass, rock on slopes / peaks, dirt where
    /// you pass a rectangle (camp yard, roads). Trees and boulders are scattered over the hills.
    /// Everything is procedural; textures are written to Art/Terrain the first time.
    /// </summary>
    public static class TerrainBuilder
    {
        const string Dir = "Assets/_Project/Art/Terrain";

        public struct Settings
        {
            public float size;           // metres (square)
            public float height;         // max height
            public float flatHalf;       // half-size of the flat play area
            public Vector2 flatCenter;
            public int seed;
            public Rect[] dirt;          // world XZ rectangles painted as dirt
            public string name;          // terrain data file name, e.g. the scene name
            // optional river running east-west (along X) through the whole map
            public float riverHalfWidth; // 0 = no river
            public float riverZ;         // centre line (world Z)
            public float riverDepth;     // bed depth below ground level
            public bool snow;            // winter: snow / packed snow / dark rock / trampled slush, pines only
        }

        /// <summary>Metres the terrain is sunk by so a river bed can go below y = 0 (ground stays at y = 0).</summary>
        static float Base(Settings s) => s.riverHalfWidth > 0 ? s.riverDepth + 1f : 0f;

        static float RiverDistance(Settings s, float z) => Mathf.Abs(z - s.riverZ);

        public static Terrain Build(Transform parent, Settings s)
        {
            Directory.CreateDirectory(Dir);
            // save the TerrainData as an asset FIRST - otherwise Unity drops the painted layers on reload
            string dataPath = $"{Dir}/{(string.IsNullOrEmpty(s.name) ? "Mission" : s.name)}_Terrain.asset";
            AssetDatabase.DeleteAsset(dataPath);
            var data = new TerrainData();
            AssetDatabase.CreateAsset(data, dataPath);
            data.heightmapResolution = 513;
            data.alphamapResolution = 512;
            data.size = new Vector3(s.size, s.height + Base(s), s.size);
            var origin = new Vector3(-s.size / 2 + s.flatCenter.x, -Base(s), -s.size / 2 + s.flatCenter.y);

            // ---- heights
            int hr = data.heightmapResolution;
            var h = new float[hr, hr];
            float ox = s.seed * 13.7f, oz = s.seed * 7.3f;
            for (int zi = 0; zi < hr; zi++)
                for (int xi = 0; xi < hr; xi++)
                {
                    float wx = origin.x + xi / (float)(hr - 1) * s.size;
                    float wz = origin.z + zi / (float)(hr - 1) * s.size;
                    h[zi, xi] = (Height(wx, wz, s, ox, oz) + Base(s)) / data.size.y;
                }
            data.SetHeights(0, 0, h);

            // ---- textures / layers
            data.terrainLayers = s.snow ? new[]
            {
                Layer("Snow", new Color(0.88f, 0.9f, 0.94f), new Color(0.76f, 0.79f, 0.85f), 6f, 0.25f, 11),
                Layer("SnowPatchy", new Color(0.74f, 0.75f, 0.77f), new Color(0.45f, 0.45f, 0.42f), 7f, 0.7f, 12),
                Layer("SnowRock", new Color(0.36f, 0.36f, 0.38f), new Color(0.2f, 0.2f, 0.22f), 10f, 0.8f, 13),
                Layer("Slush", new Color(0.56f, 0.55f, 0.53f), new Color(0.38f, 0.36f, 0.33f), 5f, 0.6f, 14),
            } : new[]
            {
                Layer("Grass", new Color(0.33f, 0.42f, 0.2f), new Color(0.24f, 0.33f, 0.14f), 6f, 0.35f, 1),
                Layer("DryGrass", new Color(0.55f, 0.5f, 0.3f), new Color(0.42f, 0.38f, 0.22f), 7f, 0.5f, 2),
                Layer("Rock", new Color(0.5f, 0.47f, 0.42f), new Color(0.32f, 0.3f, 0.27f), 10f, 0.8f, 3),
                Layer("Dirt", new Color(0.45f, 0.38f, 0.28f), new Color(0.34f, 0.28f, 0.2f), 5f, 0.6f, 4),
            };

            // ---- paint by slope / height / noise
            int ar = data.alphamapResolution;
            var a = new float[ar, ar, 4];
            for (int zi = 0; zi < ar; zi++)
                for (int xi = 0; xi < ar; xi++)
                {
                    float u = xi / (float)(ar - 1), v = zi / (float)(ar - 1);
                    float wx = origin.x + u * s.size, wz = origin.z + v * s.size;
                    float slope = data.GetSteepness(u, v);
                    float ht = data.GetInterpolatedHeight(u, v) - Base(s);
                    float patches = Mathf.PerlinNoise(wx * 0.025f + ox, wz * 0.025f + oz);
                    float rock = Mathf.Clamp01((slope - 24f) / 12f) + Mathf.Clamp01((ht - s.height * 0.45f) / (s.height * 0.15f));
                    rock = Mathf.Clamp01(rock + (Mathf.PerlinNoise(wx * 0.08f, wz * 0.08f) - 0.5f) * 0.4f * Mathf.Clamp01(ht / 20f));
                    float dry = Mathf.Clamp01((patches - 0.45f) * 3f);
                    float dirt = 0f;
                    if (s.dirt != null)
                        foreach (var r in s.dirt)
                        {
                            float dx = Mathf.Max(r.xMin - wx, 0, wx - r.xMax), dz = Mathf.Max(r.yMin - wz, 0, wz - r.yMax);
                            float d = Mathf.Sqrt(dx * dx + dz * dz);
                            // ragged edge so it doesn't look like a sticker
                            dirt = Mathf.Max(dirt, Mathf.Clamp01(1f - (d - Mathf.PerlinNoise(wx * 0.3f, wz * 0.3f) * 2f) / 2.5f));
                        }
                    if (s.riverHalfWidth > 0)   // muddy, rocky banks
                    {
                        float rd = RiverDistance(s, wz) - s.riverHalfWidth;
                        float mud = Mathf.Clamp01(1f - (rd - Mathf.PerlinNoise(wx * 0.2f, wz * 0.2f) * 3f) / 4f);
                        dirt = Mathf.Max(dirt, mud);
                        if (rd < 0) rock = Mathf.Max(rock, 0.5f);
                    }
                    float grass = (1 - rock) * (1 - dry) * (1 - dirt);
                    float dryW = (1 - rock) * dry * (1 - dirt);
                    float rockW = rock * (1 - dirt);
                    float sum = grass + dryW + rockW + dirt + 1e-5f;
                    a[zi, xi, 0] = grass / sum; a[zi, xi, 1] = dryW / sum; a[zi, xi, 2] = rockW / sum; a[zi, xi, 3] = dirt / sum;
                }
            data.SetAlphamaps(0, 0, a);

            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();

            var go = Terrain.CreateTerrainGameObject(data);
            go.name = "Terrain";
            go.transform.SetParent(parent, false);
            go.transform.position = origin;
            var t = go.GetComponent<Terrain>();
            var rp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
            if (rp && rp.defaultTerrainMaterial) t.materialTemplate = rp.defaultTerrainMaterial;   // URP terrain shader
            t.heightmapPixelError = 8;           // mobile: coarser far away
            t.basemapDistance = 250;
            t.drawInstanced = true;
            t.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // hills don't need to cast shadows
            go.isStatic = true;

            ScatterNature(go.transform, t, s, ox, oz);
            return t;
        }

        static float Height(float x, float z, Settings s, float ox, float oz)
        {
            // distance outside the flat square
            float qx = Mathf.Max(Mathf.Abs(x - s.flatCenter.x) - s.flatHalf, 0);
            float qz = Mathf.Max(Mathf.Abs(z - s.flatCenter.y) - s.flatHalf, 0);
            float d = Mathf.Sqrt(qx * qx + qz * qz);
            float land = 0f;
            if (d > 0f)
            {
                float blend0 = Smooth(0f, 55f, d);
                float rolling0 = Fbm(x * 0.007f + ox, z * 0.007f + oz, 4) * 26f + 3f;
                float ridge0 = 1f - Mathf.Abs(Fbm(x * 0.0045f + oz, z * 0.0045f + ox, 5) * 2f - 1f);
                float mountains0 = Smooth(70f, 230f, d) * (35f + ridge0 * ridge0 * (s.height - 60f));
                land = blend0 * rolling0 + mountains0;
            }
            if (s.riverHalfWidth <= 0) return Mathf.Clamp(land, 0f, s.height - 1f);
            // river: a valley floor flattens the hills near it, then the channel is cut with sloping banks
            float rd = RiverDistance(s, z);
            land *= 1f - 0.9f * Smooth(s.riverHalfWidth + 90f, s.riverHalfWidth + 10f, rd);
            float channel = Smooth(s.riverHalfWidth + 5f, s.riverHalfWidth - 3f, rd);
            return Mathf.Lerp(Mathf.Clamp(land, 0f, s.height - 1f), -s.riverDepth, channel);
        }

        static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }

        static float Fbm(float x, float z, int oct)
        {
            float sum = 0, amp = 0.5f, norm = 0;
            for (int i = 0; i < oct; i++)
            {
                sum += Mathf.PerlinNoise(x, z) * amp;
                norm += amp;
                x *= 2.03f; z *= 2.03f; amp *= 0.5f;
            }
            return sum / norm;
        }

        // ---------------------------------------------------------------- textures
        // photo-scanned ground (Poly Haven, CC0): layer name -> texture set and metres per repeat
        static readonly System.Collections.Generic.Dictionary<string, (string id, float metres)> Photo = new()
        {
            { "Grass", ("leafy_grass", 3.5f) }, { "DryGrass", ("withered_grass", 3.5f) }, { "Rock", ("rock_face", 7f) },
            { "Dirt", ("rocky_trail", 3f) }, { "Snow", ("snow_02", 4f) }, { "SnowPatchy", ("snow_03", 4f) },
            { "SnowRock", ("rock_face", 7f) }, { "Slush", ("brown_mud_02", 3f) },
        };

        static TerrainLayer Layer(string name, Color a, Color b, float tile, float grain, int seed)
        {
            if (Photo.TryGetValue(name, out var photo))
            {
                var diff = EnvTextures.Albedo(photo.id);
                if (diff)
                {
                    string photoPath = $"{Dir}/TL_{name}_Photo.terrainlayer";
                    var pl = AssetDatabase.LoadAssetAtPath<TerrainLayer>(photoPath);
                    if (!pl) { pl = new TerrainLayer(); AssetDatabase.CreateAsset(pl, photoPath); }
                    pl.diffuseTexture = diff;
                    pl.normalMapTexture = EnvTextures.Normal(photo.id);
                    pl.normalScale = 1f;
                    pl.tileSize = new Vector2(photo.metres, photo.metres);
                    pl.smoothness = name.StartsWith("Snow") ? 0.25f : 0f;
                    pl.metallic = 0f;
                    EditorUtility.SetDirty(pl);
                    return pl;
                }
            }
            string texPath = $"{Dir}/T_{name}.png", layerPath = $"{Dir}/TL_{name}.terrainlayer";
            if (!File.Exists(texPath))
            {
                const int N = 512;
                var tex = new Texture2D(N, N, TextureFormat.RGB24, false);
                var px = new Color[N * N];
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        // tileable noise: sample on a torus
                        float u = x / (float)N * Mathf.PI * 2, v = y / (float)N * Mathf.PI * 2;
                        float n = TorusNoise(u, v, 2f, seed) * 0.55f + TorusNoise(u, v, 6f, seed + 10) * 0.3f + TorusNoise(u, v, 18f, seed + 20) * 0.15f;
                        float fine = Random01(x, y, seed);
                        float k = Mathf.Clamp01(n + (fine - 0.5f) * grain * 0.5f);
                        px[y * N + x] = Color.Lerp(b, a, k);
                    }
                tex.SetPixels(px);
                tex.Apply();
                File.WriteAllBytes(texPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(texPath);
            }
            var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(layerPath);
            if (!layer)
            {
                layer = new TerrainLayer();
                AssetDatabase.CreateAsset(layer, layerPath);
            }
            layer.diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            layer.tileSize = new Vector2(tile, tile);
            layer.smoothness = 0f;
            layer.metallic = 0f;
            EditorUtility.SetDirty(layer);
            return layer;
        }

        static float TorusNoise(float u, float v, float scale, int seed)
        {
            // 4D-ish trick: two perlin samples on circles, averaged
            float r = scale / (Mathf.PI * 2);
            float x = Mathf.Cos(u) * r + seed * 3.1f, y = Mathf.Sin(u) * r + seed * 1.7f;
            float z = Mathf.Cos(v) * r + seed * 2.3f, w = Mathf.Sin(v) * r + seed * 4.9f;
            return (Mathf.PerlinNoise(x + z, y + w) + Mathf.PerlinNoise(x - w, y + z)) * 0.5f;
        }

        static float Random01(int x, int y, int seed)
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 982451653);
            h = (h ^ (h >> 13)) * 1274126177u;
            return (h & 0xFFFF) / 65535f;
        }

        // ---------------------------------------------------------------- trees and rocks on the hills
        static void ScatterNature(Transform parent, Terrain t, Settings s, float ox, float oz)
        {
            var root = new GameObject("HillNature").transform;
            root.SetParent(parent.parent, false);
            var data = t.terrainData;
            var rnd = new System.Random(s.seed);
            int trees = 0, rocks = 0;
            for (int i = 0; i < 6000 && (trees < 520 || rocks < 45); i++)
            {
                float u = (float)rnd.NextDouble(), v = (float)rnd.NextDouble();
                float wx = t.transform.position.x + u * s.size, wz = t.transform.position.z + v * s.size;
                float qx = Mathf.Abs(wx - s.flatCenter.x) - s.flatHalf, qz = Mathf.Abs(wz - s.flatCenter.y) - s.flatHalf;
                if (qx < 6f && qz < 6f) continue;   // the play area has its own hand-placed forest
                if (s.riverHalfWidth > 0 && RiverDistance(s, wz) < s.riverHalfWidth + 8f) continue;   // not in the water
                float ht = data.GetInterpolatedHeight(u, v) - Base(s);
                float slope = data.GetSteepness(u, v);
                var pos = new Vector3(wx, ht - 0.15f, wz);
                if (slope < 28f && ht < s.height * 0.42f && trees < 520)
                {
                    // woods in clumps (noise), thinning out with height like a real tree line
                    float clump = Mathf.PerlinNoise(wx * 0.02f + ox, wz * 0.02f + oz);
                    if (clump < 0.45f || rnd.NextDouble() > (1f - ht / (s.height * 0.45f))) continue;
                    double pick = rnd.NextDouble();
                    string kind = s.snow ? (pick < 0.55 ? "PineTree" : "PineTree_B")
                                : pick < 0.5 ? "BroadleafTree" : pick < 0.8 ? "PineTree" : "PineTree_B";
                    if (CampBuilder.Place(kind, root, pos, (float)rnd.NextDouble() * 360f, 0.9f + (float)rnd.NextDouble() * 0.7f,
                                          CampBuilder.Col.None)) trees++;
                }
                else if (slope > 18f && rocks < 45 && rnd.NextDouble() < 0.1)
                {
                    if (CampBuilder.Place("Rock", root, pos - Vector3.up * 0.4f, (float)rnd.NextDouble() * 360f,
                                          2f + (float)rnd.NextDouble() * 4f, CampBuilder.Col.None)) rocks++;
                }
            }
        }
    }
}
