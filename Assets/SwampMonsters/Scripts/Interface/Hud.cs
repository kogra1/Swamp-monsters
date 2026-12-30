using System.Collections.Generic;
using UnityEngine;

namespace SwampMonsters
{
    /// <summary>Each lesson is on the screen for so long in all, however often it comes and goes.</summary>
    public sealed class Tips
    {
        const float Long = 14f;
        readonly Dictionary<string[], float> shown = new();

        /// <returns>How clearly to show it, from 0 to 1.</returns>
        public float Show(string[] lesson, float dt)
        {
            shown.TryGetValue(lesson, out float t);
            shown[lesson] = t += dt;
            return Mathf.Clamp01((Long - t) * 2f);
        }

        public void Clear() => shown.Clear();
    }

    /// <summary>Everything drawn on top of the game: health, weapons, crosshair, wave, score, shout-outs and menus.</summary>
    public sealed class Hud
    {
        public static readonly Color32 Ink = Paint.Hex(0x1A1024), Cream = Paint.Hex(0xFFF6D8), Mustard = Paint.Hex(0xF2B632), Red = Paint.Hex(0xE4432F), Teal = Paint.Hex(0x5CE0C8), Shade = new(26, 16, 36, 190), Faint = new(255, 246, 216, 110);

        struct Shout { public string Text; public int Worth; public float Born; public float Tilt; }

        readonly Game game;
        readonly List<Shout> shouts = new();
        string title = "", under = "";
        float bannerAt = -99, bannerFor = 3f, lost, grab;
        Vector2 aside, slip;
        Collider seized;
        readonly Tips tips = new();

        public Hud(Game g) => game = g;

        public void Banner(string big, string small, float seconds = 3.2f) { title = big; under = small; bannerAt = Real.Time; bannerFor = seconds; }

        public void Call(string text, int worth)
        {
            shouts.Insert(0, new Shout { Text = text, Worth = worth, Born = Real.Time, Tilt = Random.Range(-.07f, .07f) });
            if (shouts.Count > 4) shouts.RemoveAt(4);
        }

        public void Clear() { shouts.Clear(); bannerAt = -99; tips.Clear(); }

        public void Draw(Pen p)
        {
            switch (game.Now)
            {
                case Game.Phase.Title: TitleScreen(p); return;
                case Game.Phase.Dead: Mourn(p); return;
            }
            var me = game.Me;
            if (!me) return;
            if (game.Paused) { PauseScreen(p); return; }
            Markers(p, me);
            Marks(p, me);
            Idols(p, me);
            Reticle(p, me);
            Health(p, me);
            Tools(p, me);
            WaveInfo(p);
            Points(p);
            BossBar(p);
            Shouts(p);
            BannerLine(p);
            Help(p, me);
        }

        // ---- in play ----

        void Health(Pen p, Player me)
        {
            float k = me.Health / me.MaxHealth, wide = 3.6f * me.MaxHealth;
            lost = Mathf.Max(k, Mathf.MoveTowards(lost, k, Real.Delta * .5f));
            var at = new Vector2(112, 56);
            p.Bar(at - new Vector2(8, 8), wide + 16, 50, Shade, 16);
            p.Bar(at, wide * lost, 34, Cream, 12);
            bool low = k < .3f && Mathf.Repeat(Real.Time * 2.4f, 1f) < .5f;
            p.Bar(at, wide * k, 34, low ? Mustard : Red, 12);
            for (float h = 10; h < me.MaxHealth; h += 10) p.Line(at + new Vector2(h * 3.6f, 0), at + new Vector2(h * 3.6f + 12, 34), 3, Shade);
            Heart(p, new Vector2(74, 73), 27 + (low ? 4 : 0), low ? Mustard : Red);
            p.Text(Mathf.CeilToInt(me.Health).ToString(), at + new Vector2(14, 5), 24, Cream, 0, .17f);
        }

