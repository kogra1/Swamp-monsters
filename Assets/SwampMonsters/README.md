# Swamp Monsters

First-person arena brawler. Every monster is a set of solid polygons held together by physics joints, so it can be knocked over, taken apart, tied up and thrown. Everything you see and hear is made by code; there are no imported models, textures or sounds.

**To play:** menu *Swamp Monsters > Play*, or open `Scenes/Swamp.unity` and press Play.

**To build:** add `Scenes/Swamp.unity` to the scene list in *File > Build Profiles*.

## Controls

| | Mouse and keyboard | Gamepad |
|---|---|---|
| Attack / charged attack | Left button / hold it | Right trigger |
| Reel in the wire | Right button | Left trigger |
| Let the wire go | E | X |
| Hammer, sword, wire | 1, 2, 3 or wheel or Q | D-pad or right shoulder |
| Turn the blade while aiming a cut | Wheel | Right shoulder |
| Kick | F | Right stick press |
| Sprint, jump, dash | Shift, Space, Ctrl | Left stick press, A, B |
| Pause | Esc | Start |

The tips on screen name the mouse and keyboard buttons only.

- **Hammer:** tap to send things flying, hold and release to slam the ground. Jump first and the slam hits harder. Armour plates stop the sword, so break them with this, a kick, an explosion or a hard crash.
- **Sword:** a quick slash cuts what is thin. Hold to slow time and line up the cut: green parts will come off, amber ones take more than one, and red ones are armour or behind it. The dot in the middle turns green when a quick slash is enough.
- **Wire:** throw it at a monster, run a full turn round its legs, then reel to bring it down. The wire pays out freely until you reel. Throw the other end at something else to tie the two together. Hook a tree and reel to pull yourself.

## Changing things

| To change | Look in |
|---|---|
| What each wave brings | `Scripts/Game/Waves.cs` |
| Upgrades | `Scripts/Game/Charms.cs`: one line each |
| Weapon strength and speed | Constants at the top of `Hammer.cs`, `Sword.cs` in `Scripts/Weapons`, `Wire.cs` in `Scripts/Physics` |
| A monster's body, colours, health | `Assemble` in its file in `Scripts/Monsters` |
| How a monster behaves | `Think` in the same file |
| Colours of the world, sky and fog | `Scripts/Rendering/Mood.cs` |
| The outline and shading | `Resources/Shaders/Ink.shader`, `Toon.shader` |
| What the ground, flesh and plates are made of | `Scripts/Core/Substance.cs`: weight and how hard they are to cut |

To add a monster, copy `Scripts/Monsters/Tick.cs`, change the shapes, then add it to `Beast` and `Wave.Spawn` in `Waves.cs`.

Tests are in *Window > General > Test Runner*.
