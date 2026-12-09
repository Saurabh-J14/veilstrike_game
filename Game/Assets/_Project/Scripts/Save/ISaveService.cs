using System.Collections.Generic;

namespace Veilstrike.Save
{
    public interface ISaveService
    {
        IReadOnlyList<string> ListProfileIds();
        PlayerProfile LoadProfile(string playerId);
        void SaveProfile(PlayerProfile profile);
        WorldState LoadWorld(string playerId);
        void SaveWorld(string playerId, WorldState world);
        void DeleteProfile(string playerId);
    }
}
