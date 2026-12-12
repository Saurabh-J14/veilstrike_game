# 07 – Change Log

Paths are relative to `Game/Assets/_Project/` unless they start with `Tools/` or `Docs/`.

## 2026-12-09 – First playable mission + code-built art

### New C# classes
| File | Class | What it does |
|---|---|---|
| `Scripts/Editor/StarterSceneBuilder.cs` | `StarterSceneBuilder` | Menu **Veilstrike > Build Starter Scenes**. Builds Boot, MainMenu and M01_RadarOutpost (player, guards, objectives, touch controls, HUD) and adds them to the build list |
| `Scripts/Editor/MeshyArt.cs` | `MeshyArt` | Finds models by file name in `Art/Models/Meshy/` and swaps them onto the placeholders: guards (with animator), guns (first-person prefabs), crates, buildings, wall tiling, rotating radar dish, helipad |
| `Scripts/Editor/MeshyImportSettings.cs` | `MeshyImportSettings` | Automatic import settings: characters = Humanoid rig with looping in-place clips; everything else = static mesh |
| `Scripts/AI/GuardAnimator.cs` | `GuardAnimator` | Feeds guard speed into the Animator (idle/walk/run); death animation or fall-over |
| `Scripts/Core/Spinner.cs` | `Spinner` | Rotates an object (radar dish) |

### Changed C# classes
| File | Class | Change |
|---|---|---|
| `Scripts/Core/GameBootstrap.cs` | `GameBootstrap` | Editor quick-start (press Play in a mission scene → auto "DevAgent" + mission); resets statics; error if Mission Database missing |
| `Scripts/Missions/MissionManager.cs` | `MissionManager` | `BeginInCurrentScene()` for quick-start; `LastPlayed` for Retry |
| `Scripts/Missions/ObjectiveTrigger.cs` | `ObjectiveTrigger` | Kinematic Rigidbody so triggers always fire; spinning/bobbing pickup visual; log line on each objective |
| `Scripts/UI/HUD.cs` | `HUD` | **Retry** button; frees the mouse on the result screen |
| `Scripts/Combat/Health.cs` | `Health` | Optional health regeneration (player: 12/s after 5 s without damage) |
| `Scripts/AI/EnemyAI.cs` | `EnemyAI` | Easier defaults: damage 8→5, fire rate 2→1.5/s, accuracy 45%→35% |
| `Scripts/Editor/SampleContentCreator.cs` | `SampleContentCreator` | `Create()` made public so the scene builder can call it |

### Blender scripts (Python, `Tools/Blender/`)
| File | What it builds |
|---|---|
| `vs_common.py` | Shared helpers (boxes, cylinders, beams, materials, FBX export) |
| `build_props.py` | Crate, IntelFolder, Rifle, Pistol → `Art/Models/Meshy/Props`, `/Weapons` |
| `build_buildings.py` | WallSegment, Barracks, RadarBuilding, RadarDish, Watchtower, IntelTable, Helipad → `Art/Models/Meshy/Buildings` |
| `preview_props.py`, `preview_buildings.py` | Render preview images for checking models |

Run: `"C:\Program Files\Blender Foundation\Blender 4.5\blender.exe" -b --factory-startup --python Tools\Blender\build_buildings.py -- Game\Assets\_Project\Art\Models\Meshy`

### Generated (do not edit by hand – re-run the menu/scripts instead)
- `Scenes/Boot.unity`, `Scenes/MainMenu.unity`, `Scenes/M01_RadarOutpost.unity` (+ NavMesh asset)
- `Prefabs/UI/ListButton.prefab`, `Prefabs/Weapons/VM_Pistol.prefab`, `VM_Rifle.prefab`
- `Art/Materials/*.mat`, `Art/Models/Meshy/**/*.fbx`

### Docs
- `Docs/06_Art_Pipeline_Meshy.md` – model slots and prompts
- `Docs/07_Changelog.md` – this file

---

## 2026-12-09 – Soldiers, sounds, muzzle flash, third-person view

### New
| File | What it does |
|---|---|
| `Tools/Blender/build_characters.py` | Rigged low-poly soldiers **Guard.fbx** + **Agent.fbx** (Unity Humanoid bone names, clips Idle/Walk/Run/Death, "Front" + rifle "Muzzle" markers) → `Art/Models/Meshy/Characters` |
| `Tools/Audio/make_sfx.py` | Code-generated WAVs → `Art/Audio`: Rifle_Shot, Guard_Shot, Pistol_Suppressed, Dry_Fire, Reload, Weapon_Switch, Footstep_1-4 |
| `Scripts/Combat/ShotFX.cs` | Muzzle flash (quads + light) and bullet tracers, no art needed |
| `Scripts/Player/CameraViewToggle.cs` | First person ⇄ third person (V key / VIEW button), camera kept out of walls |
| `Scripts/Player/PlayerBodyAnimator.cs` | Drives the player body's walk/run animation from movement speed |

### Changed
| File | Change |
|---|---|
| `Combat/PlayerWeapons.cs` | Switch + dry-fire sounds, muzzle flash, tracers, `AimRayStartOffset` / `OverrideMuzzle` for third person |
| `AI/EnemyAI.cs` | Guard shots show muzzle flash + tracer (hit or near miss) |
| `Player/PlayerController.cs` | Footstep sounds (quieter crouched, louder sprinting), `GroundSpeed` |
| `Input/GameInput.cs`, `TouchButton.cs`, `KeyboardMouseInput.cs` | New ToggleView action (V key) |
| `Editor/MeshyArt.cs` | Guards face forward using the "Front" marker; `DressPlayer()` adds the Agent body; `FindMuzzle()` |
| `Editor/StarterSceneBuilder.cs` | Assigns all sounds, guard muzzle, player body, view toggle, VIEW touch button |

### Mixamo characters (2026-12-09, later)
- `Art/Models/Meshy/Characters/Guard.fbx` = Mixamo **Steve** (enemy), `Agent.fbx` = Mixamo **Swat** (player body). Replaced the Blender soldiers (re-run `build_characters.py` to get those back).
- From the Mixamo **Pro Rifle Pack**: `Guard_Idle` (idle), `Guard_Walk` (walk forward), `Guard_Run` (run forward), `Guard_Death` (death from the front); extras for later in `Characters/Extra/` (aiming, crouching, sprint, other deaths, turns).
- New `Scripts/Combat/HeldRifle.cs`: keeps the rifle between the right and left hand, drops it on death.
- `Editor/MeshyArt.cs`: `AttachRifle()` gives Mixamo guards and the player body a rifle (from `VM_Rifle.prefab`).
- License: Mixamo characters/animations are royalty-free for games (Adobe account needed to download).

### Fixes after first Mixamo test (2026-12-09, later)
| File | Change |
|---|---|
| `Editor/MeshyArt.cs` | **T-pose fix:** the guard animation controller was deleted and rebuilt for every character, leaving earlier guards pointing at a missing file. Now built once per scene build (`BeginBuild()` + cache). **White fix:** `PrepareCharacterTextures()` extracts the textures embedded in the Mixamo FBX into `Characters/Textures` and reimports, so the materials get their colors |
| `Editor/StarterSceneBuilder.cs` | Calls `MeshyArt.BeginBuild()`; refuses to build during Play mode with a clear message; V key in the controls text |
| `Editor/MeshyImportSettings.cs` | Character textures: normal maps flagged, 2048 max (1024 + ASTC on Android); no false "no skinned mesh" warning for animation files |
| `Tools/Audio/make_sfx.py` | Sound v2: crack + falling-pitch boom + saturation + outdoor reverb and echo for gunshots; heel/toe + gravel footsteps; detailed reload/switch |

