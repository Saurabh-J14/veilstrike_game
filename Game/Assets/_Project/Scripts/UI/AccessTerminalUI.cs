using System.Collections;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Veilstrike.Combat;
using Veilstrike.Controls;
using Veilstrike.Core;
using Veilstrike.Missions;
using Veilstrike.World;

namespace Veilstrike.UI
{
    /// <summary>
    /// The screen the agent works on at an <see cref="AccessPanel"/>. It looks like the panel's own terminal:
    /// a boot log typed line by line, the code display, a keypad, the intel the agent carries (if any), and
    /// HACK BYPASS (slow brute force with live progress). Release panels show a single RELEASE LOCK button.
    /// The game keeps running - guards still patrol while you stand at the panel.
    /// Also owns the OPERATE prompt shown when you stand next to a panel.
    /// </summary>
    public class AccessTerminalUI : MonoBehaviour
    {
        static AccessTerminalUI instance;
        static Transform player;
        public static bool IsOpen => instance && instance.panel;

        static readonly Color Green = new Color(0.35f, 1f, 0.6f);
        static readonly Color GreenDim = new Color(0.2f, 0.55f, 0.35f);
        static readonly Color Screen = new Color(0.015f, 0.05f, 0.04f, 0.97f);

        /// <summary>The agent (tag Player), found once.</summary>
        public static Transform Player
        {
            get
            {
                if (!player)
                {
                    var p = GameObject.FindWithTag("Player");
                    if (p) player = p.transform;
                }
                return player && player.gameObject.activeInHierarchy ? player : null;   // hidden in a cutscene = not there
            }
        }

        AccessPanel offered, panel;
        GameObject prompt;
        TextMeshProUGUI promptLabel;
        RectTransform screen, keypadRoot;
        TextMeshProUGUI header, log, status, intelLine;
        TextMeshProUGUI[] digits;
        Image progressFill;
        GameObject progressRoot, bypassButton, releaseButton;
        readonly StringBuilder logText = new StringBuilder();
        string entered = "";
        bool busy;
        Coroutine running;
        AudioSource chatter;

        static AccessTerminalUI Ensure()
        {
            if (instance) return instance;
            var canvas = UIKit.Canvas("AccessTerminalUI", 30);
            instance = canvas.gameObject.AddComponent<AccessTerminalUI>();
            instance.Build((RectTransform)canvas.transform);
            return instance;
        }

        public static void Offer(AccessPanel p)
        {
            var ui = Ensure();
            if (ui.offered == p) return;
            ui.offered = p;
        }

        public static void Withdraw(AccessPanel p)
        {
            if (instance && instance.offered == p) instance.offered = null;
        }

        // ---- the same prompt for any other action (free a prisoner, ...): last one offered wins
        MonoBehaviour actionOwner;
        string actionLabel;
        System.Action actionUse;

        /// <summary>Show "[E] label" while the agent is close to <paramref name="owner"/>; E / tap runs <paramref name="use"/>.</summary>
        public static void OfferAction(MonoBehaviour owner, string label, System.Action use)
        {
            var ui = Ensure();
            ui.actionOwner = owner;
            ui.actionLabel = label;
            ui.actionUse = use;
        }

        public static void WithdrawAction(MonoBehaviour owner)
        {
            if (instance && instance.actionOwner == owner) { instance.actionOwner = null; instance.actionUse = null; }
        }

        void UseAction()
        {
            var use = actionUse;
            actionOwner = null;
            actionUse = null;
            use?.Invoke();
        }

        public static void Close()
        {
            if (!instance || !instance.panel) return;
            instance.CloseScreen();
        }

