using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace SwampMonsters.Tests
{
    /// <summary>Getting to you with things in the way.</summary>
    public class WalkingTests : Arena
    {
        static void Post(float x, float z, float tall = 9f)
        {
            var post = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            post.transform.localScale = new Vector3(.2f, tall * .5f, .2f);
            post.transform.position = new Vector3(x, tall * .5f - .2f, z);
        }

        static void Fence(float gap)
        {
            for (int i = -9; i < 9; i++) Post((i + .5f) * gap, 6f);
            Physics.SyncTransforms();
        }

        IEnumerator Send(Beast kind, float seconds, float to, System.Action<Legged> done)
        {
            Terra.Clear = (_, _, _) => false;                  // or the slab would charge
            Prey.Current = prey; prey.At = new Vector3(0, .9f, to);
            var c = (Legged)Wave.Spawn(kind, new Vector3(0, 0, 14f), 180);
            for (float t = 0; t < seconds && c.Position.z > 1f; t += .5f) yield return Simulate(.5f);
            Debug.Log($"{kind} got to {c.Position}");
            done(c);
        }

        /// <summary>How long it takes to get from one side to the other, on average over a few places along the fence.</summary>
        IEnumerator Cross(Beast kind, System.Action<float> mean)
        {
            const int walks = 5;
            float sum = 0;
            for (int i = 0; i < walks; i++)
            {
                var c = (Legged)Wave.Spawn(kind, new Vector3((i - 2) * .5f, 0, 14f), 180);
                for (float t = 0; t < 14f && c.Position.z > 1f; t += .1f, sum += .1f / walks) yield return Simulate(.1f);
                // A runner has all its feet off the ground now and then, for a moment. Down is when it stays that way.
                for (int k = 0; k < 30 && !c.Standing; k++) yield return Simulate(Time.fixedDeltaTime);
                Assert.IsTrue(c.Standing, $"walk {i}: down at {c.Position}");
                foreach (var p in c.Parts.ToArray()) if (p) Object.Destroy(p.gameObject);
                Object.Destroy(c.gameObject);
                yield return null;
            }
            mean(sum);
        }

        // Something that is held up gets through in the end, by squeezing past. It should not have to.
        [UnityTest]
        public IEnumerator Legs_do_not_catch_on_a_fence_the_body_fits_through([Values(Beast.Tick, Beast.Stilt, Beast.Slab, Beast.Grandfather)] Beast kind)
        {
            Terra.Clear = (_, _, _) => false;                  // or the slab would charge
            Prey.Current = prey; prey.At = new Vector3(0, .9f, -30f);
            float open = 0, fenced = 0;
            yield return Cross(kind, t => open = t);
            Fence(kind switch { Beast.Grandfather => 4.4f, Beast.Slab => 2.6f, _ => 1.5f });
            yield return Cross(kind, t => fenced = t);
            Debug.Log($"{kind}: {open:0.00} s in the open, {fenced:0.00} s through the fence");
            Assert.Less(fenced, open * 1.35f);
        }

        [UnityTest]
        public IEnumerator A_body_never_fits_where_there_is_no_room_for_it([Values(Beast.Tick, Beast.Stilt, Beast.Slab, Beast.Grandfather)] Beast kind)
        {
            Fence(kind switch { Beast.Grandfather => 1.6f, Beast.Slab => .9f, _ => .4f });
            yield return Send(kind, 9f, 0, c => Assert.Greater(c.Position.z, 5.5f));
        }

        // Whatever the map and the feelers made of it. One monster lost behind a root would hold up the whole wave.
        [UnityTest]
        public IEnumerator Squeezes_past_what_has_held_it_up_for_long([Values(Beast.Tick, Beast.Stilt, Beast.Slab, Beast.Wyrm, Beast.Grandfather)] Beast kind)
        {
            Terra.Clear = (_, _, _) => false; Prey.Current = prey; prey.At = new Vector3(0, .9f, -26f);
            float pen = kind == Beast.Grandfather ? 3.4f : kind == Beast.Wyrm ? 5.4f : 1.9f;
            for (int i = 0; i < 60; i++) Post(Mathf.Cos(i * .10472f) * pen, Mathf.Sin(i * .10472f) * pen);
            Physics.SyncTransforms();
            var c = Wave.Spawn(kind, new Vector3(0, 0, kind == Beast.Wyrm ? -2.5f : 0), 180);
            yield return Simulate(1.5f);
            Assert.Less(c.Position.Flat().magnitude, pen, "shut in");
            for (int i = 0; i < 16 && c.Position.Flat().magnitude < pen + 3; i++) yield return Simulate(.5f);
            Debug.Log($"{kind} at {c.Position}, {c.Vitality} of {c.MaxVitality}");
            Assert.Greater(c.Position.Flat().magnitude, pen + 3); Assert.AreEqual(c.MaxVitality, c.Vitality, 1f, "none the worse for it");
        }

        /// <summary>However far it is, and whatever it stretches out towards you on the way.</summary>
        [UnityTest]
        public IEnumerator Walks_as_fast_as_it_means_to([Values(Beast.Tick, Beast.Stilt, Beast.Slab, Beast.Grandfather)] Beast kind)
        {
            float pace = kind switch { Beast.Tick => 5.6f, Beast.Stilt => 3.6f, Beast.Slab => 2.7f, _ => 3.1f };
            Terra.Clear = (_, _, _) => false; Prey.Current = prey; prey.At = new Vector3(0, .9f, -75f);
            var c = Wave.Spawn(kind, new Vector3(0, 0, 10f), 180);
            yield return Simulate(2f);
            var from = c.Position;
            yield return Simulate(4f);
            float speed = Maths.FlatDistance(c.Position, from) / 4;
            Debug.Log($"{kind}: {speed:0.0} m/s");
            Assert.AreEqual(pace, speed, pace * .3f);
        }

        // Out past the edge the water is deep, and a good blow sends things flying that far. A wave has to end all the same.
        [UnityTest]
        public IEnumerator Comes_back_from_the_bottom_of_deep_water([Values(Beast.Tick, Beast.Stilt, Beast.Slab, Beast.Wyrm)] Beast kind)
        {
            const float bottom = -2.7f;
            GameObject.Find("TestFloor").transform.position += Vector3.up * bottom; Physics.SyncTransforms();
            Terra.Height = (_, _) => bottom; Terra.WaterLevel = 0; Terra.Clear = (_, _, _) => false;
            Prey.Current = prey; prey.At = new Vector3(0, .9f, -30f);
            var c = Wave.Spawn(kind, new Vector3(0, 0, 5f), 180);
            float down = c.Parts.Min(p => p.Shell.bounds.min.y) - bottom - .1f;
            foreach (var p in c.Parts) p.transform.position += Vector3.down * down;
            Physics.SyncTransforms();
            c.Stagger(1f);
            Assert.Less(c.Parts.Min(p => p.Shell.bounds.min.y), bottom + .5f, "at the bottom");
            yield return Simulate(9f);
            Debug.Log($"{kind} got to {c.Position}");
            Assert.Less(c.Position.z, -5f, "on its way to you");
        }

        // The ditches round the giants have sides like this.
        [UnityTest]
        public IEnumerator Gets_up_a_steep_bank([Values(Beast.Tick, Beast.Stilt, Beast.Slab, Beast.Wyrm)] Beast kind)
        {
            const float foot = 6f, high = 1.6f;
            Terra.Height = (_, z) => Mathf.Clamp(foot - z, 0, high);
            var ramp = GameObject.CreatePrimitive(PrimitiveType.Cube); ramp.layer = Layers.Ground;
            ramp.transform.localScale = new Vector3(40, 4, high * 1.4142f + .1f); ramp.transform.rotation = Quaternion.Euler(45, 0, 0);
            ramp.transform.position = new Vector3(0, high * .5f, foot - high * .5f) - ramp.transform.up * 2f;
            var top = GameObject.CreatePrimitive(PrimitiveType.Cube); top.layer = Layers.Ground;
            top.transform.localScale = new Vector3(40, 4, 40); top.transform.position = new Vector3(0, high - 2f, foot - high - 20f);
            Physics.SyncTransforms();
            Assert.IsTrue(Physics.Raycast(new Vector3(0, 9, foot - high * .5f), Vector3.down, out var hit) && Mathf.Abs(hit.point.y - high * .5f) < .02f, "the bank is where the land says");
            Terra.Clear = (_, _, _) => false;                  // a slab that charges at a bank only gets a headache
            Prey.Current = prey; prey.At = new Vector3(0, high + 1f, -14f);
            var all = Enumerable.Range(0, 4).Select(i => Wave.Spawn(kind, new Vector3(i * 6 - 9, 0, 9f), 180)).ToList();
            yield return Simulate(6f);
            Debug.Log($"{kind}: {string.Join(", ", all.Select(c => c.Position.ToString("0.0")))}");
            Assert.IsTrue(all.All(c => c.Position.z < foot - high - .5f));
        }

        [UnityTest]
        public IEnumerator Once_it_is_thrown_or_dead_all_of_it_hits_things([Values(false, true)] bool dead)
        {
            var c = Creature.Spawn<Stilt>(Vector3.zero);
            yield return Simulate(1f);
            var parts = c.Parts.ToArray();
            Assert.IsTrue(parts.Any(p => p.Body.excludeLayers != 0), "its legs pass through things while it walks");
            if (dead) c.Die(Source.None); else c.Stagger(1f);
            yield return Simulate(.1f);
            Assert.IsTrue(parts.All(p => p.Body.excludeLayers == 0));
        }
    }
}