### Shadows + gunfire look (2026-12-09, later)
| File | Change |
|---|---|
| `URP_Mobile.asset` | Shadows: 2 cascades (sharp near the player), 35 m distance, soft shadows on |
| `Combat/ShotFX.cs` | Rewritten: glowing additive muzzle flash (star texture made in code) + light pulse; short fast tracer streak instead of a full line; `Impact()` dust puff + sparks via two reused particle systems |
| `Combat/PlayerWeapons.cs` | Bullet impacts, tracer only every 4th shot, gun recoil kick (less when aiming) |
| `AI/EnemyAI.cs` | Guard misses hit the ground/walls near you (dust + sparks); tracers only sometimes |
| `Editor/StarterSceneBuilder.cs` | `EnsureFxMaterials()` creates `Resources/FX/FX_Additive.mat` and `FX_Alpha.mat` (URP Particles/Unlit) so effects also work in the phone build |
- Checked the rifle hold against the Mixamo animation data: hands are level, left hand 30 cm forward, so the rifle points forward. It only looked upward because the camera was looking steeply down.

## 2026-12-09 – Helicopter extraction, gun animations, phone build

### New
| File | What it does |
|---|---|
| `Tools/Blender/build_helicopter.py` | Original utility helicopter → `Art/Models/Meshy/Vehicles/Helicopter.fbx` (MainRotor, TailRotor, Front, Door) |
| `Scripts/World/HelicopterRotors.cs` | Spins rotors, engine sound volume/pitch from power |
| `Scripts/Missions/ExtractionSequence.cs` | Fly-in (curve, nose-down, flare), hover, land, "get in", cutscene lift-off and fly-away, then mission complete |
| `Scripts/Editor/AndroidBuilder.cs` | Menu **Veilstrike > Build Android APK (test on phone)**: IL2CPP ARM64, landscape, package id → `D:\CovertStrike\Builds\Veilstrike.apk` |
| `Art/Audio/Helicopter_Loop.wav` | Rotor "whop" + turbine loop (from `make_sfx.py`) |

### Changed
| File | Change |
|---|---|
| `Combat/PlayerWeapons.cs` | First-person gun motion: walk bob, sway, sprint pose, aim to centre, reload tilt + magazine jolt, switch raise, recoil |
| `Combat/Health.cs` | `Invulnerable` (cutscenes) |
| `Missions/MissionManager.cs` | `CanExtract()` |
| `Missions/ObjectiveTrigger.cs` | Extract trigger with an ExtractionSequence calls the helicopter instead of finishing at once |
| `UI/HUD.cs` | `ShowMessage()` radio lines, `SetControlsVisible()` for cutscenes |
| `Core/GameBootstrap.cs` | 60 fps target, screen never sleeps |
| `Editor/MeshyArt.cs` | `DressExtraction()` parks the helicopter on the pad and wires the sequence |
| `Editor/StarterSceneBuilder.cs` | Helicopter + radio message label in Mission 1 |
| `Tools/Audio/make_sfx.py` | Helicopter loop |

### Fixes after extraction test (2026-12-09, later)
| File | Change |
|---|---|
| `Editor/AndroidBuilder.cs` | Android build failed: "Active Input Handling is set to Both". The builder now switches to the new Input System only and asks to restart Unity once |
| `AI/EnemyAI.cs` | Guards turn so the **rifle** points at you (Mixamo rifle stance holds the gun ~27° off the body), measured live from the held rifle; NavMeshAgent rotation off while shooting; `IsAiming` |
| `AI/GuardAnimator.cs` | Drives the new "Aim" animator flag |
| `Editor/MeshyArt.cs` | Guard controller gets an "Aim" state using Mixamo "Idle Aiming" (rifle at the shoulder) |
- First Android APK: `D:\CovertStrike\Builds\Veilstrike.apk` (40 MB, debug-signed, test only). The first Unity build failed because Gradle could not download the Android Gradle Plugin 9.1.1 (one-time download glitch); running Gradle again fetched it into `%USERPROFILE%\.gradle` and finished the APK. Later builds use the cache.
- New `Scripts/AI/GuardAlertIcon.cs`: "?" (yellow, grows with awareness) / "!" (red, spotted you) / orange "?" (searching) above each guard; added to guards by `StarterSceneBuilder.cs`.
- **Phone build: all UI was magenta.** `ProjectSettings/GraphicsSettings` had an empty "Always Included Shaders" list, so the UI shader was stripped from the APK. `Editor/AndroidBuilder.cs` now adds UI/Default, Sprites/Default and the URP particle/unlit shaders before every build (`EnsureAlwaysIncludedShaders()`).

## UI pass: logo, splash, menus, HUD, settings, controls layout
- **New art** `Tools/Art/make_ui_art.py` writes the Veilstrike emblem/app icon (`Art/Branding/`), the Novaroot Games logo, 13 button icons and UI shapes (`Resources/UI/`). New `Editor/UiArtImportSettings.cs` imports them as sprites.
- **App icon and splash:** `Editor/AndroidBuilder.cs` sets the adaptive app icon and turns off the Unity splash. New `UI/SplashScreen.cs` in the Boot scene shows NOVAROOT GAMES, then the VEILSTRIKE title.
- **Loading screen:** new `UI/SceneLoader.cs` (emblem, mission title, tip, progress bar); `Missions/MissionManager.cs` uses it, plus `Abandon()`.
- **Main menu rebuilt:** new `UI/MainMenuController.cs` (agent select, home with agent card/XP, campaign list with stars, briefing and DEPLOY). Unbuilt missions show "IN DEVELOPMENT" instead of doing nothing. `AccountMenuUI`/`MissionSelectUI` are no longer used.
- **Settings:** new `Core/GameSettings.cs` (saved on device; graphics preset auto-detected from RAM) and `UI/SettingsScreen.cs`.
  - Graphics: preset Low/Medium/High/Ultra/Custom, 30/60/90/120 FPS, resolution, shadows, anti-aliasing, texture quality, HDR, battery saver, FPS counter.
  - Controls: look/aim sensitivity, invert, aim tap/hold, button size/opacity.
  - Audio: master/effects/music.
- **Touch controls:** new `UI/TouchControls.cs` builds icon buttons from one layout (FIRE, AIM, RELOAD, CROUCH, **JUMP**, SWITCH, VIEW, stick). The **layout editor** (drag to move, per-button size/opacity, reset) opens from Settings or Pause.
- **Pause menu:** new `UI/PauseMenu.cs` (Resume, Settings, Customize controls, Restart, Quit; Esc on PC). Includes `FpsCounter`.
- **Shared UI kit:** new `UI/UIKit.cs` (theme, panels, buttons, sliders, option and toggle rows).
- **HUD restyled** (`UI/HUD.cs`, `Editor/StarterSceneBuilder.cs`): health panel, objectives panel with check marks, ammo + weapon name, star result card.
- **Jump:** `Player/PlayerController.cs` (Space key / JUMP button; sensitivity now from settings), `Input/GameInput.cs` (jump, pause), `Input/TouchButton.cs` (code setup, press feedback, Jump), `Input/VirtualJoystick.cs`, `Input/KeyboardMouseInput.cs`.
- `Core/GameBootstrap.cs`: applies settings at start; lets the splash load the menu.