        // ------------------------------------------------------------------ layout
        void Build(RectTransform root)
        {
            // prompt: transparent strip (still tappable) with a key badge and outlined text, nothing behind the words
            var pr = UIKit.Rect("OperatePrompt", root, new Vector2(0.5f, 0), new Vector2(0, 400), new Vector2(640, 90));
            // on phones it is the only way to act (there is no USE button), so it looks like a button there
            var hit = UIKit.Image(pr, Application.isMobilePlatform ? new Color(0.04f, 0.06f, 0.08f, 0.85f) : new Color(0, 0, 0, 0), null, true);
            var pb = pr.gameObject.AddComponent<Button>();
            pb.targetGraphic = hit;
            pr.gameObject.AddComponent<PressScale>();
            pb.onClick.AddListener(() => { if (offered) Open(offered); else if (actionOwner) UseAction(); });
            var badge = UIKit.Rect("Key", pr, new Vector2(0, 0.5f), new Vector2(40, 0), new Vector2(64, 64));
            UIKit.Image(badge, new Color(0, 0, 0, 0), "Icon_Settings");
            var keyBox = UIKit.Rect("KeyBox", pr, new Vector2(0, 0.5f), new Vector2(40, 0), new Vector2(64, 64));
            UIKit.Image(keyBox, new Color(UIKit.Accent.r, UIKit.Accent.g, UIKit.Accent.b, 0.9f), null);
            badge.gameObject.SetActive(false);
            var key = UIKit.Label(keyBox, Application.isMobilePlatform ? "TAP" : "E", Application.isMobilePlatform ? 22 : 34,
                                  new Color(0.08f, 0.06f, 0.03f), TextAlignmentOptions.Center, FontStyles.Bold);
            UIKit.Stretch(key.rectTransform);
            promptLabel = UIKit.Label(pr, "OPERATE", 32, new Vector2(0, 0.5f), new Vector2(360, 0), new Vector2(560, 70),
                                      UIKit.Text, TextAlignmentOptions.Left, FontStyles.Bold);
            promptLabel.characterSpacing = 4;
            promptLabel.textWrappingMode = TextWrappingModes.NoWrap;
            promptLabel.overflowMode = TextOverflowModes.Overflow;
            promptLabel.outlineWidth = 0.22f;
            promptLabel.outlineColor = new Color32(0, 0, 0, 220);
            prompt = pr.gameObject;
            prompt.SetActive(false);

            // terminal screen
            screen = UIKit.Stretch(UIKit.Rect("Screen", root));
            UIKit.Image(screen, new Color(0, 0, 0, 0.6f), null, true);
            var frame = UIKit.Rect("Frame", screen, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1260, 820));
            UIKit.Image(frame, GreenDim, null, true);
            var face = UIKit.Rect("Face", frame, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1250, 810));
            UIKit.Image(face, Screen, null, true);

            header = UIKit.Label(face, "", 30, new Vector2(0, 1), new Vector2(400, -45), new Vector2(740, 44), Green, TextAlignmentOptions.Left, FontStyles.Bold);
            header.characterSpacing = 4;
            UIKit.Label(face, "SECURE ACCESS TERMINAL  v3.1", 18, new Vector2(1, 1), new Vector2(-200, -45), new Vector2(360, 30),
                        GreenDim, TextAlignmentOptions.Right, FontStyles.Bold).characterSpacing = 3;
            var line = UIKit.Rect("Rule", face, new Vector2(0.5f, 1), new Vector2(0, -80), new Vector2(1190, 2));
            UIKit.Image(line, GreenDim, null);

            // left: log + intel + bypass progress
            log = UIKit.Label(face, "", 22, new Vector2(0.5f, 0.5f), new Vector2(-300, 90), new Vector2(580, 450), Green, TextAlignmentOptions.TopLeft);
            log.textWrappingMode = TextWrappingModes.Normal;
            log.overflowMode = TextOverflowModes.Truncate;
            intelLine = UIKit.Label(face, "", 22, new Vector2(0.5f, 0.5f), new Vector2(-300, -205), new Vector2(580, 80), UIKit.Accent, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            intelLine.textWrappingMode = TextWrappingModes.Normal;
            var pg = UIKit.Rect("Progress", face, new Vector2(0.5f, 0.5f), new Vector2(-300, -150), new Vector2(580, 16));
            progressFill = UIKit.ProgressBar(pg, Green);
            progressRoot = pg.gameObject;

            // right: code display, status, keypad
            keypadRoot = UIKit.Rect("Keypad", face, new Vector2(0.5f, 0.5f), new Vector2(300, 0), new Vector2(560, 700));
            digits = new TextMeshProUGUI[6];
            for (int i = 0; i < digits.Length; i++)
            {
                var d = UIKit.Rect("Digit" + i, keypadRoot, new Vector2(0.5f, 0.5f), new Vector2(0, 260), new Vector2(84, 100));
                UIKit.Image(d, new Color(0.03f, 0.12f, 0.08f, 1f), null);
                digits[i] = UIKit.Label(d, "", 64, Green, TextAlignmentOptions.Center, FontStyles.Bold);
                UIKit.Stretch(digits[i].rectTransform);
            }
            status = UIKit.Label(keypadRoot, "", 24, new Vector2(0.5f, 0.5f), new Vector2(0, 180), new Vector2(540, 36), Green, TextAlignmentOptions.Center, FontStyles.Bold);
            status.characterSpacing = 3;
            string[] keys = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "CLR", "0", "OK" };
            for (int i = 0; i < keys.Length; i++)
            {
                string k = keys[i];
                var b = UIKit.Button(keypadRoot, k, () => Key(k), k == "OK" ? UIKit.Style.Primary : UIKit.Style.Secondary, null, 36);
                var rt = (RectTransform)b.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2((i % 3 - 1) * 150, 90 - (i / 3) * 104);
                rt.sizeDelta = new Vector2(136, 92);
            }

