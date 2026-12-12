using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Veilstrike.Core;
using Veilstrike.Missions;
using Veilstrike.Online;
using Veilstrike.Progression;
using Veilstrike.Save;

namespace Veilstrike.UI
{
    /// <summary>
    /// The whole main menu, built in code with UIKit:
    ///   Agents   - choose / create an agent (local accounts)
    ///   Home     - agent card, CAMPAIGN, CO-OP, ARSENAL (weapon loadout), SETTINGS
    ///   Missions - mission cards + briefing + DEPLOY
    /// </summary>
    public class MainMenuController : MonoBehaviour
    {
        RectTransform root, screen;
        IAuthService auth;
        MissionManager missions;
        PlayerSession session;
        MissionDefinition selected;

        void Start()
        {
            auth = Services.Get<IAuthService>();
            missions = Services.Get<MissionManager>();
            session = Services.Get<PlayerSession>();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            var canvas = UIKit.Canvas("MainMenu", 10);
            root = (RectTransform)canvas.transform;
            BuildBackground();
            if (auth.IsSignedIn && session.HasProfile) ShowHome(); else ShowAgents();
        }

        void BuildBackground()
        {
            var bg = UIKit.Stretch(UIKit.Rect("Bg", root));
            UIKit.Image(bg, UIKit.Bg, null, true);
            var glow = UIKit.Stretch(UIKit.Rect("Glow", root));
            UIKit.Image(glow, new Color(0.16f, 0.24f, 0.32f, 0.55f), "Gradient");
            var emblem = UIKit.Rect("BigEmblem", root, new Vector2(1, 0.5f), new Vector2(-330, -40), new Vector2(900, 900));
            UIKit.Image(emblem, new Color(1, 1, 1, 0.05f), "Logo_Emblem");
            var vig = UIKit.Stretch(UIKit.Rect("Vignette", root));
            UIKit.Image(vig, Color.white, "Vignette");
            FpsCounter.Create(root);
        }

        RectTransform NewScreen(string name)
        {
            if (screen) Destroy(screen.gameObject);
            screen = UIKit.Stretch(UIKit.Rect(name, root));
            var f = UIFader.Get(screen.gameObject);
            screen.GetComponent<CanvasGroup>().alpha = 0;
            f.Fade(1, 0.2f);
            return screen;
        }

        void Logo(RectTransform parent, Vector2 anchor, Vector2 pos, float scale = 1f)
        {
            var e = UIKit.Rect("Emblem", parent, anchor, pos + new Vector2(-230 * scale, 0), new Vector2(120 * scale, 120 * scale));
            UIKit.Image(e, Color.white, "Logo_Emblem");
            var t = UIKit.Label(parent, "VEILSTRIKE", 72 * scale, anchor, pos + new Vector2(70 * scale, 12 * scale), new Vector2(520 * scale, 90 * scale),
                                UIKit.Text, TextAlignmentOptions.Left, FontStyles.Bold);
            t.characterSpacing = 14;
            var s = UIKit.Label(parent, "COVERT OPERATIONS", 22 * scale, anchor, pos + new Vector2(70 * scale, -40 * scale), new Vector2(520 * scale, 30 * scale),
                                UIKit.Accent, TextAlignmentOptions.Left, FontStyles.Bold);
            s.characterSpacing = 10;
        }

