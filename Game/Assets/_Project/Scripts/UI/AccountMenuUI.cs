using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Veilstrike.Core;
using Veilstrike.Online;

namespace Veilstrike.UI
{
    /// <summary>
    /// First screen: "Continue as <callsign>" for existing local accounts, or create a new agent.
    /// After sign-in shows the mission select panel.
    /// </summary>
    public class AccountMenuUI : MonoBehaviour
    {
        [SerializeField] GameObject accountPanel;
        [SerializeField] GameObject missionPanel;
        [SerializeField] Transform accountListRoot;
        [SerializeField] Button accountButtonPrefab;   // has a TMP_Text child
        [SerializeField] TMP_InputField callsignInput;
        [SerializeField] Button createButton;
        [SerializeField] TMP_Text onlineStatusText;

        IAuthService auth;

        void Start()
        {
            auth = Services.Get<IAuthService>();
            createButton.onClick.AddListener(CreateAccount);
            if (onlineStatusText)
                onlineStatusText.text = auth.IsOnline ? "Online" : "Offline mode - progress saved on this device";
            if (auth.IsSignedIn) ShowMissions(); else ShowAccounts();
        }

        void ShowAccounts()
        {
            accountPanel.SetActive(true);
            missionPanel.SetActive(false);
            foreach (Transform c in accountListRoot) Destroy(c.gameObject);
            foreach (var a in auth.GetLocalAccounts())
            {
                var b = Instantiate(accountButtonPrefab, accountListRoot);
                b.GetComponentInChildren<TMP_Text>().text = $"{a.callsign}  -  Lv {a.level}  -  {a.missionsCompleted} missions";
                var id = a.playerId;
                b.onClick.AddListener(() => SignIn(id));
            }
        }

        async void CreateAccount()
        {
            createButton.interactable = false;
            var id = await auth.CreateAccountAsync(callsignInput.text);
            createButton.interactable = true;
            SignIn(id);
        }

        async void SignIn(string id)
        {
            if (await auth.SignInAsync(id)) ShowMissions();
        }

        void ShowMissions()
        {
            accountPanel.SetActive(false);
            missionPanel.SetActive(true);
        }

        public void SignOutButton()
        {
            auth.SignOut();
            ShowAccounts();
        }
    }
}
