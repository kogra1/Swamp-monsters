# Swamp Monsters

First-person arena brawler with a grappling wire. You swing between giant trees and come down on the monsters with a hammer or a sword. Every monster is a set of solid polygons held together by physics joints, so it can be knocked over, taken apart, tied up and thrown. Everything you see and hear is made by code; there are no imported models, textures or sounds.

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

- **Moving:** the wire is always in your left hand, whichever weapon is in the right. Hold the button to shoot it and be hauled along, and let go to fly on. Look away from the hook and you swing round it instead. Three small claws close on what the hook would catch, so you do not have to hit a branch exactly. Jump while hanging on the wire to leap off it.
- **Gas:** hold Shift on the wire for a boost, or press it in mid-air to be pushed where you steer. A full tank burns for just under two seconds and only fills up while you are standing on something, which includes platforms and big branches.
- **Hammer:** tap to send things flying, hold and release to slam the ground. The further you fall into a slam, the harder it hits. Armour plates stop the sword, so break them with this, a kick, an explosion or a hard crash.
- **Sword:** a quick slash cuts what is thin. Hold to slow time and line up the cut: green parts will come off, amber ones take more than one, and red ones are armour or behind it. The dot in the middle turns green when a quick slash is enough.
- **Wire on monsters:** hook one, run a full turn round its legs, then reel to bring it down. The wire pays out freely until you reel. Throw the other end at something else to tie the two together. From the ground you pull a monster to you; in the air a heavy one pulls you to it.

## Changing things

| To change | Look in |
|---|---|
| What each wave brings | `Scripts/Game/Waves.cs` |
| Upgrades | `Scripts/Game/Charms.cs`: one line each |
| How fast you walk, fall and fly | Constants at the top of `Player.cs` in `Scripts/Player` |
| How fast the wire hauls you, and its length | Constants at the top of `Wire.cs` in `Scripts/Physics` |
| How long the gas lasts, and how soon it is back | `BurnTime` and `FillTime` in `Scripts/Player/Gas.cs` |
| What the hook helps you aim at | `Seek` in `Scripts/Weapons/Drum.cs` |
| The giants, their platforms and the bridges | `Scripts/World/Giants.cs` |
| The land and the smaller trees | `Scripts/World/Land.cs`, `Flora.cs` |
| Weapon strength and speed | Constants at the top of `Hammer.cs` and `Sword.cs` in `Scripts/Weapons` |
| A monster's body, colours, health | `Assemble` in its file in `Scripts/Monsters` |
| How a monster behaves | `Think` in the same file |
| Colours of the world, sky and fog | `Scripts/Rendering/Mood.cs` |
| The outline and shading | `Resources/Shaders/Ink.shader`, `Toon.shader` |
| What the ground, flesh and plates are made of | `Scripts/Core/Substance.cs`: weight and how hard they are to cut |

To add a monster, copy `Scripts/Monsters/Tick.cs`, change the shapes, then add it to `Beast` and `Wave.Spawn` in `Waves.cs`.

Tests are in *Window > General > Test Runner*.
