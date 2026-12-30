using System;
using System.Collections.Generic;
using UnityEngine;

namespace SwampMonsters
{
    /// <summary>
    /// The old trees: clear trunks as thick as a hut, fins for roots, boughs big enough to run along, and shelves of fungus
    /// that glow underneath, so that from below you can see where there is something to land on.
    /// </summary>
    public static class Giants
    {
        static readonly Color32 Bark = Paint.Hex(0x8F625C), BarkDark = Paint.Hex(0x573B52), Moss = Paint.Hex(0x7E8F3A);

        static float R(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);
        static Vector3 Way(float a) => new(Mathf.Cos(a), 0, Mathf.Sin(a));
        static Func<Vector3, Vector3, Color32> BarkPaint(Color32 c) => (n, p) => Paint.Vary(n.y > .5f ? Moss : p.y < 1.6f ? BarkDark : c, p, .1f);

        // The trunk at these shares of its height, and how thick it is there.
        static readonly float[] Share = { 0, .06f, .2f, .42f, .64f, .84f, 1f }, Thick = { 1.7f, 1.18f, 1f, .87f, .7f, .48f, .26f };

        /// <param name="keep">How high up somebody has built round the trunk, or 0. Nothing grows just above or below that.</param>
        /// <param name="reach">The longest a bough may be.</param>
        public static Stamp Grow(int seed, Color32 top, Color32 under, Color32 cap, Color32 glow, float keep, float reach)
        {
            var r = new System.Random(seed);
            var s = new Stamp();
            float height = R(r, 26f, 33f), girth = R(r, 1.5f, 1.85f);
            var lean = Way(R(r, 0, 6.283f)) * R(r, .3f, 1.5f);
            for (int i = 0; i < Share.Length; i++)
            {
                float t = Share[i];
                s.Trunk.Add((new Vector3(lean.x * t * t, i == 0 ? -1.4f : height * t, lean.z * t * t) + (i > 1 ? Way(R(r, 0, 6.283f)) * .3f : Vector3.zero), girth * Thick[i]));
            }
            for (int i = 0; i + 1 < s.Trunk.Count; i++)
            {
                var (a, ra) = s.Trunk[i];
                var (b, rb) = s.Trunk[i + 1];
                s.Wood.Add(Flora.Beam(a, b, ra, rb, 9, BarkPaint(Bark), i * .35f));
                s.Solid(a, b, Mathf.Lerp(ra, rb, .5f) * .96f);
            }
            Roots(s, r, girth);

            bool Clear(float y, float below, float above) => keep <= 0 || y < keep - below || y > keep + above;
            var boughs = new List<(float y, float a)>();
            float spin = R(r, 0, 6.283f);
            int count = r.Next(6, 8);
            for (int i = 0; i < count; i++)
            {
                float y = height * Mathf.Lerp(.34f, .9f, i / (count - 1f)) + R(r, -.7f, .7f);
                if (!Clear(y, 1.8f, 5.5f)) y = keep + 5.5f + i * .8f;
                float a = spin + i * 2.4f + R(r, -.25f, .25f);
                boughs.Add((y, a));
                Bough(s, r, y, a, Mathf.Min(reach, Mathf.Lerp(9f, 5f, y / height) * R(r, .85f, 1.1f)), girth, top, under);
            }
            var crest = s.Trunk[^1].at;
            Flora.Canopy(s, r, crest + Vector3.up * .4f, R(r, 3.8f, 4.8f), top, under);
            for (int i = 0; i < 2; i++) Flora.Canopy(s, r, crest + Way(spin + i * 3.1f + .8f) * R(r, 2f, 3f) - Vector3.up * R(r, .8f, 2f), R(r, 2.8f, 3.6f), top, under);

            // Shelves climb the trunk in a spiral, each on the side where nothing is in the way overhead.
            float turn = R(r, 0, 6.283f), up = R(r, 4.5f, 5.6f);
            while (up < height * .74f)
            {
                if (Clear(up, 3.2f, 3f))
                {
                    float best = 0, room = -1;
                    for (int k = 0; k < 9; k++)
                    {
                        float a = turn + 2.2f + (k - 4) * .3f, free = 9f;
                        foreach (var (y, at) in boughs) if (y > up - 1.4f && y < up + 2.8f) free = Mathf.Min(free, Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, at * Mathf.Rad2Deg)) * Mathf.Deg2Rad);
                        free -= Mathf.Abs(k - 4) * .02f;
                        if (free > room) { room = free; best = a; }
                    }
                    turn = best;
                    if (room > 1.35f) Shelf(s, r, up, turn, R(r, 2.1f, 2.7f), cap, glow);
                }
                up += R(r, 4.2f, 5.4f);
            }
            return s;
        }

        // Fins, high against the trunk and running out low along the ground.
        static void Roots(Stamp s, System.Random r, float girth)
        {
            int count = r.Next(5, 7);
            float spin = R(r, 0, 6.283f);
            for (int i = 0; i < count; i++)
            {
                var way = Way(spin + i * 6.283f / count + R(r, -.2f, .2f));
                var side = new Vector3(-way.z, 0, way.x);
                float far = girth * R(r, 1.9f, 2.4f), high = R(r, 2.8f, 4.6f);
                Vector3 neck = way * girth * .7f + Vector3.up * high, knee = way * Mathf.Lerp(girth, far, .42f) + Vector3.up * high * .36f, tip = way * far - Vector3.up * .5f;
                s.Wood.Add(Fin(way * girth * .5f, neck, knee, side, .2f, .27f));
                s.Wood.Add(Fin(way * girth * .5f, knee, tip, side, .27f, .13f));
                s.Solid(neck - way * .15f, knee - Vector3.up * .2f, .24f);
                s.Solid(knee - Vector3.up * .2f, tip, .22f);
            }
            static ConvexPoly Fin(Vector3 foot, Vector3 a, Vector3 b, Vector3 side, float wa, float wb)
            {
                Vector3 low = Vector3.down * .9f, fa = new(a.x, -.9f, a.z), fb = new(b.x, -.9f, b.z);
                return Hull.FromPoints(new List<Vector3> { a - side * wa, a + side * wa, b - side * wb, b + side * wb, fa - side * (wa + .12f), fa + side * (wa + .12f), fb - side * (wb + .1f), fb + side * (wb + .1f), foot + low }, BarkPaint(BarkDark));
            }
        }

        static void Bough(Stamp s, System.Random r, float y, float a, float length, float girth, Color32 top, Color32 under)
        {
            var (from, trunk) = s.TrunkAt(y);
            float r0 = Mathf.Min(trunk * .55f, girth * .3f), bend = R(r, -.45f, .45f);
            var mid = from + Way(a) * (trunk * .6f + length * .5f) + Vector3.up * length * R(r, .06f, .16f);
            var tip = mid + Way(a + bend) * (length * .5f) + Vector3.up * length * R(r, .08f, .26f);
            s.Wood.Add(Flora.Beam(from, mid, r0, r0 * .72f, 6, BarkPaint(Bark), a));
            s.Wood.Add(Flora.Beam(mid, tip, r0 * .72f, r0 * .3f, 6, BarkPaint(Bark), a + 1));
            s.Solid(from, mid, r0 * .8f);
            s.Solid(mid, tip, r0 * .48f);
            Flora.Canopy(s, r, tip + Vector3.up * .5f, R(r, 2.5f, 3.6f), top, under);
            if (length > 5.5f) Flora.Canopy(s, r, mid + Way(a + 1.6f * Mathf.Sign(bend)) * R(r, .8f, 1.6f) + Vector3.up * R(r, .7f, 1.3f), R(r, 1.7f, 2.3f), top, under);
            // Moss hanging off the underside, long enough to see the wind in.
            for (int i = r.Next(2, 5); i > 0; i--) Flora.Beard(s, r, Vector3.Lerp(from, tip, R(r, .3f, .95f)) - Vector3.up * r0 * .4f, R(r, 1.6f, 4.6f), R(r, .1f, .2f), under);
        }

        static void Shelf(Stamp s, System.Random r, float y, float a, float size, Color32 cap, Color32 glow)
        {
            var (at, trunk) = s.TrunkAt(y);
            var way = Way(a);
            var centre = at + way * (trunk + size * .45f);
            centre.y = y;
            var neck = at + way * (trunk * .8f);
            Color32 rim = Paint.Hex(0xF3DDB0);
            var shape = Hull.FromPoints(Shapes.Loft(10, new Ring(new Vector3(neck.x, y - size * .42f, neck.z), size * .3f, size * .3f), new Ring(centre - Vector3.up * .26f, size * .97f, size * .97f, a), new Ring(centre - Vector3.up * .08f, size, size, a), new Ring(centre, size * .9f, size * .9f, a)),
                (n, p) => n.y > .8f ? Paint.Vary(cap, p, .06f) : n.y < -.15f ? glow : Paint.Vary(rim, p, .06f));
            s.Wood.Add(shape);
            s.Ledges.Add((shape, new SwampWorld.Deck { At = centre, Radius = size * .92f }));
            // A few small ones round it, only for looks.
            for (int i = r.Next(2, 4); i > 0; i--)
            {
                float b = a + R(r, -1.1f, 1.1f), high = y + R(r, -2.1f, -.7f), little = R(r, .45f, .95f);
                var (c, t) = s.TrunkAt(high);
                var p = c + Way(b) * (t + little * .3f);
                p.y = high;
                s.Wood.Add(Hull.FromPoints(Shapes.Loft(7, new Ring(p - Vector3.up * little * .4f, little * .4f, little * .4f), new Ring(p, little, little, b), new Ring(p + Vector3.up * .08f, little * .85f, little * .85f, b)), (n, q) => n.y > .8f ? Paint.Vary(cap, q, .08f) : n.y < -.1f ? glow : rim));
            }
        }
    }

    /// <summary>What people have built between the giants, and the other things that stick up out of the bog.</summary>
    public static class Heights
    {
        static readonly Color32 Plank = Paint.Hex(0xB58458), PlankDark = Paint.Hex(0x8E6248), PlankPale = Paint.Hex(0xCBA06F), Timber = Paint.Hex(0x6B4C58), Rope = Paint.Hex(0xE2BE74);

        static float R(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);
        static Vector3 Way(float a) => new(Mathf.Cos(a), 0, Mathf.Sin(a));
        static Color32 Board(int i) => i % 3 == 0 ? Plank : i % 3 == 1 ? PlankDark : PlankPale;

        /// <summary>A round deck of boards about a trunk, with struts under it and a rope along the edge wherever nobody needs to pass.</summary>
        /// <param name="at">The middle of its top.</param>
        /// <param name="ways">Directions, in radians, to leave open.</param>
        public static void Platform(SwampWorld w, System.Random r, Vector3 at, float trunk, float size, params float[] ways)
        {
            var m = w.Sector(at).solid;
            const int boards = 16;
            float spin = R(r, 0, 1);
            for (int i = 0; i < boards; i++)
            {
                float a = spin + i * 6.2832f / boards, half = 3.1416f / boards * .97f, far = size + R(r, -.12f, .22f), lift = R(r, 0, .035f);
                var pts = new List<Vector3>();
                foreach (float y in new[] { -.13f, lift }) foreach (var (b, d) in new[] { (a - half, trunk * .7f), (a + half, trunk * .7f), (a - half, far), (a + half, far) }) pts.Add(Way(b) * d + Vector3.up * y);
                m.Solid(Hull.FromPoints(pts, Paint.Plain(Board(i * 7), .08f)), at, Quaternion.identity);
            }
            for (int i = 0; i < 6; i++)
            {
                var way = Way(spin + .2f + i * 1.0472f);
                m.Solid(Flora.Beam(way * trunk * .7f - Vector3.up * 2.3f, way * size * .86f - Vector3.up * .1f, .13f, .1f, 5, Paint.Plain(Timber, .1f)), at, Quaternion.identity);
            }
            Vector3? last = null;
            for (int i = 0; i <= 10; i++)
            {
                float a = spin + i * .62832f;
                bool open = false;
                foreach (float b in ways) open |= Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, b * Mathf.Rad2Deg)) < 26f;
                if (open) { last = null; continue; }
                var foot = at + Way(a) * (size - .12f);
                var head = foot + Vector3.up * .95f;
                if (i < 10) m.Solid(Flora.Beam(foot - Vector3.up * .3f, head, .05f, .04f, 5, Paint.Plain(Timber, .1f)), Vector3.zero, Quaternion.identity);
                if (last is { } from) Slack(m, from, head, .22f);
                last = head;
            }
            w.Shell(Hull.FromPoints(Shapes.Loft(12, new Ring(-.28f, size * .96f), new Ring(0, size)), Paint.Plain(Plank)), at, Quaternion.identity, 1, Layers.World);
            w.Decks.Add(new SwampWorld.Deck { At = at, Radius = size });
        }

        static void Slack(MeshPaint m, Vector3 a, Vector3 b, float sag)
        {
            var mid = (a + b) * .5f - Vector3.up * sag;
            m.Solid(Flora.Beam(a, mid, .03f, .03f, 4, Paint.Plain(Rope, .1f)), Vector3.zero, Quaternion.identity);
            m.Solid(Flora.Beam(mid, b, .03f, .03f, 4, Paint.Plain(Rope, .1f)), Vector3.zero, Quaternion.identity);
        }

        /// <summary>A hanging bridge of loose boards.</summary>
        public static void Bridge(SwampWorld w, System.Random r, Vector3 a, Vector3 b)
        {
            float length = Vector3.Distance(a, b), sag = length * .065f;
            var way = (b - a).Flat().normalized;
            var side = new Vector3(-way.z, 0, way.x);
            Vector3 On(float t) => Vector3.Lerp(a, b, t) - Vector3.up * (sag * 4 * t * (1 - t));
            var m = w.Sector((a + b) * .5f).solid;
            m.Anchor = (a + b) * .5f;
            int boards = Mathf.RoundToInt(length / .56f), gone = r.Next(3, boards - 3);
            for (int i = 0; i < boards; i++)
            {
                if (i == gone) continue;
                float t = (i + .5f) / boards;
                var turn = Quaternion.LookRotation(On(t + .01f) - On(t - .01f)) * Quaternion.Euler(R(r, -3, 3), R(r, -4, 4), R(r, -3, 3));
                m.Solid(Hull.FromPoints(Shapes.Box(new Vector3(R(r, 1.45f, 1.75f), .09f, .47f)), Paint.Plain(Board(i * 5), .1f)), On(t) - Vector3.up * .05f, turn);
            }
            const int spans = 7;
            for (int i = 0; i < spans; i++)
            {
                Vector3 p = On(i / (float)spans), q = On((i + 1f) / spans);
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 over = side * (s * .82f) + Vector3.up * .95f, along = side * (s * .74f) - Vector3.up * .08f;
                    m.Solid(Flora.Beam(p + over, q + over, .035f, .035f, 4, Paint.Plain(Rope, .1f)), Vector3.zero, Quaternion.identity);
                    m.Solid(Flora.Beam(p + along, q + along, .04f, .04f, 4, Paint.Plain(Rope, .1f)), Vector3.zero, Quaternion.identity);
                    m.Solid(Flora.Beam(p + along, p + over, .02f, .02f, 3, Paint.Plain(Rope, .1f)), Vector3.zero, Quaternion.identity);
                }
                var plate = new GameObject("Bridge") { layer = Layers.World };
                plate.transform.SetParent(w.transform, false);
                plate.transform.SetPositionAndRotation((p + q) * .5f - Vector3.up * .11f, Quaternion.LookRotation(q - p));
                plate.AddComponent<BoxCollider>().size = new Vector3(1.6f, .2f, Vector3.Distance(p, q) + .12f);
                for (float t = .25f; t < 1; t += .5f) w.Decks.Add(new SwampWorld.Deck { At = Vector3.Lerp(p, q, t), Radius = .8f });
            }
        }

        /// <summary>A round house built about a trunk, on a deck of its own.</summary>
        public static void House(SwampWorld w, System.Random r, Vector3 at, float trunk)
        {
            float wall = trunk + 1.05f, eaves = wall + .75f, door = R(r, 0, 6.283f);
            Platform(w, r, at, trunk, wall + 1.75f, door, door + 3.1416f);
            var m = w.Sector(at).solid;
            Color32 boards = Paint.Hex(0xA5543F), boardsDark = Paint.Hex(0x84404A), tiles = Paint.Hex(0x3F7A74), tilesDark = Paint.Hex(0x2F5A62), light = Paint.Hex(0xFFC45A, .95f), frame = Paint.Hex(0xE8C98C);
            var shell = Hull.FromPoints(Shapes.Loft(8, new Ring(0, wall), new Ring(2.4f, wall * 1.03f)), (n, p) => Paint.Vary(Mathf.Repeat(Mathf.Atan2(p.z, p.x) * 1.273f, 1f) < .5f ? boards : boardsDark, p, .06f));
            var roof = Hull.FromPoints(Shapes.Loft(8, new Ring(2.2f, eaves), new Ring(2.38f, eaves * .98f), new Ring(4.3f, trunk * 1.05f)), (n, p) => n.y < -.5f ? Timber : Paint.Vary(Mathf.Repeat(Mathf.Atan2(p.z, p.x) * 1.273f, 1f) < .5f ? tiles : tilesDark, p, .05f));
            m.Solid(shell, at, Quaternion.identity);
            m.Solid(roof, at, Quaternion.identity);
            w.Shell(shell, at, Quaternion.identity, 1, Layers.World);
            w.Shell(roof, at, Quaternion.identity, 1, Layers.World);
            for (int i = 0; i < 8; i++)
            {
                // The middle of each wall. One is the door, every other one of the rest has a window.
                float a = (i + 1) * .7854f;
                bool isDoor = i == Mathf.RoundToInt(door / .7854f + 7) % 8;
                if (!isDoor && i % 2 == 0) continue;
                var turn = Quaternion.LookRotation(Way(a));
                float flat = wall * Mathf.Cos(.3927f) * 1.02f;
                Vector3 size = isDoor ? new Vector3(.95f, 1.9f, .1f) : new Vector3(.8f, .75f, .1f), p = at + Way(a) * flat + Vector3.up * (isDoor ? .95f : 1.35f);
                m.Solid(Hull.FromPoints(Shapes.Box(size + new Vector3(.18f, .18f, -.04f)), Paint.Plain(frame, .05f)), p, turn);
                m.Solid(Hull.FromPoints(Shapes.Box(size), Paint.Plain(isDoor ? Paint.Hex(0x3F2C44) : light, .03f)), p + Way(a) * .02f, turn);
                if (isDoor) SwampWorld.Lamp(at + Way(a) * (wall + .9f) + Vector3.up * 1.9f, Paint.Hex(0xFFB04A), 8f, 1.1f, w.transform);
            }
        }

        /// <summary>A stack of rock with a flat, mossy top.</summary>
        public static void Stack(SwampWorld w, System.Random r, Vector3 at, float height)
        {
            var m = w.Sector(at).solid;
            m.Anchor = at;
            Color32 stone = Paint.Hex(0x9A8C9C), dark = Paint.Hex(0x62566E), moss = Paint.Hex(0x7E8F3A), band = Paint.Hex(0xB88A74);
            int drums = height < 7 ? 2 : 3;
            float size = R(r, 2.5f, 3f), y = -1.2f, step = (height + 1.2f) / drums;
            var c = Vector3.zero;
            for (int i = 0; i < drums; i++)
            {
                bool last = i == drums - 1;
                float a = size * (1f - i * .1f), b = size * (last ? .8f : .92f - i * .1f), spin = R(r, 0, 1);
                var next = c + Way(R(r, 0, 6.283f)) * .3f;
                var drum = Hull.FromPoints(Shapes.Loft(8, new Ring(new Vector3(c.x, y, c.z), a, a * R(r, .9f, 1f), spin), new Ring(new Vector3(next.x, y + step * .55f, next.z), a * 1.06f, a * .98f, spin + .2f), new Ring(new Vector3(next.x, y + step - (last ? .35f : 0), next.z), b * 1.02f, b, spin + .4f), new Ring(new Vector3(next.x, y + step, next.z), b * .88f, b * .86f, spin + .4f)),
                    (n, p) => Paint.Vary(n.y > .72f ? moss : p.y < 1.2f ? dark : Mathf.Repeat(p.y * .31f, 1f) < .3f ? band : stone, p, .09f));
                m.Solid(drum, at, Quaternion.identity);
                w.Shell(drum, at, Quaternion.identity, 1, Layers.World);
                c = next;
                y += step;
                if (last) w.Decks.Add(new SwampWorld.Deck { At = at + new Vector3(c.x, y, c.z), Radius = b * .86f });
            }
            w.AddPost(at, at + Vector3.up * (height - size * .8f), size * .85f, false);
            var on = at + new Vector3(c.x, height, c.z);
            Color32 glow = r.Next(2) == 0 ? Paint.Hex(0x3FE0C5, .75f) : Paint.Hex(0xFF9A5A, .65f);
            for (int i = r.Next(3, 6); i > 0; i--) Flora.Mushroom(m, on + Way(R(r, 0, 6.283f)) * R(r, 1.1f, 1.7f) - Vector3.up * .05f, R(r, .25f, .7f), r, glow);
            SwampWorld.Lamp(on + Vector3.up * 1.1f, new Color32(glow.r, glow.g, glow.b, 255), 6f, .8f, w.transform);
        }

        /// <summary>What is left of something larger than anything that lives here now. Its back makes a good bridge.</summary>
        public static void Bones(SwampWorld w, System.Random r, Vector3 at, float yaw)
        {
            var turn = Quaternion.Euler(0, yaw, 0);
            var m = w.Sector(at).solid;
            m.Anchor = at;
            Color32 bone = Paint.Hex(0xEADFC2), old = Paint.Hex(0xBBA98C);
            Func<Vector3, Vector3, Color32> paint = (n, p) => Paint.Vary(n.y > -.2f ? bone : old, p, .08f);
            Vector3 P(float x, float y, float z) => at + turn * new Vector3(x, y, z);
            const int pairs = 6;
            const float gap = 2.3f;
            Vector3 Back(int i) => new(0, 7.6f - Mathf.Pow((i - 1.6f) * .42f, 2) * .9f, (i - (pairs - 1) * .5f) * gap);
            for (int i = 0; i < pairs; i++)
            {
                var spine = Back(i);
                float wide = 4.6f - Mathf.Abs(i - 1.8f) * .45f;
                for (int s = -1; s <= 1; s += 2)
                {
                    bool broken = i == 4 && s == 1;
                    Vector3 a = P(s * .2f, spine.y, spine.z), b = P(s * wide * .82f, spine.y * .86f, spine.z - .3f), c = P(s * wide, spine.y * .45f, spine.z - .2f), d = P(s * wide * .72f, 0, spine.z + .4f);
                    d.y = Terra.At(d) - .5f;
                    Rib(a, b, .3f, .27f);
                    if (broken) continue;
                    Rib(b, c, .27f, .22f);
                    Rib(c, d, .22f, .13f);
                }
                if (i + 1 < pairs)
                {
                    var next = Back(i + 1);
                    Rib(P(0, spine.y + .15f, spine.z), P(0, next.y + .15f, next.z), .52f, .52f);
                    for (float t = .125f; t < 1; t += .25f) w.Decks.Add(new SwampWorld.Deck { At = P(0, Mathf.Lerp(spine.y, next.y, t) + .67f, Mathf.Lerp(spine.z, next.z, t)), Radius = .3f });
                }
                for (int s = -1; s <= 1; s += 2) m.Solid(Hull.FromPoints(Shapes.Loft(5, new Ring(0, .3f, .42f), new Ring(new Vector3(s * .55f, .75f, -.3f), .06f, .1f)), paint), P(s * .32f, spine.y + .25f, spine.z), turn);
            }
            // The skull has come down and lies at the front end, jaw in the mud.
            var front = Back(pairs - 1);
            var head = P(0, 0, front.z + 4.6f);
            head.y = Mathf.Max(Terra.At(head), -.2f);
            var look = turn * Quaternion.Euler(8, 14, -7);
            var skull = Hull.FromPoints(Shapes.Loft(8, new Ring(new Vector3(0, .1f, -.2f), 1.5f, 1.9f), new Ring(new Vector3(0, 1.7f, -.3f), 1.75f, 1.9f), new Ring(new Vector3(0, 2.7f, -.6f), 1.05f, 1.1f)), paint);
            var snout = Hull.FromPoints(new List<Vector3> { new(-.95f, .1f, 1f), new(.95f, .1f, 1f), new(-.95f, 1.6f, 1f), new(.95f, 1.6f, 1f), new(-.55f, .2f, 3.5f), new(.55f, .2f, 3.5f), new(-.5f, .9f, 3.4f), new(.5f, .9f, 3.4f) }, paint);
            m.Solid(skull, head, look); m.Solid(snout, head, look);
            w.Shell(skull, head, look, 1, Layers.World); w.Shell(snout, head, look, 1, Layers.World);
            for (int s = -1; s <= 1; s += 2)
            {
                m.Solid(Hull.FromPoints(Shapes.Loft(6, new Ring(-.12f, .42f), new Ring(.12f, .5f)), (_, _) => Paint.Hex(0x3A2540)), head + look * new Vector3(s * .95f, 1.75f, 1.2f), look * Quaternion.Euler(90, s * 28, 0));
                m.Solid(Flora.Beam(new Vector3(s * 1.2f, 2f, -.6f), new Vector3(s * 2.4f, 3.3f, -1.4f), .3f, .16f, 5, paint), head, look);
                m.Solid(Flora.Beam(new Vector3(s * 2.4f, 3.3f, -1.4f), new Vector3(s * 2.6f, 4.8f, -.7f), .16f, .02f, 5, paint), head, look);
                for (int i = 0; i < 3; i++) m.Solid(Hull.FromPoints(Shapes.Loft(4, new Ring(.05f, .13f), new Ring(-.45f, 0f)), paint), head + look * new Vector3(s * (.82f - i * .1f), .25f, 1.6f + i * .75f), look);
            }

            void Rib(Vector3 a, Vector3 b, float ra, float rb)
            {
                m.Solid(Flora.Beam(a, b, ra, rb, 6, paint), Vector3.zero, Quaternion.identity);
                w.AddPost(a, b, Mathf.Min(ra, rb));
            }
        }
    }
}