        static void Heart(Pen p, Vector2 c, float r, Color32 col)
        {
            Vector2[] s = { new(0, -1), new(-1, .1f), new(-.95f, .62f), new(-.5f, .85f), new(0, .48f), new(.5f, .85f), new(.95f, .62f), new(1, .1f) };
            foreach (var (grow, tint) in new[] { (1.28f, Ink), (1f, col) })
                for (int i = 0; i < s.Length; i++) p.Tri(c + new Vector2(0, -.05f * r), c + s[i] * (r * grow), c + s[(i + 1) % s.Length] * (r * grow), tint);
        }

        void Tools(Pen p, Player me)
        {
            var arms = me.Arsenal;
            if (arms.Rack == null) return;
            for (int i = 0; i < 2; i++)
            {
                bool on = arms.Index == i;
                var at = new Vector2(p.Size.x - 396 + i * 112, on ? 56 : 46);
                p.Bar(at - new Vector2(6, 6), 100, 100, Ink, 14);
                p.Bar(at, 88, 88, on ? Mustard : new Color32(74, 58, 92, 235), 12);
                Icon(p, i, at + new Vector2(50, 46), on ? Ink : Cream);
                p.Text((i + 1).ToString(), at + new Vector2(10, 9), 17, on ? Ink : Faint, 0, .2f);
            }
            LeftHand(p, me);
            // The dash comes back quickly, so it only needs a sliver.
            p.Bar(new Vector2(112, 36), 160, 7, Shade, 2);
            p.Bar(new Vector2(112, 36), 160 * me.DashReady, 7, me.DashReady >= 1 ? Teal : Faint, 2);
        }

        // The drum, and round it what is left in the bottles.
        static void LeftHand(Pen p, Player me)
        {
            var line = me.Arsenal.Line;
            var gas = me.Gas;
            var c = new Vector2(p.Size.x - 104, 110);
            Color32 back = new(74, 58, 92, 255);
            p.Disc(c, 67, Ink, 30);
            p.Disc(c, 61, gas.Dry && Mathf.Repeat(Real.Time * 7f, 1f) < .5f ? Red : back, 30);
            p.Arc(c, 47, 61, 0, gas.Left, GasColor(gas));
            p.Disc(c, 48, Ink, 26);
            p.Disc(c, 43, line ? Mustard : back, 26);
            Icon(p, 2, c, line ? Ink : Cream);
            p.Poster("GAS", c + new Vector2(0, -96), 17, GasColor(gas), Ink, .5f);
            if (line) p.Poster($"{Mathf.RoundToInt(line.PaidOut)} OF {Wire.MaxLength:0}", c + new Vector2(0, 80), 19, line.Tension > 1200 ? Red : Cream, Ink, .5f);
        }

        static Color32 GasColor(Gas gas) => gas.Left < .25f ? Red : gas.Burning ? Cream : Teal;

        public static void Icon(Pen p, int kind, Vector2 c, Color32 col)
        {
            switch (kind)
            {
                case 0:
                    p.Line(c + new Vector2(-24, -28), c + new Vector2(8, 10), 9, col);
                    p.Quad(c + new Vector2(-14, 18), c + new Vector2(4, 36), c + new Vector2(32, 6), c + new Vector2(14, -12), col);
                    break;
                case 1:
                    p.Quad(c + new Vector2(-14, -10), c + new Vector2(22, 32), c + new Vector2(32, 34), c + new Vector2(-4, -20), col);
                    p.Line(c + new Vector2(-22, -4), c + new Vector2(2, -26), 8, col);
                    p.Line(c + new Vector2(-12, -16), c + new Vector2(-26, -32), 8, col);
                    break;
                case 2:
                    // A grapnel on a loop of line.
                    p.Line(c + new Vector2(0, 14), c + new Vector2(0, -26), 8, col);
                    p.Arc(c + new Vector2(0, -6), 17, 25, .27f, .73f, col);
                    p.Tri(c + new Vector2(-31, -8), c + new Vector2(-20, 14), c + new Vector2(-10, -4), col);
                    p.Tri(c + new Vector2(31, -8), c + new Vector2(20, 14), c + new Vector2(10, -4), col);
                    p.Arc(c + new Vector2(0, 24), 7, 13, 0, 1, col);
                    break;
                case 3: Heart(p, c, 26, col); break;
            }
        }

