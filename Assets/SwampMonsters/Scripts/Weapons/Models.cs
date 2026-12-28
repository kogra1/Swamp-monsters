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
            Hazard = Paint.Hex(0xF0642E), Wood = Paint.Hex(0xA8704A), Steel = Paint.Hex(0xD3EBDD), Edge = Paint.Hex(0xFFFFF2), Spine = Paint.Hex(0x7DB0A6), Wrap = Paint.Hex(0xC43B4A), Brass = Paint.Hex(0xE8B23C), WireCol = Paint.Hex(0xE4DCC2);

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

        /// <summary>A three-pronged grapnel flying along +Z.</summary>
        static void Grapnel(MeshPaint m, float size, Vector3 at, Quaternion turn)
        {
            m.Solid(Beam(new Vector3(0, 0, -.17f), new Vector3(0, 0, .09f), .02f, .028f, 5, Iron), at, turn, size, 0);
            for (int i = 0; i < 3; i++)
            {
                var spin = turn * Quaternion.Euler(0, 0, i * 120);
                m.Solid(Beam(new Vector3(0, 0, .08f), new Vector3(0, .095f, .075f), .024f, .02f, 4, Steel), at, spin, size, 0);
                m.Solid(Beam(new Vector3(0, .09f, .085f), new Vector3(0, .15f, -.045f), .021f, .003f, 4, Edge), at, spin, size, 0);
            }
        }

        public static GameObject Hook(Transform parent) => Make(parent, "Hook", Look.Toon, Layers.Scrap, m => Grapnel(m, 1.15f, new Vector3(0, 0, -.06f), Quaternion.identity)).gameObject;

        /// <summary>Right hand holding the hook, ready to throw.</summary>
        public static Transform HeldHook(Transform rig) => Held(rig, "Held hook", m => { Grapnel(m, .95f, new Vector3(0, .14f, .02f), Quaternion.Euler(-80, 0, 0)); Fist(m, 1); });
        public static Transform EmptyHand(Transform rig) => Held(rig, "Empty hand", m => Fist(m, 1));

        /// <summary>Left hand with the wire drum strapped to it.</summary>
        public static Transform Spool(Transform rig) => Held(rig, "Spool", m =>
        {
            Fist(m, -1);
            var turn = Quaternion.Euler(0, 0, 90);
            var at = new Vector3(0, .085f, .02f);
            m.Solid(Hull.FromPoints(Shapes.Loft(9, new Ring(-.045f, .058f), new Ring(.045f, .058f)), (n, p) => Paint.Vary(Mathf.Abs(n.y) > .8f ? IronDark : WireCol, p, .14f)), at, turn, 1, 1);
            for (int s = -1; s <= 1; s += 2) m.Solid(Hull.FromPoints(Shapes.Loft(9, new Ring(s * .044f, .082f), new Ring(s * .06f, .076f)), Paint.Plain(Hazard, .05f)), at, turn);
            m.Solid(Beam(at + new Vector3(0, -.02f, .04f), at + new Vector3(0, .015f, .16f), .02f, .014f, 5, Iron), Vector3.zero, Quaternion.identity);
        });

        public static Transform Boot(Transform rig) => Held(rig, "Boot", m =>
        {
            m.Solid(Beam(new Vector3(0, -.55f, -.32f), new Vector3(0, 0, 0), .1f, .078f, 7, GloveDark), Vector3.zero, Quaternion.identity);
            m.Solid(Hull.FromPoints(new List<Vector3> { new(-.065f, -.05f, -.03f), new(.065f, -.05f, -.03f), new(-.07f, .02f, .09f), new(.07f, .02f, .09f), new(-.06f, .2f, .1f), new(.06f, .2f, .1f), new(-.05f, .24f, .06f), new(.05f, .24f, .06f), new(-.06f, .06f, -.02f), new(.06f, .06f, -.02f) }, Paint.Plain(Glove, .05f)), Vector3.zero, Quaternion.identity);
            m.Solid(Block(new Vector3(0, .1f, .115f), new Vector3(.15f, .33f, .035f), IronDark, 1f), Vector3.zero, Quaternion.Euler(6, 0, 0));
        });
    }
}
