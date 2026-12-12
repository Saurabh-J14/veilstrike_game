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
    ///   - Stealth : during a mission. Tense and fairly quiet so footsteps and guards stay audible. Each mission picks
    ///               its own: Music_OpsDay in daylight missions, Music_OpsNight in night missions (dark fog), and
    ///               Music_Stealth if those are missing.
    ///   - Extract : replaces Stealth once only extraction objectives are left (escape to the helicopter / boat).
    ///   - Combat  : fades in over Stealth while any guard is in combat or the alarm is up, and fades back out
    ///               6 s after the last guard stops fighting.
    /// The music ignores the effects volume: it follows Settings > Volume > Master x Music. It ducks while the game is
    /// paused and fades out when a mission ends, with a short victory or failure sting.
    /// </summary>
    public class MusicPlayer : MonoBehaviour
    {
        const float StealthLevel = 0.55f, CombatLevel = 0.9f, MenuLevel = 0.8f, CombatHold = 6f;

        AudioSource menu, stealth, combat, extract, sting;
        AudioClip opsDay, opsNight, opsDefault, victory, failure;
        float menuGain, stealthGain, combatGain, extractGain, combatUntil, nextScan;
        bool extracting;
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
            extract = Layer("Music_Extract");
            sting = Layer(null);
            sting.loop = false;
            opsDefault = stealth.clip;
            opsDay = Resources.Load<AudioClip>("Music/Music_OpsDay");
            opsNight = Resources.Load<AudioClip>("Music/Music_OpsNight");
            victory = Resources.Load<AudioClip>("Music/Music_Victory");
            failure = Resources.Load<AudioClip>("Music/Music_Failure");
            SceneManager.sceneLoaded += OnScene;
            OnScene(SceneManager.GetActiveScene(), LoadSceneMode.Single);   // the scene that was already open
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnScene;
            Unhook();
        }

        AudioSource Layer(string clip)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.clip = clip == null ? null : Resources.Load<AudioClip>("Music/" + clip);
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
            // each mission starts its own tense layer from the top: night missions (dark fog) get the night theme
            extracting = false;
            if (InMission)
            {
                var fog = RenderSettings.fogColor;
                bool night = fog.r * 0.3f + fog.g * 0.59f + fog.b * 0.11f < 0.3f;
                var pick = night ? opsNight : opsDay;
                stealth.Stop(); combat.Stop(); extract.Stop(); sting.Stop();
                stealth.clip = pick ? pick : opsDefault;
            }
        }

        void Unhook()
        {
            if (missions == null) return;
            missions.MissionCompleted -= OnCompleted;
            missions.MissionFailed -= OnFailed;
            missions = null;
        }

        void OnCompleted(MissionDefinition m, int stars) { missionEnded = true; PlaySting(victory); }
        void OnFailed(MissionDefinition m, string why) { missionEnded = true; PlaySting(failure); }

        void PlaySting(AudioClip clip)
        {
            if (!clip) return;
            var s = GameSettings.V;
            sting.clip = clip;
            sting.volume = 0.85f * s.masterVolume * s.musicVolume * RemoteTuning.Float("music_volume_multiplier", 1f);
            sting.Play();
        }

        /// <summary>True when every required objective that is left is an extraction.</summary>
        bool OnlyExtractionLeft()
        {
            var m = missions?.Active;
            if (m == null) return false;
            bool anyLeft = false;
            foreach (var o in m.objectives)
            {
                if (o.optional || missions.IsDone(o) || missions.IsFailed(o)) continue;
                if (o.type != ObjectiveType.Extract) return false;
                anyLeft = true;
            }
            return anyLeft;
        }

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
                extracting = OnlyExtractionLeft();
            }
            bool combatOn = inMission && !missionEnded && Time.time < combatUntil;

            float musicScale = RemoteTuning.Float("music_volume_multiplier", 1f);   // Firebase tuning
            float tMenu = inMission ? 0f : MenuLevel * musicScale;
            bool tense = inMission && !missionEnded;
            float tStealth = (tense && !extracting ? (combatOn ? StealthLevel * 0.35f : StealthLevel) : 0f) * musicScale;
            float tExtract = (tense && extracting ? (combatOn ? 0.3f : 0.75f) : 0f) * musicScale;
            float tCombat = (combatOn ? CombatLevel : 0f) * musicScale;
            float dt = Time.unscaledDeltaTime;
            menuGain = Mathf.MoveTowards(menuGain, tMenu, dt / 2.0f);
            float endFade = missionEnded ? 0.6f : 0f;   // mission over: clear the way for the sting fast
            stealthGain = Mathf.MoveTowards(stealthGain, tStealth, dt / (endFade > 0 ? endFade : combatOn ? 1.5f : 3f));
            combatGain = Mathf.MoveTowards(combatGain, tCombat, dt / (endFade > 0 ? endFade : combatOn ? 0.8f : 4f));
            extractGain = Mathf.MoveTowards(extractGain, tExtract, dt / (endFade > 0 ? endFade : 2.5f));

            var s = GameSettings.V;
            float vol = s.masterVolume * s.musicVolume * (Time.timeScale == 0f ? 0.4f : 1f);
            Apply(menu, menuGain * vol);
            Apply(stealth, stealthGain * vol);
            Apply(combat, combatGain * vol);
            Apply(extract, extractGain * vol);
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
