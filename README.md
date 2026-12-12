# CompanionMod: a Knight clone that fights beside you

A **Hollow Knight** mod (Modding API, game version **1.5.78.11833**). It adds a second Knight, your companion. It follows you around, jumps and fights alongside you, and it plays with the same moves you have unlocked in your save.

The companion cannot die and cannot be hurt. It can be **staggered** by enemies the way you are (freeze, then knock-back), and nothing more. It never pushes enemies or corpses with its body.

> Hollow Knight only. This is not a Silksong mod.

---

## What it can do

**Looks and sounds**
- Uses the Knight's own animations, sprites and sound effects, cloned from the live Knight.
- Can wear a different skin from yours (see *Skins* below).

**Follows you**
- Walks, runs and jumps after you, steps over small obstacles and gaps, and waits for you at doors and room entries.
- Matches your speed: the slow walk in Dirtmouth and the faster run with Sprintmaster (and Sprintmaster + Dashmaster). You can switch this off in the menu.
- **Finds a way to you.** If you are on another level, or walking straight at you stops working, it plans a route over the room's floors: walking, stepping down, dropping off ledges, jumping and double jumping between platforms. If there is no route, or it gets stuck, it teleports to you.

**Fights with you**
- Attacks enemies near you with the nail: side, up and down slashes, alternating like the Knight's.
- **Pogo**: a down-slash bounces it off enemies, spikes (with the hit spark) and bounce shrooms.
- **Only abilities you have unlocked**, read live from your save: Mothwing Cloak and Shade Cloak dashes, Mantis Claw wall cling and wall jump, Monarch Wings double jump, Crystal Heart, the three nail arts (Cyclone Slash, Great Slash, Dash Slash), and the spells at your current spell level (Vengeful Spirit or Shade Soul, Desolate Dive or Descending Dark, Howling Wraiths or Abyss Shriek).
- Uses no charm effects, except the speed matching above.
- **Bosses**: when a boss (an enemy with a lot of health) is in the room, the companion fights it on its own instead of staying beside you. Normal enemies are still handled near you.
- Its hits give you no soul and do not knock you back.

**In-game settings** (*Options → Mods → CompanionMod*)

| Setting | Choices |
|---|---|
| Companion damage | 25%, 50%, 75%, 100%, 150%, 200%, 300% |
| Enemy health | 100%, 150%, 200%, 300%, 500% (enemies take less damage from everyone; boss phases are not affected) |
| Companion speed | Match player / Always base speed |
| Companion skin | Same as player, or any skin from the Custom Knight skins folder |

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
`Hollow Knight\hollow_knight_Data\Managed\Mods\Custom Knight\Skins\` (each folder needs a `Knight.png`) and pick one under *Companion skin*. The companion's body, Crystal Heart effects and void spells use the skin. Fireballs, Desolate Dive and the plunge currently keep the vanilla look.

---

## Known limits

- The companion has no health, so there is nothing to dodge; it does not avoid boss attacks.
- Route finding does not use wall jumps or Crystal Heart to cross gaps. When it cannot reach you it teleports.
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
- `src/CompanionSkin.cs`: skin loading and applying to the companion and its effects.
- `src/CompanionSpells.cs`, `src/CompanionHurtbox.cs`, `src/CompanionSettings.cs`: spell projectiles, stagger-only hurtbox, saved settings.

---

## Credits and licence

MIT licensed, see `LICENSE`. Hollow Knight belongs to Team Cherry; this fan mod is not affiliated with them. Skins are the work of their own artists and are not part of this repository.
