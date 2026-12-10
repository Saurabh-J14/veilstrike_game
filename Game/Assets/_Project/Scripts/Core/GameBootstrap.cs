using UnityEngine;
using UnityEngine.SceneManagement;
using Veilstrike.Missions;
using Veilstrike.Online;
using Veilstrike.Progression;
using Veilstrike.Save;

namespace Veilstrike.Core
{
    /// <summary>
    /// Lives in the first scene ("Boot", build index 0). Creates all services once,
    /// survives scene loads, saves when the app is paused/closed (important on Android:
    /// the OS can kill a backgrounded game at any time).
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class GameBootstrap : MonoBehaviour
    {
        [SerializeField] MissionDatabase missionDatabase;
        [SerializeField] string firstSceneAfterBoot = "MainMenu";
        [SerializeField] int targetFrameRate = 60;
        [Tooltip("Editor only: when you press Play directly in a mission scene, sign in as 'DevAgent' and start this mission.")]
        [SerializeField] string devAutoStartMissionId;

        static GameBootstrap instance;

        // Keeps things correct when "Enter Play Mode Options" skips domain reload.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; Services.Clear(); }

        void Awake()
        {
            if (instance != null) { Destroy(gameObject); return; }
            instance = this;
            DontDestroyOnLoad(gameObject);
            Screen.sleepTimeout = SleepTimeout.NeverSleep; // don't dim the screen mid-mission

            if (!missionDatabase)
                Debug.LogError("[GameBootstrap] Mission Database is not assigned. Select GameBootstrap in this scene and drag Assets/_Project/Data/MissionDatabase into it.", this);

            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            GameSettings.ApplyAll();                       // graphics preset, FPS limit, volume (Settings screen)

            Services.Clear();
            var save = new LocalSaveService();
            var session = new PlayerSession(save);
            var progression = new ProgressionService(session);

            Services.Register<ISaveService>(save);
            Services.Register(session);
            Services.Register(progression);
            // Swap these two lines for UGS implementations when you go online (see Docs/03_Architecture.md)
            Services.Register<IAuthService>(new LocalAuthService(save, session));
            Services.Register<IMultiplayerService>(new OfflineMultiplayerService());

            var missions = new MissionManager(missionDatabase, session, progression) { MenuSceneName = firstSceneAfterBoot };
            Services.Register(missions);
        }

        void Start()
        {
            if (instance != this) return; // duplicate from a later scene, being destroyed

            var active = SceneManager.GetActiveScene();
            if (active.buildIndex == 0 && active.name != firstSceneAfterBoot)
            {
                // Boot scene: the splash screen plays, then loads the menu itself.
                if (!FindAnyObjectByType<UI.SplashScreen>()) SceneManager.LoadScene(firstSceneAfterBoot);
                return;
            }

            if (Application.isEditor && !string.IsNullOrEmpty(devAutoStartMissionId)) DevQuickStart();
        }

        void DevQuickStart()
        {
            var auth = Services.Get<IAuthService>();
            var missions = Services.Get<MissionManager>();
            if (!auth.IsSignedIn)
            {
                string id = null;
                foreach (var a in auth.GetLocalAccounts()) if (a.callsign == "DevAgent") id = a.playerId;
                if (id == null) id = auth.CreateAccountAsync("DevAgent").GetAwaiter().GetResult();
                auth.SignInAsync(id).GetAwaiter().GetResult();
            }
            var m = missionDatabase ? missionDatabase.Find(devAutoStartMissionId) : null;
            // Editor test: play the open mission scene even if the story hasn't unlocked it yet
            if (m != null && missions.Active == null && !missions.BeginInCurrentScene(m, force: true))
                Debug.LogWarning($"[Dev] Mission '{devAutoStartMissionId}' could not start.");
        }

        void OnApplicationPause(bool paused) { if (paused) SaveNow(); }
        void OnApplicationQuit() => SaveNow();

        static void SaveNow()
        {
            if (Services.TryGet<PlayerSession>(out var s)) s.SaveAll();
        }
    }
}