        // ================================================================ AGENTS
        void ShowAgents()
        {
            var s = NewScreen("Agents");
            Logo(s, new Vector2(0.5f, 1), new Vector2(0, -130));

            var card = UIKit.Rect("Card", s, new Vector2(0.5f, 0.5f), new Vector2(0, -90), new Vector2(980, 640));
            UIKit.Panel(card);
            var title = UIKit.Label(card, "SELECT AGENT", 36, new Vector2(0.5f, 1), new Vector2(0, -55), new Vector2(900, 50),
                                    UIKit.Text, TextAlignmentOptions.Center, FontStyles.Bold);
            title.characterSpacing = 8;

            var listArea = UIKit.Rect("List", card, new Vector2(0.5f, 1), new Vector2(0, -250), new Vector2(880, 290));
            var list = UIKit.Scroll(listArea, 12, 4);
            var accounts = auth.GetLocalAccounts();
            if (accounts.Count == 0)
            {
                var none = UIKit.Label(list, "No agents yet. Create your first agent below.", 28, UIKit.TextDim, TextAlignmentOptions.Center);
                UIKit.Layout(none, 90);
            }
            foreach (var a in accounts)
            {
                var id = a.playerId;
                var b = UIKit.Button(list, $"{a.callsign.ToUpper()}", () => SignIn(id), UIKit.Style.Secondary, "Icon_Play", 30);
                UIKit.Layout(b, 92);
                var info = UIKit.Label(b.transform, $"LV {a.level}   |   {a.missionsCompleted} MISSIONS", 22, UIKit.TextDim, TextAlignmentOptions.Right);
                UIKit.Stretch(info.rectTransform, 0, 30, 0, 0);
            }

            // create
            var row = UIKit.Rect("Create", card, new Vector2(0.5f, 0), new Vector2(0, 110), new Vector2(880, 96));
            var inputRt = UIKit.Rect("Input", row);
            inputRt.anchorMin = Vector2.zero; inputRt.anchorMax = new Vector2(0.66f, 1);
            inputRt.offsetMin = Vector2.zero; inputRt.offsetMax = new Vector2(-12, 0);
            var input = MakeInput(inputRt, "New agent callsign");
            var create = UIKit.Button(row, "CREATE", null, UIKit.Style.Primary, null, 30);
            var crt = (RectTransform)create.transform;
            crt.anchorMin = new Vector2(0.66f, 0); crt.anchorMax = Vector2.one;
            crt.offsetMin = new Vector2(12, 0); crt.offsetMax = Vector2.zero;
            create.onClick.AddListener(async () =>
            {
                string name = input.text.Trim();
                if (name.Length < 2) { input.placeholder.GetComponent<TMP_Text>().text = "Enter at least 2 letters"; return; }
                create.interactable = false;
                var id = await auth.CreateAccountAsync(name);
                SignIn(id);
            });

            var status = UIKit.Label(card, auth.IsOnline ? "ONLINE" : "OFFLINE MODE  |  PROGRESS IS SAVED ON THIS DEVICE", 20,
                                     new Vector2(0.5f, 0), new Vector2(0, 30), new Vector2(900, 30), UIKit.TextDim, TextAlignmentOptions.Center);
            status.characterSpacing = 3;
            SettingsCorner(s);
        }

        TMP_InputField MakeInput(RectTransform rt, string placeholder)
        {
            var bg = UIKit.Panel(rt, new Color(1, 1, 1, 0.08f));
            var area = UIKit.Stretch(UIKit.Rect("TextArea", rt), 28, 28, 8, 8);
            area.gameObject.AddComponent<RectMask2D>();
            var text = UIKit.Label(area, "", 32, UIKit.Text, TextAlignmentOptions.Left);
            UIKit.Stretch(text.rectTransform);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            var ph = UIKit.Label(area, placeholder, 32, UIKit.TextDim, TextAlignmentOptions.Left, FontStyles.Italic);
            UIKit.Stretch(ph.rectTransform);
            var input = rt.gameObject.AddComponent<TMP_InputField>();
            input.textViewport = area;
            input.textComponent = text;
            input.placeholder = ph;
            input.targetGraphic = bg;
            input.characterLimit = 16;
            input.pointSize = 32;
            return input;
        }

        async void SignIn(string id)
        {
            if (await auth.SignInAsync(id)) ShowHome();
        }

        void SettingsCorner(RectTransform s)
        {
            var b = UIKit.IconButton(s, "Icon_Settings", () => SettingsScreen.Open(), 96);
            var rt = (RectTransform)b.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(1, 1);
            rt.anchoredPosition = new Vector2(-80, -80);
        }

