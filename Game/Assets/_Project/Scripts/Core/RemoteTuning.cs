using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

namespace Veilstrike.Core
{
    /// <summary>
    /// Live game balance from Firebase Remote Config - change a number in the Firebase console, restart the game,
    /// and it applies. No new build, no reinstall.
    ///
    /// Uses Firebase's REST endpoints directly (no Firebase SDK, so no extra plugins or Gradle setup):
    ///   1. Firebase Installations gives this phone an id + short-lived token.
    ///   2. Remote Config "fetch" returns every parameter as text.
    /// Project details come from google-services.json (download it from the Firebase console and put it in
    /// Assets/_Project/Resources/). Without that file, or offline, the game simply uses its built-in values.
    ///
    /// The last fetched values are saved on the phone and applied at the next launch straight away, then
    /// refreshed in the background (at most every MinFetchMinutes) - so a change shows up on the next mission
    /// once fetched, and for sure after one restart.
    ///
    /// Parameter names: see Docs/10_Remote_Config.md (and Tools/Firebase/remote_config_template.json, which can be
    /// imported in the console in one go).
    /// </summary>
    public static class RemoteTuning
    {
        const string CacheKey = "veilstrike_rc_values", FidKey = "veilstrike_rc_fid", FetchedKey = "veilstrike_rc_time";
        const float MinFetchMinutes = 1f;   // raise to ~60 for release

        static Dictionary<string, string> values = new Dictionary<string, string>();
        static readonly Dictionary<WeaponKey, float> weaponDefaults = new Dictionary<WeaponKey, float>();

        /// <summary>Fired after new values arrive from Firebase (and once at start from the saved copy).</summary>
        public static event Action Changed;
        public static string Status { get; private set; } = "built-in values";

        // ------------------------------------------------------------------ reading values
        public static float Float(string key, float fallback) =>
            values.TryGetValue(key, out var s) && float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var f) ? f : fallback;
        public static int Int(string key, int fallback) => Mathf.RoundToInt(Float(key, fallback));
        public static bool Bool(string key, bool fallback) =>
            values.TryGetValue(key, out var s) ? s == "true" || s == "1" : fallback;

        // ------------------------------------------------------------------ start-up
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { values = new Dictionary<string, string>(); Changed = null; Status = "built-in values"; weaponDefaults.Clear(); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            LoadCache();
            ApplyWeapons();
            SceneManager.sceneLoaded += (s, m) => ApplyPlayer();
            Application.quitting += RestoreWeapons;   // editor: don't leave tuned numbers in the weapon assets
#if UNITY_EDITOR
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += RestoreWeapons;   // a recompile during Play too
#endif

            var host = new GameObject("RemoteTuning").AddComponent<Runner>();
            UnityEngine.Object.DontDestroyOnLoad(host.gameObject);
            host.hideFlags = HideFlags.HideInHierarchy;
            host.StartCoroutine(Fetch());
        }

        class Runner : MonoBehaviour { }

        static void LoadCache()
        {
            string json = PlayerPrefs.GetString(CacheKey, "");
            if (string.IsNullOrEmpty(json)) return;
            values = ParseFlatObject(json);
            Status = $"saved values ({values.Count})";
        }

        // ------------------------------------------------------------------ Firebase
        [Serializable] class GsFile { public ProjectInfo project_info; public Client[] client; }
        [Serializable] class ProjectInfo { public string project_id; }
        [Serializable] class Client { public ClientInfo client_info; public ApiKey[] api_key; }
        [Serializable] class ClientInfo { public string mobilesdk_app_id; public AndroidInfo android_client_info; }
        [Serializable] class AndroidInfo { public string package_name; }
        [Serializable] class ApiKey { public string current_key; }
        [Serializable] class FisResponse { public string fid; public AuthToken authToken; }
        [Serializable] class AuthToken { public string token; }

