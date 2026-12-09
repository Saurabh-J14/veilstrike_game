using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Veilstrike.Save;

namespace Veilstrike.Online
{
    /// <summary>Offline accounts: each "account" is a local profile folder on the device.</summary>
    public class LocalAuthService : IAuthService
    {
        readonly ISaveService save;
        readonly PlayerSession session;

        public bool IsSignedIn => PlayerId != null;
        public string PlayerId { get; private set; }
        public bool IsOnline => false;

        public event Action<string> SignedIn;
        public event Action SignedOut;

        public LocalAuthService(ISaveService save, PlayerSession session)
        {
            this.save = save;
            this.session = session;
        }

        public IReadOnlyList<AccountSummary> GetLocalAccounts()
        {
            var list = new List<AccountSummary>();
            foreach (var id in save.ListProfileIds())
            {
                var p = save.LoadProfile(id);
                if (p == null) continue;
                list.Add(new AccountSummary
                {
                    playerId = p.playerId,
                    callsign = p.callsign,
                    level = p.level,
                    missionsCompleted = p.completedMissions.Count
                });
            }
            return list;
        }

        public Task<string> CreateAccountAsync(string callsign)
        {
            callsign = Sanitize(callsign);
            var profile = new PlayerProfile
            {
                playerId = Guid.NewGuid().ToString("N"),
                callsign = callsign,
                createdUtcTicks = DateTime.UtcNow.Ticks
            };
            save.SaveProfile(profile);
            save.SaveWorld(profile.playerId, new WorldState());
            return Task.FromResult(profile.playerId);
        }

        public Task<bool> SignInAsync(string playerId)
        {
            if (save.LoadProfile(playerId) == null) return Task.FromResult(false);
            if (IsSignedIn) SignOut();
            session.Load(playerId);
            PlayerId = playerId;
            SignedIn?.Invoke(playerId);
            return Task.FromResult(true);
        }

        public void SignOut()
        {
            if (!IsSignedIn) return;
            session.Unload();
            PlayerId = null;
            SignedOut?.Invoke();
        }

        static string Sanitize(string s)
        {
            s = (s ?? "").Trim();
            if (s.Length == 0) s = "Agent";
            if (s.Length > 16) s = s.Substring(0, 16);
            return s;
        }
    }
}
