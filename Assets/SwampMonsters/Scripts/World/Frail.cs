using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace SwampMonsters
{
    /// <summary>
    /// Something people have put up: a house, a mast, a few crates. It stands until somebody tall enough walks into it or
    /// something heavy enough lands on it. Then it comes down, for good.
    /// </summary>
    public sealed class Frail : MonoBehaviour
    {
        /// <summary>One solid part of it. Those are what it breaks up into.</summary>
        public struct Part { public ConvexPoly Shape; public Vector3 At; public Quaternion Turn; public Substance Made; }

        /// <summary>How hard something has to land on a house to bring it down, in kg m/s. The hips of a giant who falls on it from his full height will do.</summary>
        const float Sturdy = 3200f;
        /// <summary>Every piece needs a mesh and a collision hull of its own, so they take a few steps to appear. The dust hides it.</summary>
        const int AtOnce = 5;

        /// <summary>The middle of it, at the bottom.</summary>
        public Vector3 Foot { get; private set; }
        public Quaternion Turn { get; private set; }
        /// <summary>How long, how high and how deep it is.</summary>
        public Vector3 Size { get; private set; }
        /// <summary>How tall somebody has to be to walk through it as if it were not there.</summary>
        public float Tough { get; private set; }
        public bool Fallen { get; private set; }

        SwampWorld world;
        List<Part> parts;
        List<int> posts;
        List<SwampWorld.Deck> decks;
        int pieces;
        Action<Site> remains;
        readonly Queue<(ConvexPoly shape, Part of)> loose = new();
        Vector3 way;
        static readonly Collider[] near = new Collider[16];

        internal void Stand(SwampWorld w, Vector3 foot, Quaternion turn, Vector3 size, float tough, int into, List<Part> of, List<int> itsPosts, List<SwampWorld.Deck> itsDecks, Action<Site> leaves)
        {
            world = w; Foot = foot; Turn = turn; Size = size; Tough = tough; pieces = into; parts = of; posts = itsPosts; decks = itsDecks; remains = leaves;
            enabled = false;
            w.Frails.Add(this);
        }

        /// <summary>Whether something this thick, from one point to another, is anywhere in it.</summary>
        public bool Meets(Vector3 a, Vector3 b, float thick)
        {
            var back = Quaternion.Inverse(Turn);
            a = back * (a - Foot); b = back * (b - Foot);
            int n = 1 + Mathf.CeilToInt((b - a).magnitude / .8f);
            for (int i = 0; i <= n; i++)
            {
                var p = Vector3.Lerp(a, b, i / (float)n);
                float x = Mathf.Max(0, Mathf.Abs(p.x) - Size.x * .5f), y = Mathf.Max(0, Mathf.Abs(p.y - Size.y * .5f) - Size.y * .5f), z = Mathf.Max(0, Mathf.Abs(p.z) - Size.z * .5f);
                if (x * x + y * y + z * z < thick * thick) return true;
            }
            return false;
        }

        /// <summary>Whether a hook at this point is in some part of it.</summary>
        public bool Holds(Vector3 p)
        {
            int n = Physics.OverlapSphereNonAlloc(p, .2f, near, 1 << Layers.Frail, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (near[i].transform.IsChildOf(transform)) return true;
            return false;
        }

        /// <summary>Something has landed on it.</summary>
        public void Struck(float momentum, Vector3 along) { if (momentum > Sturdy * Mathf.Clamp01(Size.y / 9f)) Fall(along); }

        /// <param name="along">Which way whoever did it was going.</param>
        public void Fall(Vector3 along)
        {
            if (Fallen) return;
            Fallen = true;
            way = along.Flat().sqrMagnitude > .01f ? along.Flat().normalized : Vector3.forward;
            Wire.LetGo(this);
            foreach (Transform t in transform) { t.gameObject.SetActive(false); Destroy(t.gameObject); }
            world.Cleared(this, posts, decks);

            BreakUp();
            enabled = true;
            float wide = Mathf.Max(Size.x, Size.z) * .5f, big = Mathf.Clamp01(Size.y / 10f);
            Fx.Collapse(Foot, Mathf.Max(wide, Size.y * .16f), Size.y);
            if (big > .3f) Sfx.Play(Sound.Crash, Foot + Vector3.up * 2f, .4f + big * .6f, Mathf.Lerp(1.35f, .8f, big), 60f + Size.y * 6f);
            else Sfx.Play(Sound.Crack, Foot + Vector3.up * 2f, .5f + big * .5f, Mathf.Lerp(1.1f, .5f, big));
            Feel.ShakeAt(Foot, big, 8f + Size.y * 5f);

            var s = new Site(world, transform, Foot, Turn);
            remains?.Invoke(s);
            s.Done();
        }

        // The biggest piece goes in two, across its long side, until there are enough of them.
        void BreakUp()
        {
            var list = new List<(ConvexPoly shape, Part of)>();
            foreach (var p in parts) list.Add((p.Shape, p));
            for (int tries = 0; list.Count < pieces && tries < pieces * 2; tries++)
            {
                int big = 0;
                for (int i = 1; i < list.Count; i++) if (list[i].shape.Volume > list[big].shape.Volume) big = i;
                var (shape, of) = list[big];
                var e = shape.Bounds.extents;
                var n = ((e.x > e.y && e.x > e.z ? Vector3.right : e.y > e.z ? Vector3.up : Vector3.forward) + Random.insideUnitSphere * .7f).normalized;
                if (!shape.Split(n, Vector3.Dot(n, shape.Centroid), out var a, out var b)) continue;
                list[big] = (a, of);
                list.Add((b, of));
            }
            foreach (var l in list) loose.Enqueue(l);
        }

        void FixedUpdate()
        {
            for (int i = 0; i < AtOnce && loose.Count > 0; i++)
            {
                var (shape, of) = loose.Dequeue();
                var c = Chunk.Spawn(new Mold(shape, of.Made.Inside), Foot + Turn * of.At, Turn * of.Turn, of.Made, Role.Scrap, null, 160f, true);
                var arm = c.Centre - Foot;
                // Outwards, and over in the direction it was pushed: the higher up, the further.
                c.Body.linearVelocity = arm.Flat().normalized * Random.Range(1f, 3.5f) + way * (1.5f + arm.y * .32f) + Vector3.up * Random.Range(-1f, 2.5f);
                c.Body.angularVelocity = Vector3.Cross(Vector3.up, way) * Random.Range(.3f, 1.2f) + Random.insideUnitSphere * .7f;
                Scraps.Add(c, Random.Range(5f, 9f));
                c.Body.excludeLayers = Layers.MonsterMask;      // it is not to trip whoever did it
            }
            if (loose.Count == 0) enabled = false;
        }
    }
}
