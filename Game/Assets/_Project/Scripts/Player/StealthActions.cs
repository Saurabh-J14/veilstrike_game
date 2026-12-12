using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Veilstrike.AI;
using Veilstrike.Combat;
using Veilstrike.Controls;
using Veilstrike.UI;

namespace Veilstrike.Player
{
    /// <summary>
    /// Close-quarters stealth, one context button (F on PC):
    ///   TAKEDOWN   - behind an unaware guard: a silent kill, no scream, no alarm.
    ///   CARRY BODY - next to a dead guard: drag him (gun away, half speed). Firing drops him.
    ///   DROP BODY  - put him down; in a dark corner or behind a wall nobody will find him.
    /// A guard who sees a body searches the area (no full alarm); see EnemyAI.LookForBodies.
    /// Added to the agent by the HUD.
    /// </summary>
    public class StealthActions : MonoBehaviour
    {
        enum Offer { None, Takedown, Carry, Drop }

        PlayerWeapons weapons;
        PlayerController controller;
        Health health;
        AudioSource source;
        static AudioClip thud, grab;

        EnemyAI target, carried;
        readonly List<Collider> carriedColliders = new List<Collider>();
        Offer offer;

        GameObject promptRoot;
        TextMeshProUGUI promptAction, promptTitle;
        Image promptGlyph;
        TextMeshProUGUI notice;
        float noticeUntil;

        public bool Carrying => carried;

        void Awake()
        {
            weapons = GetComponent<PlayerWeapons>();
            controller = GetComponent<PlayerController>();
            health = GetComponent<Health>();
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            if (!thud) { thud = Thud(); grab = Grab(); }
        }

        void Start()
        {
            BuildUI();
            EnemyAI.BodyDiscovered += OnBodyDiscovered;
        }

        void OnDestroy() => EnemyAI.BodyDiscovered -= OnBodyDiscovered;

        void OnDisable()
        {
            Drop();
            if (promptRoot) promptRoot.SetActive(false);
        }

        void BuildUI()
        {
            var canvas = UIKit.Canvas("StealthUI", 20);
            var root = (RectTransform)canvas.transform;
            var rt = UIKit.Rect("Prompt", root, new Vector2(0.5f, 0), new Vector2(0, 390), new Vector2(520, 110));
            var bg = UIKit.Panel(rt, new Color(0.06f, 0.03f, 0.03f, 0.88f));
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            b.onClick.AddListener(GameInput.PressStealthAction);
            rt.gameObject.AddComponent<PressScale>();
            var icon = UIKit.Rect("Icon", rt, new Vector2(0, 0.5f), new Vector2(64, 0), new Vector2(78, 78));
            UIKit.Image(icon, new Color(0.85f, 0.2f, 0.15f), "Circle");
            var ic = UIKit.Rect("Glyph", icon, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(44, 44));
            promptGlyph = UIKit.Image(ic, Color.white, "Icon_Crouch");
            promptAction = UIKit.Label(rt, "", 24, new Vector2(0, 0.5f), new Vector2(310, 20), new Vector2(380, 34),
                                       new Color(1f, 0.45f, 0.35f), TextAlignmentOptions.Left, FontStyles.Bold);
            promptAction.characterSpacing = 6;
            promptTitle = UIKit.Label(rt, "", 26, new Vector2(0, 0.5f), new Vector2(310, -16), new Vector2(380, 40),
                                      UIKit.Text, TextAlignmentOptions.Left, FontStyles.Bold);
            promptRoot = rt.gameObject;
            promptRoot.SetActive(false);

            notice = UIKit.Label(root, "", 30, new Vector2(0.5f, 0.5f), new Vector2(0, 220), new Vector2(1000, 50),
                                 new Color(1f, 0.75f, 0.3f), TextAlignmentOptions.Center, FontStyles.Bold);
            notice.outlineWidth = 0.2f;
            notice.outlineColor = new Color32(0, 0, 0, 180);
            notice.characterSpacing = 4;
        }

        void Update()
        {
            bool dead = health && health.IsDead;
            if (dead || (controller && controller.IsClimbing)) Drop();
            if (carried && weapons && !weapons.Holstered) Drop();   // drew the gun (fire): let go
            if (carried && (!carried.Carried || !carried)) { carried = null; Release(); }

            offer = Offer.None;
            target = null;
            bool hudHidden = TouchControlsHUD.Instance && TouchControlsHUD.Instance.HiddenByHud;   // result card / cutscene
            if (!dead && !hudHidden && !GameInput.BinocularsOn)
            {
                if (carried) offer = Offer.Drop;
                else if ((target = FindTakedown()) != null) offer = Offer.Takedown;
                else if ((target = FindBody()) != null) offer = Offer.Carry;
            }
            ShowPrompt();

            if (GameInput.ConsumeStealthAction())
            {
                switch (offer)
                {
                    case Offer.Takedown: DoTakedown(target); break;
                    case Offer.Carry: Carry(target); break;
                    case Offer.Drop: Drop(); break;
                }
            }
            if (notice.text.Length > 0 && Time.time > noticeUntil) notice.text = "";
        }

