# Swamp Monsters

First-person arena brawler with a grappling wire. You swing between giant trees and come down on the monsters with a hammer, a sword, or whatever else you have picked up. Every monster is a set of solid polygons held together by physics joints, so it can be knocked over, taken apart, tied up and thrown. Everything you see and hear is made by code; there are no imported models, textures or sounds.

There are two levels: **THE SWAMP**, and **THE DROWNED TOWN**, which is walled and full of titans. Press **PLAY** on the title screen to pick one. Each keeps its own record.

**To play:** menu *Swamp Monsters > Play*, or open `Scenes/Swamp.unity` and press Play.

**To export it as a program:** choose *Swamp Monsters > Open scene*. In *File > Build Profiles*, click *Scene List*, press *Add Open Scenes*, and untick *SampleScene*: the first ticked scene is the one that starts. Then click *Windows* and press *Build*. You get a whole folder, and the `.exe` needs the rest of it to run.

## Controls

| | Mouse and keyboard | Gamepad |
|---|---|---|
| Attack / charged attack | Left button / hold it | Right trigger |
| Cast the line / reel in | Right button / hold it | Left trigger |
| Yank yourself in | R or middle button | Y |
| Throw the wire's other end | E | X |
| Sprint / gas in the air | Shift | Left shoulder or left stick press |
| Jump, dash | Space, Ctrl | A, B |
| First weapon, second weapon | 1, 2 or wheel or Q | D-pad left, up or right shoulder |
| Turn the blade while aiming a cut | Wheel | Right shoulder |
| Kick | F | Right stick press |
| Pause | Esc | Start |

The tips on screen name the mouse and keyboard buttons only.

- **A run:** it lasts eight minutes, and something new turns up in each of them. When the clock is out the boss comes, and everything that is still about stays about. Kill the boss and the level is yours; you can carry on into a harder round.
- **Pressure:** they arrive in groups, from several sides, and they do not wait for you to finish the last lot. With every minute there are more of them, they walk faster and they rest less between attacks. Kill four in quick succession (two giants in the town) and you go into a **frenzy**: five seconds of speed and a little health.
- **Levelling up:** every point you score is experience, tricks and multiplier included. Monsters also drop teeth, which are worth some more; go near them and they come to you. With every level the world stops and you take one of three upgrades. The first time, and now and then after that, one of the cards is a weapon. You carry two, so it asks which one it replaces. Upgrades are for what you are carrying.
- **Chests:** a few stand about under a beam of light, and some monsters leave one behind. Walk up to it. There are teeth in it, or healing, or a free upgrade, or now and then a weapon.
- **Moving:** the wire runs off the fishing rod in your left hand, whichever weapon is in the right. Hold the button to shoot it and be hauled along, and let go to fly on. Hook the edge of a roof, a platform or a ledge and keep holding, and you end up standing on it. Look away from the hook and you swing round it instead. Three small claws close on what the hook would catch, so you do not have to hit a branch exactly. Jump while hanging on the wire to leap off it.
- **Yanking:** press R and the line drags you all the way to what you are aiming at, or to what the hook is already in. You need not hold anything or keep looking at it. On a titan you come up over the spot and land on it. Press again, or jump, to let go early. Light monsters cannot pull you.
- **Gas:** hold Shift on the wire for a boost, or press it in mid-air to be pushed where you steer. A full tank burns for just under two seconds and only fills up while you are standing on something, which includes platforms and big branches.
- **Hammer:** tap to send things flying, hold and release to slam the ground. The further you fall into a slam, the harder it hits. Armour plates stop the sword, so break them with this, a kick, an explosion or a hard crash.
- **Sword:** a quick slash cuts what is thin. Hold to slow time and line up the cut: green parts will come off, amber ones take more than one, and red ones are armour or behind it. The dot in the middle turns green when a quick slash is enough.
- **Other weapons:** they load or recharge by themselves, also while they are put away.

| Weapon | Tap | Hold and let go |
|---|---|---|
| Katana | Very fast, light cuts | Dash through everybody in front of you |
| Mace | Short and heavy, breaks armour | Spin, hitting all round |
| Knives | Quick stabs | Throw one; it comes back |
| Revolver | One true shot | Keep holding to fire the rest fast |
| Shotgun | Devastating up close | Both barrels, which throws you back as well |
| Scepter | A ball of fire | Lightning that jumps from one to the next |

- **Wire on monsters:** hook one, run a full turn round its legs, then reel to bring it down. The wire pays out freely until you reel. Throw the other end at something else to tie the two together. From the ground you pull a monster to you; in the air a heavy one pulls you to it.

## The drowned town