## Level work: base camp, pickups, minimap (branch `Saurabh`)
- **Fences/buildings lying flat fixed:** `Editor/MeshyArt.cs` (DressWall/DressProp) kept overwriting the import rotation of Blender models.
- **Pickups:** new `Combat/Pickup.cs` (weapon / ammo / medkit) and `Player/PlayerInteractor.cs`.
  - Ammo and medkits are picked up automatically.
  - New weapons show a TAKE / SWAP button (E on PC). You carry at most 3 weapons; a swapped gun is dropped on the ground.
  - `Combat/PlayerWeapons.cs`: TakeAmmo, Give, RemoveForSwap, ammo cap.
  - `Combat/HeldRifle.cs`: a dead guard's rifle becomes a pickup.
- **Minimap and full map:** new `UI/Minimap.cs` (MapMarkers, Minimap, FullMap), `World/MapData.cs` and `Editor/MapBaker.cs`.
  - The map is a top-down picture baked from the level.
  - Guards are coloured by alert state; weapons, medkits, objectives and the helipad are marked.
  - Tap the minimap for the full map.
- **Base camp props:** new `Tools/Blender/build_camp.py` writes 15 models to `Art/Models/Meshy/Camp/`: chain-link fence with barbed wire, sandbags, barrels, tent, truck, water tower, lamp post, gate barrier with booth, generator, weapons crate, ammo box, medkit, pine tree, rock. Preview with `preview_camp.py`.
- **Mission 1 rebuilt** (`Editor/StarterSceneBuilder.cs`, new `Editor/CampBuilder.cs`):
  - Layout: bigger compound with a concrete front wall and main gate, chain-link perimeter, rear gate toward the helipad.
  - Buildings: 2 barracks, 2 watchtowers, tents, water tower, truck, generator, sandbag nests, barrels, lamp posts.
  - Surroundings: dirt yard and road, a forest of 70 pines, boulders.
  - Supplies: SMG cache by the tents, sniper behind barracks 2, rifle/pistol ammo, 3 medkits.
  - 6 guards (was 3).
  - HQ radio hints (new `World/RadioMessages.cs`) say where the supplies are.
  - The NavMesh now uses colliders.
- New icons in `Tools/Art/make_ui_art.py`: weapon, medkit, ammo, map, arrow, objective, helipad, dot.

## Combat feel: gear, blood, sounds (branch `Saurabh`)
- **Touch buttons fixed** (`UI/TouchControls.cs`): every button was being created as a joystick. FIRE, AIM, RELOAD and the rest now show their icons and work.
- **Guards aim at you** (`AI/EnemyAI.cs`, new `AI/GuardAimIK.cs`):
  - The body turns straight at you, and the spine bends so the rifle points at your chest.
  - Guards raise the rifle first, then fire 2-4 round bursts.
- **Guard alert badge** (`AI/GuardAlertIcon.cs`):
  - An eye with a filling ring while the guard grows suspicious; a pulsing red "!" when he spots you.
  - Stays readable at any distance.
- **Trees** (`Tools/Blender/build_camp.py`): 2 natural pine variants with ragged drooping branches, a broadleaf tree and bushes. The forest mixes them.
- **Blood and damage feedback** (`Combat/ShotFX.cs`, new `UI/DamageFeedback.cs`, `UI/HUD.cs`):
  - Blood mist, droplets and ground splats when a bullet hits; a pool spreads under dead guards.
  - Red flash on hit, with arrows showing where shots came from.
  - A heartbeat vignette when health is low; the health bar goes green, then amber, then red.
- **Bag and gear** (new `Player/PlayerInventory.cs`, `Combat/Items.cs`, `UI/InventoryScreen.cs`; `Combat/Pickup.cs`, `Player/PlayerInteractor.cs`):
  - The bag holds medkits (+75 HP, 4 s) and bandages (+20 HP, 2 s), with 4 / 8 / 12 / 16 slots for no bag / Lv1 / Lv2 / Lv3.
  - Helmet and vest Lv1/2/3 stop 30/40/55% of a hit until their durability runs out.
  - The bag button (Tab / I on PC) opens the bag screen: tap an item, then USE or DROP. Gear can be dropped too.
  - Gear chips next to the health bar show what you wear; level colours are grey / blue / purple.
  - Models come from new `Tools/Blender/build_gear.py`, written to `Resources/Pickups/`.
  - Mission 1 has a bag, helmets and vests at all 3 levels, with better gear deeper in the base. Guards can drop first aid.
- **Sounds** (`Tools/Audio/make_sfx.py` v3, new `Combat/CombatAudio.cs`, new `Player/PlayerPain.cs`):
  - Built from gunshot acoustics: supersonic crack, muzzle blast, the weapon's mechanism, falling brass and camp echoes.
  - Every gun has its own shot and reload. Guard shots arrive "crack, then thump".
  - Near misses, metal and dirt impacts, hits on people, and bodies falling.
  - Synthesised pain grunts, death cries and guard shouts; heartbeat and heavy breathing at low health.

## Weapons, Arsenal, terrain, transport helicopter (branch `Saurabh`)
- **Guard head icons removed** (the "!" / "?" badges above guards).
- **Six weapons**, original models from side profiles (`Tools/Blender/build_weapons.py`):
  suppressed pistol, 9 mm SMG, pump shotgun (new, 8 pellets), 7.62 rifle with wood furniture,
  rail carbine with red dot (new), marksman rifle with scope. Each has its own first-person model
  and a side-view picture (`Resources/UI/Weapon_<id>.png`). New sounds: shotgun shot (with pump), carbine shot, shotgun reload.
- **ARSENAL** on the main menu (was a locked "LOADOUT" button): weapon cards, a large picture, stat bars
  and EQUIP for the primary and the sidearm. The choice is saved and used when a mission starts.
- **HUD:** a picture of the gun in your hands next to the ammo counter.
- **Terrain** (`Scripts/Editor/TerrainBuilder.cs`): a flat valley for the mission, hills, then rocky mountains.
  It has painted grass, dry grass, rock and dirt, plus ~520 trees and boulders across the hills.
  Fog and camera range were pushed out so the mountains show.
- **Extraction helicopter** is now a twin-engine military transport: rounded fuselage, cockpit glass,
  sliding door, wheels, 5-blade rotor (`Tools/Blender/build_helicopter.py`).
- Mission 1: the shotgun is at barracks 2 and the carbine at the radar building.
- To see it: in Unity run **Veilstrike → Build Starter Scenes**, then Play.

## Mission 2: Silent Bridge (branch `Saurabh`)
- New scene **M02_Bridge** (built by **Veilstrike → Build Starter Scenes (Boot, MainMenu, Missions 1-2)**), set at dawn:
  low orange sun and morning haze.
- **River valley:** the terrain builder can now carve a river with muddy banks through the map. There is water, a
  looping river sound (`River_Loop`), and invisible walls along the banks so the bridge is the only crossing.
- **New models** (`Tools/Blender/build_bridge.py` → `Art/Models/Meshy/Bridge`): 44 m steel truss bridge, river pier,
  patrol boat, checkpoint terminal, command-post canopy, guard booth, concrete road barriers, shipping container, wooden jetty.
- **Layout:**
  - South bank: road approach, containers and rocks for cover, a sandbag post at the bridge.
  - The bridge, with a guard patrolling the deck.
  - North bank: checkpoint chicane, boom gate, booth, watchtower, convoy trucks, and the terminal under the canopy.
  - West along the north bank: the jetty with the escape boat.
- **Objectives:** reach the checkpoint, hack the terminal (6 s; progress is shown on screen and kept if you step
  away), extract by boat. Bonus: stay undetected. 7 guards.
- **Supplies:** scout cache behind the rock west of the road, SMG by the road, scoped rifle on the west rise,
  level-2 helmet / vest and a carbine inside the checkpoint, a level-2 bag at the jetty.

