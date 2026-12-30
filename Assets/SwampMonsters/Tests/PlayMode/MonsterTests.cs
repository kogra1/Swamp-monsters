using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace SwampMonsters.Tests
{
    /// <summary>A flat floor, a stand-in for the player, and time running as fast as the machine allows.</summary>
    public abstract class Arena
    {
        protected sealed class Dummy : IPrey
        {
            public Vector3 At; public float Taken;
            public Vector3 Position => At; public Vector3 Velocity => Vector3.zero; public bool Alive => true;
            public void Hurt(float damage, Vector3 push, string by) => Taken += damage;
        }

        protected Dummy prey;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Random.InitState(1);    // the same luck every time
            Physics.gravity = Vector3.down * 16f;
            Time.fixedDeltaTime = 1f / 60f;
            Layers.Configure();
            Terra.Reset();
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "TestFloor"; floor.layer = Layers.Ground;
            floor.transform.localScale = new Vector3(200, 2, 200);
            floor.transform.position = Vector3.down;
            Prey.Current = null;
            prey = new Dummy();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None))
                if (go.transform.parent == null && !go.name.Contains("tests runner")) Object.Destroy(go);
            Creature.All.Clear();
            yield return null;
        }

        // ---- listening ----

        static IEnumerable<AudioSource> Playing(Sound s) => GameObject.Find("Sounds").GetComponentsInChildren<AudioSource>().Where(v => v.clip && v.clip.name == s.ToString());

        /// <summary>How loud something was played, wherever that was.</summary>
        protected static float Loudness(Sound s) => Playing(s).Select(v => v.volume).DefaultIfEmpty(0).Max();

        /// <summary>How loud something is to somebody who is here.</summary>
        protected static float Heard(Sound s, Vector3 here) => Playing(s).Select(v => v.volume * Mathf.InverseLerp(v.maxDistance, v.minDistance, (v.transform.position - here).magnitude)).DefaultIfEmpty(0).Max();

        /// <summary>Waits for the sounds to be made.</summary>
        protected static IEnumerator Ready()
        {
            Sfx.Warm();
            Sfx.Volume = .8f;
            for (int i = 0; i < 400; i++) { Sfx.Play(Sound.Tick, Vector3.zero); if (Loudness(Sound.Tick) > 0) yield break; yield return new WaitForSecondsRealtime(.02f); }
            Assert.Fail("no sound");
        }

        /// <summary>Everything gone but the floor, for another go in the same test.</summary>
        protected static IEnumerator Clear()
        {
            foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None))
                if (go.transform.parent == null && go.name != "TestFloor" && !go.name.Contains("tests runner")) Object.Destroy(go);
            Creature.All.Clear();
            Prey.Current = null;
            yield return null;
        }

        /// <summary>Steps physics directly, so a second of game time costs milliseconds.</summary>
        protected static IEnumerator Simulate(float seconds, System.Action each = null)
        {
            int steps = Mathf.RoundToInt(seconds * 60f);
            float old = Time.captureDeltaTime;
            Time.captureDeltaTime = 1f / 60f;
            for (int i = 0; i < steps; i++) { each?.Invoke(); yield return null; }
            Time.captureDeltaTime = old;
        }
    }

    public class ChunkTests : Arena
    {
        static Chunk Plank(Vector3 at, float length = 2f)
        {
            var m = new Mold(Hull.FromPoints(Shapes.Box(new Vector3(.2f, length, .2f)), Paint.Plain(Color.white)), Substance.Wood.Inside);
            return Chunk.Spawn(m, at, Quaternion.identity, Substance.Wood, Role.Prop);
        }

        [UnityTest]
        public IEnumerator A_cut_makes_two_bodies_with_the_same_total_mass()
        {
            var c = Plank(Vector3.up * 3); float mass = c.Body.mass;
            Assert.IsTrue(c.Cut(Vector3.up * 3.3f, Vector3.up, 1f, Source.Sword, out var r));
            Assert.AreEqual(mass, r.Kept.Body.mass + r.Severed.Body.mass, 1e-3f);
            Assert.AreEqual(.04f, r.Area, 1e-3f);
            yield return Simulate(1.5f);
            Assert.Greater(r.Severed.Centre.y, -.1f); Assert.Less(r.Severed.Centre.y, 1.5f);
        }

        [UnityTest]
        public IEnumerator A_weak_blade_only_notches_but_repeated_hits_get_through()
        {
            var c = Plank(Vector3.up); int hits = 0;
            Assert.IsFalse(c.Cut(Vector3.up, Vector3.up, .02f, Source.Sword, out _));
            Assert.Greater(c.Wear, 0f);
            while (hits++ < 12 && !c.Cut(Vector3.up, Vector3.up, .02f, Source.Sword, out _)) { }
            Assert.Less(hits, 10);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Joints_go_with_the_half_they_were_on()
        {
            Chunk top = Plank(Vector3.up * 6), mid = Plank(Vector3.up * 4), low = Plank(Vector3.up * 2);
            mid.BondTo(top, Vector3.up * 5, 60); low.BondTo(mid, Vector3.up * 3, 60);
            Assert.IsTrue(mid.Cut(Vector3.up * 4, Vector3.up, 1f, Source.Sword, out var r));
            Assert.AreSame(mid, r.Kept, "the half still hanging from its parent stays itself");
            Assert.AreEqual(1, mid.Bonds.Count); Assert.AreSame(top, mid.Bonds[0].Other(mid));
            Assert.AreEqual(1, r.Severed.Bonds.Count); Assert.AreSame(low, r.Severed.Bonds[0].Other(r.Severed));
            yield return Simulate(1f);
            Assert.Less(Vector3.Distance(low.transform.TransformPoint(0, 1, 0), r.Severed.transform.TransformPoint(0, -1, 0)), .12f, "the lower joint still holds");
        }

        [UnityTest]
        public IEnumerator Plates_shrug_off_the_sword_and_shatter_under_the_hammer()
        {
            var stone = Substance.Shell(Color.gray);
            var c = Chunk.Spawn(new Mold(Hull.FromPoints(Shapes.Box(new Vector3(.8f, .2f, .8f)), Paint.Plain(Color.gray)), stone.Inside), Vector3.up, Quaternion.identity, stone, Role.Plate, null, 30f);
            Assert.IsFalse(c.Cut(Vector3.up, Vector3.right, 1e6f, Source.Sword, out _));
            c.Hit(new Blow { Point = Vector3.up, Direction = Vector3.down, Damage = 60, Push = 50, By = Source.Hammer });
            yield return null; yield return null;
            Assert.IsTrue(c == null); Assert.GreaterOrEqual(Scraps.Count, 3);
        }
    }

    public class LeggedTests : Arena
    {
        [UnityTest] public IEnumerator Stilt_stands_up_and_stays_up() => Stands<Stilt>(2.1f, 3.3f);
        [UnityTest] public IEnumerator Tick_stands_up_and_stays_up() => Stands<Tick>(.3f, .7f);

        IEnumerator Stands<T>(float low, float high) where T : Creature
        {
            var c = Creature.Spawn<T>(Vector3.zero);
            float worstTilt = 1; int n = 0;
            yield return Simulate(4f, () => { if (n++ > 40) worstTilt = Mathf.Min(worstTilt, c.Core.transform.up.y); });
            Debug.Log($"{typeof(T).Name}: height {c.Core.transform.position.y:0.00}, worst upright {worstTilt:0.00}, mass {c.TotalMass:0}, vitality {c.Vitality:0}/{c.MaxVitality:0}, speed {c.Core.Body.linearVelocity.magnitude:0.00}");
            Assert.That(c.Core.transform.position.y, Is.InRange(low, high));
            Assert.Greater(worstTilt, .85f);
            Assert.AreEqual(c.MaxVitality, c.Vitality, "it should not hurt itself by standing");
        }

        [UnityTest]
        public IEnumerator Stilt_walks_to_its_prey_and_pecks_it()
        {
            Prey.Current = prey; prey.At = new Vector3(0, .9f, 14f);
            var c = Creature.Spawn<Stilt>(Vector3.zero);
            float closest = 99, lowest = 9;
            yield return Simulate(9f, () => { closest = Mathf.Min(closest, Maths.FlatDistance(c.Position, prey.At)); lowest = Mathf.Min(lowest, c.Core.transform.position.y); });
            Debug.Log($"closest {closest:0.0}, lowest {lowest:0.00}, damage {prey.Taken}");
            Assert.Less(closest, 4.5f); Assert.Greater(lowest, 1.2f); Assert.Greater(prey.Taken, 0);
        }

        [UnityTest]
        public IEnumerator Stilts_seldom_miss_somebody_who_stands_still()
        {
            int landed = 0;
            for (int i = 0; i < 12; i++)
            {
                Random.InitState(i);
                Prey.Current = prey; prey.At = new Vector3(0, .9f, 14f); prey.Taken = 0;
                var c = Creature.Spawn<Stilt>(Vector3.zero);
                yield return Simulate(4.5f);    // time for one peck
                if (prey.Taken > 0) landed++;
                Object.Destroy(c.gameObject); Creature.All.Clear();
                yield return null;
            }
            Debug.Log($"{landed} of 12 first pecks landed");
            Assert.GreaterOrEqual(landed, 11);
        }

        [UnityTest]
        public IEnumerator A_stilt_holds_its_head_up_and_rears_before_it_pecks([Values(1, 2, 3)] int seed)
        {
            Random.InitState(seed);
            Prey.Current = prey; prey.At = new Vector3(0, .9f, 14f);
            var c = Creature.Spawn<Stilt>(Vector3.zero);
            var head = c.Parts.Find(p => p.Role == Role.Head);
            var heights = new List<float>();
            yield return Simulate(1f);
            for (int i = 0; i < 300 && prey.Taken <= 0; i++)
            {
                yield return Simulate(1f / 60f);
                heights.Add(head.transform.position.y - c.Core.transform.position.y);
            }
            Assert.Greater(prey.Taken, 0);
            int windup = heights.Count - 48;    // the last .8 seconds
            float walking = heights.Take(windup).Average(), top = heights.Skip(windup).Max();
            Debug.Log($"head {walking:0.0} above the body as it walks, {top:0.0} at most before the peck");
            Assert.Greater(walking, -.3f, "it should not dangle");
            Assert.Greater(top, 1f, "you should see the peck coming");
        }

        [UnityTest]
        public IEnumerator Cutting_two_legs_brings_a_stilt_down()
        {
            var c = Creature.Spawn<Stilt>(Vector3.zero);
            yield return Simulate(1f);
            var shins = c.Parts.FindAll(p => p.Role == Role.Limb && p.Poly.Bounds.size.y > 2.4f);
            Assert.AreEqual(4, shins.Count);
            shins[0].Cut(shins[0].Centre + shins[0].transform.up * .6f, shins[0].transform.up, .05f, Source.Sword, out _);
            yield return Simulate(1.5f);
            Assert.AreEqual(3, c.WorkingLegs); Debug.Log($"three legs: height {c.Core.transform.position.y:0.00} upright {c.Core.transform.up.y:0.00}");
            Assert.Greater(c.Core.transform.position.y, 1.6f, "three legs are enough to limp on");
            shins[1].Cut(shins[1].Centre + shins[1].transform.up * .6f, shins[1].transform.up, .05f, Source.Sword, out _);
            yield return Simulate(2f);
            Debug.Log($"two legs: height {(c && c.Core ? c.Core.transform.position.y : -1):0.00}");
            Assert.IsTrue(!c || c.Core.transform.position.y < 1.4f, "two are not");
        }

        [UnityTest]
        public IEnumerator Tick_leaps_and_bites()
        {
            Prey.Current = prey; prey.At = new Vector3(0, .9f, 7f);
            Creature.Spawn<Tick>(Vector3.zero);
            yield return Simulate(6f);
            Assert.Greater(prey.Taken, 0);
        }

        [UnityTest]
        public IEnumerator Slicing_the_body_in_half_kills()
        {
            var c = Creature.Spawn<Tick>(Vector3.zero); Source by = Source.None; Creature.Died += (_, s) => by = s;
            yield return Simulate(.5f);
            Assert.IsTrue(c.Core.Cut(c.Core.Centre, c.Core.transform.right, .1f, Source.Sword, out _));
            Assert.IsFalse(c.Alive); Assert.AreEqual(Source.Sword, by);
            yield return Simulate(1f);
            Assert.AreEqual(0, Creature.All.Count);
        }

        [UnityTest]
        public IEnumerator A_thrown_monster_is_hurt_by_landing()
        {
            var c = Creature.Spawn<Stilt>(Vector3.zero);
            yield return Simulate(.5f);
            c.Stagger(3f); c.Fling(new Vector3(0, 13f, 0));
            yield return Simulate(3f);
            Assert.IsTrue(!c || c.Vitality < c.MaxVitality * .9f);
        }

        [UnityTest]
        public IEnumerator Knocked_off_the_edge_of_the_world_is_the_end_of_it()
        {
            var past = new Vector3(150f, 0, 0);
            var all = new Creature[] { Creature.Spawn<Tick>(past), Creature.Spawn<Stilt>(past + Vector3.right * 9), Creature.Spawn<Slab>(past + Vector3.right * 18), Creature.Spawn<Wyrm>(past + Vector3.right * 27) };
            foreach (var c in all) c.Stagger(3f);
            yield return Simulate(4f);
            Assert.AreEqual(0, Creature.All.Count, "as long as one lives, the wave cannot end");
        }
    }
}