        static IEnumerator Fetch()
        {
            var file = Resources.Load<TextAsset>("google-services");
            if (!file) { Status = "no google-services.json - using built-in values"; yield break; }
            var gs = JsonUtility.FromJson<GsFile>(file.text);
            Client client = null;
            if (gs?.client != null)
                foreach (var c in gs.client)
                    if (c?.client_info?.android_client_info?.package_name == Application.identifier || client == null) client = c;
            string project = gs?.project_info?.project_id, appId = client?.client_info?.mobilesdk_app_id;
            string apiKey = client?.api_key != null && client.api_key.Length > 0 ? client.api_key[0].current_key : null;
            if (string.IsNullOrEmpty(project) || string.IsNullOrEmpty(appId) || string.IsNullOrEmpty(apiKey))
            { Status = "google-services.json is incomplete"; Debug.LogWarning("[RemoteTuning] google-services.json is missing project_id / app id / api key."); yield break; }

            long last = long.TryParse(PlayerPrefs.GetString(FetchedKey, "0"), out var t) ? t : 0;
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if (values.Count > 0 && now - last < MinFetchMinutes * 60) yield break;

            // 1) installation id + token
            string fid = PlayerPrefs.GetString(FidKey, "");
            if (string.IsNullOrEmpty(fid)) { fid = NewFid(); PlayerPrefs.SetString(FidKey, fid); }
            string fisBody = $"{{\"fid\":\"{fid}\",\"appId\":\"{appId}\",\"authVersion\":\"FIS_v2\",\"sdkVersion\":\"a:17.2.0\"}}";
            string token;
            using (var req = Post($"https://firebaseinstallations.googleapis.com/v1/projects/{project}/installations", fisBody, apiKey))
            {
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success)
                { Fail("installation", req); yield break; }
                var fis = JsonUtility.FromJson<FisResponse>(req.downloadHandler.text);
                if (!string.IsNullOrEmpty(fis?.fid) && fis.fid != fid) { fid = fis.fid; PlayerPrefs.SetString(FidKey, fid); }
                token = fis?.authToken?.token;
            }

