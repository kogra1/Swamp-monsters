using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SwampMonsters
{
    /// <summary>A column of choices and sliders for mouse, keyboard or gamepad.</summary>
    public sealed class Menu
    {
        public sealed class Item
        {
            public string Label;
            /// <summary>A few words beside it while it is the one picked.</summary>
            public string Note;
            public Action Pick;
            /// <summary>Set both for a slider from 0 to 1.</summary>
            public Func<float> Get;
            public Action<float> Set;
        }

        const float Step = 66f, Tall = 34f, SliderX = 330f, SliderWide = 260f;
        public readonly List<Item> Items = new();
        public Vector2 At = new(130, 560);
        int index;
        Vector2 lastMouse;

        public Menu Add(string label, Action pick, string note = null) { Items.Add(new Item { Label = label, Pick = pick, Note = note }); return this; }
        public Menu Add(string label, Func<float> get, Action<float> set) { Items.Add(new Item { Label = label, Get = get, Set = set }); return this; }

        float Y(int i) => At.y - i * Step;

        public void Update(Sheet sheet)
        {
            var keys = Keyboard.current;
            var pad = Gamepad.current;
            var mouse = Mouse.current;
            int move = 0; float slide = 0; bool pick = false;
            if (keys != null)
            {
                if (keys.downArrowKey.wasPressedThisFrame || keys.sKey.wasPressedThisFrame) move++;
                if (keys.upArrowKey.wasPressedThisFrame || keys.wKey.wasPressedThisFrame) move--;
                if (keys.rightArrowKey.wasPressedThisFrame || keys.dKey.wasPressedThisFrame) slide += .1f;
                if (keys.leftArrowKey.wasPressedThisFrame || keys.aKey.wasPressedThisFrame) slide -= .1f;
                pick |= keys.enterKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame;
            }
            if (pad != null)
            {
                if (pad.dpad.down.wasPressedThisFrame || pad.leftStick.down.wasPressedThisFrame) move++;
                if (pad.dpad.up.wasPressedThisFrame || pad.leftStick.up.wasPressedThisFrame) move--;
                if (pad.dpad.right.wasPressedThisFrame) slide += .1f;
                if (pad.dpad.left.wasPressedThisFrame) slide -= .1f;
                pick |= pad.buttonSouth.wasPressedThisFrame;
            }
            if (move != 0) { index = (index + move + Items.Count) % Items.Count; Sfx.Play(Sound.Tick, Ear, .4f); }
            if (mouse != null)
            {
                var p = sheet.Locate(mouse.position.ReadValue());
                int over = -1;
                for (int i = 0; i < Items.Count; i++) if (p.x > At.x - 40 && p.x < At.x + 660 && p.y > Y(i) - 14 && p.y < Y(i) + Tall + 18) over = i;
                if (over >= 0 && (p - lastMouse).sqrMagnitude > 1f && over != index) { index = over; Sfx.Play(Sound.Tick, Ear, .3f, 1.2f); }
                lastMouse = p;
                if (over >= 0)
                {
                    var it = Items[over];
                    if (it.Set != null && mouse.leftButton.isPressed) { it.Set(Mathf.Clamp01((p.x - At.x - SliderX) / SliderWide)); return; }
                    if (mouse.leftButton.wasPressedThisFrame) { index = over; pick = true; }
                }
            }
            var now = Items[index];
            if (now.Set != null) { if (slide != 0) { now.Set(Mathf.Clamp01(now.Get() + slide)); Sfx.Play(Sound.Tick, Ear, .4f, 1.1f); } return; }
            if (pick) { Sfx.Play(Sound.Latch, Ear, .6f); now.Pick(); }
        }

        static Vector3 Ear => Player.Current ? Player.Current.Eye.transform.position : Vector3.zero;

        public void Draw(Pen p)
        {
            for (int i = 0; i < Items.Count; i++)
            {
                var it = Items[i];
                bool on = i == index;
                var at = new Vector2(At.x + (on ? 16 : 0), Y(i));
                if (on) p.Bar(at - new Vector2(34, 15), Letters.Measure(it.Label, Tall) + 74, Tall + 30, Hud.Mustard, 12);
                p.Text(it.Label, at, Tall, on ? Hud.Ink : Hud.Cream, 0, .17f);
                if (on && it.Note != null) p.Poster(it.Note, at + new Vector2(Letters.Measure(it.Label, Tall) + 66, 6), 21, Hud.Cream, Hud.Ink);
                if (it.Get == null) continue;
                var bar = new Vector2(At.x + SliderX, Y(i) + 6);
                p.Bar(bar, SliderWide, 20, Hud.Shade, 6);
                p.Bar(bar, SliderWide * it.Get(), 20, on ? Hud.Mustard : Hud.Cream, 6);
            }
        }
    }
}
