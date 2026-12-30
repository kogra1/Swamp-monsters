# Swamp Monsters

First-person arena brawler with a grappling wire. You swing between giant trees and come down on the monsters with a hammer or a sword. Every monster is a set of solid polygons held together by physics joints, so it can be knocked over, taken apart, tied up and thrown. Everything you see and hear is made by code; there are no imported models, textures or sounds.

There are two levels, both on the title screen: **PLAY** is the swamp, **TITAN MODE** is a walled town full of giants. Each keeps its own record.

**To play:** menu *Swamp Monsters > Play*, or open `Scenes/Swamp.unity` and press Play.

**To export it as a program:** choose *Swamp Monsters > Open scene*. In *File > Build Profiles*, click *Scene List*, press *Add Open Scenes*, and untick *SampleScene*: the first ticked scene is the one that starts. Then click *Windows* and press *Build*. You get a whole folder, and the `.exe` needs the rest of it to run.

## Controls

| | Mouse and keyboard | Gamepad |
|---|---|---|
| Attack / charged attack | Left button / hold it | Right trigger |
| Shoot the wire / reel in | Right button / hold it | Left trigger |
| Throw the wire's other end | E | X |
| Sprint / gas in the air | Shift | Left shoulder or left stick press |
| Jump, dash | Space, Ctrl | A, B |
| Hammer, sword | 1, 2 or wheel or Q | D-pad left, up or right shoulder |
| Turn the blade while aiming a cut | Wheel | Right shoulder |
| Kick | F | Right stick press |
| Pause | Esc | Start |

The tips on screen name the mouse and keyboard buttons only.

- **Moving:** the wire is always in your left hand, whichever weapon is in the right. Hold the button to shoot it and be hauled along, and let go to fly on. Hook the edge of a roof, a platform or a ledge and keep holding, and you end up standing on it. Look away from the hook and you swing round it instead. Three small claws close on what the hook would catch, so you do not have to hit a branch exactly. Jump while hanging on the wire to leap off it.
- **Gas:** hold Shift on the wire for a boost, or press it in mid-air to be pushed where you steer. A full tank burns for just under two seconds and only fills up while you are standing on something, which includes platforms and big branches.
- **Hammer:** tap to send things flying, hold and release to slam the ground. The further you fall into a slam, the harder it hits. Armour plates stop the sword, so break them with this, a kick, an explosion or a hard crash.
- **Sword:** a quick slash cuts what is thin. Hold to slow time and line up the cut: green parts will come off, amber ones take more than one, and red ones are armour or behind it. The dot in the middle turns green when a quick slash is enough.
- **Wire on monsters:** hook one, run a full turn round its legs, then reel to bring it down. The wire pays out freely until you reel. Throw the other end at something else to tie the two together. From the ground you pull a monster to you; in the air a heavy one pulls you to it.

## Titan mode

Giants walk in from outside, through the broken wall or round the end of it, and want to eat you. All their limbs come off, and the town is built for flying: rooftops, masts, a clock tower and a wall to hook on to. Two rows of ledges take you up the wall in three throws. You can also jump off the far side, but they come after you there too.

- **Killing one:** cut the yellow wedge on the back of its neck. It has to be got at from behind; four small triangles close in on it whenever you can see it. Speed is what cuts: standing still you only scratch a giant, in full flight you go right through.
- **Taking one apart:** without fingers it cannot grab you, without a leg it falls and crawls after you, and with both arms and a leg gone it dies by itself. Taking its head off works too, but there is a lot more to cut through.
- **Caught in a fist:** keep pressing Space to struggle free, cut the fingers or hit the hand. You have about two seconds before it bites.
- **Hammer:** a tap sends a thrown stone back to whoever threw it. Several blows close together knock a giant over.

| Giant | Height | What to know |
|---|---|---|
| Gawper | 11 m | Slow. Grabs at anyone in reach, stamps on anyone at its feet, and throws stones at anyone who sits still out of reach |
| Bolter | 7.6 m | Runs. It crouches, then leaps at you, and lies there for a moment afterwards |
| Bulwark | 15 m | Bone over the neck and shins. The hammer cracks it, the sword only rings on it |
| Steeplejack | 30 m | Every sixth wave. Walks through houses, grows its neck back twice, and blows off with steam whoever hangs about on him |

## Changing things

| To change | Look in |
|---|---|
| What each wave brings | `Scripts/Game/Waves.cs` |
| Upgrades | `Scripts/Game/Charms.cs`: one line each |
| How fast you walk, fall and fly | Constants at the top of `Player.cs` in `Scripts/Player` |
| How fast the wire hauls you, and its length | Constants at the top of `Wire.cs` in `Scripts/Physics` |
| How long the gas lasts, and how soon it is back | `BurnTime` and `FillTime` in `Scripts/Player/Gas.cs` |
| What the hook helps you aim at | `Seek` in `Scripts/Weapons/Drum.cs` |
| The giant trees, their platforms and the bridges | `Scripts/World/Giants.cs` |
| The land and the smaller trees | `Scripts/World/Land.cs`, `Flora.cs` |
| Weapon strength and speed | Constants at the top of `Hammer.cs` and `Sword.cs` in `Scripts/Weapons` |
| A monster's body, colours, health | `Assemble` in its file in `Scripts/Monsters` |
| How a monster behaves | `Think` in the same file |
| The size, proportions and colours of the giants in titan mode | The list at the top of `Physique.cs` in `Scripts/Monsters` |
| How fast each of them walks and turns, and how many lives it has | `Titans.cs` in the same folder |
| What they do to you, and how much it hurts | `TitanMind.cs` in the same folder |
| The town: what stands where, and how it is built | `Scripts/World/Town.cs`, `Ruins.cs` |
| The music | `Part` in `Scripts/Core/Sfx.cs` for the swamp, `March.cs` for the town. Every string is one bar |
| Colours of the world, sky and fog | `Scripts/Rendering/Mood.cs` |
| The outline and shading | `Resources/Shaders/Ink.shader`, `Toon.shader` |
| What the ground, flesh and plates are made of | `Scripts/Core/Substance.cs`: weight and how hard they are to cut |

To add a monster, copy `Scripts/Monsters/Tick.cs`, change the shapes, then add it to `Beast` and `Wave.Spawn` in `Waves.cs`. For another giant, add an entry to the list in `Physique.cs` and a class like the four in `Titans.cs`, then the same.

Tests are in *Window > General > Test Runner*.