        void Reticle(Pen p, Player me)
        {
            var c = p.Size * .5f;
            var arms = me.Arsenal;
            if (arms.Rack == null) return;
            var held = arms.Held;
            var dot = Cream;
            if (held == arms.Sword)
            {
                dot = arms.Sword.Sight switch { Sword.Look.Cuts => Paint.Hex(0x8CFF9A), Sword.Look.NeedsMore => Mustard, Sword.Look.Stops => Red, _ => Cream };
                float m = arms.Sword.Meter;
                if (m < .99f || arms.Sword.Aiming) { p.Arc(c, 44, 53, .13f, .37f, Shade); p.Arc(c, 45, 52, Mathf.Lerp(.37f, .13f, m), .37f, m < .25f ? Red : Teal); }
                if (arms.Sword.Aiming) return;       // the cut guide says it all
            }
            else if (held == arms.Hammer && arms.Hammer.Raising)
            {
                float k = arms.Hammer.Charge;
                p.Arc(c, 27, 40, 0, 1, Shade);
                p.Arc(c, 29, 38, 0, k, k >= 1 ? Red : Mustard);
                if (k >= 1) p.Arc(c, 43, 47 + Mathf.PingPong(Real.Time * 20, 4), 0, 1, Red);
            }
            Claws(p, me, c);
            float left = me.Gas.Left;
            if (left < .995f || me.Hauled)
            {
                p.Arc(c, 44, 53, .39f, .61f, Shade);
                p.Arc(c, 45, 52, .5f - .11f * left, .5f + .11f * left, GasColor(me.Gas));
            }
            if (arms.Line)
            {
                float t = Mathf.Clamp01(arms.Line.Tension / 2300f);
                p.Arc(c, 44, 53, .63f, .87f, Shade);
                p.Arc(c, 45, 52, .63f, Mathf.Lerp(.63f, .87f, t), Color32.Lerp(Cream, Red, t));
            }
            p.Disc(c, 7.5f, Ink, 8, .5f);
            p.Disc(c, 4.5f, dot, 8, .5f);
            if (dot.r != Cream.r || dot.g != Cream.g)
                for (int s = -1; s <= 1; s += 2) p.Line(c + new Vector2(s * 13, 0), c + new Vector2(s * 25, 0), 4, dot);

            float hurt = Real.Time - me.HurtAt;
            if (hurt < .9f && me.HurtFrom != Vector3.zero)
            {
                var from = me.Eye.transform.InverseTransformDirection(me.HurtFrom);
                float turn = Mathf.Atan2(from.x, from.z) / (Mathf.PI * 2);
                var col = Red; col.a = (byte)(255 * (1 - hurt / .9f));
                p.Arc(c, 150, 172, turn - .06f, turn + .06f, col);
            }
        }

        // They close on what the hook would catch if the button were pressed now.
        void Claws(Pen p, Player me, Vector2 c)
        {
            var drum = me.Arsenal.Drum;
            var goal = c;
            bool on = drum.Ready && (!drum.Beside || Project(p, me, drum.Goal, out goal));
            if (!on) goal = c;
            var it = on && drum.Beside ? drum.Target : null;
            // They stay on their goal however the view turns, and glide only from one goal to the next.
            if (it != seized) slip += aside - (goal - c);
            seized = it;
            aside = goal - c;
            slip *= 1 - Maths.Damp(22f, Real.Delta);
            grab = Mathf.Lerp(grab, on ? 1 : 0, Maths.Damp(18f, Real.Delta));
            if (grab < .05f) { slip = Vector2.zero; return; }
            var claws = goal + slip;
            p.Fade = grab;
            var col = drum.Quarry ? Mustard : Teal;
            float r = Mathf.Lerp(46, 21, grab);
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.PI * 2 / 3;
                Vector2 way = new(Mathf.Sin(a), Mathf.Cos(a)), side = new(way.y, -way.x);
                p.Tri(claws + way * (r - 6), claws + way * (r + 17) + side * 11, claws + way * (r + 17) - side * 11, Ink);
                p.Tri(claws + way * r, claws + way * (r + 13) + side * 7, claws + way * (r + 13) - side * 7, col);
            }
            p.Fade = 1;
        }