## Real operations: story chain, locked gates, HQ radio, next-mission countdown (branch `Saurabh`)
- **Story chain - Chapter 1 "Operation Black Veil"** (`SampleContentCreator.Story()`). A prototype warhead was
  stolen by a private army, the Grey Hand. Each mission brings back intel that the next one needs:
  1. **First Contact** (radar outpost): override the gate lock and download the signal logs. Brings back the
     convoy schedule and the checkpoint code 4719.
  2. **Silent Bridge**: cross the bridge, open the convoy yard gate with that code, and copy the terminal. Brings back
     where Kestrel is held and the cell code 2086.
  3. **The Informant** (rescue Kestrel), 4. **Rail Yard** (disable cameras, plant trackers), 5. **Black Site**.
     These three have their story and objectives written; their levels come next.
- Missions now have a location, a local time, HQ's opening words, a debrief and the intel they produce
  (`MissionDefinition`). New objective types: **Operate system** and **Rescue**.
- **Locked gates:** 8 m motorised sliding gates (`build_security.py`) that block the agent and guards until opened from an
  **access panel**:
  - The panel screen shows a boot log, the code display and a keypad. Intel you carry shows the code.
  - 3 wrong codes lock the keypad and raise the alarm.
  - **HACK BYPASS** brute-forces the code. It is slow, with live progress, and guards keep patrolling while you work.
  - Panels inside a compound have a simple **RELEASE LOCK** button.
  - Mission 1: main gate (hack it) and a rear gate that opens from the inside.
  - Mission 2: a fenced convoy yard around the terminal; its gate uses code 4719.
- **HQ broadcast:**
  - Every mission opens with a letterbox card (operation, mission, place and time, typed like a teleprinter),
    then HQ ("Overwatch") talks.
  - The radio box shows the callsign, a live waveform and typed text, with squelch clicks.
  - HQ comments as you complete objectives and when the alarm goes off.
- **Mission complete:** the result card becomes a debrief: what HQ makes of it, the intel acquired, and the next
  mission with a **10-second countdown** that deploys it automatically (CONTINUE to go now).
- Mission briefings in the menu show the location and time, and the intel on file from earlier missions.
- New sounds: radio squelch, keypad beep, access granted / denied, gate motor, data chatter.
- Editor: opening a mission scene and pressing Play now runs it even if the story hasn't unlocked it yet.

### Fixes after first play of the locked gates
- Gate: the panel now opens the gate *before* its screen closes. Before, closing the screen could stop the step that
  opens the gate, so it stayed shut. Gate and panel now log `[AccessPanel] ... access granted` / `[LockedGate] ... opening`.
- OPERATE prompt redesigned: transparent background, a key badge (E / TAP) and outlined text. The old prompt drew
  its text over the button icon, so the two overlapped.
- New **BoomBarrier** model (`build_security.py`): motor cabinet with amber beacon, round red/white boom with a stop
  sign, and a forked rest post. It has solid colliders, so the agent can no longer walk through it; you go round it like a
  real checkpoint. It replaces the old boxy barrier in both missions. Mission 1's main gate gets a separate guard booth.
- Gates close their openings: leaves are wider than the opening and overlap the wall or fence ends. Mission 1's main gate has
  concrete pillars on both wall ends.

### Android build fixes
- **Touch controls were missing on phones.** `TouchControlsHUD` lived in `TouchControls.cs`. Unity can only save a
  component in a scene when the file is named after the class, so builds showed it as a "missing script" on
  `HUDCanvas`. It now has its own file, `UI/TouchControlsHUD.cs`; rebuild the scenes to pick it up.
- **APK build failed** with `m_LockCount == 0` / "Failed to write file ... unity_builtin_extra". The cause was URP
  package shaders in "Always Included Shaders". The builder now keeps only `UI/Default` and `Sprites/Default`
  there. URP shaders still ship through the materials that use them.
- The APK builder clears `Library/PlayerDataCache` before building and retries once clean.
- Access panel keyboard input uses the new Input System (Android builds switch input to new-only).

## Mission 3 - The Informant (branch `Saurabh`)
New scene **M03_MountainBase**. The build menu is now **Veilstrike → Build Starter Scenes (Boot, MainMenu, Missions 1-3)**.
- **Hollow Peak at 02:15:** night, snow on the ground and falling around you, moonlight, sodium lamps, dark fog.
  The terrain has a new snow mode (snow, patchy snow, dark rock, slush roads; pines only).
- **The base:**
  - A 64 x 62 m fenced compound. The main gate is a locked sliding gate (hack its panel), with a boom barrier and
    booth outside.
  - A **cut in the west fence**, hidden by bushes, is the quiet way in.
  - Four watchtowers with **sweeping searchlights**. Stand in a beam for about a second and the base is alerted.
  - Also inside: barracks, motor pool, command post, generator, water tower, and 10 guards (one patrols the clearing
    outside the north gate).
- **Cell block B:**
  - A concrete building with a steel security door. Its keypad takes **2086**, the code from the Mission 2 terminal,
    or you can hack it.
  - Inside: a corridor with a guard, the guard office (medkits, ammo, helmet) and three barred cells.
- **Kestrel** (new character, `build_characters.py` → `Prisoner.fbx`) wears plain clothes and has a bruised face. He kneels in his cell with his hands behind his back
  (a new *Captive* clip).
  - **[E] FREE KESTREL** frees him. He then follows you: he walks, runs to catch up, and waits when you stop.
  - He has little health. If he dies, the mission fails.
  - Extraction won't start until he's with you. When the helicopter lands he runs to the door and gets in with you.
- Exit through the rear gate (release panel inside) to the helicopter landing zone in the clearing, marked by green landing
  lights.
- New props (`build_prison.py`): barred cell fronts and doors, bunks, searchlight heads, steel security door.
- The OPERATE prompt now also works for other actions (`AccessTerminalUI.OfferAction`).

## Mission 4 - Rail Yard (branch `Saurabh`)
New scene **M04_RailYard**. The build menu is now **Veilstrike → Build Starter Scenes (Boot, MainMenu, Missions 1-4)**.
- **Brannock rail yard at 19:30:** last light, a low orange sun and violet haze. Sodium lamps across the yard.
- **The yard:**
  - A fenced 120 x 56 m yard with four tracks. Parked wagons on three sidings give cover.
  - The open road gate in the south has a boom barrier, a booth and two guards.
  - In the east, the tracks leave through a wide gap in the fence toward a tunnel.
  - Also inside: goods sheds, a yard office, containers, a water tower, and 11 guards (three of them on the target wagons).
- **Yard cameras:** seven pole cameras pan with a faint red cone. If one holds on you for about a second it sounds
  the alarm and tracks you.
- **Signal box** (west side): its camera panel shuts every camera down. You have no code, so hack it (14 s).
- **The train:** a locomotive and five wagons on the departure track. Plant trackers on **WAGON 07, 12 and 19** (yellow
  number plates): **[E] PLANT TRACKER**, then stay close for 2.5 s. A red light blinks on each planted wagon.
- **Countdown:** the train leaves in 20 minutes. A countdown sits at the top of the screen and Overwatch warns at
  10, 5, 2 and 1 minutes.
  - If it leaves first, the mission fails.
  - With all three trackers planted, it sounds its horn and pulls out into the tunnel about 40 s later.
- Extraction is a helicopter in the field south-east of the yard, past the tracks.
- New props (`build_rail.py`): track, locomotive, box/tank/flat wagons, buffer stop, signal box, signal post,
  camera pole and head.
