# Pro-level ideas for Veilstrike

These are ranked by how much each one lifts the game against how much work it is. Every idea is original and fits our stealth-commando style; none copies another game's levels, names or look.

Effort: **S** = about a day, **M** = 2–4 days, **L** = a week or more.

## Tier 1: biggest jump in feel (do these first)

| # | Idea | Why it matters | Effort |
|---|------|----------------|--------|
| 1 | ✅ **Silent takedown.** Sneak up behind an unaware guard; a TAKEDOWN button appears; a short animation plays and he drops without a sound. | Core stealth fantasy. Gives a reason to crouch-walk instead of shooting everything. | M |
| 2 | ✅ **Body hiding and discovery.** Drag a body into shadow or a corner. A guard who finds a body raises a search, not a full alarm. | Makes stealth a puzzle and turns mistakes into tension rather than instant failure. | M |
| 3 | ✅ **Light and shadow stealth.** A "visibility" meter on the HUD; guards see you later in shadow, sooner under lamps and searchlights. Shooting out lamps makes dark zones. | Uses the new night lighting as gameplay. Night missions become their own style. | M |
| 4 | **Cover system (snap to cover).** Near a wall or crate, tap COVER: the agent leans against it; aim pops you out, release ducks back. | Firefights feel tactical on a phone, where free movement plus aiming is hard. | L |
| 5 | ✅ **Last-known-position ghost.** When guards lose you, a faint outline marks where they think you are; they search there. | Players understand the AI and can outplay it. A trademark feature for a stealth game. | S |
| 6 | ✅ **Hit feedback polish.** Hit markers, headshot "tick" sound, small camera kick per gun, shell casings, muzzle-flash light. | Shooting feels powerful and readable. Cheap and high impact. | S |

## Tier 2: gadgets and tactics (more ways to play)

| # | Idea | Effort |
|---|------|--------|
| 7 | ✅ **Binoculars and tagging.** Look from far away and tag guards so they show on the minimap and through walls for 30 s. Fits the scope / long-range play you asked for. | S |
| 8 | **Recon drone.** Fly a small drone to scout, tag guards and short out a camera. It has a battery, and guards can hear it when close. | M |
| 9 | ✅ **Night vision goggles.** Toggle for the night missions: green view, bright lamps flare. Pairs with light stealth (#3). | S |
| 10 | **Distractions.** Throw a stone or bottle to pull a guard away from his post. | S |
| 11 | **EMP grenade / jammer.** Kills cameras, searchlights and radios in an area for 20 s, so guards can't call for help. | M |
| 12 | **Lock picking and hacking minigames.** A short skill game (timing ring or wire match) as an alternative to codes and long bypasses. | M |

## Tier 3: smarter enemies

| # | Idea | Effort |
|---|------|--------|
| 13 | **Squad tactics.** In combat, guards split: one keeps you pinned, others flank; they throw grenades if you camp. | L |
| 14 | **Radio check-ins.** Guards report on the radio every few minutes. Kill one and miss his check-in, and his post is sent to investigate. Creates a timer for silent kills. | M |
| 15 | **Enemy types.** Sniper in towers (laser line warns you), heavy armour (needs headshots), dog handler (dog smells you through cover), officer (kill him first and the others panic). | L |
| 16 | **Alert levels per base.** Green, then Yellow (more patrols, guards in pairs), then Red (reinforcements by truck). The base stays more alert after a mistake. | M |

## Tier 4: progression and replay (keeps players coming back)

| # | Idea | Effort |
|---|------|--------|
| 17 | ✅ **Mission rating screen.** Time, accuracy, headshots, detected y/n, kills vs takedowns, and a grade (S/A/B/C). Shows the stars more clearly than now. | S |
| 18 | **Weapon attachments to unlock.** Suppressor, red dot, 4x/8x scope, extended magazine, grip; earned by grade, not paid. | M |
| 19 | **Daily and weekly challenges.** For example "finish M2 without a kill" or "5 headshots at 100 m+". Uses Remote Config, so new challenges need no update. | M |
| 20 | **Ghost and Assault modes per mission.** Replay any mission with a rule: Ghost = no detection allowed; Assault = timer and more guards. | S |
| 21 | **Agent customisation.** Uniform colours and camo, helmet and mask options, unlocked by play. | M |

## Tier 5: presentation (looks and sounds like a pro game)

| # | Idea | Effort |
|---|------|--------|
| 22 | **Mission briefing screen.** Satellite map with markers, a short voice-style text, objectives and recommended loadout before the loader. | M |
| 23 | **Weather.** Rain and fog per mission (cuts guard vision distance, rain hides footsteps), lightning flashes at night. | M |
| 24 | **Dynamic radio voices.** Short processed voice lines (radio static, distorted). | M |
| 25 | **Kill cam for long sniper shots.** Over 150 m, the bullet camera follows the round in slow motion. Optional and skippable. | M |
| 26 | **Better crowd of models.** Replace the remaining blocky Commander and Prisoner with proper rigged models (like the agent now), plus realistic trees and vehicles. | M |

## Tier 6: tech that makes it professional

| # | Idea | Effort |
|---|------|--------|
| 27 | **Automatic test runs.** Unity Test Framework play-mode tests: load each mission, check every objective can be reported, guards are on the NavMesh, the player spawns, and there are no errors in 30 s. Run in GitHub Actions on every push. | M |
| 28 | **Performance budget.** A built-in FPS and memory overlay in development builds; LODs on big models; occlusion culling per base; texture budget per mission. | M |
| 29 | **Cloud save.** Firebase Auth (anonymous then Google), so progress survives a reinstall. | M |
| 30 | **Analytics.** Where players die, which objectives they get stuck on, and mission completion rates. That shows which missions to tune with Remote Config. | S |

## Recommended order
1. ✅ **Done (Dec 2026). First, the feel:** #6 hit feedback, #5 last-known position, #17 rating screen, #7 binoculars. These are small and immediately make it feel pro.
2. ✅ **Done (Dec 2026). Then the stealth core:** #1 takedown, #2 bodies, #3 light and shadow, #9 night vision.
3. **Then depth and replay:** #20 modes, #18 attachments, #19 challenges.
4. **Alongside it all:** #27 automatic tests, so new features don't break old missions.
