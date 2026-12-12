using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

namespace Veilstrike.Core
{
    /// <summary>
    /// Automatic error reporting from players' phones (and test devices) to Firebase Realtime Database.
    ///
    /// Every exception or error the game logs is recorded once per kind (same message + same code line = same kind,
    /// counted), with: scene, mission, app version, device, OS, memory, time, the full stack trace and the last 25 log
    /// lines before it (what the player was doing). Reports are kept in a file on the phone and sent in the
    /// background - right away when online, otherwise at the next launch. Nothing personal is sent: no names,
    /// accounts or location; only a random install id so repeats from one phone can be told apart.
    ///
    /// On the PC, Tools/ErrorReports/error_report.py downloads them, groups them by kind, ranks them by how many
    /// players hit them and points to the file and line in our code - the input for fixing them (see
    /// Docs/11_Error_Reporting.md).
    ///
    /// The database URL comes from google-services.json (project_info.firebase_url). No URL = nothing is sent.
    /// </summary>
    public static class ErrorReporter
    {
        const int MaxKindsPerSession = 30, BreadcrumbCount = 25, MaxQueued = 60;
        const string InstallKey = "veilstrike_err_install";

        [Serializable] class Report
        {
            public string signature, kind, message, stack, scene, mission, appVersion, unity, device, os, install;
            public int count, memoryMb;
            public long firstSeen, lastSeen;
            public string[] breadcrumbs;
        }
        [Serializable] class Queue { public List<Report> items = new List<Report>(); }
        [Serializable] class GsFile { public ProjectInfo project_info; }
        [Serializable] class ProjectInfo { public string firebase_url; }

        static readonly object gate = new object();
        static readonly Queue<string> crumbs = new Queue<string>();
        static readonly Dictionary<string, Report> session = new Dictionary<string, Report>();
        static readonly List<Report> pending = new List<Report>();
        static string dbUrl, install, savePath, sceneName = "", missionId = "";
        static Runner runner;
        static bool sending;

        public static int ReportedThisSession => session.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Init()
        {
            Application.logMessageReceivedThreaded -= OnLog;
            Application.logMessageReceivedThreaded += OnLog;
            lock (gate) { session.Clear(); pending.Clear(); crumbs.Clear(); }
            sending = false;
        }

        // read once on the main thread: Unity's device getters may not be called from other threads
        static string appVersion = "", unityVersion = "", deviceModel = "", osName = "";
        static int memoryMb;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Start()
        {
            savePath = Path.Combine(Application.persistentDataPath, "error_reports.json");
            appVersion = Application.version; unityVersion = Application.unityVersion;
            deviceModel = SystemInfo.deviceModel; osName = SystemInfo.operatingSystem; memoryMb = SystemInfo.systemMemorySize;
            install = PlayerPrefs.GetString(InstallKey, "");
            if (string.IsNullOrEmpty(install)) { install = Guid.NewGuid().ToString("N").Substring(0, 12); PlayerPrefs.SetString(InstallKey, install); }
            var gs = Resources.Load<TextAsset>("google-services");
            if (gs) dbUrl = JsonUtility.FromJson<GsFile>(gs.text)?.project_info?.firebase_url?.TrimEnd('/');
            LoadQueue();
            SceneManager.sceneLoaded += (s, m) =>
            {
                sceneName = s.name;
                missionId = Services.TryGet<Missions.MissionManager>(out var mm) && mm.Active ? mm.Active.missionId : "";
            };
            runner = new GameObject("ErrorReporter").AddComponent<Runner>();
            runner.gameObject.hideFlags = HideFlags.HideInHierarchy;
            UnityEngine.Object.DontDestroyOnLoad(runner.gameObject);
        }

        class Runner : MonoBehaviour
        {
            float next;
            void Update()
            {
                if (Time.unscaledTime < next) return;
                next = Time.unscaledTime + 10f;
                bool any;
                lock (gate) any = pending.Count > 0;
                if (any && !sending && !string.IsNullOrEmpty(dbUrl) && Application.internetReachability != NetworkReachability.NotReachable)
                    StartCoroutine(Send());
            }
            void OnApplicationPause(bool paused) { if (paused) SaveQueue(); }
            void OnApplicationQuit() => SaveQueue();
        }

