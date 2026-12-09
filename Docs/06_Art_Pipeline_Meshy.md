# 06 – Art Pipeline: Meshy → Blender → Unity (mobile)

## Visual target
Realistic-stylized military look, similar in spirit to early-2000s tactical shooters but with modern lighting: muted greens, greys and sand colors, strong sun and long shadows, fog for distance. This style hides low polygon counts well on phones.

## Polygon / texture budgets (per item, mobile)
| Asset | Triangles | Texture |
|---|---|---|
| Player arms + gun (first person) | 8–15k | 1024 (2048 max) |
| Enemy / NPC character | 5–10k | 1024 |
| Prop (crate, barrel) | 300–2k | 256–512 (use a shared atlas) |
| Building | 2–8k | 1024 atlas |
| Whole scene on screen | < 300k | — |

## Meshy workflow
1. In Meshy (web or the Unity plugin) use **Text to 3D** or **Image to 3D**. Example prompt: *"military watchtower, wooden, low poly, game asset, PBR"*.
2. Turn on **Remesh / low-poly target** (e.g. 5,000 tris) and **PBR textures**.
3. Characters: use Meshy **Auto-Rigging + Animation** (walk/run/idle) or export to **Mixamo** for rigging and animations.
4. Export **FBX** (or GLB). Save to `Assets/_Project/Art/Models/Meshy/<Category>/`.

## Chapter 1 model slots (auto-wired by Veilstrike > Build Starter Scenes)
Download as **FBX**, rename exactly as below, and drop into `Game/Assets/_Project/Art/Models/Meshy/`.
Any slot left empty keeps its grey-box placeholder. Import settings are applied automatically (`MeshyImportSettings.cs`).

| File | Meshy prompt (Text to 3D, Realistic) | Notes |
|---|---|---|
| `Characters/Guard.fbx` | *tactical mercenary soldier, olive green combat uniform, plate carrier vest, black balaclava, combat boots, full body, A-pose, realistic game character* | Rig it in Meshy before download |
| `Characters/Guard_Idle.fbx` / `Guard_Walk.fbx` / `Guard_Run.fbx` | (same rigged guard, animation chosen in Meshy) | One animation per file. Optional: `Guard_Death.fbx` |
| `Weapons/Rifle.fbx` | *modern assault rifle, black polymer and metal, generic design, realistic game asset* | Longest side becomes the barrel |
| `Weapons/Pistol.fbx` | *compact semi-automatic pistol with suppressor, black, generic design, realistic game asset* | |
| `Props/Crate.fbx` | *military wooden supply crate, olive green paint, stenciled markings, game asset* | Fitted to each crate's size |
| `Props/IntelFolder.fbx` | *closed manila folder with red classified stamp, game prop* | Spins above the table |

Rules: never name real brands or real guns (no "AK-47", "Glock") in prompts – generic designs avoid trademark problems.
If a model faces the wrong way, change `GuardYaw` / `RifleYaw` / `PistolYaw` in `Scripts/Editor/MeshyArt.cs` and rebuild.
**License:** check Meshy's current terms before publishing – free-plan models may come with attribution requirements; paid plans normally grant full commercial use.

## Blender cleanup (when needed)
- Decimate modifier to hit the triangle budget.
- Apply scale (Ctrl+A). Set the pivot to the bottom center, Z-up → Unity Y-up (FBX export: *Apply Transform*, Forward −Z, Up Y).
- Combine small props into one mesh with one material (fewer draw calls).
- Bake textures to one atlas when a model has many materials.

## Unity import settings
- Model: Read/Write OFF, Mesh Compression Medium, Generate Lightmap UVs ON for static buildings.
- Rig: **Humanoid** for characters, so one animation set works for all soldiers and NPCs.
- Textures: Max size 1024, format **ASTC 6×6** (Android), mipmaps ON.
- Materials: URP/Lit (or URP/Simple Lit for distant objects).
- Mark buildings **Static**, bake lighting (Mixed or Baked lights), use **Light Probes** for characters.
- LOD Group on characters and big props (LOD0 100% / LOD1 50% / cull at 3%).

## Other free / commercial-safe sources
- Mixamo (animations, characters): free.
- Unity Asset Store: e.g. "Low Poly Military", "Synty POLYGON Military" (paid). Check the license.
- Freesound.org / Sonniss GDC bundles: sounds (check each license).
- Quixel Megascans (Fab): textures and rocks (check the license for Unity use).

## Characters in the living world
- One base humanoid mesh plus **outfit variants** as child objects named by outfit id (`civ_basic`, `chef_uniform`, `business_suit`). `LivingNPC.ApplyOutfit` turns on the child whose name matches.
- Generate the outfit variants in Meshy from the same base prompt with a different clothing description each time.