        void WaveInfo(Pen p)
        {
            var w = game.Wave;
            if (w == null) return;
            float top = p.Size.y;
            p.Poster("WAVE " + game.WaveNumber, new Vector2(56, top - 80), 26, Mustard, Ink);
            p.Poster(w.Title, new Vector2(56, top - 136), 40, Cream, Ink, 0, .17f, 0, .5f);
            int left = game.Remaining;
            for (int i = 0; i < Mathf.Min(left, 24); i++) p.Disc(new Vector2(66 + i * 23, top - 164), 9, Ink, 4);
            for (int i = 0; i < Mathf.Min(left, 24); i++) p.Disc(new Vector2(66 + i * 23, top - 164), 6, Red, 4);
        }

        void Points(Pen p)
        {
            var s = game.Score;
            float right = p.Size.x - 56, top = p.Size.y;
            p.Poster(s.Points.ToString(), new Vector2(right, top - 96), 46, Cream, Ink, 1);
            if (s.Multiplier <= 1) return;
            p.Poster(s.Multiplier + "X", new Vector2(right, top - 154), 36, Mustard, Ink, 1, .19f, .05f);
            p.Bar(new Vector2(right - 190, top - 144), 120, 9, Shade, 3);
            p.Bar(new Vector2(right - 190, top - 144), 120 * Mathf.Clamp01(s.Heat), 9, Mustard, 3);
        }

        void BossBar(Pen p)
        {
            Creature boss = null;
            foreach (var c in Creature.All) if (c.Worth >= 1000) boss = c;
            if (!boss) return;
            float w = Mathf.Min(760, p.Size.x - 1040), x = (p.Size.x - w) * .5f, top = p.Size.y;    // clear of the wave on the left
            p.Poster(boss.Title, new Vector2(p.Size.x * .5f, top - 70), 28, Cream, Ink, .5f, .17f, 0, .4f);
            p.Bar(new Vector2(x - 7, top - 114), w + 14, 34, Ink, 12);
            p.Bar(new Vector2(x, top - 107), w * Mathf.Clamp01(boss.Vitality / boss.MaxVitality), 20, boss is Grandfather { Down: true } or Titan { Reels: true } ? Mustard : Red, 7);
            if (boss is not Titan t) return;
            // One stretch of it for every neck it has left to lose.
            for (int i = 1; i < t.LivesAtFirst; i++) p.Line(new Vector2(x + w * i / t.LivesAtFirst, top - 109), new Vector2(x + w * i / t.LivesAtFirst + 7, top - 85), 6, Ink);
        }

        void Shouts(Pen p)
        {
            float y = p.Size.y * .5f + 150;
            for (int i = 0; i < shouts.Count; i++)
            {
                var s = shouts[i];
                float age = Real.Time - s.Born;
                if (age > 1.5f) { shouts.RemoveAt(i--); continue; }
                float pop = 1f + .7f * Mathf.Exp(-age * 14f) * Mathf.Cos(age * 30f), size = (i == 0 ? 50 : 30) * pop;
                p.Fade = Mathf.Clamp01((1.5f - age) * 4f);
                p.Poster(s.Text, new Vector2(p.Size.x * .5f, y), size, i == 0 ? Mustard : Cream, Ink, .5f, .19f, s.Tilt, 1);
                if (s.Worth > 0) p.Poster("+" + s.Worth, new Vector2(p.Size.x * .5f + Letters.Measure(s.Text, size) * .5f + 24, y - 6), size * .5f, Teal, Ink);
                y += i == 0 ? 78 : 50;
            }
            p.Fade = 1;
        }