        void LateUpdate()
        {
            if (!carried) return;
            // dragged by the shoulders, a step behind the agent
            var p = transform.position - transform.forward * 1.1f;
            var body = carried.transform;
            body.position = Vector3.Lerp(body.position, new Vector3(p.x, transform.position.y, p.z), 1f - Mathf.Exp(-12f * Time.deltaTime));
            var face = transform.position - body.position;
            face.y = 0f;
            if (face.sqrMagnitude > 0.01f) body.rotation = Quaternion.LookRotation(-face.normalized);
        }

        EnemyAI FindTakedown()
        {
            EnemyAI best = null;
            float bestD = float.MaxValue;
            foreach (var g in EnemyAI.All)
            {
                if (!g || !g.CanBeTakenDownBy(transform)) continue;
                float d = (g.transform.position - transform.position).sqrMagnitude;
                if (d < bestD) { bestD = d; best = g; }
            }
            return best;
        }

        EnemyAI FindBody()
        {
            EnemyAI best = null;
            float bestD = 1.8f * 1.8f;
            foreach (var g in EnemyAI.All)
            {
                if (!g || g.State != GuardState.Dead || g.Carried) continue;
                float d = (g.transform.position - transform.position).sqrMagnitude;
                if (d < bestD) { bestD = d; best = g; }
            }
            return best;
        }

        void ShowPrompt()
        {
            bool show = offer != Offer.None;
            if (promptRoot.activeSelf != show) promptRoot.SetActive(show);
            if (!show) return;
            switch (offer)
            {
                case Offer.Takedown: promptAction.text = "TAKEDOWN"; promptTitle.text = "Silent kill"; promptGlyph.sprite = UIKit.Sprite("Icon_Crouch"); break;
                case Offer.Carry: promptAction.text = "CARRY BODY"; promptTitle.text = "Hide him in the dark"; promptGlyph.sprite = UIKit.Sprite("Icon_Bag"); break;
                case Offer.Drop: promptAction.text = "DROP BODY"; promptTitle.text = StealthLight.LevelAt(transform.position + Vector3.up * 0.5f, transform) < 0.25f ? "Well hidden here" : "Visible here"; promptGlyph.sprite = UIKit.Sprite("Icon_Drop"); break;
            }
        }

        void DoTakedown(EnemyAI g)
        {
            if (!g) return;
            g.Takedown(gameObject);
            source.PlayOneShot(thud, 0.8f);
            Missions.MissionStats.Current.takedowns++;
            Notice("TAKEDOWN", new Color(1f, 0.45f, 0.35f));
        }

        void Carry(EnemyAI g)
        {
            if (!g) return;
            carried = g;
            g.Carried = true;
            carriedColliders.Clear();
            foreach (var c in g.GetComponentsInChildren<Collider>())
                if (c.enabled) { c.enabled = false; carriedColliders.Add(c); }
            if (weapons && !weapons.Holstered) weapons.SetHolstered(true);
            if (controller) controller.SpeedMultiplier = 0.55f;
            source.PlayOneShot(grab, 0.6f);
        }

        void Drop()
        {
            if (!carried) return;
            var body = carried.transform;
            var top = body.position + Vector3.up * 1.2f;
            if (Physics.Raycast(top, Vector3.down, out var hit, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && !hit.transform.IsChildOf(transform))
                body.position = hit.point;
            carried.Carried = false;
            carried = null;
            Release();
            source.PlayOneShot(thud, 0.4f);
        }

        void Release()
        {
            foreach (var c in carriedColliders) if (c) c.enabled = true;
            carriedColliders.Clear();
            if (controller) controller.SpeedMultiplier = 1f;
        }

        void OnBodyDiscovered(EnemyAI body) => Notice("A BODY WAS FOUND - GUARDS ARE SEARCHING", new Color(1f, 0.75f, 0.3f));

        void Notice(string text, Color c)
        {
            if (!notice) return;
            notice.text = text;
            notice.color = c;
            noticeUntil = Time.time + 2.2f;
        }

        // ---- small generated sounds (no audio files needed)
        static AudioClip Thud()
        {
            int rate = 44100, n = rate / 4;
            var d = new float[n];
            var rng = new System.Random(5);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float body = Mathf.Sin(2 * Mathf.PI * (95f - 40f * t) * t) * Mathf.Exp(-t * 18f);
                float cloth = (float)(rng.NextDouble() * 2 - 1) * Mathf.Exp(-t * 35f) * 0.35f;
                d[i] = (body + cloth) * 0.8f;
            }
            var c = AudioClip.Create("TakedownThud", n, 1, rate, false);
            c.SetData(d, 0);
            return c;
        }

        static AudioClip Grab()
        {
            int rate = 44100, n = (int)(rate * 0.35f);
            var d = new float[n];
            var rng = new System.Random(9);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                lp = Mathf.Lerp(lp, (float)(rng.NextDouble() * 2 - 1), 0.08f);   // cloth rustle
                d[i] = lp * Mathf.Sin(Mathf.PI * t / 0.35f) * 1.6f;
            }
            var c = AudioClip.Create("BodyGrab", n, 1, rate, false);
            c.SetData(d, 0);
            return c;
        }
    }
}
