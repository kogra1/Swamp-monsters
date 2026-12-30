using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SwampMonsters.Tests
{
    /// <summary>The whole game, from the title screen on, played through the same controls a person uses.</summary>
    public abstract class InGame : Arena
    {
        protected Game game;

        protected IEnumerator Open(bool begin = true, int seed = 11)
        {
            Object.Destroy(GameObject.Find("TestFloor"));
            Game.Remembers = false;
            Random.InitState(7);
            var go = new GameObject("Game");
            go.SetActive(false);                // it builds the swamp the moment it wakes
            game = go.AddComponent<Game>();
            game.Seed = seed;
            go.SetActive(true);
            yield return null;
            if (begin) game.Begin();
            game.Me.Controls.Scripted = true;
            yield return Simulate(.05f);        // one frame may be over before physics has taken a step
        }

        protected static void KillAll() { foreach (var c in Creature.All.ToArray()) c.Die(Source.Impact); }

        protected IEnumerator Until(System.Func<bool> done, float most, string what)
        {
            for (float t = 0; t < most; t += .1f) { if (done()) yield break; yield return Simulate(.1f); }
            Assert.Fail($"gave up waiting for {what}: {game.Now}, {game.Remaining} left");
        }

        protected IEnumerator FinishWave()
        {
            yield return Until(() => game.Now == Game.Phase.Fight, 6, "the fight");
            game.Wave.Queue.Clear();
            KillAll();
            yield return Until(() => game.Now == Game.Phase.Choose, 12, "the idols");
        }

        /// <summary>Draws the interface as it would look in windows of several shapes, and checks that all of it is on the screen.</summary>
        protected void Fits(string what)
        {
            foreach (var window in new Vector2[] { new(1920, 1080), new(2560, 1080), new(1280, 1024), new(900, 900), new(600, 900) })
            {
                using var drawn = new VertexHelper();
                var pen = new Pen { To = drawn };
                pen.Fit(new Rect(Vector2.zero, window));
                game.Hud.Draw(pen);
                Assert.Greater(drawn.currentVertCount, 50, what);
                var v = new UIVertex(); float left = 0, right = 0, down = 0, up = 0;
                for (int i = 0; i < drawn.currentVertCount; i++)
                {
                    drawn.PopulateUIVertex(ref v, i);
                    left = Mathf.Max(left, -v.position.x); right = Mathf.Max(right, v.position.x - window.x); down = Mathf.Max(down, -v.position.y); up = Mathf.Max(up, v.position.y - window.y);
                }
                Assert.Less(Mathf.Max(left, right, down, up), 1f, $"{what} in a window of {window.x} by {window.y}: over the edge by {left:0} left, {right:0} right, {down:0} below, {up:0} above");
            }
        }
    }

    /// <summary>The swamp, from its title screen on.</summary>
    public class GameTests : InGame
    {
        [UnityTest]
        public IEnumerator From_the_title_to_the_second_wave()
        {
            yield return Open(false);
            Assert.AreEqual(Game.Phase.Title, game.Now); Assert.IsFalse(game.Me.Active); Assert.Greater(Creature.All.Count, 2);
            yield return Simulate(1f);
            game.Begin();
            game.Me.Controls.Scripted = true;
            Assert.AreEqual(1, game.WaveNumber); Assert.IsEmpty(Creature.All);
            yield return Until(() => Creature.All.Count >= 3, 12, "monsters");
            yield return FinishWave();
            Assert.AreEqual(3, game.Idols.Count);
            var here = game.Me.Body.position;
            foreach (var far in new[] { new Vector3(40, 15, 0), new Vector3(0, 15, -40) }) { game.Me.Body.position = far; yield return Simulate(.05f); Fits("a long way from the idols"); }
            game.Me.Body.position = here; game.Me.Body.linearVelocity = Vector3.zero;

            var idol = game.Idols[1];
            var to = (idol.Top - game.Me.Position).Flat();
            game.Me.Body.position = idol.Top - to.normalized * 1.8f;
            game.Me.Face(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 12);
            yield return Simulate(1f);
            game.Me.Controls.Fire = game.Me.Controls.FireHeld = true;
            yield return Simulate(.05f);
            game.Me.Controls.FireHeld = false;
            yield return Until(() => game.WaveNumber == 2, 6, "wave two");
            Assert.IsEmpty(game.Idols);
        }

        [UnityTest]
        public IEnumerator A_run_begins_where_the_swamp_says()
        {
            yield return Open();
            var (at, yaw) = SwampWorld.Current.Start;
            Assert.Less(Maths.FlatDistance(game.Me.Position, at), .3f); Assert.IsTrue(game.Me.Grounded); Assert.AreEqual(0, Mathf.DeltaAngle(yaw, game.Me.Eye.transform.eulerAngles.y), 3f);
        }

        [UnityTest]
        public IEnumerator Behind_the_title_nothing_is_stuck_in_anything([Values(11, 402, 5)] int seed)
        {
            yield return Open(false, seed);
            for (int i = 0; i < 90; i++)
            {
                var eye = Game.TitleView(i * 4 * Mathf.Deg2Rad);
                foreach (var it in Physics.OverlapSphere(eye.position, .5f, Layers.WorldMask | Layers.LeavesMask, QueryTriggerInteraction.Ignore)) Assert.Fail($"the camera is in {it.name} at {i * 4} degrees");
                Assert.IsFalse(Physics.Raycast(eye.position, eye.forward, out var hit, 7f, Layers.WorldMask), $"{(hit.collider ? hit.collider.name : "")} fills the view at {i * 4} degrees");
            }
            for (int round = 0; round < 3; round++)
            {
                // Those who are there from the start have to be clear of everything. Later ones turn up anywhere, and what matters then is their bodies: legs and heads go through things anyway.
                foreach (var c in Creature.All)
                    foreach (var p in c.Parts.Where(p => round == 0 || p == c.Core))
                        foreach (var it in Physics.OverlapBox(p.Shell.bounds.center, p.Shell.bounds.extents, Quaternion.identity, Layers.Scenery, QueryTriggerInteraction.Ignore))
                            Assert.IsFalse(Physics.ComputePenetration(p.Shell, p.transform.position, p.transform.rotation, it, it.transform.position, it.transform.rotation, out _, out float deep) && deep > .1f, $"{c.Title} in {it.name} at {c.Position}");
                // Whoever comes next.
                KillAll();
                yield return Until(() => Creature.All.Count > 0, 7, "somebody new");
            }
        }

        [UnityTest]
        public IEnumerator Leaving_the_swamp_puts_the_physics_settings_back()
        {
            // As a project would have them: everything collides, except one pair of its own.
            for (int a = 0; a < 32; a++) for (int b = a; b < 32; b++) Physics.IgnoreLayerCollision(a, b, a == 3 && b == Layers.ViewModel);
            var before = Settings();
            yield return Open();
            Assert.AreNotEqual(before, Settings());
            Object.Destroy(game.gameObject);
            yield return null;
            yield return null;
            Assert.AreEqual(before, Settings());

            static string Settings()
            {
                string ignored = "";
                for (int a = 0; a < 32; a++) for (int b = a; b < 32; b++) if (Physics.GetIgnoreLayerCollision(a, b)) ignored += $" {a}/{b}";
                return $"{Physics.gravity} {Time.fixedDeltaTime} {Time.maximumDeltaTime} {Time.timeScale}{ignored}";
            }
        }

        [UnityTest]
        public IEnumerator Starting_again_in_the_middle_of_everything_leaves_nothing_behind()
        {
            yield return Open();
            yield return Until(() => Creature.All.Count >= 3, 12, "monsters");
            var me = game.Me;
            var prey = Creature.All[0];
            Wire.Throw(me.Eye.transform.position, Vector3.up, me.Body, me.Arsenal.Hand);
            prey.Parts.First(p => p != prey.Core).Shatter(new Blow { Direction = Vector3.up, Push = 5 });
            Bang.After(5f, Vector3.zero, 5, 50, 10);
            Gland.Drop(me.Position + Vector3.up * 3, 4);
            Perks.Now.BladePower = 9;
            me.Hurt(30, Vector3.zero, "TICK");
            Feel.Slow(.1f, 30f); Feel.Stop(10f);
            yield return null;

            game.Begin();
            game.Me.Controls.Scripted = true;
            yield return null; yield return null;
            Assert.AreEqual(1f, Time.timeScale); Assert.AreEqual(100f, game.Me.Health); Assert.AreEqual(1f, Perks.Now.BladePower);
            Assert.IsEmpty(Creature.All); Assert.IsEmpty(Wire.All); Assert.AreEqual(0, Scraps.Count); Assert.AreEqual(0, game.Score.Points);
            Assert.AreEqual(1, Object.FindObjectsByType<Player>(FindObjectsSortMode.None).Length);
            Assert.AreEqual(1, Object.FindObjectsByType<SwampWorld>(FindObjectsSortMode.None).Length);
            Assert.AreEqual(1, Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length);
            Assert.IsEmpty(Object.FindObjectsByType<Bang>(FindObjectsSortMode.None)); Assert.IsEmpty(Object.FindObjectsByType<Gland>(FindObjectsSortMode.None));
            yield return Until(() => Creature.All.Count >= 2, 12, "the first wave again");
        }

        [UnityTest]
        public IEnumerator Starting_over_many_times_does_not_pile_up_objects()
        {
            yield return Open();
            int first = 0, meshes = 0;
            for (int i = 0; i < 6; i++)
            {
                game.Begin();
                game.Me.Controls.Scripted = true;
                yield return Simulate(3.5f);
                KillAll();
                yield return Simulate(.2f);
                if (i != 1) continue;
                first = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Length;
                meshes = Resources.FindObjectsOfTypeAll<Mesh>().Length;
            }
            int now = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Length, nowMeshes = Resources.FindObjectsOfTypeAll<Mesh>().Length;
            Debug.Log($"objects {first} -> {now}, meshes {meshes} -> {nowMeshes}");
            Assert.Less(now, first * 1.5f); Assert.Less(nowMeshes, meshes * 1.4f);
        }

        [UnityTest]
        public IEnumerator Dying_ends_the_run_and_offers_another()
        {
            yield return Open();
            yield return Simulate(1f);
            game.Me.Hurt(999, Vector3.back, "TICK");
            yield return Simulate(2f);
            Assert.AreEqual(Game.Phase.Dead, game.Now); Assert.AreEqual("TICK", game.Killer);
            game.Menu.Items[0].Pick();
            yield return null;
            Assert.AreEqual(Game.Phase.Arriving, game.Now); Assert.IsTrue(game.Me.Alive); Assert.IsNull(game.Menu);
        }

        [UnityTest]
        public IEnumerator Pausing_stops_the_world()
        {
            yield return Open();
            yield return Until(() => Creature.All.Count >= 1, 12, "a monster");
            game.Pause(true);
            yield return null;
            var at = Creature.All[0].Position;
            float when = Time.time;
            for (int i = 0; i < 20; i++) yield return null;
            Assert.AreEqual(0f, Time.timeScale); Assert.AreEqual(when, Time.time); Assert.AreEqual(at, Creature.All[0].Position);
            game.Pause(false);
            game.Me.Controls.Scripted = true;
            yield return Simulate(.5f);
            Assert.AreEqual(1f, Time.timeScale); Assert.Greater(Time.time, when); Assert.IsTrue(game.Me.Active);
        }

        [UnityTest]
        public IEnumerator Everything_fits_in_a_window_of_any_shape()
        {
            yield return Open(false);
            typeof(Game).GetProperty(nameof(Game.Best)).SetValue(game, 123456);
            yield return Simulate(.2f);
            Fits("title");

            game.Begin();
            game.Me.Controls.Scripted = true;
            game.Score.Bonus(123456);
            yield return Simulate(.5f);
            var waves = Enumerable.Range(1, 12).Select(n => Wave.Number(n, new System.Random(n))).ToList();
            string Longest(System.Collections.Generic.IEnumerable<string> all) => all.OrderByDescending(s => Letters.Measure(s, 1)).First();
            game.Hud.Banner(Longest(waves.Select(w => w.Title).Concat(Charm.All.Select(c => c.Name))), Longest(waves.Select(w => w.Hint).Concat(Charm.All.Select(c => c.Line))));
            Creature.Spawn<Grandfather>(new Vector3(0, 0, 25));
            yield return Simulate(1f);
            Fits("banner and boss");

            game.Pause(true);
            yield return null;
            Fits("pause");
            game.Pause(false);

            // On the wire, with the gas on and the next hook in sight.
            var me = game.Me;
            me.Controls.Scripted = true;
            var deck = SwampWorld.Current.Decks.Where(d => d.At.y > 10).OrderBy(d => (d.At - me.Position).sqrMagnitude).First().At;
            var to = deck - me.Eye.transform.position;
            me.Face(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, -Mathf.Atan2(to.y, to.Flat().magnitude) * Mathf.Rad2Deg);
            yield return Simulate(.1f);
            me.Controls.Cast = me.Controls.CastHeld = me.Controls.Sprint = true;
            yield return Until(() => me.Hauled && !me.Grounded && me.Gas.Burning, 2, "the wire and the gas");
            Fits("in flight");
            me.Controls.CastHeld = me.Controls.Sprint = false;

            Tricks.Call("DRAGGED TO HELL", 40);
            game.Me.Hurt(9999, Vector3.back, "GRANDFATHER");
            yield return Simulate(2.5f);
            Assert.AreEqual(Game.Phase.Dead, game.Now);
            Fits("death");
        }

        /// <summary>Draws the interface in this window, and tells how far the nearest claws are from this point of the world, in pen units.</summary>
        float ClawsOff(Vector3 goal, Vector2 window)
        {
            using var drawn = new VertexHelper();
            var pen = new Pen { To = drawn };
            pen.Fit(new Rect(Vector2.zero, window));
            game.Hud.Draw(pen);
            Vector2 at = game.Me.Eye.WorldToViewportPoint(goal) * window;
            // Three little triangles, a third of a turn apart, all pointing at the same place.
            var tris = new System.Collections.Generic.List<UIVertex>();
            drawn.GetUIVertexStream(tris);
            var tips = new System.Collections.Generic.List<Vector2>();
            for (int i = 0; i + 2 < tris.Count; i += 3)
            {
                float Side(int a, int b) => (tris[i + a].position - tris[i + b].position).magnitude / pen.Scale;
                if (tris[i].color.r == Hud.Teal.r && tris[i].color.g == Hud.Teal.g && Mathf.Abs(Side(1, 2) - 14) < .1f && Mathf.Abs(Side(0, 1) - 14.76f) < .1f && Mathf.Abs(Side(0, 2) - 14.76f) < .1f) tips.Add(tris[i].position);
            }
            Assert.AreEqual(3, tips.Count, "claws drawn");
            return ((tips[0] + tips[1] + tips[2]) / 3 - at).magnitude / pen.Scale;
        }

        /// <summary>Resizing the window or turning the view must not leave them behind: they say where the hook would go.</summary>
        [UnityTest]
        public IEnumerator The_claws_are_where_the_hook_would_go()
        {
            yield return Open();
            var me = game.Me; var drum = me.Arsenal.Drum;
            // Look all round for whatever stays beside the crosshair the longest.
            float yaw = 0; int run = 0, longest = 0; Collider last = null;
            for (int i = 0; i < 360; i++)
            {
                me.Face(i, -20); yield return Simulate(1 / 60f);
                var now = drum.Ready && drum.Beside ? drum.Target : null;
                run = now && now == last ? run + 1 : 0;
                last = now;
                if (run > longest) { longest = run; yaw = i - run; }
            }
            me.Face(yaw, -20); yield return Simulate(1 / 60f);
            Assert.IsTrue(drum.Ready && drum.Beside, "nothing beside the crosshair anywhere");
            void Draw(Vector2 window) { using var drawn = new VertexHelper(); var pen = new Pen { To = drawn }; pen.Fit(new Rect(Vector2.zero, window)); game.Hud.Draw(pen); }
            for (int i = 0; i < 40; i++) { Draw(new Vector2(1920, 1080)); yield return Simulate(1 / 60f); }
            foreach (var window in new Vector2[] { new(1920, 1080), new(1280, 1024), new(2560, 1080), new(900, 900) }) Assert.Less(ClawsOff(drum.Goal, window), 1.5f, $"in a window of {window.x} by {window.y}");

            // Turning past it at two hundred degrees a second.
            var thing = drum.Target; float worst = 0; int turns = 0;
            for (; turns < 12; turns++)
            {
                me.Face(yaw += 200 / 60f, -20);
                yield return Simulate(1 / 60f);
                if (!drum.Ready || !drum.Beside || drum.Target != thing) break;
                worst = Mathf.Max(worst, ClawsOff(drum.Goal, new Vector2(1920, 1080)));
            }
            Debug.Log($"claws off by {worst:0.0} at most in {turns} frames of turning");
            Assert.Greater(turns, 1); Assert.Less(worst, 6f);
        }

        /// <summary>Any error logged along the way fails this.</summary>
        [UnityTest]
        public IEnumerator Mashing_every_button_breaks_nothing([Values(1, 2, 3)] int seed)
        {
            yield return Open();
            var rng = new System.Random(seed);
            float yaw = 0, pitch = 0, aimYaw = 0, aimPitch = 0;
            game.Me.MaxHealth = 9999; game.Me.Heal(9999);
            foreach (Beast b in System.Enum.GetValues(typeof(Beast))) for (int i = 0; i < (b == Beast.Grandfather ? 1 : 3); i++) game.Wave.Queue.Insert(0, b);
            int cuts = 0;
            Chunk.WasSplit += (_, _, _, _, _) => cuts++;
            yield return Simulate(24f, () =>
            {
                var me = game.Me;
                var c = me.Controls;
                bool Chance(double perSecond) => rng.NextDouble() < perSecond / 60;
                if (Chance(3))
                {
                    var near = Creature.All.Where(k => k.Core).OrderBy(k => (k.Position - me.Position).sqrMagnitude).Skip(rng.Next(2)).FirstOrDefault();
                    var d = near ? near.Parts[rng.Next(near.Parts.Count)].Centre - me.Eye.transform.position : Random.onUnitSphere;
                    aimYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; aimPitch = -Mathf.Atan2(d.y, d.Flat().magnitude) * Mathf.Rad2Deg;
                }
                yaw = Mathf.MoveTowardsAngle(yaw, aimYaw, 9); pitch = Mathf.MoveTowards(pitch, aimPitch, 6);
                me.Face(yaw, pitch);
                if (Chance(2)) c.Move = new Vector2(rng.Next(3) - 1, rng.Next(4) - .6f);    // mostly forward, into the thick of it
                if (Chance(3)) { c.Fire = true; c.FireHeld = rng.Next(2) == 0; } else if (Chance(3)) c.FireHeld = false;
                if (Chance(1.5)) c.Cast = c.CastHeld = !c.CastHeld;
                if (Chance(.6)) c.Sprint = !c.Sprint;
                if (Chance(1.2)) c.Pick = rng.Next(2);
                if (Chance(.6)) c.Kick = true;
                if (Chance(.4)) c.Tie = true;
                if (Chance(.6)) c.Jump = true;
                if (Chance(.6)) c.Dash = true;
                if (Chance(.4)) c.Cycle = rng.Next(3) - 1;
            });
            Debug.Log($"kills {game.Score.Kills}, cuts {cuts}, score {game.Score.Points}, creatures {Creature.All.Count}, wires {Wire.All.Count}, player at {game.Me.Position}");
            Assert.IsTrue(game.Score.Kills > 0 || cuts > 0 || Creature.All.Any(k => k.Vitality < k.MaxVitality), "the weapons do something");
            Assert.IsTrue(game.Me.Position.Finite()); Assert.Less(game.Me.Position.Flat().magnitude, SwampWorld.Radius + 12);
            foreach (var c in Creature.All) Assert.IsTrue(c.Position.Finite(), c.Title);
        }

        [UnityTest]
        public IEnumerator A_slam_that_kills_half_a_crowd_copes_with_what_it_just_killed()
        {
            yield return Open();
            var me = game.Me;
            game.Wave.Queue.Clear();
            yield return Until(() => me.Grounded && me.Arsenal.Rack != null, 4, "feet on the ground");
            var at = me.Position + Vector3.forward * 2f;
            at.y = Terra.At(at);
            for (int i = 0; i < 8; i++) Creature.Spawn<Tick>(at + Quaternion.Euler(0, i * 45, 0) * Vector3.forward * (.7f + i % 2 * .5f), i * 90);
            for (int i = 0; i < 3; i++) Creature.Spawn<Bloat>(at + new Vector3(i - 1, 0, 1.5f), 0);
            me.MaxHealth = 9999; me.Heal(9999);
            Perks.Now.Aftershock = Perks.Now.Volatile = true;
            me.Face(0, 40);
            me.Controls.Fire = me.Controls.FireHeld = true;
            yield return Simulate(1.1f);
            me.Controls.FireHeld = false;
            yield return Simulate(2f);
            Debug.Log($"{Creature.All.Count} left of 11");
            Assert.Less(Creature.All.Count, 8);
        }
    }
}
