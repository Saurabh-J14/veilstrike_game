using System.Collections;
using UnityEngine;

namespace Veilstrike.Combat
{
    /// <summary>
    /// Code-only gunfire effects (no art needed):
    ///   Flash(muzzle, dir)      soft glowing muzzle flash + light pulse
    ///   Tracer(from, to)        short fast streak (call it only for some shots)
    ///   Impact(point, normal)   dust puff + sparks where a bullet lands (blood when it hits a person)
    ///   Blood(point, dir)       blood mist + droplets + a splat on the ground below
    ///   BloodPool(pos)          pool that spreads under a body
    /// Materials come from Resources/FX (created by the scene builder so the shaders ship in builds);
    /// textures are generated at runtime. One particle system each for dust and sparks, reused.
    /// </summary>
    public class ShotFX : MonoBehaviour
    {
        static ShotFX runner;
        static Material glowMat, tracerMat, dustMat;
        static ParticleSystem dust, sparks, bloodMist, bloodDrops;
        static Material decalMat;
        static readonly System.Collections.Generic.Queue<GameObject> decals = new System.Collections.Generic.Queue<GameObject>();
        const int MaxDecals = 30;

        static ShotFX Runner
        {
            get
            {
                if (runner) return runner;
                runner = new GameObject("[ShotFX]").AddComponent<ShotFX>();
                var glowTex = MakeTexture(64, star: true);
                var softTex = MakeTexture(64, star: false);
                glowMat = MakeMaterial("FX/FX_Additive", glowTex, new Color(1f, 0.78f, 0.45f));
                tracerMat = MakeMaterial("FX/FX_Additive", softTex, new Color(1f, 0.85f, 0.6f));
                dustMat = MakeMaterial("FX/FX_Alpha", softTex, Color.white);
                dust = MakeSystem("Dust", dustMat, gravity: -0.05f, life: 0.9f);
                sparks = MakeSystem("Sparks", MakeMaterial("FX/FX_Additive", softTex, new Color(1f, 0.7f, 0.35f)), gravity: 1.5f, life: 0.25f);
                bloodMist = MakeSystem("BloodMist", MakeMaterial("FX/FX_Alpha", softTex, Color.white), gravity: -0.02f, life: 0.5f);
                bloodDrops = MakeSystem("BloodDrops", MakeMaterial("FX/FX_Alpha", softTex, Color.white), gravity: 2.2f, life: 0.6f);
                shells = MakeSystem("Shells", MakeMaterial("FX/FX_Alpha", softTex, Color.white), gravity: 2.6f, life: 0.7f);
                var splat = Resources.Load<Texture2D>("UI/BloodSplat");
                decalMat = MakeMaterial("FX/FX_Alpha", splat ? splat : softTex, splat ? Color.white : new Color(0.4f, 0.02f, 0.02f));
                return runner;
            }
        }

        static ParticleSystem shells;

        /// <summary>A spent brass case flicked out of the ejection port to the right, tumbling down.</summary>
        public static void Shell(Vector3 port, Vector3 right, Vector3 up)
        {
            var r = Runner;
            var p = new ParticleSystem.EmitParams
            {
                position = port,
                velocity = right * Random.Range(1.6f, 2.6f) + up * Random.Range(0.8f, 1.6f) + Random.insideUnitSphere * 0.3f,
                startSize = Random.Range(0.018f, 0.026f),
                startLifetime = Random.Range(0.5f, 0.7f),
                startColor = new Color(0.86f, 0.66f, 0.3f, 1f),
            };
            shells.Emit(p, 1);
        }

        // ---------------------------------------------------------------- public API
        public static void Flash(Transform muzzle, Vector3 direction, float size = 0.25f, bool suppressed = false)
        {
            if (!muzzle) return;
            Runner.StartCoroutine(FlashRoutine(muzzle, direction, suppressed ? size * 0.35f : size, suppressed));
        }

        public static void Tracer(Vector3 from, Vector3 to, float width = 0.018f)
        {
            Runner.StartCoroutine(TracerRoutine(from, to, width));
        }

