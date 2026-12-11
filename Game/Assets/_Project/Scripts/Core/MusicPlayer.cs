using UnityEngine;
using UnityEngine.SceneManagement;
using Veilstrike.AI;
using Veilstrike.Missions;

namespace Veilstrike.Core
{
    /// <summary>
    /// Background music, created once at start-up and kept across scenes. Three looping layers from Resources/Music
    /// (made by Tools/Audio/make_music.py):
    ///   - Menu    : main menu / headquarters (no mission running).
    ///   - Stealth : during a mission. Tense and fairly quiet so footsteps and guards stay audible.
    ///   - Combat  : fades in over Stealth while any guard is in combat or the alarm is up, and fades back out
    ///               6 s after the last guard stops fighting.
    /// The music ignores the effects volume: it follows Settings > Volume > Master x Music. It ducks while the game is
    /// paused and fades out when a mission ends.
    /// </summary>
    public class MusicPlayer : MonoBehaviour
    {
        const float StealthLevel = 0.55f, CombatLevel = 0.9f, MenuLevel = 0.8f, CombatHold = 6f;

        AudioSource menu, stealth, combat;
        float menuGain, stealthGain, combatGain, combatUntil, nextScan;
        bool missionEnded;
        EnemyAI[] guards = new EnemyAI[0];
        MissionManager missions;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<MusicPlayer>()) return;
            var go = new GameObject("MusicPlayer");
            DontDestroyOnLoad(go);
            go.AddComponent<MusicPlayer>();
        }

        void Awake()
        {
            menu = Layer("Music_Menu");
            stealth = Layer("Music_Stealth");
            combat = Layer("Music_Combat");
            SceneManager.sceneLoaded += OnScene;
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnScene;
            Unhook();
        }

        AudioSource Layer(string clip)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.clip = Resources.Load<AudioClip>("Music/" + clip);
            s.loop = true;
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            s.ignoreListenerVolume = true;   // not scaled by the effects slider
            s.ignoreListenerPause = true;
            s.priority = 0;
            s.volume = 0f;
            return s;
        }

        void OnScene(Scene scene, LoadSceneMode mode)
        {
            guards = FindObjectsByType<EnemyAI>(FindObjectsSortMode.None);
            missionEnded = false;
            combatUntil = 0f;
            Unhook();
            if (Services.TryGet(out missions))
            {
                missions.MissionCompleted += OnCompleted;
                missions.MissionFailed += OnFailed;
            }
            // each mission starts the tense layer from the top
            if (InMission && stealth.clip) { stealth.Stop(); combat.Stop(); }
        }

        void Unhook()
        {
            if (missions == null) return;
            missions.MissionCompleted -= OnCompleted;
            missions.MissionFailed -= OnFailed;
            missions = null;
        }

        void OnCompleted(MissionDefinition m, int stars) => missionEnded = true;
        void OnFailed(MissionDefinition m, string why) => missionEnded = true;

        bool InMission => guards.Length > 0 || (missions != null && missions.Active != null);

        void Update()
        {
            if (missions == null) Services.TryGet(out missions);
            bool inMission = InMission;

            if (inMission && !missionEnded && Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + 0.5f;
                bool fighting = missions != null && missions.AlarmRaised;
                foreach (var g in guards)
                    if (g && g.State == GuardState.Combat) { fighting = true; break; }
                if (fighting) combatUntil = Time.time + CombatHold;
            }
            bool combatOn = inMission && !missionEnded && Time.time < combatUntil;

            float musicScale = RemoteTuning.Float("music_volume_multiplier", 1f);   // Firebase tuning
            float tMenu = inMission ? 0f : MenuLevel * musicScale;
            float tStealth = (inMission && !missionEnded ? (combatOn ? StealthLevel * 0.35f : StealthLevel) : 0f) * musicScale;
            float tCombat = (combatOn ? CombatLevel : 0f) * musicScale;
            float dt = Time.unscaledDeltaTime;
            menuGain = Mathf.MoveTowards(menuGain, tMenu, dt / 2.0f);
            stealthGain = Mathf.MoveTowards(stealthGain, tStealth, dt / (combatOn ? 1.5f : 3f));
            combatGain = Mathf.MoveTowards(combatGain, tCombat, dt / (combatOn ? 0.8f : 4f));

            var s = GameSettings.V;
            float vol = s.masterVolume * s.musicVolume * (Time.timeScale == 0f ? 0.4f : 1f);
            Apply(menu, menuGain * vol);
            Apply(stealth, stealthGain * vol);
            Apply(combat, combatGain * vol);
        }

        static void Apply(AudioSource src, float v)
        {
            if (!src.clip) return;
            src.volume = v;
            if (v > 0.001f && !src.isPlaying) src.Play();
            else if (v <= 0.001f && src.isPlaying) src.Stop();
        }
    }
}