        // ================================================================ HOME
        void ShowHome()
        {
            var s = NewScreen("Home");
            var p = session.Profile;
            Logo(s, new Vector2(0, 1), new Vector2(380, -120), 0.9f);
            SettingsCorner(s);

            // agent card, top right
            var agent = UIKit.Rect("Agent", s, new Vector2(1, 1), new Vector2(-460, -80), new Vector2(560, 120));
            UIKit.Panel(agent);
            UIKit.Label(agent, p.callsign.ToUpper(), 34, new Vector2(0, 1), new Vector2(200, -38), new Vector2(360, 44),
                        UIKit.Text, TextAlignmentOptions.Left, FontStyles.Bold);
            int need = ProgressionService.XpForNextLevel(p.level);
            UIKit.Label(agent, $"LEVEL {p.level}", 24, new Vector2(1, 1), new Vector2(-90, -38), new Vector2(160, 40), UIKit.Accent,
                        TextAlignmentOptions.Right, FontStyles.Bold);
            var bar = UIKit.Rect("Xp", agent, new Vector2(0.5f, 0), new Vector2(0, 46), new Vector2(500, 10));
            UIKit.ProgressBar(bar, UIKit.Accent).fillAmount = Mathf.Clamp01(p.xp / (float)need);
            UIKit.Label(agent, $"XP {p.xp}/{need}      CREDITS {p.credits}", 20, new Vector2(0.5f, 0), new Vector2(0, 18),
                        new Vector2(500, 28), UIKit.TextDim, TextAlignmentOptions.Left);

            // main buttons, left column
            var col = UIKit.Rect("Buttons", s, new Vector2(0, 0.5f), new Vector2(420, -90), new Vector2(620, 560));
            UIKit.VList(col, 20);
            var next = missions.NextStoryMission();
            var campaign = UIKit.Button(col, "CAMPAIGN", ShowMissions, UIKit.Style.Primary, "Icon_Play", 44);
            UIKit.Layout(campaign, 130);
            if (next != null)
            {
                var sub = UIKit.Label(campaign.transform, "NEXT:  " + next.title.ToUpper(), 20, new Color(0.1f, 0.07f, 0.03f, 0.8f), TextAlignmentOptions.Bottom);
                UIKit.Stretch(sub.rectTransform, 0, 0, 0, 12);
            }
            UIKit.Layout(Locked(UIKit.Button(col, "CO-OP", null, UIKit.Style.Secondary, "Icon_Lock", 36), "COMING SOON"), 100);
            UIKit.Layout(UIKit.Button(col, "ARSENAL", () => ArsenalScreen.Build(NewScreen("Arsenal"), ShowHome), UIKit.Style.Secondary, "Icon_Weapon", 36), 100);
            UIKit.Layout(UIKit.Button(col, "SETTINGS", () => SettingsScreen.Open(), UIKit.Style.Secondary, "Icon_Settings", 36), 100);

            var bottom = UIKit.Rect("Bottom", s, new Vector2(0, 0), new Vector2(260, 60), new Vector2(380, 70));
            UIKit.Layout(UIKit.Button(bottom, "SWITCH AGENT", () => { auth.SignOut(); ShowAgents(); }, UIKit.Style.Ghost, "Icon_Back", 24), 70);
            UIKit.Stretch((RectTransform)bottom.GetChild(0));
            UIKit.Label(s, $"v{Application.version}  |  NOVAROOT GAMES", 20, new Vector2(1, 0), new Vector2(-220, 40), new Vector2(400, 30),
                        UIKit.TextDim, TextAlignmentOptions.Right);
        }

        static Button Locked(Button b, string note)
        {
            b.interactable = false;
            var t = UIKit.Label(b.transform, note, 18, UIKit.TextDim, TextAlignmentOptions.Right, FontStyles.Bold);
            UIKit.Stretch(t.rectTransform, 0, 28, 0, 0);
            return b;
        }

