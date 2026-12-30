using System;
using System.Collections.Generic;
using UnityEngine;

namespace SwampMonsters
{
    /// <summary>One building while it is being put up. Everything is given in its own space: x along it, z out of the back, y up.</summary>
    public sealed class Site
    {
        readonly SwampWorld world;
        readonly MeshPaint paint;
        readonly Transform home;
        readonly int layer = Layers.World;
        public readonly Vector3 At;
        public readonly Quaternion Turn;
        // For what can come down: all that has to go with it, and what it breaks up into.
        readonly List<int> posts = new();
        readonly List<SwampWorld.Deck> decks = new();
        readonly List<Frail.Part> parts = new();

        /// <param name="frail">Whether somebody big can knock it down. If so, finish it with <see cref="Stand"/>.</param>
        public Site(SwampWorld w, string name, Vector3 at, float yaw, bool frail = false) : this(w, new GameObject(name) { layer = Layers.World }.transform, at, Quaternion.Euler(0, yaw, 0))
        {
            if (frail) layer = Layers.Frail;
            home.SetParent(w.transform, false);
        }

        /// <summary>Something else in the place of what was there.</summary>
        public Site(SwampWorld w, Transform where, Vector3 at, Quaternion turn)
        {
            world = w; home = where; At = at; Turn = turn;
            paint = new MeshPaint { Anchor = at };
        }

        public Vector3 World(Vector3 p) => At + Turn * p;
        public float Ground(float x, float z) => Terra.At(World(new Vector3(x, 0, z))) - At.y;

        /// <summary>Draws a box.</summary>
        public void Box(Vector3 centre, Vector3 size, Color32 color, Quaternion? tilt = null, float vary = .06f)
        {
            var q = Turn * (tilt ?? Quaternion.identity);
            var o = World(centre);
            for (int f = 0; f < 6; f++)
            {
                int i = f / 2;
                float s = f % 2 == 0 ? .5f : -.5f;
                Vector3 n = Vector3.zero, u = Vector3.zero, v = Vector3.zero;
                n[i] = size[i] * s; u[(i + 1) % 3] = size[(i + 1) % 3] * .5f; v[(i + 2) % 3] = size[(i + 2) % 3] * s;
                paint.Quad(o + q * (n - u - v), o + q * (n + u - v), o + q * (n + u + v), o + q * (n - u + v), Paint.Vary(color, o + q * n, vary));
            }
        }

        /// <summary>A beam with square edges from one place to another.</summary>
        public void Beam(Vector3 a, Vector3 b, float wide, float thick, Color32 color)
        {
            var way = b - a;
            Box((a + b) * .5f, new Vector3(wide, way.magnitude, thick), color, Quaternion.FromToRotation(Vector3.up, way));
        }

        public void Round(Vector3 a, Vector3 b, float ra, float rb, int sides, Color32 color) => paint.Solid(Flora.Beam(a, b, ra, rb, sides, Paint.Plain(color, .1f)), At, Turn);
        public void Solid(ConvexPoly shape, Vector3 at = default, Quaternion? tilt = null) => paint.Solid(shape, World(at), Turn * (tilt ?? Quaternion.identity));

        /// <summary>Something to bump into. It is not drawn.</summary>
        public void Block(Vector3 centre, Vector3 size, Quaternion? tilt = null)
        {
            var go = new GameObject("Block") { layer = layer };
            go.transform.SetParent(home, false);
            go.transform.SetPositionAndRotation(World(centre), Turn * (tilt ?? Quaternion.identity));
            go.AddComponent<BoxCollider>().size = size;
        }

        /// <summary>The same for any other shape.</summary>
        public void Block(ConvexPoly shape, Vector3 at = default, Quaternion? tilt = null) => world.Shell(shape, World(at), Turn * (tilt ?? Quaternion.identity), 1, layer, home);

        public void Post(Vector3 a, Vector3 b, float r)
        {
            posts.Add(world.Posts.Count);
            world.AddPost(World(a), World(b), r, true, home, layer);
        }

        public void Deck(Vector3 at, float r)
        {
            var d = new SwampWorld.Deck { At = World(at), Radius = r };
            decks.Add(d);
            world.Decks.Add(d);
        }

        /// <summary>One of the solid parts it comes apart into.</summary>
        public void Part(ConvexPoly shape, Substance made, Vector3 at = default, Quaternion? tilt = null) => parts.Add(new Frail.Part { Shape = shape, Made = made, At = at, Turn = tilt ?? Quaternion.identity });
        public void Lamp(Vector3 at, float range, float strength) => SwampWorld.Lamp(World(at), Paint.Hex(0xFFB04A), range, strength, home);
        public void Hang(MeshPaint soft, Stamp s) => s.Place(paint, soft, At, Turn, 1);

        public void Done() => world.Finish(home, paint);

        /// <summary>For what can be knocked down.</summary>
        /// <param name="size">How long, high and deep it is.</param>
        /// <param name="tough">How tall somebody has to be to walk through it.</param>
        /// <param name="pieces">How many it breaks up into.</param>
        /// <param name="remains">Draws what is left of it.</param>
        public void Stand(Vector3 size, float tough, int pieces, Action<Site> remains = null)
        {
            Done();
            home.gameObject.AddComponent<Frail>().Stand(world, At, Turn, size, tough, pieces, parts, posts, decks, remains);
        }
    }

    /// <summary>What is left of the town, and the wall that was to keep it safe.</summary>
    public static class Ruins
    {
        static readonly Color32 Stone = Paint.Hex(0x9C8F98), StoneDark = Paint.Hex(0x6B6078), Timber = Paint.Hex(0x5E4450), Pane = Paint.Hex(0xFFC45A, .95f), Blind = Paint.Hex(0x3A3448), Board = Paint.Hex(0xB58458), BoardDark = Paint.Hex(0x8E6248), Rope = Paint.Hex(0xE2BE74);
        static readonly (int wall, int tile, int dark, int shutter)[] looks =
        {
            (0xE9D3A4, 0xB9493A, 0x963A3C, 0x3F7A74), (0xDDB08C, 0x3F7A74, 0x2F5F66, 0xA5543F), (0xD9C9BC, 0xC97F35, 0xA7612F, 0x5A6B8C), (0xB9C4AE, 0x8A4460, 0x6E3552, 0xD08A3E), (0xE2C27A, 0x5C6690, 0x484F78, 0x9C3F3F),
        };

