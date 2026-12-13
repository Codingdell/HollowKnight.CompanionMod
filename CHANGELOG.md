# Changelog

## 1.2.0
This release also contains everything from 1.1.0 (the party update), which was never published on its own.
- **Mortal companions (new menu setting, Companion health).** Immortal is the old behaviour. Mortal companions have as many masks as you, lose one to each enemy hit, dodge enemy attacks (a dash, or a hop over low attacks), heal when nothing dangerous is near (one focus restores all masks in about 7 seconds), and die at zero. A dead companion comes back when you rest at a bench. A row of masks floats over a mortal companion's head when it is hurt or healed (4 seconds), or when you come close (5 seconds, and again only after you leave and return or start walking after standing still). Each party slot has its own mask: Deer, Moose, Beetle and Rhino.
- **Spell skins.** The spell sheets of a skin (VS, Wraiths, VoidSpells) are matched to the game's sheets by the shape of the picture, so companions use their own skin's fireball, quake and scream sprites when the skin has them.
- **Hornet companion.** A party slot can be set to Hornet. She wears Hollow Knight's own Hornet (preloaded from Godhome) with her animations and effects, and has her own kit whatever you have unlocked: ground and air dash, wall cling and wall jump, a needle throw, a sphere spin, a sphere dive and a dash thrust. She never uses the Knight's Shade Cloak, Monarch Wings, Crystal Heart, Great Slash or Howling Wraiths. She is faster and quicker with attacks and dashes, dodges enemy attacks far more (also when companions are immortal), calls out her voice lines from her boss fight when she uses a move, and her masks float higher. `hornet-audio.txt` lists the sounds found.
- **Parrying (all companions).** When an enemy attack comes close a companion sometimes raises its guard instead of dodging (the Knight clone swings its nail, Hornet takes her counter stance). A hit inside the guard does nothing, sparks with a metal tink, and is answered with a riposte that does double damage. Each guard is rolled to take no hit at all, one, two, or a whole combo; a guard that nothing hits leaves a short moment of being open. Hornet parries more often, from further away, takes more hits per guard and again sooner. New menu setting *Companion parry*: Off, Rare, Normal, Often. Works whether companions are mortal or immortal.
- **Retreat to heal (mortal companions).** At half their masks or less, with enemies around, companions run from the enemy (the boss if there is one) as far as the floor goes (within a leash around you), heal there, then go back to the fight. If cornered, they fight on.
- **Hornet barb.** Hornet throws a barb at the floor under an enemy; spikes burst out and hurt it.
- Menu: shorter texts and shortened skin names so they no longer run into each other.
- A development dump of Hornet (`Mods/CompanionMod/hornet-dump.txt`) is still written at start-up.

## 1.1.0 (party update)
- **Party of up to four companions.** Four menu slots (Off or Knight clone), each with its own skin. The first stands closest to the player, the others a little further back.
- Companions spread out over different enemies in a fight, and all of them fight a boss.
- Crystal Heart: companions copy yours while exploring and use it freely only against bosses.
- Better boss detection (Godhome arenas, boss names, boss rooms, and the highest health ever seen), logged once per enemy.
- Companions now keep sliding down a wall with Mantis Claw, following where your own slide went.
- **Follows the player's footsteps.** The player's route is recorded (walking, jumps and their height, double jumps, dashes, wall clings and wall jumps) and the companions replay the same moves at the same places.
- Route finding: new wall-climb routes (wall jumping, with Mantis Claw).
- Only one companion plans a route per frame, and skin textures are loaded once and shared, so a bigger party stays light.
- Log lines now say which companion they are about.
- The old single "Companion skin" setting is now "Companion 1 skin" and keeps its value.

## 1.0.0 (first complete release)
- Companion clone that follows the player, with the Knight's animations, sounds and sprites.
- Stagger-only: no health, no death, no body pushing of enemies or corpses.
- Nail slashes (side, up, down) and pogo on enemies, spikes and bounce shrooms.
- Unlock-aware abilities: dash, shadow dash, double jump, wall cling and wall jump, Crystal Heart, nail arts, spells.
- Speed matching (walk zones, Sprintmaster, Dashmaster).
- Independent boss fighting.
- Route finding to the player (walk, drop, jump, double jump) with a teleport fallback.
- Menu: companion damage, enemy health, companion speed, companion skin.
- Custom Knight skins for the companion's body, Crystal Heart effects and void spells.