        public static void Impact(Vector3 point, Vector3 normal, bool hitCharacter = false)
        {
            var r = Runner;
            if (hitCharacter) { Blood(point, -normal); return; }
            for (int i = 0; i < 7; i++)
            {
                var p = new ParticleSystem.EmitParams
                {
                    position = point + normal * 0.03f,
                    velocity = (normal + Random.insideUnitSphere * 0.6f) * Random.Range(0.4f, 1.4f),
                    startSize = Random.Range(0.12f, 0.3f),
                    startLifetime = Random.Range(0.5f, 0.9f),
                    startColor = new Color(0.55f, 0.5f, 0.42f, 0.55f),
                    rotation = Random.Range(0f, 360f),
                };
                dust.Emit(p, 1);
            }
            int n = Random.Range(2, 6);
            for (int i = 0; i < n; i++)
            {
                var p = new ParticleSystem.EmitParams
                {
                    position = point + normal * 0.02f,
                    velocity = (normal + Random.insideUnitSphere * 0.9f).normalized * Random.Range(2f, 6f),
                    startSize = Random.Range(0.025f, 0.05f),
                    startLifetime = Random.Range(0.08f, 0.22f),
                    startColor = new Color(1f, 0.75f, 0.4f, 1f),
                };
                sparks.Emit(p, 1);
            }
        }

        /// <summary>Bullet hit on a person: red mist puff, droplets flying on along the bullet, a splat on the ground.</summary>
        public static void Blood(Vector3 point, Vector3 bulletDir, float amount = 1f)
        {
            var r = Runner;
            if (bulletDir.sqrMagnitude < 0.0001f) bulletDir = Vector3.down;
            bulletDir.Normalize();
            for (int i = 0; i < 6; i++)
                bloodMist.Emit(new ParticleSystem.EmitParams
                {
                    position = point,
                    velocity = (Random.insideUnitSphere * 0.5f + bulletDir * 0.4f) * Random.Range(0.4f, 1.2f),
                    startSize = Random.Range(0.18f, 0.35f) * amount,
                    startLifetime = Random.Range(0.25f, 0.5f),
                    startColor = new Color(0.45f, 0.02f, 0.02f, 0.7f),
                    rotation = Random.Range(0f, 360f),
                }, 1);
            int drops = Mathf.RoundToInt(Random.Range(8, 14) * amount);
            for (int i = 0; i < drops; i++)
                bloodDrops.Emit(new ParticleSystem.EmitParams
                {
                    position = point,
                    velocity = (bulletDir + Random.insideUnitSphere * 0.7f).normalized * Random.Range(1.5f, 4.5f),
                    startSize = Random.Range(0.02f, 0.05f),
                    startLifetime = Random.Range(0.3f, 0.6f),
                    startColor = new Color(0.38f, 0.01f, 0.01f, 1f),
                }, 1);
            // splat where the blood lands (a little behind the target, along the bullet)
            var from = point + bulletDir * Random.Range(0.3f, 1.2f) + Vector3.up * 0.5f;
            if (Physics.Raycast(from, Vector3.down, out var hit, 4f, ~0, QueryTriggerInteraction.Ignore)
                && !hit.collider.GetComponentInParent<Health>())
                Decal(hit.point, hit.normal, Random.Range(0.35f, 0.7f) * amount, 0f);
        }

        /// <summary>Pool of blood spreading under a body (call when someone dies).</summary>
        public static void BloodPool(Vector3 position, float size = 1.6f)
        {
            Runner.StartCoroutine(PoolRoutine(position, size));
        }

        static IEnumerator PoolRoutine(Vector3 position, float size)
        {
            yield return new WaitForSeconds(0.6f);   // body hits the ground first
            if (!Physics.Raycast(position + Vector3.up * 1f, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore)) yield break;
            var go = Decal(hit.point, hit.normal, 0.2f, 0.004f);
            for (float t = 0; t < 1f && go; t += Time.deltaTime / 5f)
            {
                float k = 1f - (1f - t) * (1f - t);
                go.transform.localScale = Vector3.one * Mathf.Lerp(0.2f, size, k);
                yield return null;
            }
        }

        static GameObject Decal(Vector3 point, Vector3 normal, float size, float lift)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "BloodDecal";
            Destroy(q.GetComponent<Collider>());
            q.transform.position = point + normal * (0.012f + lift);
            q.transform.rotation = Quaternion.LookRotation(-normal) * Quaternion.Euler(0, 0, Random.Range(0f, 360f));
            q.transform.localScale = Vector3.one * size;
            var rend = q.GetComponent<Renderer>();
            rend.sharedMaterial = decalMat;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
            decals.Enqueue(q);
            while (decals.Count > MaxDecals) { var old = decals.Dequeue(); if (old) Destroy(old); }
            return q;
        }

