using System;

namespace Veilstrike.Save
{
    /// <summary>Holds the signed-in player's profile + world state and saves them.</summary>
    public class PlayerSession
    {
        readonly ISaveService save;

        public PlayerProfile Profile { get; private set; }
        public WorldState World { get; private set; }
        public bool HasProfile => Profile != null;

        public event Action<PlayerProfile> ProfileLoaded;
        public event Action<PlayerProfile> ProfileChanged;

        public PlayerSession(ISaveService save) { this.save = save; }

        public void Load(string playerId)
        {
            Profile = save.LoadProfile(playerId)
                      ?? throw new InvalidOperationException($"No local profile '{playerId}'.");
            World = save.LoadWorld(playerId);
            ProfileLoaded?.Invoke(Profile);
        }

        public void Unload()
        {
            SaveAll();
            Profile = null;
            World = null;
        }

        public void NotifyChanged() => ProfileChanged?.Invoke(Profile);

        public void SaveAll()
        {
            if (Profile == null) return;
            save.SaveProfile(Profile);
            if (World != null) save.SaveWorld(Profile.playerId, World);
        }
    }
}
