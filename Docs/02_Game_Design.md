# 02 – Game Design Document

## Pitch
One agent, one mission at a time. Get in quietly, complete the objectives, get out. Between missions you return to **Haven City**, a hub where NPCs live their own lives. They work, train, chase their goals, level up and dress better as they grow.

## Story (original)
**Operation Black Meridian.** A rogue private military company, *Vanta Group*, has stolen a prototype EMP warhead. You are **Agent Kestrel** of the covert unit *ORCA*. Your handler, *Mira Sol*, guides you over the radio.

| Chapter | Setting | Missions |
|---|---|---|
| 1 – Cold Trail | Mountain border region | Radar outpost, river bridge, mountain base, rail yard, black site (5) |
| 2 – Desert Glass | Desert oil fields | Convoy ambush, refinery, airstrip, underground lab (4–5) |
| 3 – Neon Harbor | Coastal megacity | Docks, skyscraper, subway, tower finale (4–5) |
| 4 – Meridian | Snow fortress | Final operation (3–4) |

## Mission rules
- A mission is **unlocked** when all of its prerequisites are complete and the player meets its level requirement (`MissionManager.GetStatus`).
- Objectives: Reach / Eliminate / Collect / Hack (hold position) / Extract (only after all required objectives) / *Stay undetected* (optional bonus).
- Stars: ★ complete · ★★ all optional objectives · ★★★ under par time **and** no alarm.
- First completion gives full XP and credits plus unlocks. Replays give 25%, so players can grind for outfits.
- Failure: the player dies (later: the hostage dies, or the alarm sounds in "ghost" missions).

## Stealth loop
- Guards have a **vision cone** and a **detection meter**. It fills faster when the player is close, and half as fast when crouched.
- **Noise**: sprinting is loud, walking is quiet, crouching is silent. Unsuppressed gunshots are heard at about 40 m, suppressed ones at about 6 m.
- A guard that spots you **calls nearby guards** and sounds the alarm. The *Stay undetected* bonus then fails.
- Planned: binoculars or a satellite map to mark enemies, a knife takedown from behind, hiding bodies, cameras, alarm panels you can sabotage.

## Living world – Haven City
Each NPC has:
- **Persona**: name, traits (Brave, Coward, Chatty, Ambitious, Lazy, Curious) and a bio.
- **Daily schedule** on the world clock (sleep → eat → work → train → socialize).
- **Life goals** in order (e.g. *Waiter → Head Chef → Restaurant Owner*). They earn XP by doing the activity that trains the goal. Each goal reached changes their outfit.
- **Memory across sessions**: when you return after hours away, NPCs have progressed (`WorldSimulation`, capped at 48 h).
- **Reactions**: flee from gunfire, greet the player, and (planned) offer side jobs that unlock with their level.

Planned: the player earns reputation with NPCs, NPCs unlock shops and side missions, and the NPCs' own levels change what the city looks like (new stalls, upgraded buildings).

## Player progression
- XP → level. The XP needed for the next level is `100 × level^1.5`.
- Credits buy **outfits** (looks plus small perks: damage reduction, quieter footsteps) and weapon attachments.
- Weapons unlock through story missions: silenced pistol → SMG → rifle → marksman rifle → …

## Multiplayer (online phase)
- **Co-op story**: some missions are marked `coopEnabled`. The host creates a lobby and shares a **6-character invite code**. Friends join, up to `maxPlayers`.
- Later: a PvP "Agents vs Guards" mode, leaderboards for mission times.

## Monetization (keep it fair, avoid pay-to-win)
- Free to play. Cosmetic outfits and weapon skins as in-app purchases (Google Play Billing via **Unity IAP**).
- Optional rewarded ads ("double credits") via Unity LevelPlay or Google AdMob.
- A one-time "Remove ads / Supporter pack".

## Controls (mobile)
- Left stick moves; pushing it fully forward sprints.
- Drag the right half of the screen to look.
- Buttons: Fire (drag on it to aim while shooting), Aim (toggle), Crouch, Reload, Switch weapon, Interact.
- Planned: gyro aiming option, aim assist, a button-layout editor.