        /// <summary>Somebody this tall does not go round houses.</summary>
        const float Tall = 22f;
        static float R(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);
        /// <summary>Hollow, for its size, and dark inside.</summary>
        static Substance Rubble(Color32 c)
        {
            var s = Substance.Shell(c, 45f);
            s.Inside = new CutStyle { Rind = c, Flesh = Blind, Marrow = StoneDark, RindWidth = .1f, MarrowSize = .55f };
            return s;
        }
        static ConvexPoly Crate(Vector3 size, Color32 c) => Hull.FromPoints(Shapes.Box(size), Paint.Plain(c, .1f));
        static ConvexPoly Poly(Color32 c, float vary, params Vector3[] pts) => Hull.FromPoints(pts, Paint.Plain(c, vary));
        /// <summary>The same outline at both ends, and everything in between.</summary>
        static ConvexPoly Prism(float from, float to, Func<Vector3, Vector3, Color32> paint, Func<float, Vector3[]> outline)
        {
            var pts = new List<Vector3>(outline(from));
            pts.AddRange(outline(to));
            return Hull.FromPoints(pts, paint);
        }

        /// <summary>Half-timbered, with an upper floor that leans out over the street and a roof steep enough to be proud of. It can be run on all the same.</summary>
        public static void House(SwampWorld w, System.Random r, Vector3 at, float yaw, float length, float depth)
        {
            var s = new Site(w, "House", at, yaw, true);
            var (wall, tile, dark, shutter) = looks[r.Next(looks.Length)];
            Color32 plaster = Paint.Hex(wall), shut = Paint.Hex(shutter);
            const float first = 2.9f, lean = .35f;
            float eaves = R(r, 5.5f, 6.4f), half = depth * .5f + lean, end = length * .5f + lean, rise = half * R(r, 1f, 1.16f);

            s.Box(new Vector3(0, -.2f, 0), new Vector3(length + .5f, 1.5f, depth + .5f), StoneDark);
            s.Box(new Vector3(0, first * .5f + .2f, 0), new Vector3(length, first - .3f, depth), Stone);
            s.Block(new Vector3(0, first * .5f - .2f, 0), new Vector3(length + .1f, first + .7f, depth + .1f));
            // The upper floor and the gables are one piece.
            var body = Prism(-end, end, (n, p) => n.y < -.5f ? Timber : Paint.Vary(plaster, p, .05f), x => new Vector3[] { new(x, first, -half), new(x, first, half), new(x, eaves, -half), new(x, eaves, half), new(x, eaves + rise - .2f, 0) });
            s.Solid(body); s.Block(body); s.Part(body, Rubble(plaster));
            Frame(s, r, end, half, first, eaves, rise, shut);
            Roof(s, r, end, half, eaves, rise, Paint.Hex(tile), Paint.Hex(dark));

            // The door is on the side of the square.
            float door = R(r, -.25f, .25f) * length;
            s.Box(new Vector3(door, 1.55f, -depth * .5f), new Vector3(1.5f, 2.3f, .3f), Timber);
            s.Box(new Vector3(door, 1.5f, -depth * .5f - .02f), new Vector3(1.15f, 2f, .34f), shut);
            s.Box(new Vector3(door, .32f, -depth * .5f - .7f), new Vector3(1.9f, .34f, 1f), Stone);
            for (int side = -1; side <= 1; side += 2) if (Mathf.Abs(side * length * .36f - door) > 1.6f) Window(s, r, new Vector3(side * length * .36f, 1.75f, -depth * .5f), .8f, shut, .6f);
            if (r.Next(2) == 0) s.Lamp(new Vector3(door + 1.1f, 2.3f, -depth * .5f - .9f), 8f, 1.1f);

            float cx = (r.Next(2) * 2 - 1) * length * R(r, .2f, .34f), cz = R(r, 1.25f, 1.7f), top = eaves + rise + R(r, .5f, 1.2f), foot = eaves + rise * .3f;
            s.Box(new Vector3(cx, (top + foot) * .5f, cz), new Vector3(1f, top - foot, 1f), Stone);
            s.Box(new Vector3(cx, top, cz), new Vector3(1.3f, .3f, 1.3f), StoneDark);
            s.Block(new Vector3(cx, (top + foot) * .5f + .1f, cz), new Vector3(1.15f, top - foot + .25f, 1.15f));
            s.Part(Crate(new Vector3(1f, top - foot, 1f), Stone), Rubble(Stone), new Vector3(cx, (top + foot) * .5f, cz));
            int luck = r.Next();
            s.Stand(new Vector3(end * 2f, eaves + rise, half * 2f), Tall, 15, left => Heap(left, new System.Random(luck), length, depth, plaster, Paint.Hex(tile)));
        }

        /// <summary>What is left of one: something to climb over.</summary>
        static void Heap(Site s, System.Random r, float length, float depth, Color32 plaster, Color32 tile)
        {
            float x = length * .5f, z = depth * .5f, high = R(r, .9f, 1.3f);
            var mound = Hull.FromPoints(Shapes.Loft(9, new Ring(-.7f, x * 1.25f, z * 1.3f), new Ring(.3f, x * .95f, z * .95f), new Ring(high, x * .4f, z * .4f)), (n, p) => Paint.Vary(n.y > .95f ? plaster : p.y < .2f ? StoneDark : Stone, p, .14f));
            s.Solid(mound); s.Block(mound);
            for (int i = 0; i < 18; i++)
            {
                float a = R(r, 0, 6.283f), far = Mathf.Sqrt(R(r, .02f, 1.1f));
                var p = new Vector3(Mathf.Cos(a) * far * x, Mathf.Lerp(high, .15f, far), Mathf.Sin(a) * far * z);
                var tilt = Quaternion.Euler(R(r, -24f, 24f), R(r, 0, 360f), R(r, -24f, 24f));
                if (i % 3 == 0) s.Solid(Flora.Rock(r.Next(), R(r, .4f, .9f), false), p, tilt);
                else if (i % 3 == 1) s.Box(p + Vector3.up * .1f, new Vector3(R(r, 1f, 2.2f), .16f, R(r, .9f, 1.6f)), i % 2 == 0 ? tile : plaster, tilt);
                else s.Beam(p + Vector3.down * .4f, p + Quaternion.Euler(0, R(r, 0, 360f), 0) * new Vector3(R(r, .6f, 2f), R(r, .3f, 1.7f), 0), .24f, .24f, Timber);
            }
        }

