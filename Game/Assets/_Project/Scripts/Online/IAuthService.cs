using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Veilstrike.Online
{
    /// <summary>
    /// Account system. Today: LocalAuthService (offline accounts stored on the phone).
    /// Later: UgsAuthService using Unity Authentication (anonymous + Google Play Games sign-in)
    /// - no own server needed. Methods are async so the online version drops in unchanged.
    /// </summary>
    public interface IAuthService
    {
        bool IsSignedIn { get; }
        string PlayerId { get; }
        bool IsOnline { get; }

        IReadOnlyList<AccountSummary> GetLocalAccounts();
        Task<string> CreateAccountAsync(string callsign);
        Task<bool> SignInAsync(string playerId);
        void SignOut();

        event Action<string> SignedIn;
        event Action SignedOut;
    }

    public struct AccountSummary
    {
        public string playerId;
        public string callsign;
        public int level;
        public int missionsCompleted;
    }
}
