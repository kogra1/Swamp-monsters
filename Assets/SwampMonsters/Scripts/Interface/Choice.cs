using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SwampMonsters
{
    /// <summary>The cards that come up with every new level. The world stands still until one is taken.</summary>
    public sealed class Choice
    {
        const float Wide = 440f, Tall = 430f, Gap = 40f;
        /// <summary>For this long nothing can be taken, so that a click meant for a monster does not land on a card.</summary>
        const float Pause = .45f;

        public readonly List<Charm> Cards;
        readonly Func<Charm, int> had;
        readonly Action<Charm> taken;
        readonly string title, under;
        readonly float born = Real.Time;
        int index;
        Vector2 lastMouse, size = new(1920, 1080);

        public Choice(List<Charm> cards, string title, string under, Func<Charm, int> had, Action<Charm> taken) { Cards = cards; this.title = title; this.under = under; this.had = had; this.taken = taken; index = cards.Count / 2; }

        public void Take(int i) => taken(Cards[i]);

        Vector2 At(int i) => new((size.x - Cards.Count * Wide - (Cards.Count - 1) * Gap) * .5f + i * (Wide + Gap), size.y * .5f - Tall * .5f - 30f);

        public void Update(Sheet sheet)
        {
            var keys = Keyboard.current; var pad = Gamepad.current; var mouse = Mouse.current;
            bool ready = Real.Time - born > Pause;
            int move = 0, now = -1;
            if (keys != null)
            {
                if (keys.rightArrowKey.wasPressedThisFrame || keys.dKey.wasPressedThisFrame) move++;
                if (keys.leftArrowKey.wasPressedThisFrame || keys.aKey.wasPressedThisFrame) move--;
                if (keys.enterKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame) now = index;
                if (keys.digit1Key.wasPressedThisFrame) now = 0;
                if (keys.digit2Key.wasPressedThisFrame) now = 1;
                if (keys.digit3Key.wasPressedThisFrame) now = 2;
            }
            if (pad != null)
            {
                if (pad.dpad.right.wasPressedThisFrame || pad.leftStick.right.wasPressedThisFrame) move++;
                if (pad.dpad.left.wasPressedThisFrame || pad.leftStick.left.wasPressedThisFrame) move--;
                if (pad.buttonSouth.wasPressedThisFrame) now = index;
            }
            if (move != 0) { index = (index + move + Cards.Count) % Cards.Count; Sfx.Play(Sound.Tick, Ear, .4f); }
            if (mouse != null)
            {
                var p = sheet.Locate(mouse.position.ReadValue());
                int over = -1;
                for (int i = 0; i < Cards.Count; i++) { var d = p - At(i); if (d.x > 0 && d.x < Wide && d.y > 0 && d.y < Tall) over = i; }
                if (over >= 0 && over != index && (p - lastMouse).sqrMagnitude > 1f) { index = over; Sfx.Play(Sound.Tick, Ear, .3f, 1.2f); }
                lastMouse = p;
                if (over >= 0 && mouse.leftButton.wasPressedThisFrame) now = over;
            }
            if (ready && now >= 0 && now < Cards.Count) Take(now);
        }

        static Vector3 Ear => Player.Current ? Player.Current.Eye.transform.position : Vector3.zero;

        public void Draw(Pen p)
        {
            size = p.Size;
            float age = Real.Time - born, come = 1f - Mathf.Pow(1f - Mathf.Clamp01(age * 4f), 3f);
            p.Quad(Vector2.zero, new Vector2(0, p.Size.y), p.Size, new Vector2(p.Size.x, 0), new Color32(26, 16, 36, (byte)(170 * come)));
            p.Fade = come;
            p.Poster(title, new Vector2(p.Size.x * .5f, At(0).y + Tall + 84), 76, Hud.Mustard, Hud.Ink, .5f, .2f, .02f, 1);
            p.Text(under, new Vector2(p.Size.x * .5f, At(0).y + Tall + 40), 26, Hud.Cream, .5f);
            for (int i = 0; i < Cards.Count; i++)
            {
                var c = Cards[i];
                bool on = i == index;
                var col = Charm.Colors[(int)c.Branch];
                var at = At(i) + new Vector2(0, (on ? 12 : 0) - (1f - come) * 60f);
                float mid = at.x + Wide * .5f;
                p.Bar(at - new Vector2(9, 9), Wide + 18, Tall + 18, on ? Hud.Mustard : Hud.Ink);
                p.Bar(at, Wide, Tall, new Color32(58, 42, 76, 255));
                p.Bar(at + new Vector2(0, Tall - 12), Wide, 12, col);
                p.Disc(new Vector2(mid, at.y + Tall - 104), 62, Hud.Ink, 24);
                var middle = new Vector2(mid, at.y + Tall - 104);
                if (c.Shows is { } tool) Hud.Icon(p, tool, middle, col); else Hud.Icon(p, (int)c.Branch, middle, col);
                p.Poster(c.Name, new Vector2(mid, at.y + 208), 40 * Mathf.Min(1, (Wide - 50) / Letters.Measure(c.Name, 40)), Hud.Cream, Hud.Ink, .5f, .18f);
                float y = at.y + 158;
                foreach (var line in Wrap(c.Line, 22, Wide - 60)) { p.Text(line, new Vector2(mid, y), 22, col, .5f, .16f); y -= 34; }
                // How many of these there are to be had, and how many you have.
                if (c.Branch != Branch.Weapon) for (int k = 0; k < c.Most; k++) p.Disc(new Vector2(mid + (k - (c.Most - 1) * .5f) * 30, at.y + 34), 9, k < had(c) ? col : k == had(c) && on ? Hud.Cream : Hud.Ink, 10);
                p.Text((i + 1).ToString(), at + new Vector2(18, Tall - 48), 24, Hud.Faint);
            }
            p.Fade = 1;
        }

        public static List<string> Wrap(string text, float height, float wide)
        {
            var lines = new List<string>();
            string now = "";
            foreach (var word in text.Split(' '))
            {
                string longer = now.Length == 0 ? word : now + " " + word;
                if (now.Length > 0 && Letters.Measure(longer, height) > wide) { lines.Add(now); now = word; } else now = longer;
            }
            lines.Add(now);
            return lines;
        }
    }
}