- New sound: `Train_Horn` (`make_sfx.py --only Train_Horn`).

## Mission 5 - Black Site, chapter finale (branch `Saurabh`)
New scene **M05_BlackSite**. The build menu is now **Veilstrike → Build Starter Scenes (Boot, MainMenu, Missions 1-5)**.
- **Sorrow Valley at 04:00:** cold grey-blue before dawn, heavy valley fog, lamps across the site.
- **Outer fence:**
  - Two ways in: hack the locked south gate, or slip through the **landslide gap** in the east fence.
  - Four corner towers have sweeping searchlights.
- **Perimeter control** (a hut in the south-west corner, server racks inside): hack it (18 s). This opens the inner
  blast gate and switches off the searchlights and the five cameras on the inner walls.
- **Inner compound:** concrete walls, HQ, barracks, radar dish, generator, the Grey Hand's helipad and the vault.
- **The commander** (new character `Commander.fbx`: black fatigues, maroon helmet) patrols with two bodyguards.
  - He wears a plate carrier (180 HP), so aim for the head.
  - The vault is keyed to him: kill him and the vault door rolls open.
- **The warhead** sits on its transport cradle in the vault. Lift it and the **base sirens** go off: every guard comes
  looking. This doesn't count as being detected.
- Extraction: the helicopter lands on the Grey Hand's own helipad. The debrief shows **CHAPTER COMPLETE**.
- New props (`build_blacksite.py`): warhead with cradle, vault door, server rack, radiation sign.
- New sound: `Siren_Loop`.
- Searchlights can now be wired to a control panel (`Searchlight.controlPanel`).
- New scripts: `OpenOnDeath` (a death opens a gate) and `AlarmOnObjective` (an objective sets off the base alarm).

## Weapons: carried-gun bar, holster, realistic gun surfaces, upright third-person body (branch `Saurabh`)
- **Weapon bar** (top right, under the ammo counter): one card per carried gun, showing its picture, name and
  magazine / spare rounds.
  - The gun in hand is highlighted, and an empty magazine shows red.
  - Tap a card, or press **1 / 2 / 3**, to switch.
- **Holster / draw:** **H** on PC, or the new **HOLSTER** touch button (icon `Icon_Holster`).
  - Holstered, you can't fire or aim and the crosshair hides. The ammo counter reads HOLSTERED and the cards dim.
  - Fire, a weapon key or tapping a card draws the gun again. Picking up a gun also draws it.
- **Third-person body:**
  - `Agent.fbx` is now built **unarmed**. It holds the gun you actually carry: rifles in a two-hand rifle grip,
    pistols in a two-hand pistol grip, empty hands when holstered (new Pistol / Relaxed clips).
  - The muzzle flash comes from that gun.
  - **Tilted walk fixed.** The agent used the guard's animator, whose walk speed is 1.6 m/s. At the player's
    3.5 m/s it blended mostly into the 16°-forward-lean *run* clip.
  - The agent now has its own controller (`Agent.controller`) tuned to the player's walk (3.5) and sprint (6) speeds,
    with the clips sped up to match. The agent also leans half as much as a guard.
- **Gun surfaces** (`make_gun_textures.py` → `Art/Textures/Guns`, applied by `Editor/GunSkins.cs` on import):
  - Steel parts are brushed and milled with worn bright edges.
  - Polymer is stippled satin, wood has oiled walnut grain, and grips get a rubber knurl.
  - Each surface has albedo, normal and metallic/gloss maps.
  - The gun models now carry metre-scale UVs, so the textures tile evenly along the barrel.
  - Applies to the first-person view, third-person hands and pickups alike.
- Input: `GameInput.PressHolster`, `RequestSlot`. `PlayerWeapons.Holstered`, `SetHolstered`, `SelectSlot`, `WeaponChanged`.

## Third-person crouch (branch `Saurabh`)
- The agent body now **crouches in third person**. New `CrouchIdle` / `CrouchWalk` clips (knees forward, hips low,
  back leaning in) exist for each grip: rifle, pistol and holstered.
- `Agent.controller` adds a `Crouch` bool, fed by `PlayerBodyAnimator` from `PlayerController.IsCrouching`.
  Crouch-walk is tuned to the 1.8 m/s crouch speed.

## Chapter 2 begins: Mission 6 "Dead Harbour" (branch `Saurabh`)
- **Chapter 2 - OPERATION GLASS TIDE.** The warhead from Chapter 1 was an empty shell. Its guidance core went out by
  sea through Port Kelvane, shipped by the Grey Hand's paymaster, the Broker.
  - Planned chain: m06 Dead Harbour → m07 Cold Storage → m08 The Pilot → m09 Glass Tower → m10 Last Light (finale).
  - Mission 5 now gives intel `intel_crane_code` (4471) and its debrief sets up Chapter 2.
  - The story chain runs straight on: m06 unlocks after m05. The mission list shows it as Ch2.1.
  - `SampleContentCreator` now supports several chapters (`StoryMission.chapter`, per-chapter order and operation name).
    The menu is now **Veilstrike → Create Mission Content (Chapters 1-2)**.
- **Mission 6 - Dead Harbour** (`M06_Harbour`, `StarterSceneBuilder.Mission06.cs`), Port Kelvane at 01:30, sea mist:
  - Port gate on the road, or a cut section of the west fence (an SMG is stashed outside it).
  - obj_1: the shipping manifest on the harbour-office desk, just inside the gate.
  - obj_2: tag three containers (GTX-114, GTX-207, GTX-351, red beacons and yellow number plates) in a yard of
    six container blocks stacked 1-3 high, in six colours.
  - obj_3: crane control booth on the quay (code 4471, or hack it). This freezes the cranes and switches off the
    four crane floodlights that sweep the yard.
  - obj_4: extract by boat from the west jetty.
  - 15 guards, 3 yard cameras, two warehouses, the MV Saltreach moored along the quay, sea sound.
- New models (`Tools/Blender/build_harbour.py` → `Meshy/Harbour/`): QuayCrane (ship-to-shore gantry crane),
  CargoShip (84 m feeder ship loaded with containers), Warehouse, Bollard.

## Mission 7 "Cold Storage" (branch `Saurabh`)
- **Mission 7 - Cold Storage** (`M07_Dam`, `StarterSceneBuilder.Mission07.cs`), Halden hydro dam at 05:40, in snow:
  - A 26 m gorge splits the map, with the reservoir high on the west and the river far below on the east.
  - The only crossing is the dam crest: 88 m long and 8 m wide, with parapets, lamps, two gate-hoist houses on piers
    and penstocks down the stepped downstream face.
  - obj_1: hack the dam alarm at the fenced switchyard (transformers, gantry). This kills the two searchlights and
    three cameras watching the crest.
  - obj_2: cross the dam.
  - obj_3: open the cold store with code 5830 (new Mission 6 intel `intel_coldstore_code`), or hack it.
  - obj_4: take the flight log inside (the core is already gone).
  - obj_5: extract from the plant helipad.
  - 14 guards, including a crest patrol. The north compound has a turbine hall, barracks and the cold-store bunker.
  - Mission 7 gives intel `intel_pilot`, which leads to Mission 8 "The Pilot" at Varrow airfield.
- New models (`Tools/Blender/build_dam.py` → `Meshy/Dam/`): Transformer, SwitchGantry, GateHoist, Penstock.

## Fixes and controls after the Mission 7 play-test (branch `Saurabh`)
- **Dam penstocks no longer float.** The downstream face is now a smooth concrete slope over the steps. The pipes lie
  on it with anchor blocks underneath (the side saddles were removed from `Penstock.fbx`).
