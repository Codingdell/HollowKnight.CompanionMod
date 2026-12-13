# CompanionMod: a party of Knight clones that fight beside you

A **Hollow Knight** mod (Modding API, game version **1.5.78.11833**). It adds a companion Knight, or up to **four**. They follow you around, jump and fight alongside you, and they play with the same moves you have unlocked in your save.

By default the companions cannot die: enemies can only **stagger** them the way they stagger you (freeze, then knock-back). In the menu, *Companion health* can switch them to **mortal** (see below). It never pushes enemies or corpses with its body.

> Hollow Knight only. This is not a Silksong mod.

---

## What it can do

**Looks and sounds**
- Uses the Knight's own animations, sprites and sound effects, cloned from the live Knight.
- Each companion can wear its own skin, different from yours and from each other (see *Skins* below).

**A party of up to four**
- Four party slots in the menu. Each slot is off, a Knight clone (with its own skin) or **Hornet**, Hollow Knight's own Hornet, with her own sprites, effects and voice. She has her own kit instead of the save-based one: dash and air dash, wall jump, needle throw, sphere spin and dive, dash thrust; she is faster and dodges a lot more (no skins for her). Slot 1 is on by default.
- The first companion stands closest to you, and the others stand a little further back, so they do not pile up on one spot.
- In a fight they spread out and pick different enemies when they can. Against a boss they all go for it.

**Follows you**
- Walks, runs and jumps after you, steps over small obstacles and gaps, and waits for you at doors and room entries.
- Matches your speed: the slow walk in Dirtmouth and the faster run with Sprintmaster (and Sprintmaster + Dashmaster). You can switch this off in the menu.
- **Follows your footsteps.** The mod remembers the route you take. When you jump, double jump, dash, or cling to and jump off a wall, the companions do the same moves at the same places, so they get over the platforms you did, including wall-jump climbs.
- **Finds a way to you.** If you are on another level, or your route cannot be followed, it plans a route over the room's floors: walking, stepping down, dropping off ledges, jumping and double jumping between platforms, and climbing walls by wall jumping (with Mantis Claw). If there is no route, or it gets stuck, it teleports to you.

**Fights with you**
- Attacks enemies near you with the nail: side, up and down slashes, alternating like the Knight's.
- **Pogo**: a down-slash bounces it off enemies, spikes (with the hit spark) and bounce shrooms.
- **Only abilities you have unlocked**, read live from your save: Mothwing Cloak and Shade Cloak dashes, Mantis Claw wall cling and wall jump, Monarch Wings double jump, Crystal Heart, the three nail arts (Cyclone Slash, Great Slash, Dash Slash), and the spells at your current spell level (Vengeful Spirit or Shade Soul, Desolate Dive or Descending Dark, Howling Wraiths or Abyss Shriek).
- Uses no charm effects, except the speed matching above.
- **Crystal Heart**: while exploring, companions only use it when you do (they copy your dash and stop where yours ended). Against a boss they use it freely.
- **Bosses**: when a boss is in the room (an enemy with a lot of health, a Godhome arena enemy, one with a boss name, or one in a boss room; the most health ever seen counts, so a worn-down boss stays a boss), the companion fights it on its own instead of staying beside you. Normal enemies are still handled near you.
- Its hits give you no soul and do not knock you back.

**In-game settings** (*Options → Mods → CompanionMod*)

| Setting | Choices |
|---|---|
| Companion damage | 25%, 50%, 75%, 100%, 150%, 200%, 300% |
| Enemy health | 100%, 150%, 200%, 300%, 500% (enemies take less damage from everyone; boss phases are not affected) |
| Companion speed | Match player / Always base speed |
| Companion parry | Off / Rare / Normal / Often: how often companions raise a guard against an enemy attack. A guard may take no hit, one, two or a whole combo; each parry is answered with a double-damage riposte. |
| Companion health | Immortal (only staggered) / Mortal: as many masks as you, enemy hits cost masks, they dodge enemy attacks, retreat from the fight and heal when it is safe (one focus restores all masks in about 7 seconds, a mask about every half second), die at zero, and come back when you rest at a bench |
| Companion 1 to 4 | Off, or Knight clone (more types may come later). Changes apply when you unpause. |
| Companion 1 to 4 skin | Same as player, or any skin from the Custom Knight skins folder |