            var release = UIKit.Button(face, "RELEASE LOCK", () => { if (!busy) running = StartCoroutine(Release()); }, UIKit.Style.Primary, "Icon_Play", 34);
            var rrt = (RectTransform)release.transform;
            rrt.anchorMin = rrt.anchorMax = new Vector2(0.5f, 0.5f);
            rrt.anchoredPosition = new Vector2(300, 40);
            rrt.sizeDelta = new Vector2(440, 140);
            releaseButton = release.gameObject;

            // bottom: bypass + exit
            var bypass = UIKit.Button(face, "HACK BYPASS", () => { if (!busy) running = StartCoroutine(Bypass()); }, UIKit.Style.Danger, "Icon_Settings", 28);
            var brt = (RectTransform)bypass.transform;
            brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0);
            brt.anchoredPosition = new Vector2(-300, 70);
            brt.sizeDelta = new Vector2(400, 86);
            bypassButton = bypass.gameObject;
            var exit = UIKit.Button(face, "EXIT", CloseScreen, UIKit.Style.Ghost, "Icon_Back", 28);
            exit.gameObject.AddComponent<Controls.BackAction>();   // Android Back presses it
            var ert = (RectTransform)exit.transform;
            ert.anchorMin = ert.anchorMax = new Vector2(0.5f, 0);
            ert.anchoredPosition = new Vector2(300, 70);
            ert.sizeDelta = new Vector2(300, 86);

            chatter = gameObject.AddComponent<AudioSource>();
            chatter.loop = true;
            chatter.playOnAwake = false;
            chatter.spatialBlend = 0f;
            chatter.volume = 0.5f;

            screen.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ open / close
        void Open(AccessPanel p)
        {
            if (panel || PauseMenu.IsOpen || InventoryScreen.IsOpen) return;
            panel = p;
            busy = false;
            entered = "";
            logText.Clear();
            log.text = "";
            GameInput.ResetAll();
            if (TouchControlsHUD.Instance) TouchControlsHUD.Instance.SetVisible(false);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            screen.gameObject.SetActive(true);
            prompt.SetActive(false);

            header.text = $"ACCESS CONTROL  |  {p.panelName}";
            bool keypad = p.NeedsCode;
            keypadRoot.gameObject.SetActive(keypad);
            releaseButton.SetActive(!keypad);
            bypassButton.SetActive(keypad);
            progressRoot.SetActive(false);
            for (int i = 0; i < digits.Length; i++)
            {
                bool used = keypad && i < p.code.Length;
                digits[i].transform.parent.gameObject.SetActive(used);
                ((RectTransform)digits[i].transform.parent).anchoredPosition = new Vector2((i - (p.code.Length - 1) / 2f) * 96, 260);
            }
            var intel = p.KnownIntel();
            intelLine.text = intel != null && !string.IsNullOrEmpty(intel.code)
                ? $"INTEL ON FILE: {intel.title.ToUpperInvariant()}\nCODE  {intel.code}"
                : keypad ? "No code on file. Find it, or hack the lock (slow - stay hidden)." : "";
            ShowDigits();
            SetStatus(p.LockedOut ? "KEYPAD LOCKED - BYPASS ONLY" : keypad ? "ENTER ACCESS CODE" : "EXIT RELEASE", p.LockedOut ? UIKit.Danger : Green);
            running = StartCoroutine(Boot(p));
        }

        void CloseScreen()
        {
            if (running != null) StopCoroutine(running);
            running = null;
            chatter.Stop();
            busy = false;
            panel = null;
            screen.gameObject.SetActive(false);
            if (TouchControlsHUD.Instance) TouchControlsHUD.Instance.SetVisible(true);
        }

        // ------------------------------------------------------------------ actions
        void Key(string k)
        {
            if (!panel || busy || panel.LockedOut || !panel.NeedsCode) return;
            Beep();
            if (k == "CLR") { entered = ""; ShowDigits(); return; }
            if (k == "OK") { Submit(); return; }
            if (entered.Length < panel.code.Length) entered += k;
            ShowDigits();
            if (entered.Length == panel.code.Length) Submit();
        }

        void Submit()
        {
            if (entered.Length < panel.code.Length) { SetStatus("CODE INCOMPLETE", UIKit.Accent); return; }
            if (entered == panel.code) { running = StartCoroutine(Granted()); return; }
            panel.FailedAttempts++;
            int left = panel.maxAttempts - panel.FailedAttempts;
            CombatAudio.Instance?.PlayUI(CombatAudio.Instance.accessDenied, 0.8f);
            entered = "";
            ShowDigits();
            if (left > 0)
            {
                SetStatus($"ACCESS DENIED - {left} ATTEMPT{(left == 1 ? "" : "S")} LEFT", UIKit.Danger);
                AddLog("> AUTH FAIL. Attempt logged.");
                return;
            }
            // too many failures: the system raises the alarm and only a bypass will do now
            panel.LockedOut = true;
            SetStatus("KEYPAD LOCKED - SECURITY ALERTED", UIKit.Danger);
            AddLog("> INTRUSION ALERT SENT TO SECURITY");
            if (Services.TryGet<MissionManager>(out var m)) m.ReportAlarm();
            NoiseSystem.Emit(panel.transform.position, 45f, NoiseKind.Alarm, panel.gameObject);
            Broadcast.Say("Overwatch: You tripped their security! Guards are on the way - finish it or get out of there.");
        }

        IEnumerator Boot(AccessPanel p)
        {
            busy = true;
            yield return TypeLine("BOOT ACCESS CONTROLLER ... OK");
            yield return TypeLine($"DEVICE: {p.panelName} LOCK");
            yield return TypeLine("MAGLOCK STATUS: ENGAGED");
            yield return TypeLine(p.NeedsCode ? "AUTH: KEYPAD PIN REQUIRED" : "AUTH: INTERNAL RELEASE");
            busy = false;
            running = null;
        }

        IEnumerator Bypass()
        {
            busy = true;
            SetStatus("BYPASS IN PROGRESS", UIKit.Accent);
            progressRoot.SetActive(true);
            progressFill.fillAmount = 0;
            if (CombatAudio.Instance && CombatAudio.Instance.dataChatter) { chatter.clip = CombatAudio.Instance.dataChatter; chatter.Play(); }
            string[] steps =
            {
                "> Opening service port 4407...", "> Dumping controller memory...", "> Key table found (AES-128)",
                "> Brute-forcing PIN space...", "> Injecting override token...",
            };
            float dur = Mathf.Max(3f, panel.bypassSeconds);
            int step = 0;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float k = t / dur;
                progressFill.fillAmount = k;
                if (step < steps.Length && k >= step / (float)steps.Length) AddLog(steps[step++]);
                // digits flicker while the PIN space is searched
                if (Time.frameCount % 3 == 0)
                {
                    var sb = new StringBuilder();
                    for (int i = 0; i < panel.code.Length; i++)
                        sb.Append(k > (i + 1f) / (panel.code.Length + 1f) ? panel.code[i] : (char)('0' + Random.Range(0, 10)));
                    entered = sb.ToString();
                    ShowDigits();
                }
                yield return null;
            }
            chatter.Stop();
            progressFill.fillAmount = 1;
            entered = panel.code;
            ShowDigits();
            yield return Granted();
        }

        IEnumerator Release()
        {
            busy = true;
            SetStatus("RELEASING LOCK...", UIKit.Accent);
            progressRoot.SetActive(true);
            for (float t = 0; t < 1.6f; t += Time.deltaTime) { progressFill.fillAmount = t / 1.6f; yield return null; }
            yield return Granted();
        }

        IEnumerator Granted()
        {
            busy = true;
            CombatAudio.Instance?.PlayUI(CombatAudio.Instance.accessGranted, 0.9f);
            SetStatus("ACCESS GRANTED", Green);
            AddLog("> ACCESS GRANTED. MAGLOCK RELEASED.");
            var p = panel;
            yield return new WaitForSeconds(1.1f);
            Debug.Log($"[AccessPanel] {p.panelName}: access granted");
            p.Grant();
            running = null;   // don't let CloseScreen stop this coroutine mid-way
            CloseScreen();
        }

        // ------------------------------------------------------------------ helpers
        IEnumerator TypeLine(string text)
        {
            int start = logText.Length;
            logText.AppendLine(text);
            string full = logText.ToString();
            for (int i = start; i <= full.Length; i += 2)
            {
                log.text = full.Substring(0, Mathf.Min(i, full.Length));
                yield return null;
            }
            log.text = full;
        }

        void AddLog(string text)
        {
            logText.AppendLine(text);
            // keep the last lines visible
            var lines = logText.ToString().Split('\n');
            if (lines.Length > 15) { logText.Clear(); logText.Append(string.Join("\n", lines, lines.Length - 15, 15)); }
            log.text = logText.ToString();
        }

        void SetStatus(string s, Color c) { status.text = s; status.color = c; }

        void ShowDigits()
        {
            if (!panel) return;
            for (int i = 0; i < panel.code.Length && i < digits.Length; i++)
                digits[i].text = i < entered.Length ? entered[i].ToString() : "_";
        }

        void Beep() => CombatAudio.Instance?.PlayUI(CombatAudio.Instance.keypadBeep, 0.6f);

        void Update()
        {
            // prompt next to a panel
            bool menus = PauseMenu.IsOpen || InventoryScreen.IsOpen;
            bool canOffer = offered && !panel && !offered.Granted && !menus;
            bool canAct = !canOffer && actionOwner && !panel && !menus;
            if (prompt.activeSelf != (canOffer || canAct)) prompt.SetActive(canOffer || canAct);
            if (canOffer)
            {
                promptLabel.text = $"OPERATE  {offered.panelName}";
                if (GameInput.ConsumeInteract()) Open(offered);
            }
            else if (canAct)
            {
                promptLabel.text = actionLabel;
                if (GameInput.ConsumeInteract()) UseAction();
            }
            if (!panel) return;

            GameInput.ResetAll();   // no walking or shooting while your hands are on the keypad
            if (Player && (Player.position - panel.transform.position).sqrMagnitude > 9f) { CloseScreen(); return; }
            if (!panel.NeedsCode || busy) return;
            // physical keyboard: digits, Enter, Backspace (new Input System, or the old one if that is active)
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null) return;
            for (int d = 0; d <= 9; d++)
                if (kb[TopDigits[d]].wasPressedThisFrame || kb[PadDigits[d]].wasPressedThisFrame) Key(d.ToString());
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) Key("OK");
            if (kb.backspaceKey.wasPressedThisFrame) Key("CLR");
