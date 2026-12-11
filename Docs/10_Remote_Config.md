# Live balance with Firebase Remote Config

Change gun damage, guard difficulty, agent health and the music volume from the Firebase console. You don't need a new build or a reinstall.

## How it works
- At launch, the game uses the values it saved last time, then fetches new ones in the background (at most once a minute).
- **When changes show up:** after you publish a change in the console, the next mission picks it up. If it doesn't, restarting the game (close it fully, then reopen) always does.
- **No internet, or no Firebase file:** the game uses its saved or built-in values, so nothing breaks.
- **No Firebase SDK:** the game talks to Firebase's web API directly (`Scripts/Core/RemoteTuning.cs`), so there are no plugins or Gradle changes.

## One-time setup
1. **Create the project.** Go to https://console.firebase.google.com → **Add project** → name it, e.g. `Veilstrike`. Google Analytics is optional.
2. **Register the Android app.** In the project, click **Add app** → **Android**. Use the package name **`com.novarootgames.veilstrike`** and register it.
3. **Add the config file.** Download **`google-services.json`** and put it in **`Game/Assets/_Project/Resources/`**. The game reads it from there.
4. **Import the parameters.** In the left menu, open **Run → Remote Config**. Choose **Publish from file** (in the ⋮ menu on the Remote Config page; the first time, you may need to click **Create configuration** first). Pick **`Tools/Firebase/remote_config_template.json`** and publish. This creates all 67 parameters with the game's current values.
5. **Build and install the app once.** From then on, changing a value is just: edit it in the console → **Publish changes** → play.

Check it's working with Unity's Console or `adb logcat -s Unity`. The game logs `[RemoteTuning] 67 values from Firebase Remote Config.`

## Parameters
Missing parameters keep the built-in value.

| Parameter | What it changes |
|---|---|
| `<weapon>_damage` | Damage per bullet (per pellet for the shotgun) |
| `<weapon>_fire_rate` | Rounds per minute |
| `<weapon>_magazine`, `<weapon>_reserve` | Magazine size, starting spare ammo |
| `<weapon>_reload` | Reload time in seconds |
| `<weapon>_range` | Metres |
| `<weapon>_hip_spread`, `<weapon>_aim_spread` | Inaccuracy in degrees |
| `<weapon>_noise` | Metres at which guards hear the shot |
| `guard_damage_multiplier`, `guard_accuracy_multiplier`, `guard_view_distance_multiplier`, `guard_reaction_multiplier`, `guard_hearing_multiplier`, `guard_fire_rate_multiplier`, `guard_speed_multiplier`, `guard_health_multiplier` | Guard difficulty. 1 = as built, 1.3 = 30% more, 0.7 = 30% less |
| `player_max_health`, `player_regen_per_second`, `player_regen_delay`, `player_speed_multiplier` | The agent |
| `music_volume_multiplier` | Background music loudness |

The weapon ids are `wpn_rifle`, `wpn_carbine`, `wpn_smg`, `wpn_shotgun`, `wpn_sniper` and `wpn_pistol_sd`.

**Tip:** use Remote Config **conditions** to give your own phone different values (e.g. a condition on app version, or a percentage of users) when testing balance before everyone gets it.

## Notes
- **What can't be changed here:** only numbers can be changed from Firebase. New code, missions, maps or art still need a new build.
- **`google-services.json` and git:** this file holds an API key that only identifies the project. It is not a password, so Firebase's own docs say it's OK to commit. Still, in Google Cloud → Credentials, restrict that key to the Firebase Installations and Remote Config APIs.
- **Before release:** set `MinFetchMinutes` in `RemoteTuning.cs` to ~60.
