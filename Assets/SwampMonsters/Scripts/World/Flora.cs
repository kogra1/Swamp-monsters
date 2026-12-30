using System;
using System.Collections.Generic;
using UnityEngine;

namespace SwampMonsters
{
    /// <summary>Scenery built once as a list of solids, then stamped around the map at different sizes and angles.</summary>
    public sealed class Stamp
    {
        public readonly List<ConvexPoly> Wood = new(), Leaf = new();
        /// <summary>The trunk from the ground up: its middle, and how thick it is there.</summary>
        public readonly List<(Vector3 at, float r)> Trunk = new();
        /// <summary>The parts of it that are in the way, as capsules.</summary>
        public readonly List<(Vector3 a, Vector3 b, float r)> Limbs = new();
        /// <summary>Treetops, for a hook to hold in.</summary>
        public readonly List<ConvexPoly> Crowns = new();
        /// <summary>What grows on it that can be stood on.</summary>
        public readonly List<(ConvexPoly shape, SwampWorld.Deck deck)> Ledges = new();

        public void Solid(Vector3 a, Vector3 b, float r) => Limbs.Add((a, b, r));

        public (Vector3 at, float r) TrunkAt(float y)
        {
            int i = 0;
            while (i < Trunk.Count - 2 && Trunk[i + 1].at.y < y) i++;
            var (a, ra) = Trunk[i];
            var (b, rb) = Trunk[i + 1];
            float t = Mathf.InverseLerp(a.y, b.y, y);
            return (Vector3.Lerp(a, b, t), Mathf.Lerp(ra, rb, t));
        }

        public void Place(MeshPaint wood, MeshPaint leaf, Vector3 at, Quaternion turn, float scale)
        {
            wood.Anchor = leaf.Anchor = at;
            foreach (var p in Wood) wood.Solid(p, at, turn, scale);
            foreach (var p in Leaf) leaf.Solid(p, at, turn, scale);
        }
    }

    public static class Flora
    {
        static readonly Color32 Bark = Paint.Hex(0x7A5560), BarkDark = Paint.Hex(0x4E3650), BarkPale = Paint.Hex(0xA98A84), Moss = Paint.Hex(0x7E8F3A);

        /// <summary>A tapered beam between two points.</summary>
        public static ConvexPoly Beam(Vector3 a, Vector3 b, float ra, float rb, int sides, Func<Vector3, Vector3, Color32> paint, float twist = 0)
        {
            var axis = b - a;
            var turn = Quaternion.FromToRotation(Vector3.up, axis.normalized);
            var pts = Shapes.Loft(sides, new Ring(Vector3.zero, ra, ra, twist), new Ring(new Vector3(0, axis.magnitude, 0), rb, rb, twist + .35f)).Turned(turn).Moved(a);
            return Hull.FromPoints(pts, paint);
        }

        static float R(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);

        static Func<Vector3, Vector3, Color32> BarkPaint(Color32 c) => (n, p) => Paint.Vary(n.y > .45f ? Moss : p.y < .6f ? BarkDark : c, p, .1f);

        static Func<Vector3, Vector3, Color32> LeafPaint(Color32 top, Color32 under) => (n, p) => Paint.Vary(n.y > .1f ? top : under, p + n, .12f);