        void BannerLine(Pen p)
        {
            float t = Real.Time - bannerAt;
            if (t > bannerFor || t < 0) return;
            float come = 1f - Mathf.Pow(1f - Mathf.Clamp01(t * 4f), 3f), go = Mathf.Pow(Mathf.Clamp01((t - bannerFor + .3f) / .3f), 2f);
            float x = p.Size.x * .5f + (come - 1f) * p.Size.x + go * p.Size.x, y = p.Size.y * .66f;
            float most = p.Size.x - 330, big = 96 * Mathf.Min(1, most / Letters.Measure(title, 96)), small = 28 * Mathf.Min(1, most / Mathf.Max(1, Letters.Measure(under, 28)));
            float w = Mathf.Max(Letters.Measure(title, big), Letters.Measure(under, small)) + 260;
            p.Bar(new Vector2(x - w * .5f - 34, y - 94), w, 230, Mustard, 46);
            p.Bar(new Vector2(x - w * .5f, y - 86), w - 16, 214, Ink, 46);
            p.Poster(title, new Vector2(x, y), big, Cream, Paint.Hex(0x7A2E48), .5f, .18f, .015f, 1);
            p.Text(under, new Vector2(x, y - 62), small, Mustard, .5f, .16f);
        }

        static readonly string[][] Lessons =
        {
            new[] { "CLICK", "SWEEP", "HOLD", "SLAM", "HOLD RIGHT", "WIRE", "F", "KICK" },
            new[] { "CLICK", "SLASH", "HOLD", "AIM A CUT", "WHEEL", "TURN THE BLADE", "HOLD RIGHT", "WIRE" },
            new[] { "HOLD RIGHT", "REEL IN", "E", "TIE THE OTHER END" },
            new[] { "RUN", "ROUND ITS LEGS", "HOLD RIGHT", "REEL IN", "E", "TIE THE OTHER END" },
            new[] { "SHIFT", "BURN GAS", "LET GO", "FLY ON", "SPACE", "JUMP OFF" },
            new[] { "SPACE", "STRUGGLE", "CLICK", "HIT THE HAND" },
        };

        /// <summary>Everything written here that is not made up along the way.</summary>
        public static IEnumerable<string> Says { get { foreach (var l in Lessons) foreach (var s in l) yield return s; foreach (var s in Keys) yield return s; foreach (var s in Does) yield return s; } }

        /// <summary>What can be done with what is in the player's hands, in pairs: the button, then what it does.</summary>
        public static string[] Lesson(Arsenal arms)
        {
            var line = arms.Line;
            if (!line || !line.Latched) return Lessons[arms.Index];
            return Lessons[line.Grapple ? 4 : line.Caught is Legged and not Tick ? 3 : 2];
        }

        void Help(Pen p, Player me)
        {
            if (me.Arsenal.Rack == null) return;
            if (me.Holder)
            {
                // Nobody has time to look that up.
                float k = Mathf.Clamp01(me.Wriggled), shiver = Mathf.Sin(Real.Time * 40f) * 4f * k;
                var at = new Vector2(p.Size.x * .5f - 190 + shiver, 216);
                p.Bar(at - new Vector2(7, 7), 394, 44, Ink, 14);
                p.Bar(at, 380, 30, new Color32(74, 58, 92, 255), 10);
                if (k > .01f) p.Bar(at, 380 * k, 30, k > .7f ? Teal : Mustard, 10);
                Row(p, Lessons[5]);
                return;
            }
            if (game.WaveNumber > 3) return;
            var l = Lesson(me.Arsenal);
            p.Fade = tips.Show(l, Real.Delta);
            if (p.Fade > 0) Row(p, l);
            p.Fade = 1;
        }