        /// <summary>Rows of tiles, each one lying a little on the next. What you stand on is one plain wedge just under them.</summary>
        static void Roof(Site s, System.Random r, float end, float half, float eaves, float rise, Color32 tile, Color32 dark)
        {
            const float over = .75f, flat = .3f;
            float steep = rise / half, reach = half + over, long_ = end + over, top = eaves + rise;
            float slope = Mathf.Atan(steep) * Mathf.Rad2Deg, run = Mathf.Sqrt(reach * reach + reach * steep * reach * steep);
            const int rows = 4;
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < rows; i++)
                {
                    float t = (i + .5f) / rows;
                    var tilt = Quaternion.Euler(side * (slope - 1.6f), 0, 0);
                    var on = new Vector3(R(r, -.12f, .12f), top - (1 - t) * reach * steep, side * (1 - t) * reach);
                    s.Box(on, new Vector3(long_ * 2f + R(r, -.2f, .2f), .17f, run / rows + .16f), i % 2 == 0 ? tile : dark, tilt, .05f);
                }
            s.Box(new Vector3(0, top, 0), new Vector3(long_ * 2f + .3f, .34f, flat * 2f + .14f), Timber);
            float edge = eaves - over * steep;
            var wedge = Prism(-long_, long_, (n, p) => Paint.Vary(n.y < 0 ? Timber : tile, p, .06f), x => new Vector3[] { new(x, edge - .1f, -reach), new(x, edge - .1f, reach), new(x, edge + .1f, -reach), new(x, edge + .1f, reach), new(x, top + .16f, -flat), new(x, top + .16f, flat) });
            s.Block(wedge); s.Part(wedge, Rubble(dark));
            for (float x = -long_ + .5f; x < long_ - .3f; x += 2f) s.Deck(new Vector3(x, top + .16f, 0), .28f);
        }

        // Posts, rails and braces, and windows between some of them.
        static void Frame(Site s, System.Random r, float end, float half, float first, float eaves, float rise, Color32 shut)
        {
            float mid = (first + eaves) * .5f, high = eaves - first;
            int bays = Mathf.RoundToInt(end * 2f / 2.6f);
            float bay = end * 2f / bays;
            for (int side = -1; side <= 1; side += 2)
            {
                float z = side * half;
                foreach (float y in new[] { first + .12f, eaves - .12f }) s.Box(new Vector3(0, y, z), new Vector3(end * 2f + .3f, .26f, .16f), Timber);
                for (int i = 0; i <= bays; i++) s.Box(new Vector3(-end + i * bay, mid, z), new Vector3(.24f, high, .2f), Timber);
                for (int i = 0; i < bays; i++)
                {
                    float x = -end + (i + .5f) * bay;
                    if (r.Next(5) < 3) Window(s, r, new Vector3(x, mid + .05f, z), 1f, shut, .55f, side);
                    else { int lean = r.Next(2) * 2 - 1; s.Beam(new Vector3(x - lean * bay * .42f, first + .2f, z), new Vector3(x + lean * bay * .42f, eaves - .2f, z), .2f, .14f, Timber); }
                }
                float g = side * end;
                s.Box(new Vector3(g, eaves, 0), new Vector3(.16f, .26f, half * 2f), Timber);
                s.Box(new Vector3(g, first + .12f, 0), new Vector3(.16f, .26f, half * 2f), Timber);
                s.Box(new Vector3(g, (first + eaves + rise) * .5f, 0), new Vector3(.18f, eaves + rise - first - .4f, .24f), Timber);
                for (int k = -1; k <= 1; k += 2)
                {
                    s.Beam(new Vector3(g, eaves + .1f, k * half * .15f), new Vector3(g, eaves + rise * .46f, k * half * .5f), .14f, .2f, Timber);
                    s.Beam(new Vector3(g, first + .2f, k * half * .12f), new Vector3(g, eaves - .1f, k * half * .88f), .14f, .2f, Timber);
                }
            }
        }

        static void Window(Site s, System.Random r, Vector3 at, float size, Color32 shut, float lit, int side = -1)
        {
            bool light = r.NextDouble() < lit;
            s.Box(at, new Vector3(1.12f, 1.3f, .2f) * size, Timber);
            s.Box(at, new Vector3(.86f, 1.04f, .27f) * size, light ? Pane : Blind, null, .02f);
            s.Box(at, new Vector3(.08f, 1.1f, .31f) * size, Timber);
            for (int k = -1; k <= 1; k += 2) s.Box(at + new Vector3(k * .82f * size, 0, side * .1f), new Vector3(.44f, 1.12f, .08f) * size, shut, Quaternion.Euler(0, k * side * R(r, 4f, 26f), 0));
        }

