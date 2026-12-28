# Swamp Monsters: design and build plan

**Status:** built and in the project since 2026-12-27. How to play and where to change things: `Assets/SwampMonsters/README.md`.

**Goal:** a first-person arena game where polygonal swamp monsters are real physics objects, and each weapon beats them by using that physics.

**Look:** SULFUR-like flat "vector poster": bold blocky colour, three hard light bands, hue-shifted shadows, stepped fog, thin ink lines, cartoon goo. No textures.

**Tech:** Unity 6000.3, URP 17.3 (Forward+), Input System. No new packages. Meshes, sounds, sky and world are all generated in code, so there are no binary assets to manage.

## Pillars

1. **Monsters are built, not animated.** Every body part is a convex polyhedron with its own rigidbody, joined by joints. Legs carry the body: each planted leg pushes up at its own hip, so removing legs makes a monster limp, list and fall without scripted animations.
2. **Three weapons, three physics verbs.**
   | Weapon | Verb | Good at | Bad at |
   |---|---|---|---|
   | Hammer | slam | armour, launching bodies, ground shockwaves | tall, spindly things |
   | Sword | cut | anything with a thin cross-section, along the exact plane you swing | armour, thick bodies |
   | Wire | bind | wrapping legs, dragging, tethering to trees or to each other | killing by itself |
3. **They combine.** The wire stays attached when you swap weapons. Hammer cracks a plate, sword cuts what was under it, wire drags what is left into the sulphur.

## Controls

LMB attack (hold = charged slam / slow-motion aimed cut), RMB reel the wire with any weapon out, E release wire, F kick, 1/2/3 or wheel to swap, WASD, Shift sprint, Space jump, Ctrl dash, Esc pause. Gamepad mirrored.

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

One seeded low-poly swamp: islands, black water, sulphur pools that dissolve anything, gas mushrooms that explode, stakes, trees to tether to, lanterns. Waves, a choice of one of three charms between waves, boss at wave 6, then endless.

## Rules for the code

- Everything lives under `Assets/SwampMonsters`. No edits to existing user files or project settings; layers and physics settings are applied at runtime.
- Core maths (`ConvexPoly`, `WireSolver`, `Pulley`, `Knot`, `Maths`, `Land`) is unit-tested without playing.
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

## Review focus

1. Slicing a part that is already a sliver, or a plane that grazes a vertex: must not create empty meshes or throw.
2. Wire attached to something that is then sliced, killed or despawned: must let go or follow the right half.
3. Killing a monster while the hammer is still iterating over its parts.
4. Restarting mid-wave, mid slow-motion or with wires out: time scale and leftovers must reset.
5. Falling out of the world, player or monster.