        static void Row(Pen p, string[] l)
        {
            float w = 0;
            for (int i = 0; i < l.Length; i++) w += Letters.Measure(l[i], 20) + (i % 2 == 0 ? 36 : 44);
            float x = (p.Size.x - w) * .5f;
            for (int i = 0; i < l.Length; i++)
            {
                float wide = Letters.Measure(l[i], 20);
                if (i % 2 == 0) { p.Bar(new Vector2(x - 4, 146), wide + 20, 36, Mustard, 6); p.Text(l[i], new Vector2(x + 8, 154), 20, Ink, 0, .17f); x += wide + 36; }
                else { p.Poster(l[i], new Vector2(x, 154), 20, Cream, Ink); x += wide + 44; }
            }
        }

        static bool Project(Pen p, Player me, Vector3 world, out Vector2 at)
        {
            var v = me.Eye.WorldToViewportPoint(world);
            at = new Vector2(v.x * p.Size.x, v.y * p.Size.y);
            return v.z > .1f;
        }

        /// <summary>Where a neck wants cutting, or cracking first.</summary>
        public struct Mark { public Vector3 At; public bool Bone; public float Far; }
        const float MarkedWithin = 52f;

        /// <summary>The backs of the necks that can be seen from here.</summary>
        public static IEnumerable<Mark> Napes(Player me)
        {
            var eye = me.Eye.transform.position;
            foreach (var c in Creature.All)
            {
                if (c is not Titan t || !t.Nape || t.Nape.Owner != t) continue;
                var at = t.Nape.Centre;
                float far = (at - eye).magnitude;
                bool bone = t.Collar && t.Collar.Owner == t;
                if (far > MarkedWithin) continue;
                if (Physics.Linecast(eye, at, out var hit, Layers.WorldMask | Layers.MonsterMask, QueryTriggerInteraction.Ignore) && hit.collider != t.Nape.Shell && !(bone && hit.collider == t.Collar.Shell)) continue;
                yield return new Mark { At = at, Bone = bone, Far = far };
            }
        }

        // Four corners closing in on it, and the thing to do it with.
        static void Marks(Pen p, Player me)
        {
            foreach (var m in Napes(me))
            {
                if (!Project(p, me, m.At, out var at) || at.x < 64 || at.x > p.Size.x - 64 || at.y < 64 || at.y > p.Size.y - 136) continue;
                float near = Mathf.InverseLerp(MarkedWithin, 6f, m.Far), r = Mathf.Lerp(15, 40, near) + 3f * Mathf.Sin(Real.Time * 7f);
                p.Fade = Mathf.Clamp01((MarkedWithin - m.Far) / 8f);
                var col = m.Bone ? Cream : Red;
                for (int i = 0; i < 4; i++)
                {
                    float a = (i + .5f) * Mathf.PI * .5f;
                    Vector2 way = new(Mathf.Sin(a), Mathf.Cos(a)), side = new(way.y, -way.x);
                    p.Tri(at + way * (r - 5), at + way * (r + 17) + side * 12, at + way * (r + 17) - side * 12, Ink);
                    p.Tri(at + way * r, at + way * (r + 13) + side * 8, at + way * (r + 13) - side * 8, col);
                }
                if (near > .35f) Icon(p, m.Bone ? 0 : 1, at + new Vector2(0, r + 52), col);
            }
            p.Fade = 1;
        }

        // The last few monsters get a pointer, so a wave never ends in a search. Giants get one from the start: they come a long way.
        void Markers(Pen p, Player me)
        {
            bool giants = game.Level == Level.Titans;
            if (game.Now != Game.Phase.Fight || (game.Remaining > 3 && !giants)) return;
            foreach (var c in Creature.All)
            {
                if (c is Titan t) { if (!Fills(me, t)) Pointer(p, me, c.Position + Vector3.up * (t.Height * .62f), Red, 0); }
                else if (c.Core) Pointer(p, me, c.Position + Vector3.up * 1.2f, Red);
            }
        }