        /// <summary>What a house looks like after somebody has sat down on it.</summary>
        public static void Wreck(SwampWorld w, System.Random r, Vector3 at, float yaw, float length, float depth)
        {
            var s = new Site(w, "Ruin", at, yaw, true);
            var (wall, _, _, shutter) = looks[r.Next(looks.Length)];
            Color32 plaster = Paint.Hex(wall);
            float x = length * .5f, z = depth * .5f, high = R(r, 5.2f, 6f), top = high + z * 1.05f;
            s.Box(new Vector3(0, -.2f, 0), new Vector3(length + .5f, 1.4f, depth + .5f), StoneDark);
            s.Block(new Vector3(0, -.2f, 0), new Vector3(length + .5f, 1.4f, depth + .5f));
            // One gable has kept its point, the other has not.
            Slab(plaster, new(-x, .4f, -z), new(-x, .4f, z), new(-x, high, z), new(-x, top, 0), new(-x, high, -z));
            Slab(plaster, new(x, .4f, -z), new(x, .4f, z), new(x, high * .9f, z), new(x, high * R(r, .4f, .6f), -z * .2f), new(x, 1.6f, -z));
            float left = R(r, .1f, .5f) * x;
            Slab(Stone, new(-x, .4f, z), new(x, .4f, z), new(x, high * .9f, z), new(left, high * .55f, z), new(-x, high, z));
            Slab(Stone, new(-x, .4f, -z), new(-x * .1f, .4f, -z), new(-x * .3f, 2.2f, -z), new(-x, high * .9f, -z));
            Window(s, r, new Vector3(-x * .5f, 2.2f, z), 1.1f, Paint.Hex(shutter), 0, 1);

            // The ridge has come down at one end, and some of the rafters still hang on to it.
            Vector3 a = new(-x - .3f, top - .1f, 0), b = new(x * R(r, .55f, .8f), 1.2f, z * .3f);
            s.Beam(a, b, .3f, .3f, Timber); s.Post(a, b, .17f);
            for (int i = 0; i < 4; i++)
            {
                var on = Vector3.Lerp(a, b, .04f + i * .17f);
                for (int side = -1; side <= 1; side += 2)
                {
                    if (side < 0 && i > 1) continue;
                    var foot = new Vector3(on.x, high - i * .5f, side * (z + .5f));
                    s.Beam(on, foot, .2f, .2f, Timber); s.Post(on, foot, .12f);
                }
            }
            for (int i = 0; i < 9; i++)
            {
                var p = new Vector3(R(r, -.2f, 1.3f) * x, 0, R(r, -1.5f, .6f) * z);
                p.y = Mathf.Max(.5f, s.Ground(p.x, p.z)) + .1f;
                if (i % 3 == 0) s.Box(p, new Vector3(R(r, 1.6f, 3f), .16f, .34f), BoardDark, Quaternion.Euler(R(r, -14, 14), R(r, 0, 360), R(r, -20, 20)));
                else s.Solid(Flora.Rock(r.Next(), R(r, .4f, .95f), false), p, Quaternion.Euler(0, R(r, 0, 360), 0));
            }
            int luck = r.Next();
            s.Stand(new Vector3(length, top, depth), Tall, 11, left => Heap(left, new System.Random(luck), length, depth, plaster, Stone));

            void Slab(Color32 c, params Vector3[] face)
            {
                // Half a metre thick, inwards.
                bool gable = Mathf.Abs(face[0].x - face[1].x) < .01f;
                var inward = gable ? new Vector3(-Mathf.Sign(face[0].x) * .5f, 0, 0) : new Vector3(0, 0, -Mathf.Sign(face[0].z) * .5f);
                // A dent in the top would not be convex, so it goes up in two halves on either side of its lowest corner.
                int low = 3;
                for (int i = 2; i < face.Length; i++) if (face[i].y < face[low].y) low = i;
                bool dent = face.Length == 5 && face[3].y < Mathf.Max(face[2].y, face[4].y) - .01f && low == 3;
                if (!dent) { Piece(face); return; }
                float t = Mathf.InverseLerp(gable ? face[0].z : face[0].x, gable ? face[1].z : face[1].x, gable ? face[3].z : face[3].x);
                var under = Vector3.Lerp(face[0], face[1], t);
                Piece(under, face[1], face[2], face[3]);
                Piece(face[0], under, face[3], face[4]);

                void Piece(params Vector3[] f)
                {
                    var pts = new List<Vector3>(f);
                    foreach (var p in f) pts.Add(p + inward);
                    var shape = Hull.FromPoints(pts, Paint.Plain(c, .08f));
                    s.Solid(shape); s.Block(shape); s.Part(shape, Rubble(c));
                }
            }
        }

