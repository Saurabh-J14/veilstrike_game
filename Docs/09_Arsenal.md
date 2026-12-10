# Veilstrike arsenal and weapon progression

This doc is the balance sheet for every gun in Veilstrike: which ones are in the game now, and when the rest unlock as the campaign goes on.

- **Live numbers:** the guns already in the game take their numbers from `Game/Assets/_Project/Scripts/Editor/WeaponStats.cs`. To retune one, edit its row there, then run Veilstrike → Create Mission Content and rebuild the scenes.
- **Names are our own.** No real brand or model names are used. The silhouettes stay generic (AK-pattern, AR-pattern and so on).
- **Damage values** are body hits on a guard, who has 100 HP. A guard with no armour takes them in full.

## Hit locations (in the game now)

`Hitbox.cs` applies these multipliers:

| Hit | Multiplier |
|---|---|
| Head | ×2.0 |
| Chest | ×1.0 |
| Arms | ×0.9 |
| Legs | ×0.8 |

- **Heads** have their own collider.
- **The rest of the body** is graded by where the bullet lands on the body capsule: the lower 45% counts as legs, the outer edge as arms, and everything else as chest.

## Armour (planned)

- Helmets cut headshot damage and vests cut body damage, each by tier: Lv.1 30%, Lv.2 40%, Lv.3 55%.
- Guards from Chapter 2 onward wear Lv.1–2 gear.
- The player's helmet and vest already exist (`GearInfo`). Guards will get the same component.

## Weapon classes

| Class | Best at | Typical body damage | Typical fire rate |
|---|---|---|---|
| Pistol | Close range, silent kills | 23–62 | semi-auto |
| SMG | Close range, rooms | 25–38 | 750–1280 RPM |
| Assault rifle | Mid range | 41 (5.56) / 48 (7.62) | 545–630 RPM |
| Marksman (DMR) | Mid to long range | 41–61 | semi-auto |
| Sniper (bolt) | Long range | 66–132 | 40–50 RPM |
| Shotgun | Inside 10 m | 20–24 per pellet × 9 | pump |
| LMG | Holding a position | 44–49 | 540–740 RPM |

## In the game now (Chapter 1–2)

| ID | Name | Class | Calibre | Body | Head | RPM | Mag | Unlock |
|---|---|---|---|---|---|---|---|---|
| wpn_pistol_sd | SD-9 Suppressed Pistol | Pistol | 9mm | 26 | 52 | 400 | 15 | Starting sidearm |
| wpn_smg | KV-9 Submachine Gun | SMG | 9mm | 33 | 66 | 900 | 30 | Unlocked after M2, mission pickups |
| wpn_rifle | VK-47 Assault Rifle | AR | 7.62mm | 48 | 96 | 545 | 30 | Starting primary; what guards carry |
| wpn_carbine | TR-5 Tactical Carbine | AR | 5.56mm | 41 | 82 | 625 | 30 | Mission pickups (M1–M7) |
| wpn_shotgun | P-12 Pump Shotgun | Shotgun | 12 gauge | 22 ×9 | 44 ×9 | 70 | 6 | Mission pickups |
| wpn_sniper | LR-88 Sniper Rifle | Sniper | 7.62mm | 88 | 176 | 45 | 5 | Unlocked after M4, mission pickups |

## Planned unlocks by level

These are the next guns. Each one is new content: a Blender model in `build_weapons.py`, a row in `WeaponStats`, and pickups placed in the missions.

| Level / mission | Name | Class | Calibre | Body | RPM | Mag | Role |
|---|---|---|---|---|---|---|---|
| M6 | MR-14 Battle Rifle | Marksman | 7.62mm | 58 | semi | 10 | First DMR, long harbour sightlines |
| M7 | Hornet SMG | SMG | .45 | 31 | 1100 | 19 | Very fast, short range |
| M8 | Kestrel Revolver | Pistol | .357 | 55 | semi | 6 | Heavy sidearm |
| M9 | Bulwark LMG | LMG | 5.56mm | 44 | 750 | 75 | Suppressing fire, slow reload |
| M10 | SV-10 Marksman | Marksman | 9×39 | 41 | semi | 10 | Integrally suppressed DMR |
| M11 | Rook Bolt Rifle | Sniper | 7.62mm | 72 | 45 | 5 | Cheaper, wooden stock |
| M12 | Harrier .338 | Sniper | .338 | 132 | 40 | 5 | One body shot through Lv.2 armour |
| M13 | Thumper Auto Shotgun | Shotgun | 12 gauge | 20 ×9 | 240 | 8 | Fast close range |
| Chapter 3 | Breacher launcher | Launcher | 40mm | splash | single | 1 | Vehicles and gates only, rare ammo |

## Throwables and melee (planned)

| Item | Damage | Notes |
|---|---|---|
| Frag grenade | 120 (falls off over 6 m) | 3-second fuse, carried in the bag |
| Smoke grenade | 0 | Blocks guard vision for 15 s |
| Flashbang | 0 | Guards in range are blinded for 4 s |
| Combat knife | 60 (×2 from behind = silent kill) | Always carried, no slot |

## Attachments (planned)

The details screen already shows the slots: scope, muzzle, grip, magazine and stock. For now each slot shows what is fitted from the factory, "Empty", or "N/A".

| Slot | Parts | Effect |
|---|---|---|
| Scope | Red dot, 2×, 4×, 8× | Aim FOV and aim spread |
| Muzzle | Suppressor, compensator, flash hider | Noise radius, recoil |
| Grip | Vertical, angled | Hip spread −15%, recoil −10% |
| Magazine | Extended, quick-draw | +50% capacity, −25% reload time |
| Stock | Tactical stock | Sway and hip spread −10% |

Loose attachments will drop from guards and crates, and are fitted from the bag.