        // ---------------------------------------------------------------- effects
        static IEnumerator FlashRoutine(Transform muzzle, Vector3 direction, float size, bool suppressed)
        {
            var go = new GameObject("MuzzleFlash");
            go.transform.SetParent(muzzle, false);
            go.layer = muzzle.gameObject.layer;
            go.transform.rotation = direction.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(direction) : muzzle.rotation;
            go.transform.localScale = new Vector3(1f / Mathf.Max(0.0001f, muzzle.lossyScale.x),
                                                  1f / Mathf.Max(0.0001f, muzzle.lossyScale.y),
                                                  1f / Mathf.Max(0.0001f, muzzle.lossyScale.z));
            float s = size * Random.Range(0.8f, 1.25f);
            // front star (faces along the barrel) + two crossed side flames
            Quad(go.transform, Vector3.forward * s * 0.15f, Quaternion.Euler(0, 0, Random.Range(0f, 360f)), new Vector2(s * 1.3f, s * 1.3f));
            for (int i = 0; i < 2; i++)
            {
                var rot = Quaternion.AngleAxis(i * 90f + Random.Range(-15f, 15f), Vector3.forward) * Quaternion.Euler(0f, 90f, 0f);
                Quad(go.transform, Vector3.forward * s * 0.9f, rot, new Vector2(s * 2.2f, s * 0.9f));
            }
            Light l = null;
            if (!suppressed)
            {
                l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1f, 0.72f, 0.4f);
                l.range = 8f;
                l.intensity = 6f;
                l.shadows = LightShadows.None;
            }
            // full brightness for one frame, then a very quick fade
            yield return null;
            for (float t = 0; t < 0.04f; t += Time.deltaTime)
            {
                float k = 1f - t / 0.04f;
                go.transform.localScale *= 0.92f;
                if (l) l.intensity = 6f * k;
                yield return null;
            }
            Destroy(go);
        }

        static void Quad(Transform parent, Vector3 pos, Quaternion rot, Vector2 size)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.layer = parent.gameObject.layer;
            q.transform.SetParent(parent, false);
            q.transform.localPosition = pos;
            q.transform.localRotation = rot;
            q.transform.localScale = new Vector3(size.x, size.y, 1f);
            var r = q.GetComponent<Renderer>();
            r.sharedMaterial = glowMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        static IEnumerator TracerRoutine(Vector3 from, Vector3 to, float width)
        {
            var go = new GameObject("Tracer");
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = tracerMat;
            lr.positionCount = 2;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            Vector3 dir = to - from;
            float dist = dir.magnitude;
            dir /= Mathf.Max(0.001f, dist);
            const float speed = 320f, streak = 2.5f;   // a bright streak, not a full line
            for (float d = 0f; d < dist + streak; d += speed * Time.deltaTime)
            {
                float head = Mathf.Min(d, dist), tail = Mathf.Clamp(d - streak, 0f, dist);
                lr.SetPosition(0, from + dir * tail);
                lr.SetPosition(1, from + dir * head);
                yield return null;
            }
            Destroy(go);
        }

        // ---------------------------------------------------------------- setup helpers
        static Material MakeMaterial(string resource, Texture2D tex, Color color)
        {
            var baseMat = Resources.Load<Material>(resource);
            Material m;
            if (baseMat) m = new Material(baseMat);
            else
            {
                var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (!sh) sh = Shader.Find("Sprites/Default");
                m = new Material(sh);
            }
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            m.mainTexture = tex;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            m.color = color;
            return m;
        }

        static ParticleSystem MakeSystem(string name, Material mat, float gravity, float life)
        {
            var go = new GameObject(name);
            go.transform.SetParent(runner.transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = gravity;
            main.startLifetime = life;
            main.maxParticles = 300;
            var em = ps.emission; em.enabled = false;
            var shape = ps.shape; shape.enabled = false;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, gravity < 0 ? AnimationCurve.Linear(0, 0.6f, 1, 1.6f)
                                                                         : AnimationCurve.Linear(0, 1f, 1, 0.3f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = gravity < 0 ? ParticleSystemRenderMode.Billboard : ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.04f;
            r.lengthScale = 1f;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        /// <summary>Soft round glow; with star = true adds 6 rays (muzzle flash look).</summary>
        static Texture2D MakeTexture(int size, bool star)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float a = Mathf.Clamp01(1f - r);
                    a = a * a;
                    if (star)
                    {
                        float ang = Mathf.Atan2(v, u);
                        float rays = Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * 3f)), 12f) * Mathf.Clamp01(1f - r * 0.9f);
                        a = Mathf.Clamp01(a * 1.3f + rays * 0.8f);
                    }
                    byte c = (byte)(255 * Mathf.Clamp01(0.6f + a * 0.4f));
                    px[y * size + x] = new Color32(255, c, c, (byte)(255 * a));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }
    }
}