            // 2) the parameters
            string body = $"{{\"appInstanceId\":\"{fid}\",\"appInstanceIdToken\":\"{token}\",\"appId\":\"{appId}\"," +
                          $"\"appVersion\":\"{Application.version}\",\"countryCode\":\"\",\"languageCode\":\"en\",\"platformVersion\":\"\"," +
                          $"\"timeZone\":\"UTC\",\"packageName\":\"{Application.identifier}\",\"sdkVersion\":\"22.0.0\"}}";
            using (var req = Post($"https://firebaseremoteconfig.googleapis.com/v1/projects/{project}/namespaces/firebase:fetch", body, apiKey))
            {
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success) { Fail("fetch", req); yield break; }
                string text = req.downloadHandler.text;
                int i = text.IndexOf("\"entries\"", StringComparison.Ordinal);
                var fresh = i < 0 ? new Dictionary<string, string>() : ParseFlatObject(text.Substring(text.IndexOf('{', i)));
                values = fresh;
                PlayerPrefs.SetString(CacheKey, ToJson(fresh));
                PlayerPrefs.SetString(FetchedKey, now.ToString());
                PlayerPrefs.Save();
                Status = $"Firebase ({fresh.Count} values)";
                Debug.Log($"[RemoteTuning] {fresh.Count} values from Firebase Remote Config.");
                ApplyWeapons();
                Changed?.Invoke();
            }
        }

        static UnityWebRequest Post(string url, string json, string apiKey)
        {
            var req = new UnityWebRequest(url, "POST")
            {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json)),
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = 10,
            };
            req.SetRequestHeader("Content-Type", "application/json");
            req.SetRequestHeader("Accept", "application/json");
            req.SetRequestHeader("x-goog-api-key", apiKey);
            req.SetRequestHeader("X-Android-Package", Application.identifier);
            return req;
        }

        static void Fail(string step, UnityWebRequest req)
        {
            Status = $"offline - {step} failed, using {(values.Count > 0 ? "saved" : "built-in")} values";
            Debug.LogWarning($"[RemoteTuning] {step} failed: {req.responseCode} {req.error}\n{req.downloadHandler?.text}");
        }

        /// <summary>Firebase installation id: 17 random bytes, first 4 bits 0111, base64url, 22 characters.</summary>
        static string NewFid()
        {
            var b = Guid.NewGuid().ToByteArray();
            var bytes = new byte[17];
            Array.Copy(b, bytes, 16);
            bytes[16] = (byte)UnityEngine.Random.Range(0, 256);
            bytes[0] = (byte)(0x70 | (bytes[0] & 0x0F));
            return Convert.ToBase64String(bytes).Replace('+', '-').Replace('/', '_').TrimEnd('=').Substring(0, 22);
        }

        // ------------------------------------------------------------------ applying
        struct WeaponKey { public Combat.WeaponDefinition w; public string field; }

        static readonly (string field, Func<Combat.WeaponDefinition, float> get, Action<Combat.WeaponDefinition, float> set)[] WeaponFields =
        {
            ("damage", w => w.damage, (w, v) => w.damage = v),
            ("fire_rate", w => w.fireRateRpm, (w, v) => w.fireRateRpm = v),
            ("magazine", w => w.magazineSize, (w, v) => w.magazineSize = Mathf.Max(1, Mathf.RoundToInt(v))),
            ("reserve", w => w.startingReserve, (w, v) => w.startingReserve = Mathf.Max(0, Mathf.RoundToInt(v))),
            ("reload", w => w.reloadSeconds, (w, v) => w.reloadSeconds = Mathf.Max(0.2f, v)),
            ("range", w => w.range, (w, v) => w.range = v),
            ("hip_spread", w => w.hipSpread, (w, v) => w.hipSpread = v),
            ("aim_spread", w => w.aimSpread, (w, v) => w.aimSpread = v),
            ("noise", w => w.EffectiveNoise, (w, v) => { if (w.suppressed) w.suppressedNoiseRadius = v; else w.noiseRadius = v; }),
        };

        /// <summary>Weapon numbers, e.g. wpn_rifle_damage = 30. Missing keys keep the built-in value.</summary>
        static void ApplyWeapons()
        {
            var cat = Combat.WeaponCatalog.Instance;
            if (!cat) return;
            foreach (var w in cat.weapons)
            {
                if (!w) continue;
                foreach (var (field, get, set) in WeaponFields)
                {
                    var k = new WeaponKey { w = w, field = field };
                    if (!weaponDefaults.TryGetValue(k, out float def)) weaponDefaults[k] = def = get(w);
                    set(w, Float($"{w.weaponId}_{field}", def));
                }
            }
        }

        static void RestoreWeapons()
        {
            foreach (var kv in weaponDefaults)
                foreach (var (field, _, set) in WeaponFields)
                    if (field == kv.Key.field && kv.Key.w) set(kv.Key.w, kv.Value);
        }

        static void ApplyPlayer()
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (!p) return;
            var h = p.GetComponent<Combat.Health>();
            if (h)
            {
                h.SetMax(Float("player_max_health", h.Max));
                h.regenPerSecond = Float("player_regen_per_second", h.regenPerSecond);
                h.regenDelay = Float("player_regen_delay", h.regenDelay);
            }
        }

        // ------------------------------------------------------------------ tiny JSON helpers (flat string map)
        static Dictionary<string, string> ParseFlatObject(string s)
        {
            var d = new Dictionary<string, string>();
            int i = s.IndexOf('{');
            if (i < 0) return d;
            i++;
            while (i < s.Length)
            {
                SkipWs(s, ref i);
                if (i >= s.Length || s[i] == '}') break;
                if (s[i] == ',') { i++; continue; }
                string key = ReadString(s, ref i);
                SkipWs(s, ref i);
                if (i < s.Length && s[i] == ':') i++;
                SkipWs(s, ref i);
                string val;
                if (i < s.Length && s[i] == '"') val = ReadString(s, ref i);
                else { int st = i; while (i < s.Length && s[i] != ',' && s[i] != '}') i++; val = s.Substring(st, i - st).Trim(); }
                if (key != null) d[key] = val;
            }
            return d;
        }

        static void SkipWs(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

        static string ReadString(string s, ref int i)
        {
            if (i >= s.Length || s[i] != '"') return null;
            var sb = new StringBuilder();
            i++;
            while (i < s.Length && s[i] != '"')
            {
                if (s[i] == '\\' && i + 1 < s.Length)
                {
                    i++;
                    char e = s[i];
                    if (e == 'u' && i + 4 < s.Length) { sb.Append((char)Convert.ToInt32(s.Substring(i + 1, 4), 16)); i += 4; }
                    else sb.Append(e == 'n' ? '\n' : e == 't' ? '\t' : e);
                }
                else sb.Append(s[i]);
                i++;
            }
            i++;
            return sb.ToString();
        }

        static string ToJson(Dictionary<string, string> d)
        {
            var sb = new StringBuilder("{");
            foreach (var kv in d)
            {
                if (sb.Length > 1) sb.Append(',');
                sb.Append('"').Append(Esc(kv.Key)).Append("\":\"").Append(Esc(kv.Value)).Append('"');
            }
            return sb.Append('}').ToString();
        }

        static string Esc(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n");
    }
}