- **Guards fight back properly** (`EnemyAI`):
  - Shot or shot at: the guard whips round toward the shooter with the rifle up, even from behind. If the shooter
    is behind cover he pauses to look, then moves in.
  - In combat there is no vision cone, and sight range is ×1.5.
  - Accuracy builds over about 2.5 s of steady aim. Hurried first shots miss more, and a sprinting target is harder
    to hit.
  - New defaults: accuracy 0.45, 7 damage per hit, attack range 30 m, view distance 28 m.
- **Sprint lock (auto-run):**
  - Touch: slide the move stick up onto the padlock that appears above it while sprinting, or tap the padlock.
  - PC: press **Caps Lock**.
  - You keep running forward and steer with the stick. Pulling back, aiming, crouching or tapping the padlock
    stops it.
- **360° free look:**
  - Hold the new **LOOK** button (`Icon_Look360`) and drag on it, or hold **Left Alt** and move the mouse.
  - The camera orbits all the way round the agent in third person (and turns the head in first person) without
    changing where the body is heading. Let go and it swings back.

## Loadout bar, gun details, bag redesign, weapon balance

- **Loadout bar (HUD, bottom centre)** replaces the top-right weapon cards, the old top-left health panel and the old ammo panel.
  - There is one card per carried gun: a white silhouette, the name, the fire mode, and the magazine and spare round counts.
  - The health bar sits under the cards. Lost health drains in red, and the bar pulses when you're low.
  - The gun in hand gets a lit frame. Tap another card to switch to it. Tap the gun in hand to open its details.
- **Gun details screen** (`UI/WeaponDetailsScreen.cs`):
  - Shows a picture of the gun, its class, calibre and fire mode, the ammo, and a description.
  - Stat bars: damage, fire rate, range, accuracy, stability, reload and magazine.
  - Attachment slots: scope, muzzle, grip, magazine and stock. Each shows the part fitted from the factory, "Empty" or "N/A".
- **Auto-switch:** when the gun in hand is completely out of ammo, you switch to the next gun that still has rounds, and a message says so.
- **Bag screen redesign:**
  - Left side: your carried guns (picture, calibre, ammo, attachment slots; tap one for details), then helmet, vest and bag.
  - Right side: a backpack list showing items with counts, then spare rounds grouped by calibre. USE and DROP work on the selected item.
- **Weapon balance** (`Editor/WeaponStats.cs`, one table): new fictional names, classes and calibres. Damage and fire rate are based on real weapon classes.
  - The 7.62 rifle hits for 48; the 5.56 carbine hits for 41 and is steadier.
  - The SMG fires at 900 RPM; the shotgun fires 9 pellets.
  - New `WeaponClass` and `caliber` fields on WeaponDefinition.
- **Hit locations:** head ×2 (was ×3), chest ×1, arms ×0.9, legs ×0.8.
- **Guns:** more detail on all six models (rivets, sights, rings, bipod, shell saddle and more) and machined bevelled edges. The guns are now rendered lit for the bag and details screens, plus white silhouettes for the HUD.
- **`Docs/09_Arsenal.md`:** a new balance sheet and level-by-level unlock plan for the guns, throwables, melee and attachments still to come.

## Real gunshots and background music

- **Gunshots are now real recordings.** They come from "The Free Firearm Sound Library", which is CC0 (free for commercial use, no credit required). It was recorded by Ben Jaszczak, Brian Nelson, Kevin Heras and Matthew Nanney: https://opengameart.org/content/the-free-firearm-sound-library
  - `Tools/Audio/import_firearm_sfx.py` finds each shot in the library's 96 kHz takes, trims it with its natural tail, and writes the game's existing file names. The guns needed no code changes.

  | Game file | Recording |
  |---|---|
  | Rifle_Shot | 7.62×39 rifle, near |
  | Guard_Shot | Same rifle, mid distance |
  | Carbine_Shot | 5.56 carbine |
  | SMG_Shot | 9mm SMG |
  | Shotgun_Shot | 12 gauge pump |
  | Sniper_Shot | 7.62×54R bolt-action rifle |
  | Pistol_Suppressed | 9mm pistol, filtered to sound suppressed |

  - The library has no reload recordings, so reloads stay code-made. `make_sfx.py` now skips the shot files unless you pass `--synth-shots`.
- **Background music** (`Tools/Audio/make_music.py`, original, composed in code). The loops are in `Resources/Music`:
  - **Menu theme:** dark cinematic D minor strings, an arpeggio and low hits. Plays in the main menu.
  - **Stealth:** tense drone, ticking pulse, heartbeat sub and dissonant swells. Plays during missions, quiet enough to hear footsteps.
  - **Combat:** a 128 BPM drum and bass ostinato with string stabs. It fades in while guards are fighting you or the alarm is up, and fades out 6 s after the fighting stops.
  - **`Core/MusicPlayer.cs`** starts automatically and carries across scenes. It follows Settings → Master × Music volume, ducks while paused and fades out when a mission ends.
  - **`Editor/MusicImportSettings.cs`:** the music streams as compressed Vorbis, so it isn't unpacked into memory.

## Loader fix, real-size gear, scope zoom, climbable watch towers

- **Loading screen stuck (8%) on phones:**
  - The loader no longer holds the new scene back (`allowSceneActivation = false`), which could stall Android's loading queue. It also loads at high priority and logs `[SceneLoader]` progress every second, so if it ever sticks, the phone's log shows where.
  - Music is now Vorbis-compressed in memory instead of streamed, so it doesn't compete with scene loading.
  - Every progress bar (`UIKit.ProgressBar`) now has a sprite. Before, Unity ignored `fillAmount` on them and drew them full.
- **Real-size gear:** helmets, vests, bags, medkits and guns lie on the ground at their true size and a random angle. They no longer float, spin or get enlarged (×1.3–1.6), and their glow is fainter.
- **Scope zoom:**
  - Scoped guns (the sniper) have 4×, 6× and 8× zoom: mouse wheel on PC, or the + / − buttons beside the scope on touch.
  - The view shows a round lens with a mil-dot reticle, the zoom level and a rangefinder in metres. The gun model is hidden while you look through the scope.
  - Aiming slows down as you zoom in.
- **Climbable watch towers:**
  - The tower model has PlatformTop / LadderBottom / LadderTop markers. The scene builder replaces the old solid block with real colliders: legs, platform, railings with a gap at the ladder, and the roof.
  - Walk into the ladder and push forward to climb. At the top you step onto the platform. Walk back out through the gap to climb down; jump to let go.
  - Guards spot you 1.7× faster while you're on a ladder.

## Realistic look: photo surfaces, real sky, filmic colour