        // ================================================================ MISSIONS
        void ShowMissions()
        {
            var s = NewScreen("Missions");
            var back = UIKit.IconButton(s, "Icon_Back", ShowHome, 90, new Color(1, 1, 1, 0.08f));
            back.gameObject.AddComponent<Controls.BackAction>();   // Android Back presses it
            var brt = (RectTransform)back.transform;
            brt.anchorMin = brt.anchorMax = new Vector2(0, 1);
            brt.anchoredPosition = new Vector2(90, -80);
            var title = UIKit.Label(s, "CAMPAIGN  |  CHAPTER 1", 40, new Vector2(0, 1), new Vector2(480, -80), new Vector2(700, 60),
                                    UIKit.Text, TextAlignmentOptions.Left, FontStyles.Bold);
            title.characterSpacing = 6;
            SettingsCorner(s);

            // mission list (left)
            var listArea = UIKit.Rect("List", s, new Vector2(0, 0.5f), new Vector2(450, -60), new Vector2(780, 820));
            var list = UIKit.Scroll(listArea, 14, 4);
            // briefing (right)
            var brief = UIKit.Rect("Briefing", s, new Vector2(1, 0.5f), new Vector2(-560, -60), new Vector2(980, 820));
            UIKit.Panel(brief);

            foreach (var m in missions.Database.Ordered)
            {
                var mm = m;
                var status = missions.GetStatus(m);
                bool built = SceneAvailable(m);
                var b = UIKit.Button(list, "", () => Select(mm, brief), UIKit.Style.Secondary);
                UIKit.Layout(b, 130);
                var rt = (RectTransform)b.transform;
                Destroy(rt.Find("Row").gameObject);
                var num = UIKit.Label(rt, $"{m.chapter}.{m.order}", 44, new Vector2(0, 0.5f), new Vector2(75, 0), new Vector2(110, 80),
                                      status == MissionStatus.Locked ? UIKit.Locked : UIKit.Accent, TextAlignmentOptions.Center, FontStyles.Bold);
                UIKit.Label(rt, m.title.ToUpper(), 32, new Vector2(0, 0.5f), new Vector2(370, 18), new Vector2(480, 46),
                            status == MissionStatus.Locked ? UIKit.TextDim : UIKit.Text, TextAlignmentOptions.Left, FontStyles.Bold);
                string tag = status == MissionStatus.Locked ? "LOCKED" : !built ? "IN DEVELOPMENT"
                           : status == MissionStatus.Completed ? "COMPLETED" : "NEW";
                Color tagColor = status == MissionStatus.Completed ? UIKit.Success : status == MissionStatus.Locked || !built ? UIKit.TextDim : UIKit.Accent;
                UIKit.Label(rt, tag, 20, new Vector2(0, 0.5f), new Vector2(370, -24), new Vector2(480, 30), tagColor, TextAlignmentOptions.Left, FontStyles.Bold)
                     .characterSpacing = 4;
                if (status == MissionStatus.Locked)
                {
                    var l = UIKit.Rect("Lock", rt, new Vector2(1, 0.5f), new Vector2(-60, 0), new Vector2(48, 48));
                    UIKit.Image(l, UIKit.TextDim, "Icon_Lock");
                }
                else
                {
                    int stars = missions.GetBestStars(m);
                    for (int i = 0; i < 3; i++)
                    {
                        var st = UIKit.Rect("Star", rt, new Vector2(1, 0.5f), new Vector2(-150 + i * 48, 0), new Vector2(40, 40));
                        UIKit.Image(st, i < stars ? UIKit.Accent : new Color(1, 1, 1, 0.12f), "Icon_Star");
                    }
                }
            }
            Select(missions.NextStoryMission() ?? missions.Database.Ordered.FirstOrDefault(), brief);
        }

        static bool SceneAvailable(MissionDefinition m) =>
            !string.IsNullOrEmpty(m.sceneName) && Application.CanStreamedLevelBeLoaded(m.sceneName);

