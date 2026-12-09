using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Veilstrike.Core;
using Veilstrike.Missions;
using Veilstrike.Online;
using Veilstrike.Save;

namespace Veilstrike.UI
{
    /// <summary>Story map: list of missions, locked ones greyed out, stars on completed ones.</summary>
    public class MissionSelectUI : MonoBehaviour
    {
        [SerializeField] Transform listRoot;
        [SerializeField] Button missionButtonPrefab; // TMP_Text child
        [SerializeField] TMP_Text profileText;
        [SerializeField] TMP_Text briefingTitle;
        [SerializeField] TMP_Text briefingBody;
        [SerializeField] Button playButton;
        [SerializeField] Button coopButton;

        MissionManager missions;
        PlayerSession session;
        MissionDefinition selected;

        void OnEnable()
        {
            missions = Services.Get<MissionManager>();
            session = Services.Get<PlayerSession>();
            if (!session.HasProfile) return;
            playButton.onClick.RemoveAllListeners();
            playButton.onClick.AddListener(() => { if (selected) missions.StartMission(selected); });
            if (coopButton)
            {
                coopButton.onClick.RemoveAllListeners();
                coopButton.onClick.AddListener(StartCoop);
            }
            Refresh();
            Select(missions.NextStoryMission());
        }

        void Refresh()
        {
            var p = session.Profile;
            profileText.text = $"{p.callsign}   Lv {p.level}   XP {p.xp}/{Progression.ProgressionService.XpForNextLevel(p.level)}   Credits {p.credits}";
            foreach (Transform c in listRoot) Destroy(c.gameObject);

            foreach (var m in missions.Database.Ordered)
            {
                var status = missions.GetStatus(m);
                var b = Instantiate(missionButtonPrefab, listRoot);
                string stars = new string('*', missions.GetBestStars(m)).PadRight(3, '-');
                string label = status == MissionStatus.Locked ? $"[LOCKED]  Ch{m.chapter}.{m.order}  {m.title}"
                             : status == MissionStatus.Completed ? $"Ch{m.chapter}.{m.order}  {m.title}   {stars}"
                             : $"Ch{m.chapter}.{m.order}  {m.title}   NEW";
                b.GetComponentInChildren<TMP_Text>().text = label;
                b.interactable = status != MissionStatus.Locked;
                var mm = m;
                b.onClick.AddListener(() => Select(mm));
            }
        }

        void Select(MissionDefinition m)
        {
            selected = m;
            playButton.interactable = m != null;
            if (m == null) { briefingTitle.text = "All missions complete"; briefingBody.text = ""; return; }
            briefingTitle.text = m.title;
            var objectives = "";
            foreach (var o in m.objectives) objectives += $"\n - {o.description}{(o.optional ? " (optional)" : "")}";
            briefingBody.text = $"{m.briefing}\n\nObjectives:{objectives}\n\nReward: {m.rewardXp} XP, {m.rewardCredits} credits";
            if (coopButton) coopButton.gameObject.SetActive(m.coopEnabled);
        }

        async void StartCoop()
        {
            var mp = Services.Get<IMultiplayerService>();
            if (!mp.IsAvailable) { briefingBody.text += "\n\nCo-op needs online mode (coming soon)."; return; }
            var code = await mp.CreateInviteLobbyAsync(selected.missionId, selected.maxPlayers);
            briefingBody.text += $"\n\nInvite code: {code}";
        }
    }
}