- **Poly Haven photo-scanned textures** (CC0, https://polyhaven.com, no credit required). There are 15 surfaces, each with a 1K colour photo and a normal map, plus one HDRI sky, all in `Art/Textures/PolyHaven`.
  - **Terrain** (`TerrainBuilder`):

    | Layer | Texture |
    |---|---|
    | Grass | leafy_grass |
    | Dry grass | withered_grass |
    | Rock / snow rock | rock_face |
    | Dirt | rocky_trail |
    | Snow | snow_02 / snow_03 |
    | Slush | brown_mud_02 |

  - **World models** (`Editor/EnvTextures.cs`): every Blender model now has metre-scale UVs (`vs_common.join → world_uvs`), and on import its materials get a texture picked by material name:

    | Material name | Texture |
    |---|---|
    | concrete | concrete_wall_008 |
    | floor | concrete_floor_worn_001 |
    | asphalt / road | asphalt_02 |
    | corrugated / roof | rusty_corrugated_iron |
    | wood / plank | weathered_planks |
    | steel / metal / containers / hulls / vehicles | A grey copy of rusty_painted_metal, tinted with the object's paint colour, so a blue container stays blue with real wear and rust streaks |
    | rock | rock_face |
    | gravel / ballast | gravel_ground_01 |

    Glass, lights, screens, foliage, cloth and characters stay as they were.
  - **Scene boxes** (walls, yards, roads, containers): `Mat()` applies the same mapping, and `Box()` gives each box metre UVs so a 40 m wall shows 40 m of concrete instead of one stretched tile.
- **Atmosphere** (`Editor/Atmosphere.cs`, run when each mission scene is saved):
  - **Real photographed sky:** daylight in M1, warm golden hour in M2, dusk in M4, and a dim blue cloudy night in M3, M5, M6 and M7, all read from each mission's fog colour.
  - Soft sun shadows.
  - A post-processing volume per mission: ACES filmic tone mapping, contrast, muted colour, cool shadows, bloom on lamps and searchlights at night, a light vignette, and FXAA anti-aliasing.

## Live balance via Firebase Remote Config

- **What you can tune:** gun stats (damage, fire rate, magazine, reserve, reload, range, spread, noise), guard difficulty multipliers, agent health, regen and speed, and the music volume. Change them in the Firebase console with no new build or reinstall. Setup is in `Docs/10_Remote_Config.md`.
- **How it's built:** `Scripts/Core/RemoteTuning.cs` uses the Firebase REST API, with no SDK or plugins. It saves the last values on the phone and falls back to the built-in values when offline.
- **Console template:** `Tools/Firebase/remote_config_template.json` holds all 67 parameters with the current values, ready to import into the console.
- **Hooks into the game:** `Health.SetMax`, guard tuning in `EnemyAI.Start`, the player speed multiplier and the music volume multiplier.

## Night visibility, real agent model, gyro, Android Back, no pause on notifications

- **Night missions (M3, M5, M6, M7):**
  - The night now has a floor: a minimum moonlight strength and minimum ambient light, plus more exposure in the night colour grading, all in `Atmosphere.cs`. It reads as a bright moonlit night, not black.
  - New **Settings → Graphics → Brightness** slider (−0.5 to +1.5), applied on top of every mission's grading.
- **Agent model:** the third-person agent now wears the supplied soldier, `Characters/AgentSkin.fbx` (the Mixamo Ch15 model, about 25k polygons), instead of the blocky Blender stand-in. The existing agent animations (`Agent.fbx`, Humanoid) retarget onto it.
- **Gyro aiming:** **Settings → Controls → Gyroscope** has three modes (Off / When aiming / Always), a sensitivity setting (1 = 1:1 degrees) and invert up/down. The code is in `Input/GyroLook.cs` and uses the Input System gyroscope.
- **Android Back button / gesture** (it did nothing before, because only the PC keyboard script listened for it). Back now:
  - closes the top screen: settings, map, bag, terminal, gun details or arsenal;
  - otherwise pauses or resumes the mission;
  - on the main menu, sends the app to the background.
  - The code is `Input/MobileSystemInput.cs`, plus `BackAction` markers on the close buttons.
- **Pulling down the notification shade no longer pauses the game:** run-in-background is now on, both at runtime and in the Android build settings.
- **Objectives panel:**
  - Folded, it shows one small line with the current objective in the top-left corner. Tap it to see the full list.
  - It opens by itself for a few seconds at mission start and when an objective changes.
- **Kestrel (Mission 3):** on phones the action prompt ("FREE KESTREL", "OPERATE ...") is now a visible button. Kestrel also snaps onto the walkable area when freed, so he always follows.

## Mission music by type, automatic error reporting

- **Five new original tracks** (`Tools/Audio/make_music.py`, in `Resources/Music`):

  | Track | Used for | Sound |
  |---|---|---|
  | Music_OpsDay | Daylight missions | Cello ostinato, muted war drum, brass swells |
  | Music_OpsNight | Night missions | Drone, sonar pings, heartbeat, low piano |
  | Music_Extract | The final escape | Urgent pulse, climbing strings |
  | Music_Victory / Music_Failure | Mission end | Short stings |

  - `MusicPlayer` picks the day or night theme for each mission (from its fog), switches to the extraction theme once only extraction objectives are left, still crossfades to combat when guards fight, and plays the sting when the mission ends.
- **Error reporting** (`Scripts/Core/ErrorReporter.cs`): every exception or error on a phone is grouped by kind, saved, and sent to the Firebase Realtime Database with the scene, mission, version, device and the last 25 log lines.
  - `Tools/ErrorReports/error_report.py` ranks the errors and maps each one to its file and line in our code. The output is `ErrorReport.md`.
  - The database rules are in `Tools/ErrorReports/database.rules.json`. Setup is in `Docs/11_Error_Reporting.md`.

## Full systems check: 33 bugs fixed

Four parallel audits (player and controls, AI and missions, UI and core, builders and saves). Every finding was checked against the code before fixing.

**Mission blockers**
- Missions 5 and 6: the hut and office doorways were 0.71 m wide and the agent couldn't fit through, so obj_1 couldn't be reached. They are now 1.4 m and 1.5 m.
- Missions 5 and 7: the start points were below the hills. The builder now lifts the player onto the ground.
- Restart, Retry and Next mission: the old scene kept running during loading, so guards could kill you or raise the alarm for the new run, and the mission could soft-lock. The old scene is now frozen while the next one loads.
- Kestrel boarding the helicopter can no longer crash the extraction if he is off the NavMesh.

**Stealth**
- A silent kill no longer raises the alarm. The killing shot used to make the dying guard call it in, so you lost the stealth star every time.
- Guards that hear an alarm join the fight without counting as a new detection. This fixes the scripted M5 warhead alarm costing the star.
- While the agent is hidden in the helicopter cutscene, guards, cameras and searchlights can no longer see him.
- Guards walk to their first patrol point at the start.

**Player and controls**
- **Ladders:** you can climb down from the top (pushing toward the gap used to bounce you back onto the platform), and jumping off a ladder no longer grabs it again at once.
- **Pickups:**
  - Dropped items and gear aren't picked straight back up; they wait until you step away.
  - A swapped-out gun isn't offered back instantly.
  - An Interact press nobody used expires after 0.2 s, so it can't cause a surprise swap later.
- **Aim:** holding AIM with the gun holstered no longer slows you or blocks sprint and climbing.
- **Gyro:** the axes now match the Input System's screen-orientation handling.
- **Android Back:** it now closes the control-layout editor.
- **Leaving the app:** going to the background opens the pause menu. Pulling down the notification shade no longer turns game sound back on while paused.

**Screens**
- Touch controls and the pause button stay hidden over the result card and the extraction cutscene. Before, the bag, terminal, settings or gun details could bring them back.
- The result card closes any open terminal or gun details screen.
- The objectives line has the right size from the start, and one tap always opens or folds it.
- The scope's zoom buttons moved to the top right, so they no longer cover CROUCH.
- The radio box moved beside the minimap instead of on top of it.
- Extraction without a helicopter now says "complete your objectives" if you arrive early.
- Radio hints wait for HQ's opening line.

**Music and services**
- The win and fail stings follow the remote volume, and the mission music clears quickly for them.
- Music works when you press Play directly in a mission scene in the editor.
- ErrorReporter reads device info on the main thread and can't get stuck "sending".
- RemoteTuning restores weapon numbers after a recompile during Play.

**Saves and builds**
- Saves are flushed to storage before the file swap, and a broken save file never overwrites the good backup.
- One agent animation controller is now shared by all missions. Before, each scene build deleted the previous one, leaving the agent in a T-pose in earlier missions.
- The Android version code goes up on every build, which Google Play requires.

**Not changed, needs a decision:** weapons aren't locked by mission rewards. The Arsenal lets any agent equip any gun, and the loadout is shared between agents.

## Weapons unlock through missions

- **Starting guns:** every new agent owns the VK rifle and the silenced pistol.

  | Mission completed | Unlocks |
  |---|---|
  | M1 | Carbine |
  | M2 | SMG |
  | M3 | Shotgun |
  | M4 | Sniper |

  These come from `unlockWeaponIds` in `SampleContentCreator`. Run **Create Mission Content** (or Build Starter Scenes) to update the mission data.
- **Arsenal:** locked guns are greyed out and marked LOCKED, with "complete <mission> to unlock". They can't be equipped.
- **Loadout per agent:** each agent's loadout is saved in their own profile, not shared through PlayerPrefs. A locked or unknown gun is never handed out; the starter gun is used instead.
- **Agents from before this change** keep everything their completed missions earned.
- **Guns found in a mission:** you can still pick them up and use them during that mission.

## Pro ideas, batch 1: hit feedback, last known position, mission rating, binoculars

**Hit feedback** (`UI/HitMarker.cs`, `PlayerWeapons`, `PlayerController.AddRecoil`, `ShotFX.Shell`)
- **Hit marker:** a white X on the crosshair when a shot lands. A headshot makes it gold and bigger; a kill makes it red.
- **Hit sounds:** a short tick on every hit, a higher tick for a headshot and a low thud for a kill. The sounds are generated in code, so no audio files were added.
- **Camera kick:** each gun kicks the view by its power. The sniper and shotgun kick hard, the silenced pistol barely moves it, and aiming halves the kick. About 70% of the kick settles back by itself.
- **Brass casings:** spent cases fly out to the right in first person.

**Last known position** (`UI/WorldMarkers.cs`, `EnemyAI.HuntLastSeen`)
- When the hunting guards lose sight of the agent for more than 1.2 s, a pulsing gold "LAST KNOWN" marker appears where they last saw him. Off screen, it sticks to the screen edge.
- The same spot shows on the minimap. Guards search around it, so you can flank them.
- The marker disappears once they see you again or stop hunting.

**Mission rating** (`Missions/MissionStats.cs`, debrief card in `HUD`)
- Every win is scored out of 100:

  | Part | Points |
  |---|---|
  | Finishing the mission | 40 |
  | Never detected | +25 |
  | Under par time | +15 (+8 within 1.5× par) |
  | Accuracy | up to +10 (the full 10 if you never fired) |
  | Bonus objectives | +10 |

- **Grade:** S (90+), A (75+), B (60+), C (45+), otherwise D.
- **Debrief card:** the grade badge pops in on the left and the score sits on the right, marked NEW BEST when it is your best. Under the stars is one line with time vs par, accuracy, headshots, kills and whether you stayed undetected.
- The best score per mission is saved in `MissionResult.bestScore`.

**Binoculars** (`UI/BinocularsView.cs`, BINOS button, B key on PC)
- About 7× zoom through two lenses, with a rangefinder. The gun is lowered and can't fire; FIRE or AIM puts the binoculars away.
- **Tagging:** hold a guard in the centre ring for 0.5 s to tag him. It needs a clear view and a range of 220 m or less.
- **Tagged guards:**
  - show on the minimap at any range, with a red ring;
  - show as a red diamond over their head, through walls;
  - stay tagged for 90 s, and the diamond blinks for the last 3 s.
- The new BINOS button sits under SWITCH. Saved custom layouts get it at its default place.

## Real reload sounds (CC0)

- **Sources:** the reloads are now real recordings instead of synthetic ones. Both are CC0, credited in `Tools/Audio/import_reload_sfx.py`:
  - [Gun reload sounds](https://opengameart.org/content/gun-reload-sounds) by SpringySpringo: rifle reload, slap and shotgun pump.
  - [Handgun Reload Sound Effect](https://opengameart.org/content/handgun-reload-sound-effect) by zer0_sol: magazine drop, magazine in and slide rack.
- **How they fit:** the tool cuts the recordings into parts (magazine out, magazine in, charging handle or bolt) and lays them out so each gun's last click lands just before its magazine refills.

  | Gun | Reload | Sound |
  |---|---|---|
  | Pistol | 1.6 s | the real handgun take |
  | SMG | 2.0 s | higher and snappier |
  | Carbine | 2.2 s | its own file, `Reload_Carbine.wav` (it used to share the rifle's) |
  | Rifle | 2.5 s | pitched down for the heavier AK |
  | Shotgun | 3.2 s | four shells pushed in, then the pump |
  | Sniper | 3.2 s | bolt back, magazine in, bolt home |
- **Mixing:** a little room ambience matches them to the gunshots, and a soft limiter tames peaks that were clipped in the source recordings.
- **Re-running:** keep the 4 source WAVs outside the repo (`D:\VeilStrikeAudioSources\reloads_cc0`), then run
  `python Tools/Audio/import_reload_sfx.py D:/VeilStrikeAudioSources/reloads_cc0 Game/Assets/_Project/Art/Audio`.
- The PUBG AKM video wasn't used: it is Krafton's copyrighted game audio.

## Pro ideas, batch 2: the stealth core

**Silent takedown** (`Player/StealthActions.cs`, `EnemyAI.Takedown`)
- **How:** get within 1.7 m behind an unaware guard (not in combat). A red **TAKEDOWN** prompt appears; tap it, or press F on PC.
- **Result:** he drops with only a soft thud. No scream, no alarm, no blood pool.
- **Mission rating:** takedowns are counted and shown in the debrief stats line.

**Bodies**
- **Carrying:** next to a dead guard, **CARRY BODY** drags him a step behind you. The gun goes away and you move at about half speed.
- **Dropping:** **DROP BODY** puts him down. The prompt tells you whether the spot is "Well hidden here" or "Visible here". Firing, climbing or dying drops the body too.
- **Guards finding them:** a calm guard who sees a body goes to it and searches the area. Nearby guards come to look as well. This doesn't raise the full alarm or cost the stealth star.
  - You see "A BODY WAS FOUND - GUARDS ARE SEARCHING".
  - Bodies in a dark corner (light below 0.25) are only noticed from 4 m or closer.
  - Bodies behind walls aren't seen at all.

**Light and shadow** (`AI/StealthLight.cs`, `UI/VisibilityMeter.cs`)
- **Light level:** the agent's light level runs from 0 to 1.
  - Day: 1 in the sun, 0.6 in shade.
  - Night: moonlight or darkness, plus every lamp and searchlight in range, with falloff, spot cone and walls in between.
- **Guards:** a calm guard's sight range drops to 40% in full darkness and he notices you about 3× slower. Lamps and searchlights give you away fast. Alerted guards aren't affected.
- **Meter:** a small eye and bar under the crosshair shows the level, and says HIDDEN in deep shadow. It is faint by day.

**Night vision goggles** (`UI/NightVision.cs`, NVG button, N key)
- **The view:** green, grainy and brighter, with a soft vignette. Lamps flare with strong bloom.
- **Power:** it powers up with a whine and is weak in daylight.
- **Brightness setting:** it doesn't affect the goggles.
- It switches off on the result card and in cutscenes.

**Buttons**
- BINOS moved to the top right (0.84, 0.82). It used to overlap the weapon bar.
- The new NVG button sits beside it (0.94, 0.82).