        void Select(MissionDefinition m, RectTransform brief)
        {
            selected = m;
            foreach (Transform c in brief) Destroy(c.gameObject);
            if (m == null) return;
            var status = missions.GetStatus(m);
            bool built = SceneAvailable(m);

            var head = UIKit.Label(brief, $"MISSION {m.chapter}.{m.order}", 24, new Vector2(0, 1), new Vector2(240, -50), new Vector2(400, 34),
                                   UIKit.Accent, TextAlignmentOptions.Left, FontStyles.Bold);
            head.characterSpacing = 6;
            UIKit.Label(brief, m.title.ToUpper(), 54, new Vector2(0, 1), new Vector2(490, -105), new Vector2(900, 70),
                        UIKit.Text, TextAlignmentOptions.Left, FontStyles.Bold);

            if (!string.IsNullOrEmpty(m.location))
                UIKit.Label(brief, $"{m.location.ToUpper()}{(string.IsNullOrEmpty(m.localTime) ? "" : "   |   " + m.localTime)}", 22,
                            new Vector2(0, 1), new Vector2(490, -152), new Vector2(900, 30), UIKit.TextDim, TextAlignmentOptions.Left, FontStyles.Bold)
                    .characterSpacing = 3;

            var area = UIKit.Rect("Body", brief, new Vector2(0.5f, 1), new Vector2(0, -425), new Vector2(920, 500));
            var body = UIKit.Scroll(area, 8, 4);
            var briefing = UIKit.Label(body, m.briefing, 25, UIKit.TextDim);
            UIKit.Layout(briefing, 175);
            UIKit.Header(body, "Objectives");
            foreach (var o in m.objectives)
            {
                var line = UIKit.Label(body, $"<color=#E8A33D>></color>  {o.description}{(o.optional ? "  <color=#9AA6B0>(optional)</color>" : "")}", 25);
                UIKit.Layout(line, 36);
            }
            // what the agent learned on earlier missions (codes, locations) - the reason this mission is possible
            var intel = new System.Collections.Generic.List<IntelEntry>();
            foreach (var pre in m.prerequisites)
                if (pre && missions.GetStatus(pre) == MissionStatus.Completed && pre.intelGained != null) intel.AddRange(pre.intelGained);
            if (intel.Count > 0)
            {
                UIKit.Header(body, "Intel on file");
                foreach (var i in intel)
                {
                    string code = string.IsNullOrEmpty(i.code) ? "" : $"   <color=#E8A33D>CODE {i.code}</color>";
                    var line = UIKit.Label(body, $"<b>{i.title}</b>{code}\n<size=85%><color=#9AA6B0>{i.body}</color></size>", 24);
                    UIKit.Layout(line, 72);
                }
            }
            UIKit.Header(body, "Reward");
            UIKit.Layout(UIKit.Label(body, $"{m.rewardXp} XP     {m.rewardCredits} CREDITS", 25, UIKit.Text), 36);

            string label = status == MissionStatus.Locked ? "LOCKED" : !built ? "IN DEVELOPMENT" : "DEPLOY";
            var deploy = UIKit.Button(brief, label, () => { if (selected) missions.StartMission(selected); },
                                      UIKit.Style.Primary, status == MissionStatus.Locked ? "Icon_Lock" : "Icon_Play", 40);
            var drt = (RectTransform)deploy.transform;
            drt.anchorMin = drt.anchorMax = new Vector2(1, 0);
            drt.sizeDelta = new Vector2(440, 110);
            drt.anchoredPosition = new Vector2(-270, 90);
            deploy.interactable = status != MissionStatus.Locked && built;
            if (!built && status != MissionStatus.Locked)
            {
                var note = UIKit.Label(brief, "This mission's level is still being built. Coming in a future update.", 24,
                                       new Vector2(0, 0), new Vector2(260, 90), new Vector2(420, 90), UIKit.TextDim);
                note.fontStyle = FontStyles.Italic;
            }
        }
    }
}
