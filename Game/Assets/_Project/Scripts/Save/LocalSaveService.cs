using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Veilstrike.Save
{
    /// <summary>
    /// Offline save system: JSON files in Application.persistentDataPath (private app storage on Android).
    /// Writes go to a temp file first and the previous file is kept as .bak, so a crash or
    /// a dead battery mid-save never corrupts the player's progress.
    /// </summary>
    public class LocalSaveService : ISaveService
    {
        readonly string root;

        public LocalSaveService()
        {
            root = Path.Combine(Application.persistentDataPath, "saves");
            Directory.CreateDirectory(root);
        }

        string Dir(string id) => Path.Combine(root, id);
        string ProfilePath(string id) => Path.Combine(Dir(id), "profile.json");
        string WorldPath(string id) => Path.Combine(Dir(id), "world.json");

        public IReadOnlyList<string> ListProfileIds()
        {
            var ids = new List<string>();
            foreach (var d in Directory.GetDirectories(root))
                if (File.Exists(Path.Combine(d, "profile.json")) || File.Exists(Path.Combine(d, "profile.json.bak")))
                    ids.Add(Path.GetFileName(d));
            return ids;
        }

        public PlayerProfile LoadProfile(string id) => Read<PlayerProfile>(ProfilePath(id));

        public void SaveProfile(PlayerProfile p)
        {
            p.lastPlayedUtcTicks = DateTime.UtcNow.Ticks;
            Write(ProfilePath(p.playerId), p);
        }

        public WorldState LoadWorld(string id) => Read<WorldState>(WorldPath(id)) ?? new WorldState();

        public void SaveWorld(string id, WorldState w)
        {
            w.lastSavedUtcTicks = DateTime.UtcNow.Ticks;
            Write(WorldPath(id), w);
        }

        public void DeleteProfile(string id)
        {
            if (Directory.Exists(Dir(id))) Directory.Delete(Dir(id), true);
        }

        static T Read<T>(string path) where T : class
        {
            foreach (var candidate in new[] { path, path + ".bak" })
            {
                try
                {
                    if (!File.Exists(candidate)) continue;
                    var obj = JsonUtility.FromJson<T>(File.ReadAllText(candidate));
                    if (obj != null) return obj;
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[Save] Could not read {candidate}: {e.Message}");
                }
            }
            return null;
        }

        static void Write<T>(string path, T data)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var tmp = path + ".tmp";
            var bytes = System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(data, true));
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(true);   // really on the flash storage before we swap files
            }
            if (File.Exists(path))
            {
                var bak = path + ".bak";
                if (IsReadable<T>(path))   // only a good file becomes the backup
                {
                    if (File.Exists(bak)) File.Delete(bak);
                    File.Move(path, bak);
                }
                else File.Delete(path);
            }
            File.Move(tmp, path);
        }

        static bool IsReadable<T>(string file)
        {
            try { return JsonUtility.FromJson<T>(File.ReadAllText(file)) != null; }
            catch (Exception) { return false; }
        }
    }
}
