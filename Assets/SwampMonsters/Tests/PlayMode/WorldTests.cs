using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace SwampMonsters.Tests
{
    /// <summary>The swamp as something to fly through. Every rule has to hold whatever the seed.</summary>
    public class WorldTests : Arena
    {
        const int Seeds = 4;
        static readonly int[] seeds = Enumerable.Range(0, Seeds).Select(i => 11 + i * 1000).ToArray();
        SwampWorld swamp;

        IEnumerator Grow(int seed)
        {
            Object.Destroy(GameObject.Find("TestFloor"));
            yield return null;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            swamp = SwampWorld.Build(seed);
            Debug.Log($"seed {seed}: {clock.ElapsedMilliseconds} ms, {swamp.Decks.Count} places to stand, {swamp.Posts.Count} posts");
            Physics.SyncTransforms();
            yield return null;
        }

        internal static IEnumerable<Vector3> Grid(float radius, float step, float up)
        {
            for (float x = -radius; x <= radius; x += step)
                for (float z = -radius; z <= radius; z += step)
                    if (x * x + z * z <= radius * radius) yield return new Vector3(x, Mathf.Max(Terra.Height(x, z), 0) + up, z);
        }

        /// <summary>In how many of the eight directions there is something to hook well above this point. The drum helps with the aim, so near enough will do.</summary>
        internal static int Hooks(Vector3 from)
        {
            int found = 0;
            for (int way = 0; way < 8; way++)
            {
                bool any = false;
                for (int i = 0; i < 24 && !any; i++)
                {
                    var dir = Quaternion.Euler(-(14 + i / 4 * 9), way * 45 + i % 4 * 11.25f - 17, 0) * Vector3.forward;
                    float wood = Physics.Raycast(from, dir, out var hit, Wire.MaxLength - 1, Layers.WorldMask, QueryTriggerInteraction.Ignore) || Physics.SphereCast(from + dir * 9, 1f, dir, out hit, Wire.MaxLength - 11, Layers.WorldMask, QueryTriggerInteraction.Ignore) ? (hit.point - from).magnitude : 99;
                    float leaves = Physics.Raycast(from + dir * Wire.Brush, dir, out hit, Wire.MaxLength - 1 - Wire.Brush, Layers.LeavesMask, QueryTriggerInteraction.Ignore) ? hit.distance + Wire.Brush : 99;
                    any = Mathf.Min(wood, leaves) is < 99 and var far && dir.y * far > 4f;
                }
                if (any) found++;
            }
            return found;
        }

        [UnityTest]
        public IEnumerator There_is_something_to_hook_whichever_way_you_go([ValueSource(nameof(seeds))] int seed)
        {
            yield return Grow(seed);
            foreach (float up in new[] { 1.6f, 11f })
            {
                var all = Grid(40, 5, up).Where(p => !Physics.CheckCapsule(p, p + Vector3.up * 4, .3f, Layers.WorldMask, QueryTriggerInteraction.Ignore)).Select(p => (p, n: Hooks(p))).ToList();
                float enough = all.Count(h => h.n >= 5) / (float)all.Count;
                Debug.Log($"{up} m up: {enough:P0} of {all.Count} places have hooks in 5 directions or more, {all.Average(h => h.n):0.0} on average, the worst {string.Join(", ", all.OrderBy(h => h.n).Take(3).Select(h => $"{h.n} at {h.p}"))}");
                Assert.Greater(enough, .95f); Assert.Greater(all.Min(h => h.n), 2);
            }
        }

        [UnityTest]
        public IEnumerator There_are_places_to_land_at_every_height_and_they_are_what_they_say([ValueSource(nameof(seeds))] int seed)
        {
            yield return Grow(seed);
            float Above(SwampWorld.Deck d) => d.At.y - Mathf.Max(0, Terra.At(d.At));
            foreach (var (low, high) in new[] { (3.5f, 7.5f), (7.5f, 14f), (14f, 24f) })
            {
                var band = swamp.Decks.Where(d => Above(d) >= low && Above(d) < high && d.Radius > 1.4f).ToList();
                Assert.GreaterOrEqual(band.Count, 7, $"places to land between {low} and {high} m");
                // Not all in one corner.
                Assert.GreaterOrEqual(band.Select(d => Mathf.FloorToInt((Mathf.Atan2(d.At.x, d.At.z) / 6.2832f + 1) % 1 * 4)).Distinct().Count(), 3, $"quarters of the swamp with a place to land between {low} and {high} m");
            }
            int blocked = 0;
            foreach (var d in swamp.Decks)
            {
                bool room = false;
                for (int i = 0; i < 9; i++)
                {
                    var p = d.At + (i == 0 ? Vector3.zero : Quaternion.Euler(0, i * 45, 0) * Vector3.forward * (d.Radius * .75f));
                    if (Physics.CheckSphere(p + Vector3.up * .8f, .6f, Layers.WorldMask, QueryTriggerInteraction.Ignore)) continue;      // the trunk it grows on
                    Assert.IsTrue(Physics.Raycast(p + Vector3.up * .8f, Vector3.down, out var hit, 1.4f, Layers.WorldMask, QueryTriggerInteraction.Ignore), $"nothing to stand on at {p}, {d.Radius:0.0} m round {d.At}");
                    Assert.AreEqual(d.At.y, hit.point.y, .35f, $"the top of what is at {d.At}, {d.Radius:0.0} m round, when tried at {p}"); Assert.Greater(hit.normal.y, .8f, $"steep at {p}, on what is at {d.At}, {d.Radius:0.0} m round");
                    room |= !Physics.CheckCapsule(p + Vector3.up * .6f, p + Vector3.up * 1.7f, .4f, Layers.WorldMask, QueryTriggerInteraction.Ignore);
                }
                if (!room) blocked++;
            }
            Assert.AreEqual(0, blocked, "places where there is no room to stand up");
        }

        // The largest monster is ten metres tall and lives here for a whole wave.
        [UnityTest]
        public IEnumerator The_middle_stays_open([ValueSource(nameof(seeds))] int seed)
        {
            yield return Grow(seed);
            var inside = Physics.OverlapCapsule(new Vector3(0, 13.5f, 0), new Vector3(0, 30f, 0), 8.5f, Layers.WorldMask, QueryTriggerInteraction.Ignore);
            Assert.IsEmpty(inside.Where(c => c.bounds.max.y > 5).Select(c => $"{c.name} at {c.bounds.center}"));
            var low = Physics.OverlapCapsule(new Vector3(0, 13f, 0), new Vector3(0, 13.1f, 0), 8.5f, Layers.WorldMask, QueryTriggerInteraction.Ignore);
            Assert.IsEmpty(low.Where(c => c.bounds.max.y > 5).Select(c => $"{c.name} at {c.bounds.center}"));
        }

        [UnityTest]
        public IEnumerator Nothing_grows_in_the_pools([ValueSource(nameof(seeds))] int seed)
        {
            yield return Grow(seed);
            Assert.AreEqual(4, swamp.Pools.Count);
            foreach (var p in swamp.Pools)
                foreach (var c in Physics.OverlapCapsule(p.transform.position + Vector3.up * p.Radius, p.transform.position + Vector3.up * 5, p.Radius * .8f, Layers.Scenery, QueryTriggerInteraction.Ignore)) Assert.Fail($"{c.name} at {c.bounds.center} in the pool at {p.transform.position}");
        }

        [UnityTest]
        public IEnumerator Whatever_climbs_out_of_the_bog_has_room_to_do_so([ValueSource(nameof(seeds))] int seed, [Values(Beast.Tick, Beast.Stilt, Beast.Slab, Beast.Wyrm, Beast.Bloat, Beast.Grandfather)] Beast kind)
        {
            yield return Grow(seed);
            var luck = new System.Random(seed); int stuck = 0; float nearest = 99;
            for (int i = 0; i < 12; i++)
            {
                var c = Waves.Arrive(kind, swamp.Start.at, luck);
                Physics.SyncTransforms();
                nearest = Mathf.Min(nearest, Maths.FlatDistance(c.Position, swamp.Start.at));
                // Grandfather is nine metres across and steps over things. For him it is the body that counts.
                var inside = c.Parts.Where(p => kind != Beast.Grandfather || p.Role is Role.Core or Role.Prop).Where(p => Physics.OverlapBox(p.Shell.bounds.center, p.Shell.bounds.extents, Quaternion.identity, Layers.Scenery, QueryTriggerInteraction.Ignore)
                    .Any(it => Physics.ComputePenetration(p.Shell, p.transform.position, p.transform.rotation, it, it.transform.position, it.transform.rotation, out _, out float deep) && deep > .1f)).ToList();
                if (inside.Count > 0) { stuck++; Debug.Log($"{kind} at {c.Position}: {string.Join(", ", inside.Select(p => p.name))}"); }
                Creature.All.Clear(); Object.DestroyImmediate(c.gameObject);
            }
            Assert.AreEqual(0, stuck, "grew out of a tree or a rock");
            Assert.Greater(nearest, 15f, "or on top of you");
        }

        [UnityTest]
        public IEnumerator Nothing_climbs_out_where_another_stands([ValueSource(nameof(seeds))] int seed)
        {
            yield return Grow(seed);
            var luck = new System.Random(seed); int tangled = 0;
            for (int round = 0; round < 4; round++)
            {
                var all = new[] { Beast.Grandfather, Beast.Grandfather, Beast.Slab, Beast.Slab, Beast.Wyrm, Beast.Wyrm, Beast.Stilt, Beast.Stilt, Beast.Bloat, Beast.Tick }.Select(kind => Waves.Arrive(kind, swamp.Start.at, luck)).ToList();
                Physics.SyncTransforms();
                for (int i = 0; i < all.Count; i++)
                    for (int j = i + 1; j < all.Count; j++)
                        if (all[i].Parts.Any(p => all[j].Parts.Any(q => p.Shell.bounds.Intersects(q.Shell.bounds)))) { tangled++; Debug.Log($"{all[i].name} at {all[i].Position} and {all[j].name} at {all[j].Position}"); }
                Creature.All.Clear();
                foreach (var c in all) Object.DestroyImmediate(c.gameObject);
            }
            Assert.AreEqual(0, tangled, "pairs in one another");
        }

        // Whatever climbs out of the bog has to get past the giants and everything between them.
        [UnityTest]
        public IEnumerator Every_kind_of_monster_finds_its_way_to_you([ValueSource(nameof(seeds))] int seed, [Values(Beast.Tick, Beast.Stilt, Beast.Slab, Beast.Wyrm, Beast.Grandfather)] Beast kind)
        {
            yield return Grow(seed);
            Prey.Current = prey; prey.At = swamp.Start.at + Vector3.up;
            var luck = new System.Random(seed); int count = kind == Beast.Grandfather ? 2 : 4;
            var all = Enumerable.Range(0, count).Select(_ => Waves.Arrive(kind, prey.At, luck)).ToList();
            var nearest = Enumerable.Repeat(99f, count).ToArray(); var from = all.Select(c => Maths.FlatDistance(c.Position, prey.At)).ToArray();
            float enough = kind == Beast.Grandfather ? 9f : 6.5f, seconds = kind == Beast.Tick ? 20f : 40f;      // long enough for one that was knocked over by another to get up again
            for (float t = 0; t < seconds && nearest.Any(d => d > enough); t += .5f)
                yield return Simulate(.5f, () => { for (int i = 0; i < count; i++) if (all[i] && all[i].Core) nearest[i] = Mathf.Min(nearest[i], Maths.FlatDistance(all[i].Position, prey.At)); });
            Debug.Log($"{kind}: from {string.Join(", ", from.Select(d => d.ToString("0")))} m to {string.Join(", ", nearest.Select(d => d.ToString("0.0")))} m");
            string Now(Creature c) => !c || !c.Core ? "gone" : $"at {c.Position}, {(c is Legged { Standing: false } ? "down" : "up")}, moving {c.Core.Body.linearVelocity.magnitude:0.0} m/s, vitality {c.Vitality:0} of {c.MaxVitality:0}, stunned {c.Stunned:0.0}";
            Assert.IsTrue(nearest.All(d => d <= enough), $"{string.Join("; ", all.Select(Now))}; time runs at {Time.timeScale}, {(Prey.Current == prey ? "after the player" : "after nobody")}");
        }

        [UnityTest]
        public IEnumerator You_start_with_room_to_move_and_something_to_look_at([ValueSource(nameof(seeds))] int seed)
        {
            yield return Grow(seed);
            var (at, yaw) = swamp.Start;
            Assert.AreEqual(Terra.At(at), at.y, .01f); Assert.Less(at.Flat().magnitude, 9);
            Assert.IsFalse(Physics.CheckCapsule(at + Vector3.up * .7f, at + Vector3.up * 1.5f, .5f, Layers.WorldMask, QueryTriggerInteraction.Ignore), "standing in something");
            for (int side = -20; side <= 20; side += 10)
                Assert.IsFalse(Physics.Raycast(at + Vector3.up * 1.6f, Quaternion.Euler(0, yaw + side, 0) * Vector3.forward, 6f, Layers.WorldMask, QueryTriggerInteraction.Ignore), $"something in the way at {side} degrees");
        }

        // The trees out past the edge look like any others, so a hook has to hold in them too.
        [UnityTest]
        public IEnumerator Whatever_looks_like_a_tree_can_be_hooked([ValueSource(nameof(seeds))] int seed)
        {
            yield return Grow(seed);
            var all = Grid(46, 4, 9f).Where(p => p.Flat().magnitude > 40 && !Physics.CheckCapsule(p, p + Vector3.up * 4, .3f, Layers.WorldMask, QueryTriggerInteraction.Ignore)).Select(p => (p, n: Hooks(p))).ToList();
            Debug.Log($"at the edge: {all.Average(h => h.n):0.0} directions of 8 on average, the worst {all.Min(h => h.n)}");
            Assert.Greater(all.Average(h => h.n), 6f); Assert.Greater(all.Min(h => h.n), 3);
        }

        [UnityTest]
        public IEnumerator Knows_what_is_under_you()
        {
            yield return Grow(11);
            foreach (var d in swamp.Decks)
            {
                Assert.AreEqual(d.At.y, Terra.Floor(d.At + Vector3.up * .3f), 1.2f); Assert.AreEqual(d.At.y, Terra.Floor(d.At + Vector3.up * 2.5f), 1.2f);
                Assert.Less(Terra.Floor(d.At - Vector3.up * 1.6f), d.At.y - 1f, "from below it is not the floor");
            }
            var open = new Vector3(3, 0, 3);
            Assert.AreEqual(Terra.At(open), Terra.Floor(open + Vector3.up * 20), 1e-3f);
        }

        // A hook goes into leaves. Nothing else does anything with them.
        [UnityTest]
        public IEnumerator Leaves_hold_a_hook_and_nothing_else()
        {
            yield return Grow(11);
            // One with nothing above it, and no branch in it that would stop a ball.
            bool Alone(Collider c)
            {
                var over = c.bounds.center + Vector3.up * (c.bounds.extents.y + 6f);
                return Physics.Raycast(over, Vector3.down, out var top, 9f, ~0, QueryTriggerInteraction.Ignore) && top.collider == c && !Physics.SphereCast(over, .7f, Vector3.down, out _, c.bounds.extents.y + 9f, Layers.WorldMask, QueryTriggerInteraction.Ignore);
            }
            var leaf = Object.FindObjectsByType<Collider>(FindObjectsSortMode.None).Where(c => c.gameObject.layer == Layers.Leaves).OrderBy(c => c.bounds.center.x).ThenBy(c => c.bounds.center.y).First(Alone);
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere); ball.layer = Layers.Player;
            ball.transform.position = leaf.bounds.center + Vector3.up * (leaf.bounds.extents.y + 2f);
            var body = ball.AddComponent<Rigidbody>();
            var from = leaf.bounds.center + Vector3.up * (leaf.bounds.extents.y + 6f);
            var wire = Wire.Throw(from, Vector3.down, body, () => from);
            yield return Simulate(.3f);
            Assert.IsTrue(wire.Latched && wire.Grapple); Assert.Less(Mathf.Abs(wire.Hook.World.y - leaf.bounds.center.y), leaf.bounds.extents.y + .3f);
            yield return Simulate(.9f);
            Debug.Log($"fell to {ball.transform.position.y - leaf.bounds.center.y:0.0} m from the middle of the leaf");
            Assert.Less(ball.transform.position.y, leaf.bounds.center.y - .5f, "fell straight through");
        }
    }
}