        // ------------------------------------------------------------------ capture (any thread)
        static void OnLog(string message, string stack, LogType type)
        {
            string line = $"{DateTime.UtcNow:HH:mm:ss} {type.ToString()[0]} {Trim(message, 200)}";
            lock (gate)
            {
                crumbs.Enqueue(line);
                while (crumbs.Count > BreadcrumbCount) crumbs.Dequeue();
            }
            if (type != LogType.Exception && type != LogType.Error && type != LogType.Assert) return;
            if (message.StartsWith("[ErrorReporter]")) return;

            string firstFrame = FirstOwnFrame(stack);
            string sig = Hash($"{type}|{StripNumbers(message)}|{firstFrame}");
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            lock (gate)
            {
                if (session.TryGetValue(sig, out var known)) { known.count++; known.lastSeen = now; return; }
                if (session.Count >= MaxKindsPerSession) return;
                var r = new Report
                {
                    signature = sig, kind = type.ToString(), message = Trim(message, 600), stack = Trim(stack, 4000),
                    scene = sceneName, mission = missionId, appVersion = appVersion, unity = unityVersion,
                    device = deviceModel, os = osName, memoryMb = memoryMb,
                    install = install, count = 1, firstSeen = now, lastSeen = now, breadcrumbs = crumbs.ToArray(),
                };
                session[sig] = r;
                pending.Add(r);
                if (pending.Count > MaxQueued) pending.RemoveAt(0);
            }
        }

        /// <summary>The first stack line in our own code (Veilstrike.*), the best "where" for grouping.</summary>
        static string FirstOwnFrame(string stack)
        {
            if (string.IsNullOrEmpty(stack)) return "";
            foreach (var l in stack.Split('\n'))
                if (l.Contains("Veilstrike.")) return l.Trim();
            int nl = stack.IndexOf('\n');
            return (nl > 0 ? stack.Substring(0, nl) : stack).Trim();
        }

        static string StripNumbers(string s)
        {
            var sb = new StringBuilder(s.Length);
            foreach (char c in s) sb.Append(char.IsDigit(c) ? '#' : c);
            return sb.ToString();
        }

        static string Hash(string s)
        {
            unchecked
            {
                ulong h = 1469598103934665603UL;
                foreach (char c in s) { h ^= c; h *= 1099511628211UL; }
                return h.ToString("x16");
            }
        }

        static string Trim(string s, int max) => string.IsNullOrEmpty(s) ? "" : s.Length <= max ? s : s.Substring(0, max);

        // ------------------------------------------------------------------ store + send
        static void LoadQueue()
        {
            try
            {
                if (!File.Exists(savePath)) return;
                var q = JsonUtility.FromJson<Queue>(File.ReadAllText(savePath));
                if (q?.items != null) lock (gate) pending.AddRange(q.items);
            }
            catch (Exception) { /* a broken file is just dropped */ }
        }

        static void SaveQueue()
        {
            try
            {
                Queue q;
                lock (gate) q = new Queue { items = new List<Report>(pending) };
                if (q.items.Count == 0) { if (File.Exists(savePath)) File.Delete(savePath); return; }
                File.WriteAllText(savePath, JsonUtility.ToJson(q));
            }
            catch (Exception) { }
        }

        static IEnumerator Send()
        {
            sending = true;
            List<Report> batch;
            lock (gate) batch = new List<Report>(pending);
            foreach (var r in batch)
            {
                // one record per report under /errors/<signature>/<push id>; the PC tool merges them
                string url = $"{dbUrl}/errors/{r.signature}.json";
                using (var req = new UnityWebRequest(url, "POST")
                {
                    uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(r))),
                    downloadHandler = new DownloadHandlerBuffer(),
                    timeout = 10,
                })
                {
                    req.SetRequestHeader("Content-Type", "application/json");
                    yield return req.SendWebRequest();
                    if (req.result != UnityWebRequest.Result.Success)
                    {
                        // keep it for later; only log once (and not as an error, or it would report itself)
                        Debug.LogWarning($"[ErrorReporter] upload failed ({req.responseCode}); will retry later.");
                        break;
                    }
                    lock (gate) pending.Remove(r);
                }
            }
            SaveQueue();
            sending = false;
        }
    }
}