Giants walk in from outside, through the broken wall or round the end of it, and want to eat you. All their limbs come off, and the town is built for flying: rooftops, masts, a clock tower and a wall to hook on to. Two rows of ledges take you up the wall in three throws. You can also jump off the far side, but they come after you there too.

- **Killing one:** cut the yellow wedge on the back of its neck. It has to be got at from behind; four small triangles close in on it whenever you can see it. Speed is what cuts: standing still you only scratch a giant, in full flight you go right through.
- **Taking one apart:** without fingers it cannot grab you, without a leg it falls and crawls after you, and with both arms and a leg gone it dies by itself. Everything it loses makes it slower and its blows weaker, and on its belly it turns so slowly that you can run round behind it. Taking its head off works too, but there is a lot more to cut through.
- **Caught in a fist:** keep pressing Space to struggle free, cut the fingers or hit the hand. You have about two seconds before it bites.
- **Hammer:** a tap sends a thrown stone back to whoever threw it. Several blows close together knock a giant over.

| Giant | Height | What to know |
|---|---|---|
| Gawper | 11 m | Slow. Grabs at anyone in reach, stamps on anyone at its feet, and throws stones at anyone who sits still out of reach |
| Bolter | 7.6 m | Runs. It crouches, then leaps at you, and lies there for a moment afterwards |
| Bulwark | 15 m | Bone over the neck and shins. The hammer cracks it, the sword only rings on it |
| Steeplejack | 30 m | The boss, when the time is up. Walks through houses, grows its neck back twice, and blows off with steam whoever hangs about on him |

## Changing things

| To change | Look in |
|---|---|
| How long a run lasts, what each minute brings, and the boss | `Scripts/Game/Waves.cs`: `Minutes`, `Beasts`, `Giants` and `Last`. `Pack` is how many come at a time, `Every` how many seconds apart, `Crowd` the most at once |
| How angry they get, and what sets off a frenzy | `Fury` and `Frenzy` in the same file |
| What a level costs, and from how far teeth come to you | `Scripts/Game/Growth.cs` |
| Upgrades | `Scripts/Game/Charms.cs`: one line each |
| How often a weapon is among the cards | `WeaponOften` in `Scripts/Game/Game.cs` |
| Chests: how often, how many, and what is in them | `Scripts/World/Chest.cs`, and `Stock` and `Found` in `Game.cs` |
| How fast you walk, fall and fly | Constants at the top of `Player.cs` in `Scripts/Player` |
| How fast the wire hauls you, its length, and how hard it yanks | Constants at the top of `Wire.cs` in `Scripts/Physics` |
| How long the gas lasts, and how soon it is back | `BurnTime` and `FillTime` in `Scripts/Player/Gas.cs` |
| What the hook helps you aim at | `Seek` in `Scripts/Weapons/Drum.cs` |
| The giant trees, their platforms and the bridges | `Scripts/World/Giants.cs` |
| The land and the smaller trees | `Scripts/World/Land.cs`, `Flora.cs` |
| Weapon strength and speed | Constants at the top of each class in `Scripts/Weapons`: `Hammer.cs`, `Sword.cs`, `Blades.cs`, `Guns.cs` |
| A monster's body, colours, health | `Assemble` in its file in `Scripts/Monsters` |
| How a monster behaves | `Think` in the same file |
| The size, proportions and colours of the giants in the town | The list at the top of `Physique.cs` in `Scripts/Monsters` |
| How fast each of them walks and turns, and how many lives it has | `Titans.cs` in the same folder |
| What losing a limb costs a giant, and how fast it turns on its belly | `HandCost`, `ArmCost`, `LegCost` and `CrawlTurn` in `Titan.cs` |
| What they do to you, and how much it hurts | `TitanMind.cs` in the same folder |
| The town: what stands where, and how it is built | `Scripts/World/Town.cs`, `Ruins.cs` |
| The music | `Part` in `Scripts/Core/Sfx.cs` for the swamp, `March.cs` for the town. Every string is one bar |
| Colours of the world, sky and fog | `Scripts/Rendering/Mood.cs` |
| The outline and shading | `Resources/Shaders/Ink.shader`, `Toon.shader` |
| What the ground, flesh and plates are made of | `Scripts/Core/Substance.cs`: weight and how hard they are to cut |

To add a monster, copy `Scripts/Monsters/Tick.cs`, change the shapes, then add it to `Beast` and `Wave.Spawn` in `Waves.cs`. For another giant, add an entry to the list in `Physique.cs` and a class like the four in `Titans.cs`, then the same.

To add a weapon, write a class like the ones in `Blades.cs`, add it to `Tool` and `Weapon.Make` in `Weapon.cs`, and give it a model (`Models.cs`), a card (`Charm.Weapons`), and an icon and a tip (`Icon` and `Drill` in `Hud.cs`).

Tests are in *Window > General > Test Runner*.
