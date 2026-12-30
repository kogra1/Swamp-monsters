using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SwampMonsters
{
    /// <summary>The things in the player's hands. Grips sit at the origin, shafts and blades run up +Y, and the business side faces +Z.</summary>
    public static class Models
    {
        static readonly Dictionary<string, Mesh> made = new();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() => made.Clear();

        static readonly Color32 Glove = Paint.Hex(0xF2B632), GloveDark = Paint.Hex(0xC9832B), Sleeve = Paint.Hex(0x4C5A3C), Iron = Paint.Hex(0x625A7A), IronDark = Paint.Hex(0x3C3550),
            Hazard = Paint.Hex(0xF0642E), Wood = Paint.Hex(0xA8704A), Steel = Paint.Hex(0xD3EBDD), Edge = Paint.Hex(0xFFFFF2), Spine = Paint.Hex(0x7DB0A6), Wrap = Paint.Hex(0xC43B4A), Brass = Paint.Hex(0xE8B23C), WireCol = Paint.Hex(0xE4DCC2), Cork = Paint.Hex(0xD9A066), Blank = Paint.Hex(0x2F6F6A);

        static Mesh Get(string name, Action<MeshPaint> build)
        {
            if (made.TryGetValue(name, out var m) && m) return m;
            var p = new MeshPaint();
            build(p);
            return made[name] = p.Build(name);
        }

        static ConvexPoly Beam(Vector3 a, Vector3 b, float ra, float rb, int sides, Color32 c) => Flora.Beam(a, b, ra, rb, sides, Paint.Plain(c, .05f));
        static ConvexPoly Block(Vector3 at, Vector3 size, Color32 c, float top = 1f) => Hull.FromPoints(Shapes.Box(size, top).Moved(at), Paint.Plain(c, .05f));

        static Transform Make(Transform parent, string name, Material mat, int layer, Action<MeshPaint> build)
        {
            var go = new GameObject(name) { layer = layer };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = Get(name, build);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            if (layer == Layers.ViewModel) r.shadowCastingMode = ShadowCastingMode.Off;
            return go.transform;
        }

        static Transform Held(Transform rig, string name, Action<MeshPaint> build) => Make(rig, name, Look.Held, Layers.ViewModel, build);

        // A blocky rubber glove gripping along Y.
        static void Fist(MeshPaint m, float side)
        {
            m.Solid(Block(new Vector3(0, 0, -.012f), new Vector3(.098f, .1f, .092f), Glove, .92f), Vector3.zero, Quaternion.identity, 1, .5f);
            for (int i = 0; i < 4; i++) m.Solid(Block(new Vector3(side * -.012f, -.036f + i * .024f, .042f), new Vector3(.08f, .021f, .032f), i % 2 == 0 ? Glove : GloveDark, .9f), Vector3.zero, Quaternion.identity, 1, 0);
            m.Solid(Beam(new Vector3(side * -.045f, .02f, .02f), new Vector3(side * -.01f, .062f, .05f), .018f, .015f, 5, Glove), Vector3.zero, Quaternion.identity, 1, 0);
        }

        /// <summary>A forearm from the wrist at the origin back along +Z. Aimed at the shoulder every frame, wherever the hand goes.</summary>
        public static Transform Arm(Transform rig, string name) => Held(rig, name, m =>
        {
            m.Solid(Beam(new Vector3(0, 0, .02f), new Vector3(0, 0, .16f), .044f, .062f, 7, GloveDark), Vector3.zero, Quaternion.identity, 1, .5f);
            m.Solid(Beam(new Vector3(0, 0, .15f), new Vector3(0, 0, .75f), .054f, .09f, 7, Sleeve), Vector3.zero, Quaternion.identity, 1, 1);
        });

        public static Transform Hammer(Transform rig) => Held(rig, "Held hammer", m =>
        {
            m.Solid(Beam(new Vector3(0, -.2f, 0), new Vector3(0, .6f, 0), .021f, .026f, 6, Wood), Vector3.zero, Quaternion.identity);
            for (int i = 0; i < 3; i++) m.Solid(Beam(new Vector3(0, .07f + i * .055f, 0), new Vector3(0, .1f + i * .055f, 0), .029f, .029f, 6, i % 2 == 0 ? Wrap : Brass), Vector3.zero, Quaternion.identity, 1, 0);
            var turn = Quaternion.Euler(90, 0, 0);
            var core = Hull.FromPoints(Shapes.Loft(8, new Ring(-.12f, .086f, .086f), new Ring(0, .073f), new Ring(.12f, .086f)), Paint.Plain(IronDark, .05f));
            m.Solid(core, new Vector3(0, .6f, 0), turn);
            for (int s = -1; s <= 1; s += 2)
            {
                var face = Hull.FromPoints(Shapes.Loft(8, new Ring(.09f, .1f), new Ring(.18f, .113f), new Ring(.2f, .096f)), (n, p) => n.y > .9f ? Paint.Hex(0xA79FC0) : Paint.Vary(p.y < .13f ? Hazard : Iron, p, .06f));
                m.Solid(face, new Vector3(0, .6f, 0), Quaternion.Euler(90 * s, 0, 0));
            }
            m.Solid(Block(new Vector3(0, .6f, 0), new Vector3(.105f, .21f, .08f), Brass, .8f), Vector3.zero, Quaternion.identity);
            Fist(m, 1);
        });

        public static Transform Sword(Transform rig) => Held(rig, "Held sword", m =>
        {
            const float w = .052f, t = .011f;
            // Spine and edge are separate slabs, so the edge can shine. The tip is chopped at an angle.
            var back = new List<Vector3>();
            var edge = new List<Vector3>();
            for (int s = -1; s <= 1; s += 2)
            {
                back.Add(new Vector3(s * t, .1f, -w)); back.Add(new Vector3(s * t, .1f, w * .35f)); back.Add(new Vector3(s * t, .78f, -w * .9f)); back.Add(new Vector3(s * t, .86f, w * .35f));
                edge.Add(new Vector3(s * t, .1f, w * .3f)); edge.Add(new Vector3(s * t, .858f, w * .3f));
            }
            edge.Add(new Vector3(0, .12f, w * 1.2f)); edge.Add(new Vector3(0, .93f, w * 1.15f));
            m.Solid(Hull.FromPoints(back, (n, p) => Mathf.Abs(n.x) > .8f ? Steel : Spine), Vector3.zero, Quaternion.identity, 1, .7f);
            m.Solid(Hull.FromPoints(edge, (_, _) => Edge), Vector3.zero, Quaternion.identity, 1, 0);
            m.Solid(Block(new Vector3(0, .084f, .005f), new Vector3(.05f, .03f, .19f), Brass, .85f), Vector3.zero, Quaternion.identity);
            m.Solid(Beam(new Vector3(0, -.09f, 0), new Vector3(0, .08f, 0), .021f, .019f, 6, Wrap), Vector3.zero, Quaternion.identity);
            m.Solid(Beam(new Vector3(0, -.12f, 0), new Vector3(0, -.075f, 0), .03f, .026f, 6, Brass), Vector3.zero, Quaternion.identity);
            Fist(m, 1);
        });

        /// <summary>Thinner than the sword, longer, and bent a little backwards.</summary>
        public static Transform Katana(Transform rig) => Held(rig, "Held katana", m =>
        {
            const int parts = 4;
            Vector3 On(int i) { float k = i / (float)parts; return new Vector3(0, .1f + .86f * k, -.075f * k * k); }
            for (int i = 0; i < parts; i++)
            {
                Vector3 a = On(i), b = On(i + 1);
                float wa = .027f, wb = i == parts - 1 ? .008f : .026f;
                var blade = new List<Vector3>();
                for (int s = -1; s <= 1; s += 2) { blade.Add(a + new Vector3(s * .008f, 0, -wa)); blade.Add(b + new Vector3(s * .008f, 0, -wb)); }
                blade.Add(a + new Vector3(0, 0, wa)); blade.Add(b + new Vector3(0, 0, wb));
                m.Solid(Hull.FromPoints(blade, (n, _) => n.z > .1f ? Edge : n.z < -.8f ? Spine : Steel), Vector3.zero, Quaternion.identity, 1, .5f);
            }
            m.Solid(Beam(new Vector3(0, .078f, 0), new Vector3(0, .1f, 0), .055f, .055f, 8, IronDark), Vector3.zero, Quaternion.identity);
            m.Solid(Beam(new Vector3(0, -.17f, 0), new Vector3(0, .08f, 0), .019f, .02f, 6, Blank), Vector3.zero, Quaternion.identity);
            for (int i = 0; i < 3; i++) m.Solid(Beam(new Vector3(0, -.15f + i * .035f, 0), new Vector3(0, -.137f + i * .035f, 0), .024f, .024f, 6, Brass), Vector3.zero, Quaternion.identity, 1, 0);
            Fist(m, 1);
        });

        public static Transform Mace(Transform rig) => Held(rig, "Held mace", m =>
        {
            m.Solid(Beam(new Vector3(0, -.14f, 0), new Vector3(0, .44f, 0), .02f, .024f, 6, IronDark), Vector3.zero, Quaternion.identity);
            m.Solid(Beam(new Vector3(0, -.17f, 0), new Vector3(0, -.13f, 0), .034f, .028f, 6, Brass), Vector3.zero, Quaternion.identity);
            m.Solid(Hull.FromPoints(Shapes.Loft(8, new Ring(.4f, .04f), new Ring(.47f, .085f), new Ring(.56f, .085f), new Ring(.62f, .04f)), Paint.Plain(Iron, .06f)), Vector3.zero, Quaternion.identity);
            for (int i = 0; i < 6; i++)
            {
                var turn = Quaternion.Euler(0, i * 60, 0);
                m.Solid(Beam(new Vector3(0, .515f, .07f), new Vector3(0, .515f, .145f), .032f, .004f, 4, Steel), Vector3.zero, turn);
            }
            m.Solid(Beam(new Vector3(0, .6f, 0), new Vector3(0, .69f, 0), .03f, .004f, 4, Steel), Vector3.zero, Quaternion.identity);
            Fist(m, 1);
        });

        static void Dagger(MeshPaint m)
        {
            var blade = new List<Vector3> { new(-.008f, .07f, -.022f), new(.008f, .07f, -.022f), new(-.004f, .07f, .026f), new(.004f, .07f, .026f), new(-.006f, .24f, -.018f), new(.006f, .24f, -.018f), new(0, .34f, -.006f), new(0, .24f, .026f) };
            m.Solid(Hull.FromPoints(blade, (n, _) => Mathf.Abs(n.x) > .9f ? Steel : Edge), Vector3.zero, Quaternion.identity, 1, .5f);
            m.Solid(Block(new Vector3(0, .062f, 0), new Vector3(.03f, .02f, .1f), Brass), Vector3.zero, Quaternion.identity, 1, 0);
            m.Solid(Beam(new Vector3(0, -.08f, 0), new Vector3(0, .06f, 0), .017f, .015f, 6, Wrap), Vector3.zero, Quaternion.identity, 1, 0);
        }

        public static Transform Knife(Transform rig) => Held(rig, "Held knife", m => { Dagger(m); Fist(m, 1); });
        /// <summary>One in the air, point first along +Z and twice as big, or nobody would see it.</summary>
        public static Transform ThrownKnife() => Make(null, "Knife", Look.Toon, Layers.Scrap, m =>
        {
            var turn = Quaternion.Euler(90, 0, 0);
            m.Solid(Hull.FromPoints(new List<Vector3> { new(-.008f, .0f, -.03f), new(.008f, .0f, -.03f), new(-.008f, 0, .03f), new(.008f, 0, .03f), new(-.006f, .2f, -.024f), new(.006f, .2f, -.024f), new(0, .3f, 0), new(0, .2f, .03f) }, (_, _) => Edge), Vector3.zero, turn, 1.8f, 0);
            m.Solid(Beam(new Vector3(0, -.14f, 0), Vector3.zero, .017f, .017f, 5, Wrap), Vector3.zero, turn, 1.8f, 0);
        });

        public static Transform Fireball() => Make(null, "Fireball", Look.Toon, Layers.Scrap, m =>
        {
            m.Solid(Hull.FromPoints(Shapes.Rock(new Vector3(.15f, .15f, .22f), 12, 5), (n, _) => n.z > 0 ? Paint.Hex(0xFFF4A8, 1f) : Paint.Hex(0xFF8A2A, 1f)), Vector3.zero, Quaternion.identity);
            m.Solid(Beam(new Vector3(0, 0, -.1f), new Vector3(0, 0, -.6f), .11f, .004f, 6, Paint.Hex(0xF0502A, 1f)), Vector3.zero, Quaternion.identity, 1, 0);
        });

        /// <summary>Guns point along +Z, with the hand round the grip at the origin.</summary>
        public static Transform Revolver(Transform rig) => Held(rig, "Held revolver", m =>
        {
            m.Solid(Beam(new Vector3(0, .085f, .06f), new Vector3(0, .085f, .4f), .019f, .017f, 8, Iron), Vector3.zero, Quaternion.identity);
            m.Solid(Block(new Vector3(0, .108f, .23f), new Vector3(.008f, .012f, .32f), IronDark), Vector3.zero, Quaternion.identity, 1, 0);
            m.Solid(Beam(new Vector3(0, .075f, .02f), new Vector3(0, .075f, .12f), .04f, .04f, 6, Steel), Vector3.zero, Quaternion.identity);
            m.Solid(Block(new Vector3(0, .07f, .02f), new Vector3(.03f, .1f, .16f), IronDark), Vector3.zero, Quaternion.identity);
            m.Solid(Beam(new Vector3(0, .1f, -.05f), new Vector3(0, .15f, -.09f), .012f, .009f, 4, Brass), Vector3.zero, Quaternion.identity, 1, 0);
            m.Solid(Beam(new Vector3(0, .05f, -.02f), new Vector3(0, -.1f, -.05f), .024f, .03f, 6, Wood), Vector3.zero, Quaternion.identity);
            Fist(m, 1);
        });

        public static Transform Shotgun(Transform rig) => Held(rig, "Held shotgun", m =>
        {
            for (int s = -1; s <= 1; s += 2)
            {
                m.Solid(Beam(new Vector3(s * .023f, .085f, .05f), new Vector3(s * .023f, .085f, .52f), .024f, .022f, 8, Iron), Vector3.zero, Quaternion.identity);
                m.Solid(Beam(new Vector3(s * .023f, .085f, .5f), new Vector3(s * .023f, .085f, .53f), .027f, .027f, 8, IronDark), Vector3.zero, Quaternion.identity, 1, 0);
            }
            m.Solid(Block(new Vector3(0, .07f, .03f), new Vector3(.075f, .08f, .15f), Brass, .9f), Vector3.zero, Quaternion.identity);
            m.Solid(Block(new Vector3(0, .05f, .24f), new Vector3(.07f, .045f, .2f), Wood, .8f), Vector3.zero, Quaternion.identity);
            m.Solid(Beam(new Vector3(0, .06f, -.03f), new Vector3(0, -.06f, -.2f), .03f, .045f, 6, Wood), Vector3.zero, Quaternion.identity);
            Fist(m, 1);
        });

        public static Transform Scepter(Transform rig) => Held(rig, "Held scepter", m =>
        {
            m.Solid(Beam(new Vector3(0, -.28f, 0), new Vector3(0, .5f, 0), .017f, .022f, 6, Wood), Vector3.zero, Quaternion.identity);
            m.Solid(Beam(new Vector3(0, .46f, 0), new Vector3(0, .52f, 0), .032f, .045f, 6, Brass), Vector3.zero, Quaternion.identity);
            for (int i = 0; i < 3; i++)
            {
                var turn = Quaternion.Euler(0, i * 120, 0);
                m.Solid(Beam(new Vector3(0, .51f, .035f), new Vector3(0, .61f, .085f), .012f, .01f, 4, Brass), Vector3.zero, turn, 1, 0);
                m.Solid(Beam(new Vector3(0, .61f, .085f), new Vector3(0, .7f, .05f), .01f, .003f, 4, Brass), Vector3.zero, turn, 1, 0);
            }
            m.Solid(Hull.FromPoints(Shapes.Loft(6, new Ring(.53f, .008f), new Ring(.6f, .05f), new Ring(.64f, .046f), new Ring(.72f, .004f)), (n, _) => n.x > 0 ? Paint.Hex(0xBDF4FF, 1f) : Paint.Hex(0x5CC8E0, .8f)), Vector3.zero, Quaternion.identity, 1, 0);
            Fist(m, 1);
        });

        /// <summary>A box to put things in. The lid turns about the edge at the back.</summary>
        public static Transform Chest(out Transform lid)
        {
            var box = Make(null, "Chest", Look.Toon, Layers.Scrap, m =>
            {
                m.Solid(Block(new Vector3(0, .28f, 0), new Vector3(1f, .56f, .66f), Wood, 1.04f), Vector3.zero, Quaternion.identity);
                for (int s = -1; s <= 1; s += 2) m.Solid(Block(new Vector3(s * .36f, .285f, 0), new Vector3(.09f, .59f, .71f), Iron, 1.04f), Vector3.zero, Quaternion.identity);
                m.Solid(Block(new Vector3(0, .57f, 0), new Vector3(.92f, .02f, .58f), Paint.Hex(0xFFD23A, 1f)), Vector3.zero, Quaternion.identity, 1, 0);
            });
            lid = Make(box, "Lid", Look.Toon, Layers.Scrap, m =>
            {
                m.Solid(Block(new Vector3(0, .13f, .34f), new Vector3(1.06f, .26f, .72f), Wood, .7f), Vector3.zero, Quaternion.identity);
                for (int s = -1; s <= 1; s += 2) m.Solid(Block(new Vector3(s * .33f, .135f, .34f), new Vector3(.09f, .28f, .76f), Iron, .7f), Vector3.zero, Quaternion.identity);
                m.Solid(Block(new Vector3(0, .0f, .72f), new Vector3(.16f, .2f, .06f), Brass, .8f), Vector3.zero, Quaternion.identity);
            });
            lid.localPosition = new Vector3(0, .58f, -.34f);
            return box;
        }

        /// <summary>A treble hook under a painted lure, flying along +Z. The line is tied to the eye at the back.</summary>
        static void Lure(MeshPaint m, float size, Vector3 at, Quaternion turn)
        {
            m.Solid(Beam(new Vector3(0, 0, -.2f), new Vector3(0, 0, -.16f), .012f, .012f, 5, Steel), at, turn, size, 0);
            m.Solid(Beam(new Vector3(0, 0, -.17f), new Vector3(0, 0, -.07f), .016f, .042f, 7, Edge), at, turn, size, .5f);
            m.Solid(Beam(new Vector3(0, 0, -.07f), new Vector3(0, 0, .03f), .042f, .018f, 7, Wrap), at, turn, size, .5f);
            for (int i = 0; i < 3; i++)
            {
                // Down the shank, round the bend and back up to a barbed point.
                var spin = turn * Quaternion.Euler(0, 0, i * 120);
                Vector3 a = new(0, .006f, .02f), b = new(0, .02f, .1f), c = new(0, .07f, .135f), d = new(0, .12f, .1f), e = new(0, .135f, .015f);
                m.Solid(Beam(a, b, .012f, .012f, 4, Steel), at, spin, size, 0);
                m.Solid(Beam(b, c, .012f, .013f, 4, Steel), at, spin, size, 0);
                m.Solid(Beam(c, d, .013f, .012f, 4, Steel), at, spin, size, 0);
                m.Solid(Beam(d, e, .012f, .002f, 4, Edge), at, spin, size, 0);
                m.Solid(Beam(Vector3.Lerp(d, e, .55f), new Vector3(0, .1f, .07f), .007f, .001f, 4, Edge), at, spin, size, 0);
            }
        }

        public static GameObject Hook(Transform parent) => Make(parent, "Hook", Look.Toon, Layers.Scrap, m => Lure(m, 1.35f, new Vector3(0, 0, -.06f), Quaternion.identity)).gameObject;

        /// <summary>The hook on a bit of line below the end of the rod, ready to be cast. The line is tied on at the origin and it hangs along +Z.</summary>
        public static Transform Loaded(Transform tip) => Held(tip, "Loaded hook", m =>
        {
            m.Solid(Beam(Vector3.zero, new Vector3(0, 0, .11f), .0016f, .0016f, 4, WireCol), Vector3.zero, Quaternion.identity, 1, 0);
            Lure(m, .5f, new Vector3(0, 0, .2f), Quaternion.identity);
        });

        /// <summary>The fishing rod in the left hand.</summary>
        public sealed class Rod
        {
            public const int Parts = 6;
            public const float From = .15f, PartLength = .155f;
            public Transform Root, Crank, Tip;
            /// <summary>The blank, each piece hanging on the one before, so that it can bend.</summary>
            public readonly Transform[] Pieces = new Transform[Parts];

            /// <summary>Bends it toward a direction in its own space, more and more towards the thin end.</summary>
            public void Bend(Vector3 way, float degrees)
            {
                var axis = Vector3.Cross(Vector3.up, way);
                if (axis.sqrMagnitude < 1e-5f) axis = Vector3.right;
                degrees = Mathf.Min(degrees, Vector3.Angle(Vector3.up, way));
                const float all = Parts * (Parts + 1) * .5f;
                for (int i = 0; i < Parts; i++) Pieces[i].localRotation = Quaternion.AngleAxis(degrees * (i + 1) / all, axis);
            }
        }

        /// <summary>Cork, a reel on top of it, and a blank with rings for the line. The reel is on the -Z side, where its owner can see it.</summary>
        public static Rod FishingRod(Transform rig)
        {
            var rod = new Rod();
            rod.Root = Held(rig, "Fishing rod", m =>
            {
                Fist(m, -1);
                m.Solid(Beam(new Vector3(0, -.23f, 0), new Vector3(0, -.06f, 0), .025f, .021f, 7, Cork), Vector3.zero, Quaternion.identity, 1, .5f);
                m.Solid(Beam(new Vector3(0, -.25f, 0), new Vector3(0, -.225f, 0), .029f, .029f, 7, IronDark), Vector3.zero, Quaternion.identity, 1, 0);
                m.Solid(Beam(new Vector3(0, -.06f, 0), new Vector3(0, .1f, 0), .018f, .018f, 7, IronDark), Vector3.zero, Quaternion.identity, 1, 0);
                m.Solid(Beam(new Vector3(0, .08f, 0), new Vector3(0, .16f, 0), .022f, .013f, 7, Cork), Vector3.zero, Quaternion.identity, 1, .5f);
                // The reel: a foot, two side plates and the line wound up between them.
                m.Solid(Block(ReelAt + new Vector3(0, 0, .045f), new Vector3(.03f, .07f, .03f), Iron), Vector3.zero, Quaternion.identity, 1, 0);
                var turn = Quaternion.Euler(0, 0, 90);
                m.Solid(Hull.FromPoints(Shapes.Loft(9, new Ring(-.032f, .035f), new Ring(.032f, .035f)), (n, p) => Paint.Vary(WireCol, p, .16f)), ReelAt, turn, 1, 1);
                for (int s = -1; s <= 1; s += 2) m.Solid(Hull.FromPoints(Shapes.Loft(9, new Ring(s * .031f, .05f), new Ring(s * .044f, .044f)), Paint.Plain(Hazard, .05f)), ReelAt, turn);
            });
            rod.Crank = Held(rod.Root, "Crank", m =>
            {
                m.Solid(Beam(Vector3.zero, new Vector3(.022f, 0, 0), .009f, .009f, 5, Steel), Vector3.zero, Quaternion.identity, 1, 0);
                m.Solid(Block(new Vector3(.024f, 0, 0), new Vector3(.009f, .1f, .015f), Steel), Vector3.zero, Quaternion.identity, 1, 0);
                for (int s = -1; s <= 1; s += 2) m.Solid(Beam(new Vector3(.025f, s * .046f, 0), new Vector3(.056f, s * .046f, 0), .011f, .013f, 6, Cork), Vector3.zero, Quaternion.identity, 1, 0);
            });
            rod.Crank.localPosition = ReelAt + new Vector3(.042f, 0, 0);

            var on = rod.Root;
            for (int i = 0; i < Rod.Parts; i++)
            {
                float a = Mathf.Lerp(.0115f, .0035f, i / (float)Rod.Parts), b = Mathf.Lerp(.0115f, .0035f, (i + 1f) / Rod.Parts), ring = Mathf.Lerp(.019f, .009f, i / (Rod.Parts - 1f));
                bool first = i == 0;
                var piece = Held(on, "Rod " + i, m =>
                {
                    m.Solid(Beam(Vector3.zero, new Vector3(0, Rod.PartLength, 0), a, b, 6, Blank), Vector3.zero, Quaternion.identity, 1, 0);
                    // A ring at the far end, bound on with red thread, and the line running through it.
                    m.Solid(Beam(new Vector3(0, Rod.PartLength - .024f, 0), new Vector3(0, Rod.PartLength - .004f, 0), b * 1.5f, b * 1.4f, 6, Wrap), Vector3.zero, Quaternion.identity, 1, 0);
                    var at = new Vector3(0, Rod.PartLength - .012f, -b - ring);
                    for (int k = 0; k < 6; k++)
                    {
                        Vector3 p = Quaternion.Euler(0, k * 60, 0) * Vector3.forward * ring, q = Quaternion.Euler(0, k * 60 + 60, 0) * Vector3.forward * ring;
                        m.Solid(Beam(at + p, at + q, .0026f, .0026f, 4, Brass), Vector3.zero, Quaternion.identity, 1, 0);
                    }
                    float before = first ? .085f : Mathf.Lerp(.0115f, .0035f, i / (float)Rod.Parts) + Mathf.Lerp(.019f, .009f, (i - 1f) / (Rod.Parts - 1f));
                    m.Solid(Beam(new Vector3(0, first ? -.05f : -.012f, -before), at, .0016f, .0016f, 4, WireCol), Vector3.zero, Quaternion.identity, 1, 0);
                });
                piece.localPosition = new Vector3(0, i == 0 ? Rod.From : Rod.PartLength, 0);
                rod.Pieces[i] = on = piece;
            }
            rod.Tip = new GameObject("Rod tip").transform;
            rod.Tip.SetParent(on, false);
            rod.Tip.localPosition = new Vector3(0, Rod.PartLength, -.012f);
            return rod;
        }
        static readonly Vector3 ReelAt = new(0, .085f, -.075f);

        public static Transform Boot(Transform rig) => Held(rig, "Boot", m =>
        {
            m.Solid(Beam(new Vector3(0, -.55f, -.32f), new Vector3(0, 0, 0), .1f, .078f, 7, GloveDark), Vector3.zero, Quaternion.identity);
            m.Solid(Hull.FromPoints(new List<Vector3> { new(-.065f, -.05f, -.03f), new(.065f, -.05f, -.03f), new(-.07f, .02f, .09f), new(.07f, .02f, .09f), new(-.06f, .2f, .1f), new(.06f, .2f, .1f), new(-.05f, .24f, .06f), new(.05f, .24f, .06f), new(-.06f, .06f, -.02f), new(.06f, .06f, -.02f) }, Paint.Plain(Glove, .05f)), Vector3.zero, Quaternion.identity);
            m.Solid(Block(new Vector3(0, .1f, .115f), new Vector3(.15f, .33f, .035f), IronDark, 1f), Vector3.zero, Quaternion.Euler(6, 0, 0));
        });
    }
}