        /// <summary>The tower is the tallest thing inside the wall. There is a floor among the bells, and boards round it halfway up.</summary>
        public static void Church(SwampWorld w, System.Random r, Vector3 at, float yaw)
        {
            var s = new Site(w, "Church", at, yaw);
            Color32 pale = Paint.Hex(0xC9B49A), dark = Paint.Hex(0xA68F86), roof = Paint.Hex(0x3F7A74), roofDark = Paint.Hex(0x2F5F66), gold = Paint.Hex(0xF2B632, .3f);
            const float wide = 3.1f, bells = 21.5f, crown = 26.6f, walk = 13.5f;
            float[] storeys = { -1.5f, 7f, 14f, bells };
            for (int i = 0; i < 3; i++)
            {
                s.Box(new Vector3(0, (storeys[i] + storeys[i + 1]) * .5f, 0), new Vector3(wide * 2f, storeys[i + 1] - storeys[i], wide * 2f), i % 2 == 0 ? pale : dark, null, .04f);
                if (i != 1) s.Box(new Vector3(0, storeys[i + 1] - .2f, 0), new Vector3(wide * 2f + .5f, .5f, wide * 2f + .5f), StoneDark);
            }
            s.Block(new Vector3(0, bells * .5f - .75f, 0), new Vector3(wide * 2f, bells + 1.5f, wide * 2f));
            for (int i = 0; i < 4; i++)
            {
                var way = Quaternion.Euler(0, i * 90, 0);
                var corner = way * new Vector3(wide, 0, wide);
                // Buttresses, the pillars between the openings, and the boards.
                var foot = Poly(dark, .06f, corner + new Vector3(-.9f, -1.5f, -.9f), corner + new Vector3(.9f, -1.5f, -.9f), corner + new Vector3(-.9f, -1.5f, .9f), corner + new Vector3(.9f, -1.5f, .9f), corner * .97f + new Vector3(-.4f, 11f, -.4f), corner * .97f + new Vector3(.4f, 11f, -.4f), corner * .97f + new Vector3(-.4f, 11f, .4f), corner * .97f + new Vector3(.4f, 11f, .4f));
                s.Solid(foot); s.Block(foot);
                s.Box(corner * .87f + Vector3.up * (bells + crown) * .5f, new Vector3(.85f, crown - bells, .85f), pale);
                s.Block(corner * .87f + Vector3.up * (bells + crown) * .5f, new Vector3(.85f, crown - bells, .85f));
                s.Box(way * new Vector3(0, crown - .35f, wide - .32f), new Vector3(wide * 2f, .8f, .55f), dark, way);
                s.Block(way * new Vector3(0, crown - .35f, wide - .32f), new Vector3(wide * 2f, .8f, .55f), way);
                Walk(way, i % 2 == 0 ? 1.7f : 0);
                // A clock on every side. No two agree.
                var face = way * new Vector3(0, 17.8f, wide + .06f);
                s.Solid(Hull.FromPoints(Shapes.Loft(12, new Ring(-.08f, 1.5f), new Ring(.08f, 1.5f)), Paint.Plain(StoneDark)), face, way * Quaternion.Euler(90, 0, 0));
                s.Solid(Hull.FromPoints(Shapes.Loft(12, new Ring(-.08f, 1.24f), new Ring(.13f, 1.24f)), Paint.Plain(Paint.Hex(0xFFE9B8, .8f), .02f)), face, way * Quaternion.Euler(90, 0, 0));
                foreach (float far in new[] { .8f, 1.1f })
                {
                    float a = R(r, 0, 360f);
                    s.Box(face + way * (Quaternion.Euler(0, 0, a) * new Vector3(0, far * .5f, .15f)), new Vector3(.12f, far, .05f), Timber, way * Quaternion.Euler(0, 0, a));
                }
            }
            s.Deck(new Vector3(0, bells + .05f, 0), 1.7f);
            // It still hangs there.
            var bell = Hull.FromPoints(Shapes.Loft(9, new Ring(0, 1.05f), new Ring(.35f, .8f), new Ring(1.25f, .55f), new Ring(1.55f, .2f)), (n, p) => Paint.Vary(n.y < -.5f ? Timber : gold, p, .06f));
            s.Solid(bell, new Vector3(0, crown - 2.45f, 0)); s.Block(bell, new Vector3(0, crown - 2.45f, 0));
            s.Box(new Vector3(0, crown - .6f, 0), new Vector3(wide * 1.9f, .3f, .3f), Timber);

            var cap = Hull.FromPoints(Shapes.Box(new Vector3(wide * 2f + 1f, .5f, wide * 2f + 1f)), Paint.Plain(StoneDark, .05f));
            s.Solid(cap, Vector3.up * (crown + .25f));
            float y = crown + .5f, half = wide + .35f;
            foreach (var (up, to) in new[] { (3.4f, .62f), (3.6f, .3f), (4.4f, .02f) })
            {
                float next = (wide + .35f) * to;
                var part = Hull.FromPoints(new List<Vector3> { new(-half, y, -half), new(half, y, -half), new(-half, y, half), new(half, y, half), new(-next, y + up, -next), new(next, y + up, -next), new(-next, y + up, next), new(next, y + up, next) }, (n, p) => Paint.Vary(Mathf.Abs(n.x) > Mathf.Abs(n.z) ? roof : roofDark, p, .05f));
                s.Solid(part);
                y += up; half = next + .12f;
            }
            var spire = Hull.FromPoints(new List<Vector3> { new(-wide - .5f, crown, -wide - .5f), new(wide + .5f, crown, -wide - .5f), new(-wide - .5f, crown, wide + .5f), new(wide + .5f, crown, wide + .5f), new(-wide - .4f, crown + .5f, -wide - .4f), new(wide + .4f, crown + .5f, -wide - .4f), new(-wide - .4f, crown + .5f, wide + .4f), new(wide + .4f, crown + .5f, wide + .4f), new(0, y, 0) }, Paint.Plain(roof));
            s.Block(spire);
            s.Round(new Vector3(0, y - .6f, 0), new Vector3(0, y + 2.4f, 0), .09f, .05f, 5, Timber);
            s.Box(new Vector3(0, y + 1.9f, 0), new Vector3(1.7f, .12f, .12f), gold);
            s.Box(new Vector3(.55f, y + 2.1f, 0), new Vector3(.6f, .45f, .06f), gold);

            // The rest of the church, outwards.
            const float nave = 10.5f, broad = 4.1f, high = 7f, rise = 5f;
            Vector3 mid = new(0, 0, wide + nave * .5f - .2f);
            var hall = Prism(mid.z - nave * .5f, mid.z + nave * .5f, Paint.Plain(pale, .05f), z => new Vector3[] { new(-broad, -1.2f, z), new(broad, -1.2f, z), new(-broad, high, z), new(broad, high, z), new(0, high + rise - .2f, z) });
            s.Solid(hall); s.Block(hall);
            var sideways = Quaternion.Euler(0, 90, 0);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < 4; i++)
                {
                    float t = (i + .5f) / 4f, slope = Mathf.Atan(rise / broad) * Mathf.Rad2Deg, run = Mathf.Sqrt(rise * rise + broad * broad) * 1.13f;
                    s.Box(mid + new Vector3(side * (1 - t) * broad * 1.13f, high + rise - (1 - t) * rise * 1.13f, .25f), new Vector3(run / 4f + .16f, .17f, nave + .9f), i % 2 == 0 ? roof : roofDark, Quaternion.Euler(0, 0, -side * (slope - 1.6f)), .05f);
                }
                for (int i = 0; i < 3; i++)
                {
                    var p = mid + new Vector3(side * broad, 3.6f, (i - 1) * 3.1f);
                    s.Box(p, new Vector3(.2f, 3.6f, 1.2f), StoneDark);
                    s.Box(p, new Vector3(.28f, 3.2f, .85f), i == 1 ? Paint.Hex(0xFF7A5A, .9f) : Paint.Hex(0x6FE0D0, .85f), null, .03f);
                    s.Box(p + new Vector3(side * .5f, -1.2f, 1.55f), new Vector3(1.1f, 6f, .7f), dark);
                    s.Block(p + new Vector3(side * .5f, -1.2f, 1.55f), new Vector3(1.1f, 6f, .7f));
                }
            }
            float ez = nave * .5f + .45f, eave = high - .13f * rise;
            s.Block(Prism(mid.z - nave * .5f, mid.z + ez + .2f, Paint.Plain(roof), z => new Vector3[] { new(-broad * 1.13f, eave - .1f, z), new(broad * 1.13f, eave - .1f, z), new(-broad * 1.13f, eave + .1f, z), new(broad * 1.13f, eave + .1f, z), new(-.3f, high + rise + .16f, z), new(.3f, high + rise + .16f, z) }));
            s.Box(new Vector3(0, high + rise, mid.z + .25f), new Vector3(.74f, .34f, nave + 1.1f), Timber);
            for (float z = wide + 2.6f; z < wide + nave; z += 2f) s.Deck(new Vector3(0, high + rise + .16f, z), .28f);
            s.Done();

            // Two metres of boards along one side of the tower, on struts.
            void Walk(Quaternion way, float corner)
            {
                const float deep = 1.7f;
                var on = way * new Vector3(0, walk - .11f, wide + deep * .5f);
                float along = (wide + corner) * 2f;
                for (int i = 0; i < 7; i++) s.Box(way * new Vector3((i - 3) * along / 7f, walk - .1f + R(r, 0, .03f), wide + deep * .5f), new Vector3(along / 7f * .95f, .16f, deep), i % 2 == 0 ? Board : BoardDark, way);
                s.Block(on, new Vector3(along, .22f, deep), way);
                for (int i = -1; i <= 1; i++) s.Beam(way * new Vector3(i * 2.4f, walk - 2.2f, wide), way * new Vector3(i * 2.4f, walk - .2f, wide + deep * .85f), .18f, .18f, Timber);
                for (int i = -1; i <= 1; i++) s.Deck(way * new Vector3(i * 2.2f, walk, wide + deep * .5f), .8f);
            }
        }

        /// <summary>A ship's mast. Its ship is down there somewhere.</summary>
        public static void Mast(SwampWorld w, System.Random r, Vector3 at, float yaw, float height)
        {
            var s = new Site(w, "Mast", at, yaw, true);
            var tip = new Vector3(R(r, -1f, 1f), height, R(r, -1f, 1f));
            Vector3 On(float t) => tip * t;
            s.Round(Vector3.down * 1.2f, On(.5f), .46f, .36f, 7, BoardDark); s.Round(On(.5f), tip, .36f, .16f, 7, BoardDark);
            s.Post(Vector3.down * .8f, On(.5f), .4f); s.Post(On(.5f), tip, .24f);
            foreach (var (from, to, thick) in new[] { (.08f, .3f, .42f), (.3f, .5f, .38f), (.5f, .75f, .32f), (.75f, 1f, .22f) }) s.Part(Flora.Beam(On(from), On(to), thick, thick * .85f, 7, Paint.Plain(BoardDark, .1f)), Substance.Wood);
            Color32 cloth = Paint.Hex(r.Next(2) == 0 ? 0xD8C49A : 0xC2705A);
            foreach (var (t, wide) in new[] { (.44f, 5.2f), (.84f, 3.4f) })
            {
                var c = On(t) - Vector3.forward * .45f;
                var tilt = Quaternion.Euler(0, 0, R(r, -9f, 9f));
                Vector3 a = c + tilt * Vector3.left * wide, b = c + tilt * Vector3.right * wide;
                s.Round(a, c, .1f, .17f, 5, Timber); s.Round(c, b, .17f, .1f, 5, Timber); s.Post(a, b, .15f);
                s.Part(Flora.Beam(a, b, .16f, .16f, 5, Paint.Plain(Timber, .1f)), Substance.Wood);
                // What is left of the sail.
                for (int i = 0; i < 4; i++)
                {
                    float x0 = Mathf.Lerp(-wide, wide, (i + .06f) / 4f), x1 = Mathf.Lerp(-wide, wide, (i + .97f) / 4f), long_ = wide * R(r, .35f, 1.05f);
                    if (r.Next(4) == 0) continue;
                    Vector3 p = c + tilt * Vector3.right * x0, q = c + tilt * Vector3.right * x1, belly = Vector3.back * R(r, .3f, .8f);
                    s.Solid(Poly(cloth, .1f, p, q, p + Vector3.forward * .05f, q + Vector3.forward * .05f, p + belly + Vector3.down * long_ * .55f, q + belly + Vector3.down * long_ * .55f, Vector3.Lerp(p, q, R(r, .1f, .4f)) + Vector3.down * long_, Vector3.Lerp(p, q, R(r, .6f, .9f)) + Vector3.down * long_ * .9f));
                }
            }
            // The crow's nest.
            var nest = On(.66f);
            var floor = Hull.FromPoints(Shapes.Loft(9, new Ring(-.35f, .9f), new Ring(-.12f, 1.65f), new Ring(0, 1.65f)), Paint.Plain(Board, .1f));
            s.Solid(floor, nest); s.Block(floor, nest); s.Part(floor, Substance.Wood, nest);
            for (int i = 0; i < 9; i++) { var way = Quaternion.Euler(0, i * 40f, 0) * Vector3.forward * 1.56f; if (i % 9 != 0) s.Beam(nest + way, nest + way * 1.06f + Vector3.up * .8f, .3f, .06f, BoardDark); }
            s.Deck(nest, 1.5f);
            for (int i = 0; i < 3; i++) { var way = Quaternion.Euler(0, 60 + i * 120f, 0) * Vector3.forward * 5.5f; way.y = s.Ground(way.x, way.z); s.Round(way, On(.63f), .05f, .05f, 4, Rope); }
            s.Stand(new Vector3(1.2f, height, 1.2f), Tall, 7, left =>
            {
                // A stump with splinters.
                left.Round(Vector3.down * 1.2f, On(.06f), .46f, .42f, 7, BoardDark); left.Post(Vector3.down * .8f, On(.045f), .4f);
                for (int i = 0; i < 5; i++) { var edge = On(.055f) + Quaternion.Euler(0, i * 72f, 0) * Vector3.forward * .27f; left.Beam(edge, edge * 1.1f + Vector3.up * (.4f + i % 3 * .3f), .22f, .1f, i % 2 == 0 ? Board : BoardDark); }
            });
        }

        /// <summary>Barrels, crates and a cart: things to see how big the others are.</summary>
        public static void Goods(SwampWorld w, System.Random r, Vector3 at)
        {
            var s = new Site(w, "Goods", at, R(r, 0, 360f), true);
            Color32 hoop = Paint.Hex(0x4A4058);
            if (r.Next(3) == 0)
            {
                var tip = Quaternion.Euler(R(r, 7f, 13f), 0, R(r, -4f, 4f));
                s.Box(new Vector3(0, 1f, 0), new Vector3(1.6f, .14f, 2.7f), Board, tip);
                foreach (int side in new[] { -1, 1 })
                {
                    s.Box(new Vector3(side * .8f, 1.3f, 0), new Vector3(.1f, .55f, 2.7f), BoardDark, tip);
                    var wheel = Hull.FromPoints(Shapes.Loft(10, new Ring(-.07f, .72f), new Ring(.07f, .72f)), Paint.Plain(Timber));
                    s.Solid(wheel, new Vector3(side * 1f, .7f, .2f), Quaternion.Euler(0, 0, 90)); s.Part(wheel, Substance.Wood, new Vector3(side * 1f, .7f, .2f), Quaternion.Euler(0, 0, 90));
                    s.Part(Crate(new Vector3(.1f, .55f, 2.7f), BoardDark), Substance.Wood, new Vector3(side * .8f, 1.3f, 0), tip);
                }
                s.Part(Crate(new Vector3(1.6f, .14f, 2.7f), Board), Substance.Wood, new Vector3(0, 1f, 0), tip);
                s.Block(new Vector3(0, .8f, 0), new Vector3(2f, 1.5f, 2.7f));
            }
            else
                for (int i = r.Next(2, 5); i > 0; i--)
                {
                    var p = new Vector3(R(r, -1.1f, 1.1f), 0, R(r, -1.1f, 1.1f));
                    p.y = s.Ground(p.x, p.z);
                    var spin = Quaternion.Euler(0, R(r, 0, 360f), 0);
                    if (r.Next(2) == 0)
                    {
                        var barrel = Hull.FromPoints(Shapes.Loft(9, new Ring(0, .36f), new Ring(.55f, .46f), new Ring(1.1f, .36f)), (n, q) => n.y > .8f ? Board : Mathf.Abs(q.y - .55f) > .22f ? BoardDark : hoop);
                        s.Solid(barrel, p, spin); s.Part(barrel, Substance.Wood, p, spin);
                        s.Block(p + Vector3.up * .55f, new Vector3(.7f, 1.1f, .7f), spin);
                    }
                    else
                    {
                        float size = R(r, .7f, 1.1f);
                        s.Box(p + Vector3.up * size * .5f, Vector3.one * size, Board, spin); s.Box(p + Vector3.up * size * .5f, new Vector3(size * 1.05f, size * .16f, size * 1.05f), BoardDark, spin);
                        s.Block(p + Vector3.up * size * .5f, Vector3.one * size, spin);
                        s.Part(Crate(Vector3.one * size, Board), Substance.Wood, p + Vector3.up * size * .5f, spin);
                    }
                }
            s.Stand(new Vector3(2.6f, 1.4f, 2.6f), 5f, 8);
        }

        // ---- the wall ----

        const float WallAt = 76f, High = 42f, Step = 8.7f, Low = -3f;
        const int Blocks = 8;

        /// <summary>A third of a ring, with the hole in the middle of it.</summary>
        /// <param name="front">Which way the hole is, in degrees.</param>
        public static void Wall(SwampWorld w, System.Random r, float front)
        {
            Color32[] courses = { Paint.Hex(0xB9A3A8), Paint.Hex(0xD0B8A6), Paint.Hex(0xE2CEAE) };
            Color32 trim = Paint.Hex(0x8C7C92);
            var ivy = new[] { Paint.Hex(0x6F8A3E), Paint.Hex(0x54733F), Paint.Hex(0xA8863A) };
            float half = Step * .5f * Mathf.Deg2Rad;
            for (int i = -Blocks; i <= Blocks; i++)
            {
                if (i == 0) continue;
                int side = Math.Sign(i), n = Math.Abs(i);
                float yaw = front + i * Step;
                var way = Quaternion.Euler(0, yaw, 0);
                var s = new Site(w, "Wall", way * Vector3.forward * WallAt, yaw);
                // How high it still stands: whole, but for the two beside the hole and the ones at the ends. In its own space the hole is always at the near side.
                float near = n == 1 ? 30f : n == Blocks ? 25f : High, far = n == Blocks - 1 ? 31f : n == Blocks ? 9f : High;
                bool whole = near == High && far == High;

                float Deep(float y) => Mathf.Lerp(4.2f, 2.5f, Mathf.InverseLerp(Low, High, y));
                float Edge(float y, float z, bool hole) => hole && n == 1 ? -(WallAt + z) * Mathf.Tan(half) + Mathf.Lerp(2.4f, 6.5f, Mathf.InverseLerp(0, High, y)) : (hole ? -1 : 1) * (WallAt + z) * Mathf.Tan(half) + (hole ? -.03f : .03f);
                // The corners between two heights.
                List<Vector3> Slice(float a, float b)
                {
                    var pts = new List<Vector3>();
                    foreach (bool hole in new[] { true, false })
                    {
                        float to = Mathf.Min(b, hole ? near : far);
                        foreach (float y in to > a + .01f ? new[] { a, to } : new[] { a })
                            foreach (int o in new[] { -1, 1 }) pts.Add(new Vector3(Edge(y, o * Deep(y), hole) * side, y, o * Deep(y)));
                    }
                    return pts;
                }
                float lowest = Mathf.Min(near, far);
                for (int k = 0; k < 3; k++)
                {
                    float a = k == 0 ? Low : k * 14f, b = (k + 1) * 14f;
                    if (a >= Mathf.Max(near, far) - .5f) break;
                    if (b <= lowest || k == 0) { s.Solid(Hull.FromPoints(Slice(a, Mathf.Min(b, Mathf.Max(lowest, a + 1f))), Paint.Plain(courses[k], .07f))); if (b <= lowest) continue; }
                    // The broken part, above the last whole course.
                    float from = Mathf.Max(a, k == 0 ? lowest : a);
                    s.Solid(Hull.FromPoints(Slice(from, High), Paint.Plain(courses[k], .07f)));
                    break;
                }
                s.Block(Hull.FromPoints(Slice(Low, High), Paint.Plain(trim)));

                float left = Edge(20f, 0, true), right = Edge(20f, 0, false), mid = (left + right) * .5f * side, wide = right - left;
                // Ledges on the inside, deep enough to stand on.
                foreach (float y in new[] { 14f, 28f })
                {
                    if (y > lowest - 2f) continue;
                    float z = -Deep(y) - .5f, length = wide - (n == 1 ? 1.4f : .1f);
                    s.Box(new Vector3(mid, y - .3f, z), new Vector3(length, .6f, 1.9f), trim);
                    s.Block(new Vector3(mid, y - .3f, z), new Vector3(length, .6f, 1.9f));
                    for (int k = -1; k <= 1; k++) s.Deck(new Vector3(mid + k * length * .33f, y, z - .35f), .5f);
                }
                // A rib where it meets the next one.
                if (n < Blocks && far == High)
                {
                    float x = Edge(20f, -3f, false) * side;
                    var rib = Poly(trim, .06f, new(x - 1.3f, Low, -3f), new(x + 1.3f, Low, -3f), new(x - 1.2f, Low, -5.6f), new(x + 1.2f, Low, -5.6f), new(x - .9f, 37f, -2.6f), new(x + .9f, 37f, -2.6f), new(x - .8f, 34.5f, -3.7f), new(x + .8f, 34.5f, -3.7f));
                    s.Solid(rib); s.Block(rib);
                }
                if (whole)
                {
                    for (int k = -1; k <= 1; k++)
                    {
                        s.Deck(new Vector3(mid + k * wide * .3f, High, -.3f), 1.5f);
                        var tooth = new Vector3(mid + k * wide * .32f, High + .8f, 2f);
                        s.Box(tooth, new Vector3(2.1f, 1.7f, .9f), trim); s.Block(tooth, new Vector3(2.1f, 1.7f, .9f));
                    }
                    // Cut at the ends to meet the next one.
                    Vector3 Rim(float y, float z, bool hole) => new(Edge(High, z, hole) * side, High + y, z);
                    var walk = Poly(trim, .06f, Rim(-.51f, -2.8f, true), Rim(-.51f, -2.8f, false), Rim(-.51f, 2.8f, true), Rim(-.51f, 2.8f, false), Rim(.01f, -2.8f, true), Rim(.01f, -2.8f, false), Rim(.01f, 2.8f, true), Rim(.01f, 2.8f, false));
                    s.Solid(walk); s.Block(walk);
                }
                if (whole && n % 2 == 0) Gallery(s, r, mid, R(r, 7f, 9f), Deep(8f)); else if (whole) Gallery(s, r, mid, R(r, 20.5f, 22.5f), Deep(21f));
                if (whole && n % 3 == 0) Crane(s, r, mid);
                if (n == 1) Rubble(s, r, side);

                // Whatever has roots has found a crack in it.
                var green = new Stamp();
                for (int k = r.Next(2, 5); k > 0; k--)
                {
                    float y = R(r, 6f, Mathf.Min(40f, lowest)), x = mid + R(r, -.42f, .42f) * wide;
                    var c = ivy[r.Next(ivy.Length)];
                    green.Leaf.Add(Hull.FromPoints(Shapes.Rock(new Vector3(R(r, 1f, 2.1f), R(r, .5f, 1f), .7f), 12, r.Next()).Moved(new Vector3(x, y, -Deep(y))), (nn, p) => Paint.Vary(nn.y > .1f ? c : ivy[1], p, .12f)));
                    for (int b = r.Next(2, 5); b > 0; b--) Flora.Beard(green, r, new Vector3(x + R(r, -1.2f, 1.2f), y, -Deep(y) - .35f), R(r, 2f, 6f), R(r, .25f, .5f), c);
                }
                s.Hang(w.Sector(s.At).soft, green);
                s.Done();
            }
        }

        /// <summary>Boards on struts on the inside of the wall, for whoever used to mend it.</summary>
        static void Gallery(Site s, System.Random r, float mid, float y, float face)
        {
            const float deep = 2.7f, wide = 7.2f;
            float z = -face - deep * .5f + .1f;
            for (int i = 0; i < 8; i++) s.Box(new Vector3(mid + (i - 3.5f) * wide / 8f, y - .1f + R(r, 0, .04f), z + R(r, -.1f, .1f)), new Vector3(wide / 8f * .95f, .17f, deep), i % 3 == 0 ? BoardDark : Board, Quaternion.Euler(0, R(r, -2f, 2f), 0));
            s.Block(new Vector3(mid, y - .1f, z), new Vector3(wide, .22f, deep));
            for (int k = -1; k <= 1; k++)
            {
                float x = mid + k * wide * .42f;
                s.Beam(new Vector3(x, y - 2.8f, -face + .1f), new Vector3(x, y - .2f, z - deep * .4f), .2f, .2f, Timber);
                s.Beam(new Vector3(x, y - .2f, z - deep * .46f), new Vector3(x, y + 1f, z - deep * .46f), .1f, .1f, Timber);
                s.Deck(new Vector3(mid + k * wide * .32f, y, z), 1.1f);
            }
            // Somebody still lights the lamps.
            var lamp = new Vector3(mid + (r.Next(2) * 2 - 1) * wide * .42f, y + 1.35f, z - deep * .46f);
            s.Box(lamp, new Vector3(.3f, .42f, .3f), Pane); s.Box(lamp + Vector3.up * .26f, new Vector3(.42f, .1f, .42f), Timber);
            s.Lamp(lamp + new Vector3(0, .5f, -.5f), 15f, 1.5f);
            s.Round(new Vector3(mid - wide * .42f, y + .95f, z - deep * .46f), new Vector3(mid, y + .75f, z - deep * .46f), .04f, .04f, 4, Rope);
            s.Round(new Vector3(mid, y + .75f, z - deep * .46f), new Vector3(mid + wide * .42f, y + .95f, z - deep * .46f), .04f, .04f, 4, Rope);
        }

        /// <summary>An arm out over the edge, with nothing on the end of it any more. A hook will do.</summary>
        static void Crane(Site s, System.Random r, float mid)
        {
            Vector3 foot = new(mid + 2.6f, High, .6f), head = foot + new Vector3(0, 6f, -1f), tip = foot + new Vector3(R(r, -2.5f, 1f), 5.2f, -12f), heel = foot + new Vector3(0, 4.6f, 2.4f);
            s.Beam(foot, head, .45f, .45f, Timber); s.Post(foot, head, .28f);
            s.Beam(heel, tip, .36f, .36f, BoardDark); s.Post(heel, tip, .22f);
            s.Beam(foot + Vector3.up * 2.2f, Vector3.Lerp(foot + Vector3.up * 4.9f, tip, .35f), .24f, .24f, Timber);
            s.Round(head, tip, .05f, .05f, 4, Rope);
            var end = tip + Vector3.down * R(r, 5f, 9f);
            s.Round(tip, end, .05f, .05f, 4, Rope);
            s.Solid(Hull.FromPoints(Shapes.Loft(6, new Ring(-.7f, .3f), new Ring(0, .42f), new Ring(.3f, .1f)), Paint.Plain(StoneDark)), end);
        }

        // Heaped up on either side of the hole. The middle has been trodden flat.
        static void Rubble(Site s, System.Random r, int side)
        {
            for (int i = 0; i < 11; i++)
            {
                float size = i < 3 ? R(r, 2.4f, 3.4f) : R(r, .8f, 1.9f);
                var p = new Vector3(side * R(r, -4.2f, .5f), 0, R(r, -11f, 8f));
                if (i < 3) p = new Vector3(side * R(r, -3f, 0), 0, -6f + i * 4.5f);
                p.y = s.Ground(p.x, p.z) + size * .15f;
                var rock = Flora.Rock(r.Next(), size, i % 2 == 0);
                var tilt = Quaternion.Euler(R(r, -20, 20), R(r, 0, 360), R(r, -20, 20));
                s.Solid(rock, p, tilt); s.Block(rock, p, tilt);
            }
        }
    }
}