---

## Requirements

- Hollow Knight 1.5.78.11833 with the Modding API (Lumafly installs it).
- **Custom Knight is optional, but you need it to give the companion its own skin.** Without it the companion simply wears the same skin as you and the *Companion skin* menu only offers *Same as player*. Everything else works without it.

---

## Install

**With Lumafly** (once it is listed there): search for *CompanionMod* and press install.

**By hand:**
1. Install the Hollow Knight Modding API (easiest through [Lumafly](https://themulhima.github.io/Lumafly)).
2. Download `CompanionMod.zip` from the [Releases](../../releases) page.
3. Unzip it into `Hollow Knight\hollow_knight_Data\Managed\Mods\CompanionMod\` so that `CompanionMod.dll` sits inside that folder.
4. Start the game. The version shows in the mod list on the main menu.

### Skins (needs the Custom Knight mod)
Install the **Custom Knight** mod first (it is in Lumafly). Put skin folders in
`Hollow Knight\hollow_knight_Data\Managed\Mods\Custom Knight\Skins\` (each folder needs a `Knight.png`) and pick one under *Companion 1 skin* (and 2, 3 and 4 for the others). The companion's body, Crystal Heart effects and void spells use the skin. Fireballs, Desolate Dive and the plunge currently keep the vanilla look.

---

## Known limits

- Immortal companions have no health and do not retreat. Companions dodge and parry enemy attacks only some of the time, ignore spikes, acid and other hazards, and heal for free (no soul).
- Hornet's effects and sounds are taken from her boss fight in the game and may not match every move perfectly. Hornet doesn't support custom skins yet. This may change in a future update.
- In the mod menu, moving with the arrow keys can get stuck between two neighbouring rows (the mouse always works). The cause is not found yet.
- The wall-climb routes of the route finder are new and not as well tested as walking and jumping. When a route fails, the companion teleports to you.
- Four companions use more processing. If the game slows down, use fewer.
- Dream Nail is not used.
- Single player only. It has not been tried with HKMP or randomizer mods, and other mods that change the Knight's controls may confuse it.
- Tested on the Steam version 1.5.78.11833 with Modding API 77.

If something goes wrong, open an issue and attach the file `ModLog.txt` from
`%USERPROFILE%\AppData\LocalLow\Team Cherry\Hollow Knight\`. The mod writes what it is doing there (targets, route finding, skins).

---

## Build from source

You need the .NET SDK and a Hollow Knight install with the Modding API.

```
git clone https://github.com/Codingdell/HollowKnight.CompanionMod
cd HollowKnight.CompanionMod
dotnet build -c Release -p:HollowKnightDir="D:\SteamLibrary\steamapps\common\Hollow Knight"
```

The build copies `CompanionMod.dll` into the game's `Mods\CompanionMod` folder when that folder exists. The game's own DLLs are only referenced and are never included in this repository.

### How it is built
- `src/Class1.cs`: the mod entry point, hooks, settings menu and spawning of the clone.
- `src/CompanionController.cs`: movement, attacks, nail arts, spells, Crystal Heart, pogo and targeting.
- `src/CompanionNav.cs`: route finding over the room's floors.
- `src/PlayerTrail.cs`: records the player's route (walking, jumps, dashes, wall jumps) for the companions to copy.
- `src/CompanionSkin.cs`: skin loading and applying to the companion and its effects.
- `src/CompanionSpells.cs`, `src/CompanionHurtbox.cs`, `src/CompanionSettings.cs`: spell projectiles, stagger-only hurtbox, saved settings.

---

## Credits and licence

MIT licensed, see `LICENSE`. Hollow Knight belongs to Team Cherry; this fan mod is not affiliated with them. Skins are the work of their own artists and are not part of this repository.
