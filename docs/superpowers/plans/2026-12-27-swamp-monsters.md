# Swamp Monsters: design and build plan

**Status:** version 1 in the project since 2026-12-27, version 2 (movement first) since 2026-12-28. How to play and where to change things: `Assets/SwampMonsters/README.md`.

**Goal:** a first-person arena game where polygonal swamp monsters are real physics objects, and each weapon beats them by using that physics. Since version 2 the main pull is getting about: grappling through a tall swamp, with whatever weapon is out.

**Look:** SULFUR-like flat "vector poster": bold blocky colour, three hard light bands, hue-shifted shadows, stepped fog, thin ink lines, cartoon goo. No textures.

**Tech:** Unity 6000.3, URP 17.3 (Forward+), Input System. No new packages. Meshes, sounds, sky and world are all generated in code, so there are no binary assets to manage.

## Pillars

1. **Monsters are built, not animated.** Every body part is a convex polyhedron with its own rigidbody, joined by joints. Legs carry the body: each planted leg pushes up at its own hip, so removing legs makes a monster limp, list and fall without scripted animations.
2. **Three tools, three physics verbs.** The hammer and the sword take turns in the right hand. The wire is always in the left.
   | Weapon | Verb | Good at | Bad at |
   |---|---|---|---|
   | Hammer | slam | armour, launching bodies, ground shockwaves | tall, spindly things |
   | Sword | cut | anything with a thin cross-section, along the exact plane you swing | armour, thick bodies |
   | Wire | bind, and fly | wrapping legs, dragging, tethering to trees or to each other, hauling the player about | killing by itself |
3. **They combine.** Hammer cracks a plate, sword cuts what was under it, wire drags what is left into the sulphur. A slam hits harder the further you fell into it.
4. **Movement comes first** (version 2). A hook that nearly hits still catches, a catch never kills your speed, and there is always something to hook, land on or swing round.

## Controls

LMB attack (hold = charged slam / slow-motion aimed cut), RMB shoot the wire and reel, with any weapon out, E throw the wire's other end, F kick, 1/2, wheel or Q to swap, WASD, Shift sprint and in the air gas, Space jump (on the wire: leap off it), Ctrl dash, Esc pause. Gamepad mirrored.

## Movement (version 2)

- **Hauling and swinging are one thing.** Look at the hook and the drum winds you in; look away and it only holds, which makes it a swing. The hauled wire is exact rope geometry (`Span`), because a chain of particles trails behind somebody flying at 20 m/s.
- **Aim is helped, not automatic.** What the crosshair is on comes first, then the nearest thing beside it that would hold (`Drum.Seek`). Treetops hold a hook and let everything else through.
- **Gas** (`Gas`) is Shift in the air: 1.8 s to a tank, back in 1.1 s on anything you can stand on. Each burst starts with a kick. On the wire it also makes the drum wind faster.
- **Monsters answer it.** Ticks leap up to the lower platforms, bloats rise, the boss throws ticks at whoever is out of his reach. On foot they find their way through the trees (`Paths`).

## Monsters

| Name | Body | Threat | Intended answer |
|---|---|---|---|
| Tick | small, six legs | swarms, leaps | anything; good ammunition |
| Stilt | tall, four thin legs, long neck | stomps, pecks | cut or bind the legs |
| Slab | heavy, plated | charge | crack plates, or flip it: the belly is soft |
| Wyrm | jointed chain | lunge | cut it, but both halves live if long enough |
| Bloat | floating gas sac | drifts in, bursts | wire it into its friends |
| Grandfather Stilt (boss) | nine metres, six armoured legs | stomps, quakes | break knee plates, cut or bind legs, hit the core when it falls |

## World

One seeded low-poly swamp: islands, black water, sulphur pools that dissolve anything, gas mushrooms that explode, stakes, trees to tether to, lanterns. Since version 2 it goes up as well: giant trees 26 to 33 m tall with shelves of fungus to land on, platforms and hanging bridges at 13 m round the clearing, tree houses, stacks of rock, and a large skeleton to run along. Waves, a choice of one of three charms between waves, boss at wave 6, then endless.

## Rules for the code

- Everything lives under `Assets/SwampMonsters`. No edits to existing user files or project settings; layers and physics settings are applied at runtime.
- Core maths (`ConvexPoly`, `WireSolver`, `Span`, `Pulley`, `Knot`, `Gas`, `Maths`, `Land`) is unit-tested without playing.
- Statics reset on play, because play mode can run without a domain reload.

## Tasks

- [x] 1. Convex polyhedra: hull, volume, plane split, cap rings (tests: volume conserved, closed surface, joint side)
- [x] 2. Wire: particle solver against capsules, pulley impulse (tests: wraps without tunnelling, tightens, momentum balance)
- [x] 3. Chunks: rigidbody part, slice, shatter, impact damage, re-linking of joints
- [x] 4. Legged controller, then each monster (tests: stands, walks, falls when legs are cut)
- [x] 5. Toon, water, sky and ink shaders; checked by screenshot
- [x] 6. World generator
- [x] 7. Player and the three weapons
- [x] 8. Sound synthesis, goo, hit-stop, HUD, menus
- [x] 9. Waves, charms, boss
- [x] 10. Autopilot smoke test of the whole loop, real player build, sync to the project

Version 2:

- [x] 11. The wire off the weapon rack and onto the left hand; controls that work with either weapon
- [x] 12. Hauling, swinging, leaping off, climbing over the rim at the end; help with aiming the hook
- [x] 13. Gas, its gauge, sound and speed strokes
- [x] 14. The tall swamp, and rules every seed has to keep (something to hook whichever way you go, places to land at every height)
- [x] 15. Monsters that cope with height and with a forest in the way
- [x] 16. Tests for all of it, swamps by the dozen, bot games up to the boss, real player build

## Review focus

1. Slicing a part that is already a sliver, or a plane that grazes a vertex: must not create empty meshes or throw.
2. Wire attached to something that is then sliced, killed or despawned: must let go or follow the right half.
3. Killing a monster while the hammer is still iterating over its parts.
4. Restarting mid-wave, mid slow-motion or with wires out: time scale and leftovers must reset.
5. Falling out of the world, player or monster.
