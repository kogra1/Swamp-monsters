using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace SwampMonsters.Tests
{
    /// <summary>The drowned town, grown from a seed.</summary>
    public abstract class InTown : Arena
    {
        protected SwampWorld town;

        protected IEnumerator Grow(int seed)
        {
            Object.Destroy(GameObject.Find("TestFloor"));
            yield return null;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            town = SwampWorld.Build(seed, Level.Titans);
            Debug.Log($"seed {seed}: {clock.ElapsedMilliseconds} ms, {town.Decks.Count} places to stand, {town.Posts.Count} posts, {Object.FindObjectsByType<Collider>(FindObjectsSortMode.None).Length} colliders");
            Physics.SyncTransforms();
            yield return null;
        }
    }

    /// <summary>Where the giants come. It asks the same of its map as the swamp does, for things up to thirty metres tall.</summary>
    public class TownTests : InTown
    {
        const int Seeds = 4;
        static readonly int[] seeds = Enumerable.Range(0, Seeds).Select(i => 11 + i * 1000).ToArray();
        static readonly Beast[] kinds = { Beast.Gawper, Beast.Bolter, Beast.Bulwark, Beast.Steeplejack };

        static float Above(SwampWorld.Deck d) => d.At.y - Mathf.Max(0, Terra.At(d.At));
        static bool Open(Vector3 p) => !Physics.CheckCapsule(p, p + Vector3.up * 4, .3f, Layers.WorldMask, QueryTriggerInteraction.Ignore);

        [UnityTest]
        public IEnumerator There_is_something_to_hook_whichever_way_you_go([ValueSource(nameof(seeds))] int seed)
        {
            yield return Grow(seed);
            foreach (float up in new[] { 1.6f, 14f, 26f })
            {
                var all = WorldTests.Grid(70, 8, up).Where(Open).Select(p => (p, n: WorldTests.Hooks(p))).ToList();
                float enough = all.Count(h => h.n >= 5) / (float)all.Count;
                Debug.Log($"{up} m up: {enough:P0} of {all.Count} places have hooks in 5 directions or more, {all.Average(h => h.n):0.0} on average, the worst {string.Join(", ", all.OrderBy(h => h.n).Take(3).Select(h => $"{h.n} at {h.p}"))}");
                Assert.Greater(enough, up > 2 ? .88f : .93f); Assert.Greater(all.Min(h => h.n), 2);
            }
        }

        [UnityTest]
        public IEnumerator There_are_places_to_land_at_every_height([ValueSource(nameof(seeds))] int seed)
        {
            yield return Grow(seed);
            foreach (var (low, high, least) in new[] { (4f, 9f, 6), (9f, 16f, 10), (16f, 26f, 8), (26f, 46f, 8) })
            {
                // Several on one roof are one place.
                var places = town.Decks.Where(d => Above(d) >= low && Above(d) < high).GroupBy(d => (Mathf.RoundToInt(d.At.x / 9), Mathf.RoundToInt(d.At.z / 9))).Select(g => g.First().At).ToList();
                int quarters = places.Select(p => Mathf.FloorToInt((Mathf.Atan2(p.x, p.z) / 6.2832f + 1) % 1 * 4)).Distinct().Count();
                Debug.Log($"{low} to {high} m: {places.Count} places in {quarters} quarters");
                Assert.GreaterOrEqual(places.Count, least, $"places to land between {low} and {high} m"); Assert.GreaterOrEqual(quarters, 3, $"quarters of the town with a place to land between {low} and {high} m");
            }
        }

        [UnityTest]
        public IEnumerator They_are_what_they_say([ValueSource(nameof(seeds))] int seed)
        {
            yield return Grow(seed);
            var wrong = new List<string>();
            foreach (var d in town.Decks)
            {
                bool room = false;
                for (int i = 0; i < 9; i++)
                {
                    var p = d.At + (i == 0 ? Vector3.zero : Quaternion.Euler(0, i * 45, 0) * Vector3.forward * (d.Radius * .75f));
                    if (Physics.CheckSphere(p + Vector3.up * .8f, .6f, Layers.WorldMask, QueryTriggerInteraction.Ignore)) continue;
                    if (!Physics.Raycast(p + Vector3.up * .8f, Vector3.down, out var hit, 1.4f, Layers.WorldMask, QueryTriggerInteraction.Ignore)) { wrong.Add($"nothing at {p}, {d.Radius:0.0} m round {d.At}, only {string.Join(" and ", Physics.OverlapSphere(p + Vector3.up * .8f, .7f, Layers.WorldMask, QueryTriggerInteraction.Ignore).Select(c => $"{(c.transform.parent ? c.transform.parent.name : "")} {c.name} at {c.bounds.center}, {c.bounds.size}"))}"); continue; }
                    if (Mathf.Abs(d.At.y - hit.point.y) > .35f || hit.normal.y < .8f) wrong.Add($"{hit.point.y - d.At.y:0.00} m off, steep {hit.normal.y:0.00}, at {p}, {d.Radius:0.0} m round {d.At}");
                    room |= !Physics.CheckCapsule(p + Vector3.up * .6f, p + Vector3.up * 1.7f, .4f, Layers.WorldMask, QueryTriggerInteraction.Ignore);
                }
                if (!room) wrong.Add($"no room to stand up at {d.At}, {d.Radius:0.0} m round, for {string.Join(" and ", Physics.OverlapCapsule(d.At + Vector3.up * .6f, d.At + Vector3.up * 1.7f, .4f, Layers.WorldMask, QueryTriggerInteraction.Ignore).Select(c => $"{(c.transform.parent ? c.transform.parent.name : "")} {c.name} at {c.bounds.center}, {c.bounds.size}"))}");
            }
            Assert.IsEmpty(wrong.Take(8), $"{wrong.Count} of {town.Decks.Count}");
        }

        /// <summary>From any one of them the next one up is never further than a wire is long.</summary>
        [UnityTest]
        public IEnumerator You_can_get_to_the_top_of_the_wall_from_the_ground([ValueSource(nameof(seeds))] int seed)
        {
            yield return Grow(seed);
            float top = town.Decks.Max(d => d.At.y), reached = 0;
            Assert.Greater(top, 38f);
            for (int i = 0; i < 40; i++)
            {
                var next = town.Decks.Where(d => d.At.y > reached + .5f && d.At.y - reached < 17f).ToList();
                if (next.Count == 0) break;
                reached = next.Max(d => d.At.y);
            }
            Assert.AreEqual(top, reached, .1f);
        }

        [UnityTest]
        public IEnumerator The_square_stays_open([ValueSource(nameof(seeds))] int seed)
        {
            yield return Grow(seed);
            var inside = Physics.OverlapCapsule(new Vector3(0, 11f, 0), new Vector3(0, 40f, 0), 10f, Layers.WorldMask, QueryTriggerInteraction.Ignore);
            Assert.IsEmpty(inside.Where(c => c.bounds.max.y > 5).Select(c => $"{c.name} at {c.bounds.center}"));
            // The idols come up here.
            for (int i = 0; i < 24; i++)
            {
                var p = Quaternion.Euler(0, i * 15, 0) * Vector3.forward * 3.3f; p.y = Terra.At(p);
                Assert.Greater(p.y, .1f, "dry"); Assert.IsFalse(Physics.CheckCapsule(p + Vector3.up * .8f, p + Vector3.up * 2f, .6f, Layers.WorldMask, QueryTriggerInteraction.Ignore), $"something at {p}");
            }
        }

        [UnityTest]
        public IEnumerator You_start_on_the_square_looking_at_the_breach([ValueSource(nameof(seeds))] int seed)
        {
            yield return Grow(seed);
            var (at, yaw) = town.Start;
            Assert.AreEqual(Terra.At(at), at.y, .01f); Assert.Less(at.Flat().magnitude, 14); Assert.Greater(at.y, .1f, "dry feet");
            Assert.IsFalse(Physics.CheckCapsule(at + Vector3.up * .7f, at + Vector3.up * 1.5f, .5f, Layers.WorldMask, QueryTriggerInteraction.Ignore), "standing in something");
            var ahead = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            // Over the fire there is nothing in the way, right through the gap. On both sides of that there is the wall.
            Assert.IsFalse(Physics.SphereCast(at + Vector3.up * 12f, 3f, ahead, out var hit, 95f, Layers.WorldMask, QueryTriggerInteraction.Ignore), hit.collider ? $"{hit.collider.name} at {hit.point}" : "");
            float High(float off) => Physics.Raycast(Quaternion.Euler(0, yaw + off, 0) * Vector3.forward * 76f + Vector3.up * 60f, Vector3.down, out hit, 70f, Layers.WorldMask, QueryTriggerInteraction.Ignore) ? hit.point.y : 0;
            Assert.Less(High(0), 2f); foreach (float off in new[] { -50f, -17f, 17f, 50f }) Assert.Greater(High(off), 38f, $"{off} degrees from the breach");
        }

        [UnityTest]
        public IEnumerator Giants_come_from_where_you_cannot_see_them_appear([ValueSource(nameof(seeds))] int seed, [ValueSource(nameof(kinds))] Beast kind)
        {
            yield return Grow(seed);
            var luck = new System.Random(seed); var eye = town.Start.at + Vector3.up * 1.6f; int seen = 0, stuck = 0, gap = 0; const int all = 14;
            for (int i = 0; i < all; i++)
            {
                var c = (Titan)Waves.Arrive(kind, town.Start.at, luck);
                Physics.SyncTransforms();
                var to = c.Head.Centre - eye;
                bool hidden = Physics.Raycast(eye, to.normalized, out var hit, to.magnitude, Layers.WorldMask, QueryTriggerInteraction.Ignore);
                if (!hidden && Mood.Dawn.Mist(to.magnitude) < .7f) { seen++; Debug.Log($"{kind} in plain view, {to.magnitude:0} m away at {c.Position}"); }
                if (Vector3.Angle(c.Position.Flat(), Quaternion.Euler(0, town.Start.yaw, 0) * Vector3.forward) < 40) gap++;
                if (Physics.OverlapBox(c.Core.Shell.bounds.center, c.Core.Shell.bounds.extents, Quaternion.identity, Layers.Scenery, QueryTriggerInteraction.Ignore).Length > 0) { stuck++; Debug.Log($"{kind} in something at {c.Position}"); }
                Creature.All.Clear(); Object.DestroyImmediate(c.gameObject);
            }
            Debug.Log($"{kind}: {gap} of {all} through the breach");
            Assert.AreEqual(0, seen); Assert.AreEqual(0, stuck); Assert.Greater(gap, 1, "through the breach"); Assert.Less(gap, all - 1, "and out of the mist");
        }

        /// <summary>On the ground, this many degrees round from the breach and this far from the square.</summary>
        Vector3 Ground(float round, float far) { var p = Quaternion.Euler(0, town.Start.yaw + round, 0) * Vector3.forward * far; p.y = Terra.At(p); return p; }

        [UnityTest]
        public IEnumerator Nor_do_they_next_to_somebody_on_the_wall_or_outside_it([ValueSource(nameof(seeds))] int seed)
        {
            yield return Grow(seed);
            var luck = new System.Random(seed); var bad = new List<string>(); int n = 0;
            foreach (var (round, far, up) in new[] { (0f, 78f, 0f), (17f, 92f, 0f), (-17f, 92f, 0f), (45f, 95f, 0f), (20f, 76f, 43f), (-20f, 76f, 43f), (-50f, 76f, 43f), (90f, 76f, 0f), (180f, 76f, 0f) })
                foreach (var kind in kinds)
                    for (int i = 0; i < 10; i++, n++)
                    {
                        var me = Ground(round, far) + Vector3.up * up; var at = town.Approach(me, luck, Waves.Girth(kind));
                        var eye = me + Vector3.up * 1.6f; float away = (at - me).magnitude, tall = Physique.Of(kind).Height;
                        bool Seen(float share) => !Physics.Linecast(eye, at + Vector3.up * (tall * share), Layers.WorldMask, QueryTriggerInteraction.Ignore);
                        if (away < 45f || (Seen(.9f) && Seen(.5f) && Mood.Dawn.Mist(away) < .7f)) bad.Add($"{kind} {away:0} m from somebody {round} degrees round, {far} m out and {up} m up");
                    }
            Assert.IsEmpty(bad.Take(6), $"{bad.Count} of {n}");
        }

        /// <summary>Jumping off the wall is half the fun of being up there, on whichever side.</summary>
        [UnityTest]
        public IEnumerator Over_the_wall_you_land_outside_and_can_climb_back_in([Values(-60f, -35f, 35f, 60f)] float round)
        {
            yield return Grow(11);
            var way = Quaternion.Euler(0, town.Start.yaw + round, 0) * Vector3.forward;
            var me = Player.Create(way * 80f + Vector3.up * 44f, town.Start.yaw + round); me.Active = true; me.Controls.Scripted = true;
            me.Body.linearVelocity = way * 14f;
            yield return Simulate(5f);
            float R() => me.Position.Flat().magnitude;
            Assert.IsTrue(me.Grounded, $"at {me.Position}"); Assert.Greater(R(), 90f, "not wedged in behind the wall");
            // And you can go for a walk out there.
            var from = me.Position; me.Face(town.Start.yaw + round + 90f, 0); me.Controls.Move = Vector2.up;
            yield return Simulate(2f);
            Assert.Greater(Maths.FlatDistance(from, me.Position), 6f);
            me.Controls.Move = Vector2.zero;

            yield return UpTheWall(me, 14f);
        }

        // Straight up the face and over the top in one go, also where one of the teeth is in the way.
        [UnityTest]
        public IEnumerator Nothing_stops_you_on_the_way_up_the_wall([Values(-49f, -34.8f, -25f, 20.3f, 23.6f, 26.1f, 40.7f)] float round)
        {
            yield return Grow(11);
            var me = Player.Create(Ground(round, 92f), town.Start.yaw + round + 180f); me.Active = true; me.Controls.Scripted = true;
            yield return Simulate(.5f);
            yield return UpTheWall(me, 6f);
        }

        // On the inside by way of the two ledges, running at it all the time as anybody would.
        [UnityTest]
        public IEnumerator Two_ledges_take_you_up_the_inside_of_the_wall([Values(-50f, -40f, -30f, -20f, 20f, 30f, 40f, 50f)] float round)
        {
            yield return Grow(11);
            var way = Quaternion.Euler(0, town.Start.yaw + round, 0) * Vector3.forward;
            var me = Player.Create(Ground(round, 60f), town.Start.yaw + round); me.Active = true; me.Controls.Scripted = true;
            yield return Simulate(.5f);
            float took = 0; int throws = 0;
            foreach (float goal in new[] { 14f, 28f, 42f })
            {
                // A look back at the edge of the ledge, and up.
                me.Face(town.Start.yaw + round + 180f, 0); me.Controls.Move = goal > 14f ? Vector2.up : Vector2.zero;
                for (int i = 0; i < 40 && me.Position.Flat().magnitude > 71.5f; i++) { yield return Simulate(1 / 60f); took += 1 / 60f; }
                bool On() => me.Position.y > goal + .5f && me.Grounded;
                for (float t = 0; t < 7f && !On(); throws++)
                {
                    var hook = way * (76f - (goal > 41f ? 2.8f : Mathf.Lerp(4.2f, 2.5f, goal / 42f) + 1.45f)) + Vector3.up * (goal - .3f); var d = hook - me.Eye.transform.position;
                    me.Face(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -Mathf.Atan2(d.y, d.Flat().magnitude) * Mathf.Rad2Deg);
                    me.Controls.Move = Vector2.up; me.Controls.Cast = me.Controls.CastHeld = true;
                    for (int i = 0; i < 130 && !On(); i++) { yield return Simulate(1 / 60f); t += 1 / 60f; took += 1 / 60f; }
                    me.Controls.CastHeld = false; me.Controls.Move = Vector2.zero; yield return Simulate(.1f); t += .1f; took += .1f;
                }
                Assert.IsTrue(On(), $"on the ledge at {goal} m, and not at {me.Position} after {took:0.0} s");
            }
            Debug.Log($"on top after {took:0.0} s and {throws} throws, at {me.Position}");
            Assert.LessOrEqual(throws, 5);
        }

        /// <summary>Shoots at the face of the wall above, no higher than just below the rim, and holds on.</summary>
        IEnumerator UpTheWall(Player me, float within)
        {
            float R() => me.Position.Flat().magnitude;
            Physics.Raycast(me.Position.Flat().normalized * 76f + Vector3.up * 60f, Vector3.down, out var wall, 70f, Layers.WorldMask, QueryTriggerInteraction.Ignore);
            float top = wall.point.y, took = 0; int throws = 0; Assert.Greater(top, 25f, "there is a wall here");
            bool Up() => me.Position.y > top - .5f && R() < 80.5f;
            me.Controls.Move = Vector2.up;
            for (; took < within && !Up(); throws++)
            {
                var hook = me.Position.Flat().normalized * 79.5f + Vector3.up * Mathf.Min(me.Position.y + 25f, top - .5f); var d = hook - me.Eye.transform.position;
                me.Face(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -Mathf.Atan2(d.y, d.Flat().magnitude) * Mathf.Rad2Deg);
                me.Controls.Cast = me.Controls.CastHeld = true;
                for (int i = 0; i < 100 && took < within && !Up(); i++) { yield return Simulate(1 / 60f); took += 1 / 60f; }
                me.Controls.CastHeld = false;
                yield return Simulate(.1f); took += .1f;
            }
            Debug.Log($"on top after {took:0.0} s and {throws} throws, at {me.Position}, {R():0.0} m out");
            Assert.IsTrue(Up(), $"on top, {top:0} m up, within {within} s, and not at {me.Position}");
        }

        // Round the houses and through the breach, from every side there is.
        [UnityTest]
        public IEnumerator There_is_a_street_for_every_size([ValueSource(nameof(seeds))] int seed)
        {
            yield return Grow(seed);
            var luck = new System.Random(seed); var bad = new List<string>();
            foreach (var kind in kinds)
            {
                float worst = 0;
                for (int i = 0; i < 24; i++)
                {
                    float girth = Waves.Girth(kind);
                    var from = town.Approach(town.Start.at, luck, girth); var gap = Quaternion.Euler(0, town.Start.yaw, 0) * Vector3.forward * 76f;
                    foreach (float d in new[] { 0f, 39f, 62f })
                    {
                        // From behind the wall there is only the one way in.
                        var to = town.Room(Quaternion.Euler(0, i * 15, 0) * Vector3.forward * d, girth);
                        float far = from.magnitude < 110f ? Maths.FlatDistance(from, gap) + Maths.FlatDistance(gap, to) : Maths.FlatDistance(from, to), walk = town.Walk(from, to, girth), round = walk / Mathf.Max(20f, far);
                        worst = Mathf.Max(worst, round);
                        if (round > 1.8f) bad.Add($"{kind}: {far:0} m from {from} to {to} are {walk:0} m on foot");
                    }
                }
                Debug.Log($"{kind}: at worst {worst:0.00} times as far as it looks");
            }
            Assert.IsEmpty(bad.Take(6), $"{bad.Count}");
        }

        [UnityTest]
        public IEnumerator Every_giant_gets_to_you([ValueSource(nameof(seeds))] int seed, [ValueSource(nameof(kinds))] Beast kind)
        {
            yield return Grow(seed);
            var luck = new System.Random(seed); prey.At = town.Start.at + Vector3.up;
            yield return Hunted(Enumerable.Range(0, kind == Beast.Steeplejack ? 1 : 3).Select(_ => (Titan)Waves.Arrive(kind, prey.At, luck)).ToList(), kind, 150f);
        }

        // Neither for those on their way in, nor for those already on the square, who have to go back out through the breach.
        [UnityTest]
        public IEnumerator Nobody_is_safe_from_them_outside_the_wall([Values(-60f, 45f)] float round, [Values(false, true)] bool inside, [ValueSource(nameof(kinds))] Beast kind)
        {
            yield return Grow(11);
            var luck = new System.Random(5); prey.At = Ground(round, 95f) + Vector3.up;
            yield return Hunted(new List<Titan> { (Titan)(inside ? Wave.Spawn(kind, town.Room(town.Start.at, Waves.Girth(kind)), 0) : Waves.Arrive(kind, prey.At, luck)) }, kind, 330f);
        }

        // Slower with a leg off, but no more stupid. Lying down it is lower than much of what it would have stepped over.
        [UnityTest]
        public IEnumerator Those_on_their_bellies_get_to_you_too([Values(11, 402)] int seed, [ValueSource(nameof(kinds))] Beast kind)
        {
            yield return Grow(seed);
            prey.At = town.Start.at + Vector3.up;
            var all = Enumerable.Range(0, kind == Beast.Steeplejack ? 1 : 4).Select(i => (Titan)Wave.Spawn(kind, town.Room(Ground(i * 90f + 40f, 42f), Waves.Girth(kind)), i * 90f + 220f)).ToList();
            yield return Simulate(1f);
            for (int i = 0; i < all.Count; i++) TitanBodyTests.Sever(all[i].LegOn(i % 2 == 0 ? 1 : -1).Limb.Upper);
            yield return Simulate(4f);
            Assert.IsTrue(all.All(t => t.Prone), "all of them are down");
            yield return Hunted(all, kind, 200f, true);
        }

        /// <summary>Waits for all of them to get to where the prey is, for as long as it takes to walk so far.</summary>
        IEnumerator Hunted(List<Titan> all, Beast kind, float walk, bool crawling = false)
        {
            Prey.Current = prey; int count = all.Count;
            var nearest = Enumerable.Repeat(999f, count).ToArray(); var from = all.Select(c => Maths.FlatDistance(c.Position, prey.At)).ToArray();
            // On its belly something that size takes its time to turn round.
            float enough = .75f * all[0].Height, seconds = walk / all[0].Pace + (crawling ? 25f : 0), took = 0; int down = 0;
            for (; took < seconds && nearest.Any(d => d > enough); took += .5f)
                yield return Simulate(.5f, () => { for (int i = 0; i < count; i++) if (all[i] && all[i].Core) { nearest[i] = Mathf.Min(nearest[i], Maths.FlatDistance(all[i].Position, prey.At)); if (nearest[i] > enough && took > 0 && all[i].Prone) down++; } });
            Debug.Log($"{kind}: from {string.Join(", ", from.Select(d => d.ToString("0")))} m to {string.Join(", ", nearest.Select(d => d.ToString("0.0")))} m in {took:0} s");
            Assert.IsTrue(nearest.All(d => d <= enough), string.Join("; ", all.Select(c => !c || !c.Core ? "gone" : $"at {c.Position}, {(c.Standing ? "up" : "down")}, moving {c.Core.Body.linearVelocity.magnitude:0.0} m/s, vitality {c.Vitality:0} of {c.MaxVitality:0}")));
            if (!crawling) Assert.AreEqual(0, down, "steps on the way on its belly");
        }

        /// <summary>What a person can stand on, run along and jump off: the roofs.</summary>
        [UnityTest]
        public IEnumerator You_can_stand_on_the_tiles()
        {
            yield return Grow(11);
            var ridges = town.Decks.Where(d => d.Radius < .5f && Above(d) is > 7f and < 16f).ToList();
            Assert.Greater(ridges.Count, 10);
            int stood = 0, tried = 0;
            for (int i = 0; i < ridges.Count && tried < 6; i += ridges.Count / 6)
            {
                foreach (int side in new[] { -1, 1 })
                {
                    // A little way down the slope, on whichever side is one.
                    var ridge = ridges[i].At; Vector3? tiles = null;
                    for (int way = 0; way < 12 && tiles == null; way++)
                    {
                        var p = ridge + Quaternion.Euler(0, way * 30, 0) * Vector3.forward * (1.6f * side);
                        if (Physics.Raycast(p + Vector3.up, Vector3.down, out var hit, 4f, Layers.WorldMask, QueryTriggerInteraction.Ignore) && hit.normal.y is > .6f and < .85f) tiles = hit.point;
                    }
                    if (tiles == null) continue;
                    var me = Player.Create(tiles.Value + Vector3.up * .3f, 0); me.Active = true; me.Controls.Scripted = true;
                    yield return Simulate(1.2f);
                    tried++; if (me.Grounded && (me.Position - tiles.Value).magnitude < 1.6f) stood++; else Debug.Log($"from {tiles.Value} to {me.Position}");
                    Assert.Greater(me.Gas.Left, .95f, "and the tank fills up there");
                    Object.DestroyImmediate(me.gameObject);
                }
            }
            Assert.Greater(tried, 5); Assert.AreEqual(tried, stood);
        }

        [UnityTest]
        public IEnumerator The_edge_is_where_the_wall_is()
        {
            yield return Grow(11);
            Assert.Greater(SwampWorld.Radius, 70f);
            Object.DestroyImmediate(town.gameObject);
            Assert.AreEqual(46f, SwampWorld.Radius, "without a town it is the swamp's");
        }
    }
}