        /// <summary>A swollen, leaning swamp tree on stilt roots.</summary>
        public static Stamp Cypress(int seed, Color32 top, Color32 under)
        {
            var r = new System.Random(seed);
            var s = new Stamp();
            float height = R(r, 7f, 10f), girth = R(r, .42f, .62f);
            var lean = new Vector3(R(r, -1, 1), 0, R(r, -1, 1)) * .9f;
            Vector3 p = new(0, -.6f, 0);
            const int parts = 4;
            var joints = new List<Vector3> { p };
            for (int i = 1; i <= parts; i++)
            {
                float t = i / (float)parts;
                var q = new Vector3(lean.x * t * t + R(r, -.25f, .25f), height * t, lean.z * t * t + R(r, -.25f, .25f));
                s.Wood.Add(Beam(p, q, girth * Mathf.Lerp(1.25f, .4f, (i - 1f) / parts), girth * Mathf.Lerp(1.25f, .4f, t), 6, BarkPaint(Bark), i));
                joints.Add(p = q);
            }
            int roots = r.Next(4, 7);
            for (int i = 0; i < roots; i++)
            {
                float a = i * 6.283f / roots + R(r, -.3f, .3f);
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var knee = dir * girth * R(r, 1.7f, 2.2f) + Vector3.up * R(r, .45f, .9f);
                s.Wood.Add(Beam(dir * girth * .5f + Vector3.up * R(r, 1.2f, 1.8f), knee, girth * .34f, girth * .26f, 5, BarkPaint(Bark), i));
                s.Wood.Add(Beam(knee, dir * girth * R(r, 3f, 4.2f) + Vector3.down * .7f, girth * .26f, girth * .1f, 5, BarkPaint(BarkDark), i));
            }
            int boughs = r.Next(3, 5);
            for (int i = 0; i < boughs; i++)
            {
                float a = i * 6.283f / boughs + R(r, -.4f, .4f);
                var from = Vector3.Lerp(joints[2], joints[4], R(r, .1f, .8f));
                var to = from + new Vector3(Mathf.Cos(a), R(r, .25f, .6f), Mathf.Sin(a)) * R(r, 1.8f, 3f);
                s.Wood.Add(Beam(from, to, girth * .3f, girth * .12f, 5, BarkPaint(Bark), i));
                Canopy(s, r, to, R(r, 1.3f, 2f), top, under);
            }
            Canopy(s, r, joints[4] + Vector3.up * .3f, R(r, 1.8f, 2.5f), top, under);
            s.Solid(new Vector3(0, -.5f, 0), joints[3], girth * .95f);
            return s;
        }

        public static void Canopy(Stamp s, System.Random r, Vector3 at, float size, Color32 top, Color32 under)
        {
            var crown = Hull.FromPoints(Shapes.Rock(new Vector3(size, size * R(r, .32f, .5f), size * R(r, .8f, 1.1f)), 15, r.Next()).Moved(at), LeafPaint(top, under));
            s.Leaf.Add(crown);
            s.Crowns.Add(crown);
            for (int i = r.Next(3, 6); i > 0; i--)
            {
                float a = R(r, 0, 6.283f), d = size * R(r, .45f, .85f);
                Beard(s, r, at + new Vector3(Mathf.Cos(a) * d, -.05f, Mathf.Sin(a) * d), R(r, .7f, 2.1f), R(r, .09f, .2f), under);
            }
        }

        /// <summary>A beard of moss.</summary>
        public static void Beard(Stamp s, System.Random r, Vector3 at, float length, float width, Color32 color)
        {
            float a = R(r, 0, 6.283f);
            s.Leaf.Add(Hull.FromPoints(Shapes.Loft(4, new Ring(at, width, width * .35f, a), new Ring(at + Vector3.down * length * .45f, width * .8f, width * .3f, a), new Ring(at + Vector3.down * length, 0, 0)), LeafPaint(color, color)));
        }

        /// <summary>Bare, broken and clawing.</summary>
        public static Stamp Dead(int seed)
        {
            var r = new System.Random(seed);
            var s = new Stamp();
            float height = R(r, 4f, 7f), girth = R(r, .24f, .36f);
            Vector3 p = new(0, -.5f, 0), dir = Vector3.up, top = p;
            for (int i = 0; i < 4; i++)
            {
                dir = (dir + new Vector3(R(r, -.35f, .35f), 0, R(r, -.35f, .35f))).normalized;
                var q = p + dir * (height / 4f);
                s.Wood.Add(Beam(p, q, girth * (1.2f - i * .24f), girth * (1.2f - (i + 1) * .24f), 5, BarkPaint(BarkPale), i));
                if (i > 0)
                {
                    float a = R(r, 0, 6.283f);
                    var elbow = q + new Vector3(Mathf.Cos(a), .35f, Mathf.Sin(a)) * R(r, .7f, 1.4f);
                    s.Wood.Add(Beam(q, elbow, girth * .4f, girth * .24f, 4, BarkPaint(BarkPale), i));
                    s.Wood.Add(Beam(elbow, elbow + new Vector3(Mathf.Cos(a + .9f), .9f, Mathf.Sin(a + .9f)) * R(r, .5f, 1.1f), girth * .22f, .015f, 4, BarkPaint(BarkPale), i));
                }
                if (i == 2) top = q;
                p = q;
            }
            s.Solid(new Vector3(0, -.4f, 0), top, girth * 1.05f);
            return s;
        }

