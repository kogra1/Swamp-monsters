# Titan mode: design and build plan

**Status:** in the project since 2026-12-30 as the second level. How to play it and where to change things: `Assets/SwampMonsters/README.md`. The swamp has a plan of its own, `2026-12-27-swamp-monsters.md`; its rules for the code hold here too.

**Goal:** a level called TITAN MODE where the enemies are large giants, like the ones in Attack on Titan, and their limbs can be cut off. It should lean on the movement, because that is the main pull of the game.

**Look:** the same flat polygons as the swamp. The giants, their names, the town and the music are our own designs; nothing is copied from the show.

## Pillars

1. **Their size is real.** A giant is built like every other monster, from solid parts and joints, and stands on planted feet that push it up. You can land on its shoulders and ride along.
2. **Everything comes off where you cut it, and it matters.** No fingers, no grabbing. No leg, no walking: it falls and crawls after you. With both arms and a leg gone it dies by itself.
3. **The neck is the quick way, and only from behind.** The rest of the body covers it, and on one of them so does a collar of bone. Four small triangles mark it whenever it can be seen.
4. **Speed cuts.** Against a giant the blade has half its strength from somebody standing still, all of it at 8 m/s, and more in proportion after that.
5. **The town is for flying.** Something to hook whichever way you look, and somewhere to land at every height up to the top of the wall.

## Giants

| Name | Height | Walks | Threat | Intended answer |
|---|---|---|---|---|
| Gawper | 11 m | 4.4 m/s | grabs and bites, stamps, throws stones at whoever sits still | fly round it and cut the neck |
| Bolter | 7.6 m | 8.8 m/s | crouches, then leaps, onto roofs as well | get out of the way, then cut while it lies there |
| Bulwark | 15 m | 4.8 m/s | the same as the gawper, with bone over neck and shins | hammer the bone off, then cut |
| Steeplejack (boss) | 30 m | 5.6 m/s | walks through houses, blows off with steam whoever clings to him | through the neck three times; he grows it back twice |

A fist gives you about two seconds before it bites. You get out by struggling, by cutting the fingers or by hitting the hand. Thrown stones can be batted back with the hammer.

Waves 1 to 5 bring in one idea each, the boss comes every sixth, and the rest are dealt from a growing budget. There are never more than five giants about at once. Six charms are only on offer here, and the ones about throwing and tying up monsters are only on offer in the swamp.

## World

One seeded town, 78 m from the middle to the edge: a square with a fire, a church with a tower of 26 m, two rings of houses, ruins and giant trees with streets a giant can walk down, masts of 25 to 31 m, and round a third of it a wall of 42 m with a breach. The strip of land outside the wall is open as well, out to 104 m, so that a jump off the top on that side ends somewhere; everywhere else the rim turns you round at 78 m, as in the swamp. The giants come from where you cannot see them appear, wherever you are, and find you on either side of the wall. Houses, masts and crates come down for good when the boss walks through them or something heavy enough falls on them.

## Rules for the code

- The swamp plays as it did before, but for one thing both levels gained: whoever is hauled to an edge ends up on top of it (`Player.Mount`), even with W held, where they used to swing in underneath and hang there. An edge only brushed in passing no longer cuts the wire.
- What differs between the two levels hangs on `SwampWorld.Level`, and what differs for giants on `Creature.Giant`.
- Lengths in `Physique` are shares of the giant's height, so one set of numbers does for all four.
- `Titan` is the body and what becomes of it, `TitanMind` is what it does with it, `Titans` holds the four kinds, `Boulder` a thrown stone.
- `Town` says what stands where, `Ruins` builds it, and `Frail` is anything that can be knocked down. `Paths` keeps one map for each size of giant and measures again where something fell.
- Way-finding, hearing distance and fog are scaled for things you can see from the other end of the town.
- The map a giant finds its way by is made for one on its feet, and only shows what it cannot step over. One that crawls uses the same map, so nothing lower may stop it either (`Titan.Passing`), and it pulls itself along the ground, up a bank and not into it (`Titan.Crawl`).
- Hands and feet are pulled at the tip by a force from outside (`Limb.Haul`), so whatever a foot is told to do also moves the giant it hangs on. Two things follow. A foot must not be sent far ahead of a body that is already going faster than it can walk, or it pulls it along faster still (`Legged.Lead`, `Legged.Brake`). And a foot held up on purpose, as for a stamp, belongs to the brain alone until it is down again (`Leg.Held`).

## Tasks

- [x] 1. The body: four sets of proportions, standing, walking, turning, falling, getting up, crawling
- [x] 2. Cutting: every limb anywhere along it, what each loss does, what is cut off boils away, four ways to die
- [x] 3. What they do: grab, bite, swat, stamp, leap, throw, steam; and every way of getting out of it
- [x] 4. The town, with rules every seed has to keep (hooks, landing places, streets for every size, an open square)
- [x] 5. Buildings that come down, and whoever stood on them lands on their feet
- [x] 6. Speed behind the blade, the neck only from behind, stones batted back
- [x] 7. Title screen, waves, charms, separate records, marks on the necks, struggle bar, end screen
- [x] 8. Voices, footsteps, falling houses, and a march for the town
- [x] 9. Edges: from the ground to the top of the wall in three throws without ever letting go of W, and back in again from outside
- [x] 10. Tests for all of it, bot games in the real build up to wave 14, frame times, the swamp checked against how it was

The strength of the giants was set with bots. How it feels to a person, and how it sounds, has yet to be judged.

## Review focus

1. A giant losing a part in the middle of doing something with it, above all the hand that holds the player.
2. The player in a fist when the giant dies, is knocked down or vanishes, or when the run ends: must not be left hanging.
3. A house coming down with the player on it, a wire in it or a giant beside it.
4. Going back and forth between the two places: nothing left behind, records kept apart.
5. Reaching the neck through the face, the shoulders or the bone.
