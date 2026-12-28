using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace SwampMonsters.Tests
{
    public class ConvexPolyTests
    {
        static readonly Color32 White = new(255, 255, 255, 255);

        static ConvexPoly Cube() => Hull.FromPoints(new[]
        {
            new Vector3(-.5f, -.5f, -.5f), new Vector3(.5f, -.5f, -.5f), new Vector3(-.5f, .5f, -.5f), new Vector3(.5f, .5f, -.5f),
            new Vector3(-.5f, -.5f, .5f), new Vector3(.5f, -.5f, .5f), new Vector3(-.5f, .5f, .5f), new Vector3(.5f, .5f, .5f),
        }, (_, _) => White);

        static ConvexPoly Rock(int seed) => Hull.FromPoints(Shapes.Rock(new Vector3(.6f, .4f, .8f), 14, seed), (_, _) => White);

        // Every directed edge must be matched by exactly one edge running the other way: no holes, no T-junctions.
        static void AssertClosed(ConvexPoly p, string what)
        {
            var edges = new HashSet<(int, int)>();
            foreach (var f in p.Faces)
                for (int i = 0; i < f.Loop.Length; i++)
                    Assert.IsTrue(edges.Add((f.Loop[i], f.Loop[(i + 1) % f.Loop.Length])), $"{what}: duplicated edge");
            foreach (var (a, b) in edges) Assert.IsTrue(edges.Contains((b, a)), $"{what}: open edge {a}-{b}");
        }

        [Test]
        public void Hull_of_a_cube_has_six_quads_and_unit_volume()
        {
            var c = Cube();
            Assert.AreEqual(6, c.Faces.Length);
            foreach (var f in c.Faces) Assert.AreEqual(4, f.Loop.Length);
            Assert.AreEqual(1f, c.Volume, 1e-4f);
            Assert.Less(c.Centroid.magnitude, 1e-4f);
        }

        [Test]
        public void Hull_drops_points_inside_the_shape()
        {
            var pts = new List<Vector3>(Cube().Verts) { Vector3.zero, new(.2f, .1f, -.3f) };
            Assert.AreEqual(8, Hull.FromPoints(pts, (_, _) => White).Verts.Length);
        }

        [Test]
        public void Hulls_of_random_rocks_are_closed_with_outward_faces()
        {
            for (int seed = 0; seed < 60; seed++)
            {
                var r = Rock(seed);
                Assert.Greater(r.Faces.Length, 8, "rock " + seed);
                AssertClosed(r, "rock " + seed);
                for (int i = 0; i < r.Faces.Length; i++)
                    Assert.Greater(Vector3.Dot(r.FaceNormal(i), r.FaceCentre(i) - r.Centroid), 0f, "rock " + seed);
            }
        }

        [Test]
        public void Cross_section_area_depends_on_the_cut_angle()
        {
            Assert.AreEqual(1f, Cube().CrossSection(Vector3.up, 0f), 1e-3f);
            Assert.AreEqual(Mathf.Sqrt(2f), Cube().CrossSection(new Vector3(1, 1, 0).normalized, 0f), 1e-3f);
            Assert.AreEqual(0f, Cube().CrossSection(Vector3.up, 2f), 1e-6f);
        }

        [Test]
        public void Splitting_conserves_volume_and_leaves_two_closed_solids()
        {
            var rng = new System.Random(5);
            for (int seed = 0; seed < 60; seed++)
            {
                var r = Rock(seed);
                var n = new Vector3((float)rng.NextDouble() - .5f, (float)rng.NextDouble() - .5f, (float)rng.NextDouble() - .5f).normalized;
                float d = Vector3.Dot(n, r.Centroid) + ((float)rng.NextDouble() - .5f) * .3f;
                Assert.IsTrue(r.Split(n, d, out var above, out var below), "seed " + seed);
                Assert.AreEqual(r.Volume, above.Volume + below.Volume, r.Volume * 1e-3f);
                AssertClosed(above, "above " + seed); AssertClosed(below, "below " + seed);
                foreach (var v in above.Verts) Assert.GreaterOrEqual(Vector3.Dot(n, v) - d, -1e-3f);
                foreach (var v in below.Verts) Assert.LessOrEqual(Vector3.Dot(n, v) - d, 1e-3f);
            }
        }

        [Test]
        public void The_fresh_cut_is_one_cap_face_on_each_half()
        {
            Cube().Split(Vector3.up, .1f, out var above, out var below);
            Assert.AreEqual(1, System.Array.FindAll(above.Faces, f => f.Kind == FaceKind.Cap).Length);
            Assert.AreEqual(1, System.Array.FindAll(below.Faces, f => f.Kind == FaceKind.Cap).Length);
        }

        [Test]
        public void A_cut_that_misses_or_only_grazes_does_nothing()
        {
            Assert.IsFalse(Cube().Split(Vector3.up, .5f, out _, out _), "flush with a face");
            Assert.IsFalse(Cube().Split(Vector3.up, 3f, out _, out _), "clean miss");
            Assert.IsFalse(Cube().Split(new Vector3(1, 1, 1).normalized, Mathf.Sqrt(3) / 2, out _, out _), "touching one corner");
        }

        // The sword outlines what it is going to cut, so it must not outline something that then refuses to be cut.
        [Test]
        public void There_is_a_section_to_show_exactly_where_a_cut_would_work()
        {
            Random.InitState(3); int cut = 0, missed = 0;
            for (int i = 0; i < 400; i++)
            {
                var p = Rock(i % 20);
                var n = Random.onUnitSphere;
                float d = Vector3.Dot(n, p.Bounds.center) + Random.Range(-1f, 1f) * p.Bounds.extents.magnitude;
                bool works = p.Split(n, d, out _, out _);
                Assert.AreEqual(works, p.CrossSection(n, d) > 0, $"rock {i % 20}, normal {n}, distance {d}");
                if (works) cut++; else missed++;
            }
            Assert.Greater(cut, 100); Assert.Greater(missed, 50);
        }

        [Test]
        public void A_cut_exactly_through_existing_corners_works()
        {
            Assert.IsTrue(Cube().Split(new Vector3(1, 1, 0).normalized, 0f, out var a, out var b));
            AssertClosed(a, "a"); AssertClosed(b, "b");
            Assert.AreEqual(.5f, a.Volume, 1e-3f);
        }

        [Test]
        public void Cutting_the_pieces_again_and_again_never_breaks_them()
        {
            var rng = new System.Random(9); var bits = new List<ConvexPoly> { Rock(3) }; float total = bits[0].Volume;
            for (int i = 0; i < 80; i++)
            {
                bits.Sort((x, y) => y.Volume.CompareTo(x.Volume));
                var n = new Vector3((float)rng.NextDouble() - .5f, (float)rng.NextDouble() - .5f, (float)rng.NextDouble() - .5f).normalized;
                if (!bits[0].Split(n, Vector3.Dot(n, bits[0].Centroid), out var a, out var b)) continue;
                AssertClosed(a, "cut " + i); AssertClosed(b, "cut " + i);
                bits[0] = a; bits.Add(b);
            }
            float sum = 0; foreach (var b in bits) sum += b.Volume;
            Assert.Greater(bits.Count, 70); Assert.AreEqual(total, sum, total * 5e-3f);
        }

        [Test]
        public void Render_mesh_is_flat_shaded_and_collider_mesh_is_welded()
        {
            Cube().Split(Vector3.up, 0f, out var half, out _);
            var m = half.ToRenderMesh(CutStyle.Default);
            var v = m.vertices; var n = m.normals; var t = m.triangles;
            for (int i = 0; i < t.Length; i += 3)
            {
                var g = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]).normalized;
                Assert.Greater(Vector3.Dot(g, n[t[i]]), .999f, "winding agrees with the stored flat normal");
            }
            Assert.Greater(t.Length, 36);
            Assert.AreEqual(v.Length, m.colors32.Length);
            Assert.AreEqual(half.Verts.Length, half.ToColliderMesh().vertexCount);
        }
    }
}
