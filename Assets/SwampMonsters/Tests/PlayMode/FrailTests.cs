using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace SwampMonsters.Tests
{
    /// <summary>What people have put up in the town, and what becomes of it when somebody big comes through.</summary>
    public class FrailTests : InTown
    {
        Vector3 way, from, to;
        Frail it;

        // Looks for a building of that kind with a straight way across it and nothing else in that way.
        IEnumerator Across(string what, float run, float wide, float high)
        {
            for (int seed = 11; seed < 6000; seed += 1000)
            {
                yield return Grow(seed);
                if (Lane(what, run, wide, high)) yield break;
                Object.DestroyImmediate(town.gameObject);
            }
            Assert.Fail($"no way across a {what} in any of them");
        }

        bool Lane(string what, float run, float wide, float high)
        {
            foreach (var f in town.Frails.Where(f => f.name == what).OrderBy(f => f.Foot.sqrMagnitude))
                for (int i = 0; i < 24; i++)
                {
                    way = Quaternion.Euler(0, i * 15, 0) * Vector3.forward; from = f.Foot - way * run; to = f.Foot + way * run; it = f;
                    from.y = Terra.At(from); to.y = Terra.At(to);
                    var hits = Physics.OverlapBox(f.Foot + Vector3.up * (high * .5f + 2f), new Vector3(wide, high * .5f - 1f, run + wide), Quaternion.LookRotation(way), Layers.Scenery, QueryTriggerInteraction.Ignore);
                    if (hits.All(h => h.GetComponentInParent<Frail>() == f) && Mathf.Min(from.y, to.y) > -.6f) return true;
                }
            return false;
        }

        Titan Walks(Beast kind)
        {
            Terra.Steer = (_, v, _) => v;      // whatever he may think of it
            Prey.Current = prey; prey.At = to + way * 30 + Vector3.up;
            return (Titan)Wave.Spawn(kind, from, Quaternion.LookRotation(way).eulerAngles.y);
        }

        [UnityTest]
        public IEnumerator The_biggest_goes_straight_through([Values("House", "Ruin", "Mast")] string what)
        {
            yield return Across(what, 17f, 2.8f, 17f);
            var t = Walks(Beast.Steeplejack);
            yield return Simulate(.5f);
            Assert.IsFalse(it.Fallen, "not before he gets there");
            float life = t.Vitality; int down = 0;
            yield return Simulate(34f / t.Pace + 3f, () => { if (!t || !t.Standing) down++; });
            Assert.IsTrue(it.Fallen); Assert.AreEqual(0, down, "steps off his feet");
            Assert.AreEqual(life, t.Vitality, 1f, "and it does him no harm");
            Assert.Greater(Vector3.Dot(t.Position - it.Foot, way), 9f, "he is on the other side");
        }

        [UnityTest]
        public IEnumerator The_others_do_not([Values(Beast.Gawper, Beast.Bulwark)] Beast kind)
        {
            yield return Across("House", 16f, 3f, 14f);
            var t = Walks(kind);
            yield return Simulate(9f);
            Assert.IsFalse(it.Fallen); Assert.IsTrue(it.GetComponentsInChildren<Collider>().Length > 3);
        }

        [UnityTest]
        public IEnumerator His_hands_go_through_as_well()
        {
            yield return Across("House", 16f, 3f, 14f);
            var t = Walks(Beast.Steeplejack); prey.At = it.Foot + Vector3.up * (it.Size.y + 1f);
            bool reached = false;
            yield return Simulate(9f, () => { if (it.Fallen && t.Doing is Titan.Act.Reach or Titan.Act.Swat or Titan.Act.Stomp or Titan.Act.Lift or Titan.Act.Miss or Titan.Act.Walk) reached = true; });
            Assert.IsTrue(it.Fallen, "nobody is safe on a roof from him"); Assert.IsTrue(reached);
        }

        [UnityTest]
        public IEnumerator Only_something_heavy_brings_it_down()
        {
            yield return Across("House", 12f, 3f, 14f);
            var f = Physique.Of(Beast.Bulwark);
            void Drop(Mold what, float up) { var c = Chunk.Spawn(what, it.Foot + Vector3.up * (it.Size.y + up), Quaternion.identity, f.Flesh, Role.Scrap); Debug.Log($"{c.Body.mass:0} kg from {up} m up"); Scraps.Add(c, 99); }
            Drop(f.Finger, 12f); Drop(f.Palm, 9f);
            yield return Simulate(2.5f);
            Assert.IsFalse(it.Fallen, "a hand");
            Drop(f.Hips, 7f);
            yield return Simulate(2.5f);
            Assert.IsTrue(it.Fallen, "half a giant");
            Assert.AreEqual(1, town.Frails.Count(h => h.Fallen), "and it does not take the rest of the street with it");
        }

        [UnityTest]
        public IEnumerator Whoever_stood_on_it_comes_down_on_their_feet([Values("House", "Mast")] string what)
        {
            yield return Across(what, 12f, 3f, 14f);
            var on = town.Decks.Where(d => Maths.FlatDistance(d.At, it.Foot) < 5f && d.At.y > it.Foot.y + 6f).OrderBy(d => Maths.FlatDistance(d.At, it.Foot)).First().At;
            var me = Player.Create(on + Vector3.up * .2f, 0); me.Active = true; me.Controls.Scripted = true;
            yield return Simulate(.8f);
            Assert.Greater(me.Position.y, on.y - 1f, "up there");
            var line = Wire.Throw(me.Eye.transform.position, (on + Vector3.right * .3f - me.Eye.transform.position).normalized, me.Body, () => me.Eye.transform.position); line.Reeling = true;
            yield return Simulate(.4f);
            Assert.IsTrue(line.Latched);
            it.Fall(way);
            yield return Simulate(.05f);
            Assert.IsFalse(line.Live, "nothing left to hold on to");
            yield return Simulate(4f);
            Assert.IsTrue(me.Grounded); Assert.Less(me.Position.y - Terra.At(me.Position), 3f); Assert.AreEqual(100f, me.Health);
            // And out of it.
            float best = 0; var here = me.Position;
            for (int i = 0; i < 3 && best < 5f; i++) { me.Face(i * 120f, 0); me.Controls.Move = Vector2.up; yield return Simulate(1.4f, () => best = Mathf.Max(best, Maths.FlatDistance(me.Position, here))); }
            Assert.Greater(best, 5f, "not stuck in what is left");
        }

        [UnityTest]
        public IEnumerator Nothing_of_it_is_left_in_the_air([Values(11, 1011)] int seed)
        {
            yield return Grow(seed);
            var decks = town.Decks.Select(d => d.At).ToList(); var clock = new System.Diagnostics.Stopwatch(); float slowest = 0;
            Assert.Greater(town.Frails.Count, 15);
            foreach (var f in town.Frails) { clock.Restart(); f.Fall(Vector3.forward); slowest = Mathf.Max(slowest, clock.ElapsedMilliseconds); }
            decks.RemoveAll(d => town.Decks.Any(k => k.At == d));
            Debug.Log($"{town.Frails.Count} things came down, {decks.Count} places to stand with them, at worst in {slowest} ms");
            Assert.Greater(decks.Count, 30);
            yield return Simulate(.5f);
            Physics.SyncTransforms();
            foreach (var d in decks)
            {
                Assert.IsFalse(Physics.CheckSphere(d, .3f, 1 << Layers.Frail, QueryTriggerInteraction.Ignore), $"something at {d}"); Assert.Less(Terra.Floor(d + Vector3.up * .2f), d.y - .5f);
            }
            foreach (var d in town.Decks) Assert.IsTrue(Physics.Raycast(d.At + Vector3.up * .8f, Vector3.down, 1.4f, Layers.WorldMask, QueryTriggerInteraction.Ignore), $"nothing under {d.At} any more");
            foreach (var f in town.Frails) foreach (var p in town.Posts) Assert.IsFalse(p.Radius > 0 && p.A.y > f.Foot.y + 3f && Under(p.A, f) && Under(p.B, f), $"a post of a {f.name} is still there for the wire");
            Assert.IsTrue(town.Frails.All(f => f.Fallen));
        }

        static bool Under(Vector3 p, Frail f)
        {
            var q = Quaternion.Inverse(f.Turn) * (p - f.Foot);
            return Mathf.Abs(q.x) < f.Size.x * .5f + .4f && Mathf.Abs(q.z) < f.Size.z * .5f + .4f && q.y > 3f;
        }

        // He would trip over them, and hurt himself.
        [UnityTest]
        public IEnumerator The_pieces_fly_past_him_however_small_they_get()
        {
            yield return Across("House", 11f, 3f, 14f);
            var lanterns = Object.FindObjectsByType<Chunk>(FindObjectsSortMode.None);
            it.Fall(way);
            yield return Simulate(.2f);
            var big = Object.FindObjectsByType<Chunk>(FindObjectsSortMode.None).Except(lanterns).ToArray();
            Assert.Greater(big.Length, 8);
            foreach (var c in big.Take(5)) c.Hit(new Blow { Point = c.Centre, Direction = Vector3.up, Damage = 999, By = Source.Hammer });
            yield return Simulate(.05f);
            var all = Object.FindObjectsByType<Chunk>(FindObjectsSortMode.None).Except(lanterns).ToArray();
            Assert.IsTrue(all.Except(big).Any(), "smaller ones");
            Assert.IsEmpty(all.Where(c => (c.Body.excludeLayers & Layers.MonsterMask) == 0).Select(c => c.name));
        }

        [UnityTest]
        public IEnumerator Where_it_stood_there_is_a_way_through()
        {
            yield return Across("House", 11f, 3f, 14f);
            float before = town.Walk(from, to, 1.4f), straight = Maths.FlatDistance(from, to);
            Assert.Greater(before, straight * 1.3f, "round it");
            it.Fall(way);
            yield return Simulate(.1f);
            Assert.Less(town.Walk(from, to, 1.4f), straight * 1.25f, "over what is left of it");
        }

        [UnityTest]
        public IEnumerator Any_of_them_kicks_crates_to_bits()
        {
            yield return Across("Goods", 9f, 2f, 9f);
            var t = Walks(Beast.Gawper);
            yield return Simulate(5f);
            Assert.IsTrue(it.Fallen);
        }

        // He leaves the trees, the church and the wall, and that has to do.
        [UnityTest]
        public IEnumerator With_everything_flat_you_can_still_fly([Values(11, 2011)] int seed)
        {
            yield return Grow(seed);
            foreach (var f in town.Frails) f.Fall(Vector3.forward);
            yield return Simulate(.2f);
            Physics.SyncTransforms();
            foreach (float up in new[] { 1.6f, 14f, 26f })
            {
                var all = WorldTests.Grid(66, 8, up).Where(p => !Physics.CheckCapsule(p, p + Vector3.up * 4, .3f, Layers.WorldMask, QueryTriggerInteraction.Ignore)).Select(p => WorldTests.Hooks(p)).ToList();
                float enough = all.Count(n => n >= 3) / (float)all.Count;
                Debug.Log($"{up} m up: hooks in 3 directions or more at {enough:P0} of {all.Count} places, {all.Average():0.0} on average, the worst {all.Min()}");
                Assert.Greater(enough, .9f);
            }
        }
    }
}
