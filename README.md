# Veilstrike

A 3D first-person **tactical stealth shooter for Android**. You play a lone covert agent sent on story missions, and each mission unlocks the next. Around the missions there is a **living world**: NPCs with their own daily routines, life goals, levels and outfit upgrades.

> Name checked in Dec 2026: no existing game, app or trademark called "Veilstrike" was found. Re-check the Play Store and do a trademark search (ipindia.gov.in, tmsearch.uspto.gov) before the first upload. Store title idea: "Veilstrike: Covert Ops". The project folder is still `D:\CovertStrike`; only the game name changed.
> The game is *inspired by* classic stealth shooters, but it uses **its own** name, story, characters, maps, art and music. Copying IGI's name, logo, levels or audio would get the app rejected or taken down from Google Play.

## Engine decision: Unity 6 LTS (not Unreal)

| | Unity 6 | Unreal 5 |
|---|---|---|
| Android build size / performance on mid-range phones | Small, runs well | Large APK, needs high-end phones |
| Your PC (NVIDIA T1200, 32 GB RAM) | Comfortable | Slow editor, long shader compiles |
| Language | C# (easy to learn) | C++ / Blueprints |
| Meshy plugin | Yes | Yes |
| **Online without your own server** | **Unity Gaming Services**: Authentication, Cloud Save, Lobby, Relay, Netcode. Free tier | Needs EOS or your own dedicated servers |

## Folder layout

```
D:\CovertStrike
├── Game\                      <- open THIS folder in Unity Hub
│   ├── Assets\_Project\
│   │   ├── Scripts\           Core, Save, Online, Missions, Progression, Controls(Input), Combat, AI, World, UI, Editor
│   │   ├── Data\              Missions, Weapons, Outfits, NPCs (ScriptableObjects)
│   │   ├── Art\Models\Meshy\  Meshy-generated 3D models
│   │   ├── Prefabs\  Scenes\  Audio\
│   ├── Packages\manifest.json URP, Input System, AI Navigation, Cinemachine, uGUI/TextMeshPro
│   └── ProjectSettings\
└── Docs\
    ├── 01_Setup_Guide.md          what to install + first-time project setup
    ├── 02_Game_Design.md          story, missions, living world, progression
    ├── 03_Architecture_Online.md  offline-first design + going online without a server
    ├── 04_Roadmap.md              milestones until Play Store launch
    ├── 05_PlayStore_Checklist.md  everything Google requires
    └── 06_Art_Pipeline_Meshy.md   Meshy -> Blender -> Unity for mobile
```

## What is already built (code)

- **Offline accounts**: create an agent or continue an existing one. Saves are stored on the phone and survive a crash mid-save (temp file + backup).
- **Story missions** with prerequisites (a mission unlocks after the earlier ones are complete). Objectives: reach, eliminate, collect intel, hack, extract, plus a bonus objective to stay undetected. Each mission gives 1 to 3 stars, XP, credits and weapon/outfit unlocks.
- **Player**: touch joystick, look by dragging, fire/aim/crouch/reload buttons, sprint, crouch, footstep noise. Keyboard and mouse work in the Editor for testing.
- **Weapons**: hitscan, spread, aim-down-sights, ammo and reload, suppressed weapons for stealth, headshot hitboxes.
- **Enemy AI**: patrol routes, vision cone with a detection meter, hearing, investigate, alerting nearby guards, combat, search.
- **Living-world NPCs**: day/night clock, daily schedules, life goals, XP, levels and outfit changes, fleeing from gunfire. Progress is saved, and **life goes on while you're away**.
- **Online-ready interfaces** (`IAuthService`, `IMultiplayerService`). Online sign-in and invite-code co-op plug in later without touching gameplay code.

Start with **Docs/01_Setup_Guide.md**.