        public static ConvexPoly Rock(int seed, float size, bool mossy = true)
        {
            Color32 grey = Paint.Hex(0x8F8A94), dark = Paint.Hex(0x5C5468);
            return Hull.FromPoints(Shapes.Rock(new Vector3(size, size * .68f, size * .85f), 14, seed, .3f), (n, p) => Paint.Vary(n.y > .72f && mossy ? Moss : n.y > -.1f ? grey : dark, p, .1f));
        }

        public static void Reeds(MeshPaint m, Vector3 at, System.Random r, float scale)
        {
            m.Anchor = at;
            int blades = r.Next(5, 9);
            for (int i = 0; i < blades; i++)
            {
                float a = R(r, 0, 6.283f), h = R(r, .7f, 1.7f) * scale, w = R(r, .025f, .05f) * scale;
                var foot = at + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * R(r, 0, .4f) * scale;
                Vector3 bend = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * h * R(r, .1f, .35f), side = new Vector3(-Mathf.Sin(a + 1), 0, Mathf.Cos(a + 1)) * w;
                var c = Paint.Vary(i % 3 == 0 ? Paint.Hex(0xC8A24A) : Paint.Hex(0x8C9A3C), foot, .15f);
                Vector3 mid = foot + Vector3.up * h * .6f + bend * .35f, tip = foot + Vector3.up * h + bend;
                m.Quad(foot - side, mid - side, mid + side, foot + side, c, 0);
                m.Tri(mid - side, tip, mid + side, c, 0);
                if (i % 3 == 0) m.Solid(Cattail, mid + (tip - mid) * .5f, Quaternion.FromToRotation(Vector3.up, tip - mid), scale, 0);
            }
        }

        static ConvexPoly cattail;
        static ConvexPoly Cattail => cattail ??= Hull.FromPoints(Shapes.Loft(5, new Ring(-.16f, .035f), new Ring(.16f, .035f)), Paint.Plain(Paint.Hex(0x7A4030)));

        public static void Mushroom(MeshPaint m, Vector3 at, float size, System.Random r, Color32 cap)
        {
            var lean = Quaternion.Euler(R(r, -14, 14), R(r, 0, 360), R(r, -14, 14));
            m.Solid(Beam(Vector3.zero, Vector3.up * size, size * .16f, size * .11f, 5, Paint.Plain(Paint.Hex(0xE8D9B0, .15f))), at, lean);
            var dome = Shapes.Loft(7, new Ring(size * .85f, size * .52f), new Ring(size * 1.05f, size * .4f), new Ring(size * 1.24f, size * .12f));
            m.Solid(Hull.FromPoints(dome, (n, p) => n.y < -.5f ? Paint.Hex(0xFFF0C0, .5f) : Paint.Vary(cap, p, .08f)), at, lean);
        }

        public static void LilyPad(MeshPaint m, Vector3 at, float size, System.Random r)
        {
            m.Anchor = at;
            var c = Paint.Vary(Paint.Hex(0x7FA83E), at, .15f);
            float spin = R(r, 0, 6.283f);
            for (int i = 0; i < 7; i++)   // one of eight wedges is missing, as in any self-respecting lily pad
            {
                float a = spin + i * .785f, b = a + .785f;
                m.Tri(at, at + new Vector3(Mathf.Cos(b), 0, Mathf.Sin(b)) * size, at + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * size, c, .4f);
            }
            if (r.Next(4) == 0) m.Solid(Hull.FromPoints(Shapes.Loft(5, new Ring(0, .02f), new Ring(.1f, .13f), new Ring(.2f, .05f)), Paint.Plain(Paint.Hex(0xF29BB5))), at, Quaternion.identity, 1, 0);
        }
    }
}
