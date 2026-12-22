# CompanionMod: a party of Knight clones that fight beside you

**English** | [中文](README.zh.md) | [Русский](README.ru.md) | [Português (Brasil)](README.pt-BR.md) | [日本語](README.ja.md)

A **Hollow Knight** mod (Modding API, game version **1.5.78.11833**). It adds a companion Knight, or up to **four**. They follow you around, jump and fight alongside you, and they play with the same moves you have unlocked in your save.

By default the companions cannot die: enemies can only **stagger** them the way they stagger you (freeze, then knock-back). In the menu, *Companion health* can switch them to **mortal** (see below). It never pushes enemies or corpses with its body.

> Hollow Knight only. This is not a Silksong mod.

---

## What it can do

**Looks and sounds**
- Uses the Knight's own animations, sprites and sound effects, cloned from the live Knight.
- Each companion can wear its own skin, different from yours and from each other (see *Skins* below).

**A party of up to four**
- Four party slots in the menu. Each slot is off, a Knight clone (with its own skin) or **Hornet**, Hollow Knight's own Hornet, with her own sprites, effects and voice. She has her own kit instead of the save-based one: dash and air dash, wall jump, needle throw, sphere spin and dive, dash thrust; she is faster and dodges a lot more (no skins for her). Slot 1 is on by default. **Regret (Experimental)** is switched on in the *Experimental* page of the menu, in a place of his own (he is not in the *Companions* page, and that page holds nothing but him): an original saber duelist with hand-made sprites and his own slim body and saber (quick, precise swings; none of the Knight's abilities, only walking, jumping, sword swings, pogo, parry and healing). He is faster than the others only while he is in a fight (walking and running around, everyone is the same speed), he is the best parrier of the three (the riposte after a parry hits three times as hard instead of twice, and each parry gives back half a mask in Mortal mode), and when a hit does land he is stunned much longer than the others (no skins for him). Everything on the Experimental page is unfinished: it may be redone, changed or removed, it can break, and many things may not work yet. He has hand-made pictures for walking, running, jumping, three-swing combos, guarding, parrying, the counter, healing, getting hurt, dying, a lunge, an agile step, a wide sweep and an idle saber twirl.
- **Companion healthbar** (menu): choose the mask style of each companion's health bar (mortal companions): the plain Hollow Knight mask (*Default*), or the drawn Deer, Moose, Beetle, Rhino and Wasp masks to tell companions apart. **Your own masks:** put a PNG picture of a mask in `Mods/CompanionMod/masks/` (the folder is made the first time the game starts with the mod) and it appears in the same choice list, for example a Hornet face for Hornet. The picture is the full mask; the empty mask is made from it, or save it next to it as `<name>_empty.png` (same size). A see-through or plain white background both work, and any size is scaled to fit.
- **Extra Hornet** (menu): switch it on and Hornet joins as a fifth companion on top of the four slots, with her own mask style.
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
- Uses no charm effects of yours, except the speed matching above. Each companion can wear its own charms, picked on the *Charms* page of the menu (see below).
- **Crystal Heart**: while exploring, companions only use it when you do (they copy your dash and stop where yours ended). Against a boss they use it freely.
- **Bosses**: when a boss is in the room (an enemy with a lot of health, a Godhome arena enemy, one with a boss name, or one in a boss room; the most health ever seen counts, so a worn-down boss stays a boss), the companion fights it on its own instead of staying beside you. Normal enemies are still handled near you.
- Its hits give you no soul and do not knock you back.

**In-game settings** (*Options → Mods → Companion*). The menu has five pages: *Companions* (who is in the party), *Appearance* (skins and health bars), *Combat* (the rest), *Charms* (what each companion wears) and *Controls* (keys).