        /// <summary>Whether a giant is near enough and in plain enough view to need no pointing at.</summary>
        public static bool Fills(Player me, Titan t)
        {
            if ((t.Position - me.Position).magnitude > 40f) return false;
            foreach (var at in new[] { t.Position, t.Chest.Centre, t.Head ? t.Head.Centre : t.Neck.Centre })
                if (me.Eye.WorldToViewportPoint(at) is { z: > .1f, x: > .06f and < .94f, y: > .06f and < .94f }) return true;
            return false;
        }

        /// <summary>An arrow over something, or at the edge of the screen on the side it is on. Not when it is in plain view close by.</summary>
        static void Pointer(Pen p, Player me, Vector3 to, Color32 col, float plain = 13f)
        {
            bool ahead = Project(p, me, to, out var at);
            Vector2 mid = p.Size * .5f, off = at - mid;
            if (!ahead) off = -off;
            bool inside = ahead && Mathf.Abs(off.x) < mid.x - 60 && Mathf.Abs(off.y) < mid.y - 60;
            if (inside && (to - me.Position).magnitude < plain) return;
            Vector2 way = Vector2.down;
            if (!inside) { off = off.normalized * Mathf.Min((mid.x - 80) / Mathf.Max(.01f, Mathf.Abs(off.normalized.x)), (mid.y - 200) / Mathf.Max(.01f, Mathf.Abs(off.normalized.y))); at = mid + off; way = off.normalized; }
            var side = new Vector2(-way.y, way.x);
            p.Tri(at + way * 25, at - way * 13 + side * 23, at - way * 13 - side * 23, Ink);
            p.Tri(at + way * 16, at - way * 8 + side * 14, at - way * 8 - side * 14, col);
        }

        void Idols(Pen p, Player me)
        {
            foreach (var i in game.Idols)
            {
                if (!i || !Project(p, me, i.Top, out var at)) continue;
                float d = (i.Top - me.Eye.transform.position).magnitude, near = Mathf.Clamp01((16f - d) / 6f), size = Mathf.Lerp(20, 32, Mathf.Clamp01(1f - (d - 2.5f) / 8f));
                if (near <= 0) continue;
                p.Fade = near;
                var col = Charm.Colors[(int)i.Charm.Branch];
                float room = Mathf.Max(Letters.Measure(i.Charm.Name, size), d < 7f ? Letters.Measure(i.Charm.Line, 17) : 0) * .5f + 30;
                if (at.x > -room && at.x < p.Size.x + room) at.x = Mathf.Clamp(at.x, room, p.Size.x - room);
                Icon(p, (int)i.Charm.Branch, at + new Vector2(0, 118), col);
                p.Poster(i.Charm.Name, at + new Vector2(0, 46), size, col, Ink, .5f, .18f, 0, .6f);
                if (d < 7f) p.Poster(i.Charm.Line, at + new Vector2(0, 16), 17, Cream, Ink, .5f);
            }
            p.Fade = 1;
            if (game.Idols.Count == 0) return;
            p.Poster("BREAK ONE", new Vector2(p.Size.x * .5f, 214), 34, Cream, Ink, .5f, .18f, 0, 1);
            // They stand by the fire, and there are trees in between.
            if (me.Position.Flat().magnitude > 15f) Pointer(p, me, Vector3.up * (Terra.Height(0, 0) + 3f), Teal);
        }

        // ---- screens ----

        static readonly string[] Keys = { "MOUSE", "HOLD", "RIGHT MOUSE", "SHIFT", "E", "SPACE", "CTRL", "F", "1 2", "ESC" };
        static readonly string[] Does = { "ATTACK", "CHARGED ATTACK", "WIRE, HOLD TO REEL", "RUN, IN THE AIR: GAS", "THROW THE OTHER END", "JUMP", "DASH", "KICK", "HAMMER, SWORD", "PAUSE" };

