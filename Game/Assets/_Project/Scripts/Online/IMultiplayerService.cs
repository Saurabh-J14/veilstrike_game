using System;
using System.Threading.Tasks;

namespace Veilstrike.Online
{
    /// <summary>
    /// Invite-based co-op / multiplayer.
    /// Online plan (no own server): Unity Lobby (invite code) + Unity Relay (NAT traversal)
    /// + Netcode for GameObjects, host = the player who created the lobby.
    /// </summary>
    public interface IMultiplayerService
    {
        bool IsAvailable { get; }
        string CurrentLobbyCode { get; }

        /// <summary>Creates a private lobby and returns the invite code friends type in.</summary>
        Task<string> CreateInviteLobbyAsync(string missionId, int maxPlayers);
        Task<bool> JoinByInviteCodeAsync(string code);
        Task LeaveAsync();

        event Action<string> PlayerJoined;
        event Action<string> PlayerLeft;
    }

    /// <summary>Used while the game is offline-only. Lets UI show "Online coming soon".</summary>
    public class OfflineMultiplayerService : IMultiplayerService
    {
        public bool IsAvailable => false;
        public string CurrentLobbyCode => null;

        public event Action<string> PlayerJoined { add { } remove { } }
        public event Action<string> PlayerLeft { add { } remove { } }

        public Task<string> CreateInviteLobbyAsync(string missionId, int maxPlayers) =>
            Task.FromResult<string>(null);

        public Task<bool> JoinByInviteCodeAsync(string code) => Task.FromResult(false);

        public Task LeaveAsync() => Task.CompletedTask;
    }
}