#elif ENABLE_LEGACY_INPUT_MANAGER
            for (int d = 0; d <= 9; d++)
                if (Input.GetKeyDown(KeyCode.Alpha0 + d) || Input.GetKeyDown(KeyCode.Keypad0 + d)) Key(d.ToString());
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) Key("OK");
            if (Input.GetKeyDown(KeyCode.Backspace)) Key("CLR");
#endif
        }

#if ENABLE_INPUT_SYSTEM
        // spelled out: in the Input System's Key enum Digit0 comes after Digit9
        static readonly UnityEngine.InputSystem.Key[] TopDigits =
        {
            UnityEngine.InputSystem.Key.Digit0, UnityEngine.InputSystem.Key.Digit1, UnityEngine.InputSystem.Key.Digit2,
            UnityEngine.InputSystem.Key.Digit3, UnityEngine.InputSystem.Key.Digit4, UnityEngine.InputSystem.Key.Digit5,
            UnityEngine.InputSystem.Key.Digit6, UnityEngine.InputSystem.Key.Digit7, UnityEngine.InputSystem.Key.Digit8,
            UnityEngine.InputSystem.Key.Digit9,
        };
        static readonly UnityEngine.InputSystem.Key[] PadDigits =
        {
            UnityEngine.InputSystem.Key.Numpad0, UnityEngine.InputSystem.Key.Numpad1, UnityEngine.InputSystem.Key.Numpad2,
            UnityEngine.InputSystem.Key.Numpad3, UnityEngine.InputSystem.Key.Numpad4, UnityEngine.InputSystem.Key.Numpad5,
            UnityEngine.InputSystem.Key.Numpad6, UnityEngine.InputSystem.Key.Numpad7, UnityEngine.InputSystem.Key.Numpad8,
            UnityEngine.InputSystem.Key.Numpad9,
        };
#endif

        void OnDestroy() { if (instance == this) instance = null; }
    }
}