        static void ControlsList(Pen p, Vector2 at)
        {
            for (int i = 0; i < Keys.Length; i++)
            {
                float y = at.y - i * 40;
                float w = Letters.Measure(Keys[i], 19);
                p.Bar(new Vector2(at.x - w - 24, y - 8), w + 22, 35, Mustard, 6);
                p.Text(Keys[i], new Vector2(at.x - w - 10, y), 19, Ink, 0, .17f);
                p.Poster(Does[i], new Vector2(at.x + 26, y), 19, Cream, Ink);
            }
        }

        static void Logo(Pen p, Vector2 at, float k)
        {
            float sway = Mathf.Sin(Real.Time * .9f) * .008f;
            p.Poster("SWAMP", at, 190 * k, Mustard, Ink, 0, .2f, .035f + sway, 1);
            p.Poster("MONSTERS", at + new Vector2(6, -150) * k, 118 * k, Cream, Ink, 0, .2f, .02f - sway, 1);
        }

        static readonly (Level, string)[] Places = { (Level.Swamp, "BEST"), (Level.Titans, "TITANS") };

        void TitleScreen(Pen p)
        {
            Logo(p, new Vector2(120, 772), .94f);
            game.Menu?.Draw(p);
            ControlsList(p, new Vector2(p.Size.x - 420, 470));
            float y = p.Size.y - 86;
            foreach (var (where, name) in Places)
            {
                var (points, wave) = game.Record(where);
                if (points <= 0) continue;
                p.Poster($"{name} {points}   WAVE {wave}", new Vector2(p.Size.x - 60, y), 28, Cream, Ink, 1);
                y -= 46;
            }
        }

        void PauseScreen(Pen p)
        {
            p.Quad(Vector2.zero, new Vector2(0, p.Size.y), p.Size, new Vector2(p.Size.x, 0), new Color32(26, 16, 36, 175));
            p.Poster("PAUSED", new Vector2(120, 780), 120, Mustard, Ink, 0, .2f, .03f, 1);
            game.Menu?.Draw(p);
            ControlsList(p, new Vector2(p.Size.x - 420, 700));
        }

        public static string Named(string by) => by switch { "STEAM" => "HOT STEAM", "STEEPLEJACK" => "THE STEEPLEJACK", "BLAST" => "AN EXPLOSION", "TREMOR" => "A VERY LARGE FOOT", "SULPHUR" => "MOLTEN SULPHUR", "GRANDFATHER" => by, _ => "A " + by };

        void Mourn(Pen p)
        {
            float t = Real.Time - game.Since;
            if (t < 1f) return;
            p.Fade = Mathf.Clamp01((t - 1f) * 2f);
            p.Quad(Vector2.zero, new Vector2(0, p.Size.y), p.Size, new Vector2(p.Size.x, 0), new Color32(26, 16, 36, 150));
            bool giants = game.Level == Level.Titans;
            p.Poster(game.Eaten ? "DOWN IN ONE" : giants ? "THE TOWN IS THEIRS" : "THE BOG KEEPS YOU", new Vector2(120, 800), 92, Mustard, Ink, 0, .2f, .02f, 1);
            p.Text((game.Eaten ? "EATEN BY " : giants ? "ENDED BY " : "SENT THERE BY ") + Named(game.Killer), new Vector2(128, 748), 26, Cream);
            var s = game.Score;
            Row(0, "SCORE", s.Points.ToString(), s.Points >= game.Best && s.Points > 0);
            Row(1, "WAVE", game.WaveNumber.ToString(), false);
            Row(2, giants ? "GIANTS" : "MONSTERS", s.Kills.ToString(), false);
            if (s.BestTrick.Length > 0) Row(3, "BEST TRICK", s.BestTrick, false);
            game.Menu?.Draw(p);
            p.Fade = 1;

            void Row(int i, string name, string value, bool record)
            {
                var at = new Vector2(128, 670 - i * 52);
                p.Text(name, at, 24, Faint);
                p.Text(value, at + new Vector2(270, -4), 34, record ? Mustard : Cream, 0, .17f);
                if (record) p.Text("NEW BEST", at + new Vector2(300 + Letters.Measure(value, 34), 0), 24, Mustard);
            }
        }
    }
}
