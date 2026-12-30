using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace SwampMonsters.Tests
{
    public class SpanTests
    {
        readonly List<GameObject> made = new();
        [TearDown] public void Clear() { foreach (var g in made) Object.DestroyImmediate(g); made.Clear(); }

        void Trunk(Vector3 at, float radius)
        {
            var g = new GameObject("Trunk");
            var c = g.AddComponent<CapsuleCollider>();
            c.radius = radius; c.height = 40; g.transform.position = at;
            made.Add(g);
            Physics.SyncTransforms();
        }

        static Vector3 Round(float turns, float far) => new(-Mathf.Cos(turns * Mathf.PI * 2) * far, 5, Mathf.Sin(turns * Mathf.PI * 2) * far);

        [Test]
        public void Runs_straight_with_nothing_in_the_way()
        {
            var s = new Span(); s.Follow(Vector3.up * 5, new Vector3(3, 9, 0));
            Assert.AreEqual(5, s.Length, 1e-4f); Assert.AreEqual(Vector3.up * 5, s.Bend); Assert.AreEqual(0, s.Corners.Count);
        }

        [Test]
        public void Goes_round_a_trunk_like_a_wire_would_and_comes_off_again()
        {
            const float r = 1.7f, far = 9f;
            Trunk(Vector3.zero, r);
            // The hook is in something 6 m to the left. Somebody 9 m out runs round the trunk one and a half times and back.
            var hook = new Vector3(-6, 5, 0); var s = new Span();
            float Snug(float turns)
            {
                // Two tangents and the arc between them.
                float arc = turns * Mathf.PI * 2 - Mathf.Acos(r / 6f) - Mathf.Acos(r / far);
                return Mathf.Sqrt(36 - r * r) + Mathf.Sqrt(far * far - r * r) + arc * r;
            }
            for (float t = .02f; t < 1.5f; t += .004f)
            {
                s.Follow(hook, Round(t, far));
                if (t > .6f) Assert.AreEqual(Snug(t), s.Length, .06f * Snug(t), $"after {t:0.00} turns, {s.Corners.Count} corners");
            }
            Assert.That(s.Corners.Count, Is.InRange(8, 45));
            Assert.Less((s.Bend.Flat()).magnitude, r + .5f, "the last corner is on the trunk");
            for (float t = 1.5f; t > .02f; t -= .004f) s.Follow(hook, Round(t, far));
            Assert.AreEqual(0, s.Corners.Count); Assert.AreEqual((Round(.02f, far) - hook).magnitude, s.Length, .05f);
        }

        // The hook sits on the skin of what it is in, which must not count as being in its own way.
        [Test]
        public void A_hook_in_the_side_of_a_trunk_is_not_in_its_own_way()
        {
            Trunk(Vector3.zero, 1.7f);
            var s = new Span(); s.Follow(new Vector3(-1.7f, 5, 0), new Vector3(-9, 3, 2));
            Assert.AreEqual(0, s.Corners.Count);
            s.Follow(new Vector3(-1.7f, 5, 0), new Vector3(9, 3, 2));
            Assert.Greater(s.Corners.Count, 0, "but from the far side it is");
        }
    }
}
