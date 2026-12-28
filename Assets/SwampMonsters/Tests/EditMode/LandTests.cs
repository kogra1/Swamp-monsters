using NUnit.Framework;
using UnityEngine;

namespace SwampMonsters.Tests
{
    public class LandTests
    {
        [Test]
        public void Height_lookup_matches_the_triangles_that_are_drawn()
        {
            var land = new Land(40, 2f, (x, z) => Mathf.PerlinNoise(x * .13f + 50, z * .17f + 50) * 6f);
            var go = new GameObject("land"); var col = go.AddComponent<MeshCollider>();
            col.sharedMesh = land.ToMesh((_, _) => new Color32(255, 255, 255, 255));
            Physics.SyncTransforms();
            var rng = new System.Random(3); float worst = 0; int hits = 0;
            for (int i = 0; i < 400; i++)
            {
                float x = ((float)rng.NextDouble() - .5f) * 76, z = ((float)rng.NextDouble() - .5f) * 76;
                if (!col.Raycast(new Ray(new Vector3(x, 50, z), Vector3.down), out var hit, 100)) continue;
                hits++; worst = Mathf.Max(worst, Mathf.Abs(hit.point.y - land.At(x, z)));
            }
            Object.DestroyImmediate(go);
            Assert.Greater(hits, 395); Assert.Less(worst, 2e-3f);
        }

        [Test]
        public void Height_outside_the_map_is_the_nearest_edge()
        {
            var land = new Land(10, 2f, (x, z) => x);
            Assert.AreEqual(10f, land.At(500, 0), 1e-3f); Assert.AreEqual(-10f, land.At(-500, 3), 1e-3f);
        }

        [Test]
        public void Knee_reaches_the_foot_with_the_right_bone_lengths()
        {
            Vector3 hip = new(0, 3, 0), foot = new(1.5f, 0, .5f), pole = Vector3.up + Vector3.right;
            var knee = Maths.Knee(hip, foot, pole, 1.75f, 2.5f);
            Assert.AreEqual(1.75f, Vector3.Distance(hip, knee), 1e-3f); Assert.AreEqual(2.5f, Vector3.Distance(knee, foot), 1e-3f);
            Assert.Greater(Vector3.Dot(knee - Vector3.Lerp(hip, foot, .5f), pole), 0, "bends toward the pole");
            Assert.AreEqual(1.75f, Vector3.Distance(hip, Maths.Knee(hip, new Vector3(0, -50, 0), pole, 1.75f, 2.5f)), 1e-2f, "out of reach still gives a straight limb");
        }

        [Test]
        public void A_limb_does_not_spin_round_itself_as_it_swings_upright()
        {
            Quaternion upperWas = default, lowerWas = default;
            for (int a = -60; a <= 80; a += 4)
            {
                var tip = Quaternion.Euler(-a, 0, 0) * Vector3.forward * 1.5f;
                Limb.Pose(Vector3.zero, tip, Vector3.up, 1f, 1f, out _, out var upper, out var lower);
                if (a > -60)
                {
                    Assert.Less(Quaternion.Angle(upper, upperWas), 10f, "upper half at " + a);
                    Assert.Less(Quaternion.Angle(lower, lowerWas), 10f, "lower half at " + a);
                }
                upperWas = upper; lowerWas = lower;
            }
        }

        [Test]
        public void Lob_lands_on_target()
        {
            Vector3 from = new(1, 2, 3), to = new(6, 1, -4); const float t = .6f;
            var v = Maths.Lob(from, to, t);
            Assert.Less((from + v * t + Physics.gravity * (t * t * .5f) - to).magnitude, 1e-3f);
        }
    }
}
