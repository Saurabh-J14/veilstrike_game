# 01 – Setup Guide (Windows)

You do **not** need Android Studio. Unity installs its own Android SDK, NDK and JDK.

## 1. Install these (in order)

| # | Tool | Why | Get it |
|---|---|---|---|
| 1 | **Unity Hub** | Installs and manages Unity versions | `winget install Unity.UnityHub` or unity.com/download |
| 2 | **Unity 6 LTS** (newest 6000.x LTS in the Hub) | The game engine | Unity Hub > Installs > Install Editor > choose the LTS |
|   | ↳ module **Android Build Support** + **OpenJDK** + **Android SDK & NDK Tools** | Builds the APK/AAB | Tick all three when installing the editor |
|   | ↳ module **Microsoft Visual Studio Community** | C# IDE with Unity debugging | Tick it in the same module list |
| 3 | **Visual Studio 2022 Community** with the *Game development with Unity* workload | Code editor (if the Hub didn't install it) | `winget install Microsoft.VisualStudio.2022.Community` |
| 4 | **Blender 4.x LTS** | Clean up Meshy models: reduce polygons, fix pivots, rig | `winget install BlenderFoundation.Blender.LTS.4.2` (or the newest LTS) |
| 5 | **Meshy account + Meshy for Unity plugin** | AI-generated 3D models from text or images | meshy.ai > Plugins > Unity (download the package, or get it from the Asset Store) |
| 6 | Git + Git LFS | Version control | **Already installed** on this PC |
| 7 | A GitHub/GitLab **private** repo | Off-PC backup of the project | github.com |
| 8 | (optional) **Audacity** | Edit sound effects | `winget install Audacity.Audacity` |

Alternative IDE: JetBrains Rider (paid, the best Unity tooling). VS Code also works with the "Unity" extension.

## 2. Open the project

1. Unity Hub > **Projects > Add > Add project from disk** > select `D:\CovertStrike\Game`.
2. If the Hub reports a different editor version, choose the Unity 6 LTS you installed. Unity creates the missing project files on first open, which takes 5–15 minutes.
3. Package Manager resolves the packages in `Packages/manifest.json`. If it flags a version, click **Update**: newer Unity 6 versions bundle newer package versions.
4. **Edit > Project Settings > Player > Other Settings > Active Input Handling = "Both"** (restart when asked). This lets the touch UI and the Editor keyboard script both work.

## 3. First-time project configuration

**Graphics (URP)**
- If the project opened without URP active: *Assets > Create > Rendering > URP Asset (with Universal Renderer)*, then assign it in *Project Settings > Graphics* and in *Quality*.
- Mobile settings: HDR off, MSAA 2x, Render Scale 0.8–1.0, shadow distance 30–40 m, 1 cascade.

**Android player settings** (*File > Build Profiles > Android > Switch Platform*, then *Player Settings*)
- Company Name and Product Name; **Package Name** e.g. `com.yourstudio.veilstrike`. **This can never change after publishing.**
- Minimum API Level: **Android 8.0 (API 26)** or higher; Target API Level: **Automatic (highest installed)**. Google requires the latest-1 level.
- Scripting Backend: **IL2CPP**. Target Architectures: **ARM64** (required by Google; ARMv7 optional).
- Graphics APIs: **Vulkan**, then OpenGLES3 as a fallback.
- Default Orientation: **Landscape Left / Right** only.
- Build: **Build App Bundle (Google Play)** = ON (the Play Store needs an `.aab`).

**Signing key (very important)**
- *Player Settings > Publishing Settings > Keystore Manager > Create new*. Save it **outside** the project (e.g. `D:\Keys\veilstrike.keystore`). Back it up to 2 places and write down the passwords.
- Turn on **Play App Signing** in the Play Console. Your keystore then becomes the *upload key*, and Google can reset it if you lose it.

## 4. Build the first scenes

Create these scenes in `Assets/_Project/Scenes` and add them to *Build Profiles > Scene List* in this order:

1. **Boot**: an empty GameObject with `GameBootstrap`. Assign the `MissionDatabase` asset.
2. **MainMenu**: a Canvas (Scale With Screen Size, 1920×1080, match 0.5) with:
   - `AccountMenuUI` (account panel: callsign input, Create button, account list)
   - `MissionSelectUI` (mission list, briefing text, Play button)
   - An EventSystem. With the Input System active, click *Replace with InputSystemUIInputModule*.
3. **M01_RadarOutpost** (first mission) – see section 5.

Then run **Veilstrike > Create Chapter 1 Sample Content** from the top menu. It creates 5 chained missions and 4 weapons.

## 5. Mission scene recipe

1. Terrain or ground plus buildings (Meshy models, or ProBuilder for blockout).
2. **AI Navigation**: add a GameObject with a `NavMeshSurface` and click **Bake**.
3. **Player** (Tag = `Player`):
   - Components: `CharacterController`, `PlayerController`, `Health`, `PlayerWeapons`, `KeyboardMouseInput`, `AudioSource`
   - Child `CameraPivot` (y = 1.65) holds the **Main Camera**, which holds a child `WeaponSocket`
4. **Touch UI canvas**:
   - Left: `VirtualJoystick` (background image plus knob)
   - Right half: transparent image with `TouchLookArea`
   - Buttons with `TouchButton`: Fire, Aim, Crouch, Reload, Switch
   - `HUD` (health slider, ammo text, objectives text, alarm banner, result panel)
5. **Enemies**:
   - Capsule or Meshy soldier with `NavMeshAgent`, `Health`, `EnemyAI`
   - Child "Eyes" at head height
   - Head collider with `Hitbox` (multiplier 3)
   - A `PatrolRoute` object with child waypoints
6. **Objectives**: trigger colliders with `ObjectiveTrigger`. Set objectiveId to match the mission asset (`obj_1`, `obj_2`, …). The last one is type Extract.
7. **Living world** (hub/city scenes):
   - `WorldClock` (assign the Directional Light as the sun), `WorldSimulation`
   - `WorldLocation` areas tagged home/cafe/work/gym/plaza
   - NPCs with `NavMeshAgent` and `LivingNPC`, each using an `NpcPersona` asset

## 6. Test on your phone

1. On the phone: Settings > About > tap Build Number 7× > Developer options > **USB debugging ON**.
2. Connect USB. In Unity: *Build Profiles > Android > Run Device* = your phone > **Build And Run**.
3. Logs: *Window > Package Manager > install "Android Logcat"*, then *Window > Analysis > Android Logcat*.
4. Performance: *Window > Analysis > Profiler* with "Autoconnect Profiler" ticked in the build settings.

## 7. Version control (once)

```powershell
cd D:\CovertStrike
git init
git lfs install
git add .
git commit -m "Initial project skeleton"
```