| Setting | Choices |
|---|---|
| Companion damage | Slider, 25% to 500% in steps of 25 (default 100%) |
| Enemy health | Slider, 100% to 1000% in steps of 50 (enemies take less damage from everyone; boss phases are not affected) |
| Companion speed | Match player / Always base speed |
| Companion parry | Off / Rare / Normal / Often / Perfect (every enemy hit is parried: companions never take enemy hits): how often companions raise a guard against an enemy attack. A guard may take no hit, one, two or a whole combo; each parry is answered with a double-damage riposte. |
| Full heal time | Slider, 1 to 60 (default 7): how long a mortal companion needs to heal from no masks to all masks |
| Charms (Charms page) | Per companion, on or off: Quick Slash, Longnail, Mark of Pride, Fragile Strength, Fury of the Fallen, Quick Focus. A charm works only while you own it. |
| Teleport companions (Controls page) | Key (default **T**) and controller button (none by default): brings every living companion next to you |
| Companion health | Immortal (only staggered) / Mortal: as many masks as you, enemy hits cost masks, they dodge enemy attacks, retreat from the fight and heal when it is safe (one focus restores all masks in about 7 seconds, a mask about every half second), die at zero, and come back when you rest at a bench |
| Companion 1 to 4 | Off, or Knight clone (more types may come later). Changes apply when you unpause. |
| Appearance page | Pick a companion, then its skin (Same as player, or any skin from the Custom Knight skins folder) in the left column and its health bar mask style (Default, Deer, Moose, Beetle, Rhino, Wasp, or your own PNGs from the masks folder) in the right column |
| Extra Hornet | Off / On: Hornet joins as a fifth companion |

---

## Requirements

- Hollow Knight 1.5.78.11833 with the Modding API (Lumafly installs it).
- **Satchel** (draws the menu). Lumafly installs it for you; if you install by hand, add it from Lumafly too.
- **Custom Knight is optional, but you need it to give the companion its own skin.** Without it the companion simply wears the same skin as you and the skin column of the *Appearance* page only offers *Same as player*. Everything else works without it.

---

## Install

**With Lumafly:** search for *CompanionMod* and press install.

**By hand:**
1. Install the Hollow Knight Modding API (easiest through [Lumafly](https://themulhima.github.io/Lumafly)).
2. Download `CompanionMod.zip` from the [Releases](../../releases) page.
3. Unzip it into `Hollow Knight\hollow_knight_Data\Managed\Mods\CompanionMod\` so that `CompanionMod.dll` sits inside that folder.
4. Start the game. The version shows in the mod list on the main menu.

### Skins (needs the Custom Knight mod)
Install the **Custom Knight** mod first (it is in Lumafly). Put skin folders in
`Hollow Knight\hollow_knight_Data\Managed\Mods\Custom Knight\Skins\` (each folder needs a `Knight.png`) and pick one on the *Appearance* page (choose the companion in the first row, then its skin in the left column). The companion's body, Crystal Heart effects and void spells use the skin. Fireballs, Desolate Dive and the plunge currently keep the vanilla look.

---

## Languages

The menu follows the game's language. **English**, **Simplified Chinese**, **Russian**, **Brazilian Portuguese** and **Japanese** are built in. For another language, open the menu once, then copy `Mods\CompanionMod\lang\template.txt` to a file named after the game's language code (for example `fr.txt`, `de.txt`, `ja.txt`), change the text after each ` = `, and save it as UTF-8. A file there also overrides a built-in translation. Translations are welcome as a pull request or an issue.

---

## Known limits

- Companions show the Knight's focus particles when they heal and the wing feathers when they double jump. These are found by name on your Knight; if a build of the game names them differently they are simply missing (`player-effects.txt` lists what was found).
- **The Radiance fight** has its own handling: companions notice enemies well above and below them, dodge a bit earlier and from every direction, stop at platform edges instead of walking or dashing off, and are brought back to you if they fall. Before the fight they take the same stance as your Knight and hold it until the fight begins (the Knight clones only). Other arenas with no floor are not covered yet, and everywhere else the old detection is used. A companion that falls with nothing to land on is brought back in any room.
- Immortal companions have no health and do not retreat. Companions dodge and parry enemy attacks only some of the time, ignore spikes, acid and other hazards, and heal for free (no soul).
- Hornet's effects and sounds are taken from her boss fight in the game and may not match every move perfectly. She cannot wear skins.
- In the mod menu, moving with the arrow keys can jump back to a row the mouse pointer is resting on (the game selects the row under the pointer, and the list scrolls under it). Move the pointer off the list, or use the mouse.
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
