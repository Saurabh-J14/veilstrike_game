# 03 – Architecture & Going Online (without your own server)

## Offline-first design
```
GameBootstrap (Boot scene, DontDestroyOnLoad)
 ├─ ISaveService        -> LocalSaveService      (JSON in persistentDataPath, tmp + .bak)
 ├─ PlayerSession       (current PlayerProfile + WorldState)
 ├─ ProgressionService  (XP, level, credits, outfits)
 ├─ IAuthService        -> LocalAuthService      (accounts = local profiles)
 ├─ IMultiplayerService -> OfflineMultiplayerService (IsAvailable = false)
 └─ MissionManager      (unlocking, objectives, rewards)
Gameplay code only ever calls Services.Get<Interface>().
```
Going online means **writing new classes that implement the same interfaces** and changing two lines in `GameBootstrap`. The missions, UI and AI stay as they are.

## Why you don't need a server or database
**Unity Gaming Services (UGS)** is hosted by Unity and has a free tier that covers an indie launch (check current limits at unity.com/products/gaming-services/pricing):

| Need | UGS product | Replaces |
|---|---|---|
| Create account / login | **Authentication**: anonymous, Google Play Games, Apple, username/password | your own user DB + login API |
| Save progress in the cloud | **Cloud Save** (stores the same `PlayerProfile` JSON) | your own DB |
| Invite friends with a code | **Lobby** (private lobby + join code) | matchmaking server |
| Connect players' phones | **Relay** (NAT punch-through, no port forwarding) | dedicated game servers |
| Sync gameplay | **Netcode for GameObjects** (host-client) | — |
| Leaderboards | **Leaderboards** | — |
| Tune the game after launch | **Remote Config** | — |
| Crashes / analytics | **Analytics** + Cloud Diagnostics | — |

## Online phase – step by step
1. Unity Dashboard (cloud.unity.com) > create a project. In the Editor: *Edit > Project Settings > Services* > link the project.
2. Package Manager > install: `com.unity.services.authentication`, `com.unity.services.cloudsave`, `com.unity.services.lobby`, `com.unity.services.relay` (Unity 6: or the combined `com.unity.services.multiplayer`), `com.unity.netcode.gameobjects`.
3. Create `Online/UgsAuthService.cs : IAuthService`:
   - `await UnityServices.InitializeAsync();`
   - `await AuthenticationService.Instance.SignInAnonymouslyAsync();` creates the account automatically on first launch
   - later, link Google Play Games so the account survives a reinstall or a phone change
   - load and save `PlayerProfile` through Cloud Save (`CloudSaveService.Instance.Data.Player.SaveAsync(...)`)
   - **Merge rule** on first online login: keep the local profile when its `lastPlayedUtcTicks` is newer
4. Create `Online/UgsMultiplayerService.cs : IMultiplayerService`:
   - **Create**: allocate Relay (maxPlayers-1) → get the relay join code → create a *private* Lobby with the join code in its data → return `lobby.LobbyCode` (this is the invite code) → `NetworkManager.StartHost()`
   - **Join**: `JoinLobbyByCodeAsync(code)` → read the relay join code → `JoinAllocationAsync` → `NetworkManager.StartClient()`
   - Send a lobby heartbeat every 15 s while hosting
5. Networked gameplay: add `NetworkObject` to the Player and Enemy prefabs. Make `PlayerController` and `PlayerWeapons` owner-driven (`IsOwner`). Enemy AI runs **only on the host** (`IsServer`) and syncs its transform with `NetworkTransform`. Damage goes through `[Rpc(SendTo.Server)]`.
6. Swap the registrations in `GameBootstrap` and fall back to the offline services when there is no internet.

## Security notes
- Offline saves can be edited on rooted phones. That's acceptable for single-player. Once online, validate rewards with **Cloud Code**, server-side scripts Unity hosts for you, so you still run no server of your own.
- Never put secrets in the app. UGS only needs the project ID, which is safe to include.

## Data privacy (needed for the Play Store)
- Offline only: no personal data leaves the device.
- Online: you collect a player ID plus whatever the analytics SDKs gather. Declare this in Play Console > **Data safety**, and publish a privacy policy URL.
