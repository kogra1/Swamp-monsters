using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace SwampMonsters.Tests
{
    /// <summary>The town and its giants as a way to play, from the title screen on.</summary>
    public class TitanModeTests : InGame
    {
        void Pick(string label) { game.Menu.Items.First(i => i.Label == label).Pick(); game.Me.Controls.Scripted = true; }

        IEnumerator Enter(int seed = 11)
        {
            yield return Open(false, seed);
            Pick("TITAN MODE");
            yield return Simulate(.05f);
        }

        IEnumerator Fall(string to)
        {
            game.Me.Hurt(9999, Vector3.back, to);
            yield return Simulate(2f);
            Assert.AreEqual(Game.Phase.Dead, game.Now);
        }

        [UnityTest]
        public IEnumerator It_is_on_the_title_screen_right_under_play()
        {
            yield return Open(false);
            Assert.AreEqual(Level.Swamp, game.Level); Assert.AreEqual("PLAY", game.Menu.Items[0].Label); Assert.AreEqual("TITAN MODE", game.Menu.Items[1].Label);
            yield return Simulate(1f);
            Pick("TITAN MODE");
            yield return Simulate(.05f);
            Assert.AreEqual(Level.Titans, game.Level); Assert.AreEqual(Level.Titans, SwampWorld.Current.Level); Assert.AreEqual(1, Object.FindObjectsByType<SwampWorld>(FindObjectsSortMode.None).Length);
            Assert.AreEqual(Game.Phase.Arriving, game.Now); Assert.AreEqual(1, game.WaveNumber); Assert.IsEmpty(Creature.All); Assert.IsNull(game.Menu);
            var (at, yaw) = SwampWorld.Current.Start;
            Assert.IsTrue(game.Me.Active); Assert.Less(Maths.FlatDistance(game.Me.Position, at), .3f); Assert.AreEqual(0, Mathf.DeltaAngle(yaw, game.Me.Eye.transform.eulerAngles.y), 3f);
        }

        /// <summary>How loud the band of a place is playing.</summary>
        static float Band(Level where) => Object.FindFirstObjectByType<Music>().GetComponents<AudioSource>().Where(s => s.clip && s.clip.name.StartsWith(where == Level.Titans ? "March" : "Blues")).Sum(s => s.volume);

        [UnityTest]
        public IEnumerator Each_place_has_a_band_of_its_own()
        {
            // Writing the music down takes them a moment.
            IEnumerator Playing(Level where) { for (int i = 0; i < 1500 && Band(where) < .2f; i++) { yield return Simulate(1 / 60f); yield return new WaitForSecondsRealtime(.01f); } Assert.GreaterOrEqual(Band(where), .2f, $"{where}: music"); }
            yield return Open(false);
            yield return Playing(Level.Swamp); Assert.AreEqual(0, Band(Level.Titans));
            Pick("TITAN MODE");
            yield return Playing(Level.Titans); yield return Simulate(3f); Assert.AreEqual(0, Band(Level.Swamp), "the others have packed up");
            yield return Fall("GAWPER");
            Pick("TITLE");
            yield return Playing(Level.Swamp); yield return Simulate(3f); Assert.AreEqual(0, Band(Level.Titans));
        }

        [UnityTest]
        public IEnumerator Only_giants_come_and_they_come_for_you()
        {
            yield return Enter();
            yield return Until(() => Creature.All.Count >= 2, 20, "giants");
            float Nearest() => Creature.All.Min(c => Maths.FlatDistance(c.Position, game.Me.Position));
            float far = Nearest();
            Assert.Greater(far, 45f, "out of sight to begin with");
            yield return Simulate(12f);
            Assert.Less(Nearest(), far - 25f); foreach (var c in Creature.All) Assert.IsInstanceOf<Titan>(c);
        }

        [UnityTest]
        public IEnumerator Once_in_the_town_you_stay_there_until_you_go_back_to_the_title()
        {
            yield return Enter();
            void In(Level where, string when) { Assert.AreEqual(where, game.Level, when); Assert.AreEqual(where, SwampWorld.Current.Level, when); Assert.AreEqual(1, Object.FindObjectsByType<SwampWorld>(FindObjectsSortMode.None).Length, when); }
            yield return Fall("GAWPER");
            Pick("AGAIN"); yield return Simulate(.05f); In(Level.Titans, "again");
            game.Pause(true); Pick("START AGAIN"); yield return Simulate(.05f); In(Level.Titans, "start again"); Assert.IsFalse(game.Paused);
            game.Pause(true); Pick("TITLE"); yield return Simulate(.05f); In(Level.Swamp, "title"); Assert.AreEqual(Game.Phase.Title, game.Now);
            Pick("PLAY"); yield return Simulate(.05f); In(Level.Swamp, "play"); Assert.IsFalse(game.Wave.Queue.Any(b => b >= Beast.Gawper));
        }

        [UnityTest]
        public IEnumerator Each_place_has_a_record_of_its_own()
        {
            yield return Enter();
            game.Score.Bonus(777);
            yield return Fall("BOLTER");
            Assert.AreEqual(777, game.Best);
            Pick("TITLE"); yield return Simulate(.05f);
            Assert.AreEqual(0, game.Best); Assert.AreEqual((777, 1), game.Record(Level.Titans)); Assert.AreEqual((0, 0), game.Record(Level.Swamp));
            Pick("PLAY"); yield return Simulate(.05f); game.Score.Bonus(55);
            yield return Fall("TICK");
            Assert.AreEqual((777, 1), game.Record(Level.Titans)); Assert.AreEqual((55, 1), game.Record(Level.Swamp));
        }

        [UnityTest]
        public IEnumerator From_one_wave_to_the_next()
        {
            yield return Enter();
            Assert.AreEqual(1, game.Me.Arsenal.Index, "with the sword in hand, which is what it takes");
            yield return FinishWave();
            Assert.AreEqual(3, game.Idols.Count);
            foreach (var i in game.Idols) Assert.AreNotEqual(Level.Swamp, i.Charm.Only, i.Charm.Name);
            var idol = game.Idols[1];
            var to = (idol.Top - game.Me.Position).Flat();
            game.Me.Body.position = idol.Top - to.normalized * 1.8f; game.Me.Body.linearVelocity = Vector3.zero;
            game.Me.Face(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 12);
            yield return Simulate(1f);
            game.Me.Controls.Fire = game.Me.Controls.FireHeld = true;
            yield return Simulate(.05f);
            game.Me.Controls.FireHeld = false;
            yield return Until(() => game.WaveNumber == 2, 6, "wave two");
            Assert.IsEmpty(game.Idols);
        }

        [UnityTest]
        public IEnumerator Going_back_and_forth_leaves_nothing_behind()
        {
            yield return Open(false);
            int objects = 0, meshes = 0;
            for (int i = 0; i < 4; i++)
            {
                Pick("TITAN MODE");
                yield return Simulate(4f);
                Creature.Spawn<Gawper>(SwampWorld.Current.Room(new Vector3(14, 0, 8), 2f)); Wire.Throw(game.Me.Eye.transform.position, Vector3.up, game.Me.Body, game.Me.Arsenal.Hand);
                SwampWorld.Current.Frails[i].Fall(Vector3.right);
                yield return Simulate(.5f);
                Pick2("TITLE");
                yield return Simulate(.2f);
                Assert.IsEmpty(Wire.All); Assert.AreEqual(0, Scraps.Count); Assert.AreEqual(1, Object.FindObjectsByType<Player>(FindObjectsSortMode.None).Length); Assert.IsFalse(Creature.All.Any(c => c is Titan));
                Assert.Less(Maths.FlatDistance(Vector3.zero, game.Me.Position), 20f);
                if (i != 1) continue;
                objects = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Length;
                meshes = Resources.FindObjectsOfTypeAll<Mesh>().Length;
            }
            int now = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Length, nowMeshes = Resources.FindObjectsOfTypeAll<Mesh>().Length;
            Debug.Log($"objects {objects} -> {now}, meshes {meshes} -> {nowMeshes}");
            Assert.Less(now, objects * 1.4f); Assert.Less(nowMeshes, meshes * 1.4f);
            void Pick2(string label) { game.Pause(true); Pick(label); }
        }

        /// <summary>Any error logged along the way fails this.</summary>
        [UnityTest]
        public IEnumerator Mashing_every_button_breaks_nothing([Values(1, 2, 3)] int seed)
        {
            yield return Enter();
            var rng = new System.Random(seed);
            float yaw = 0, pitch = 0, aimYaw = 0, aimPitch = 0;
            game.Me.MaxHealth = 9999; game.Me.Heal(9999);
            game.Wave.Queue.Clear();
            yield return Until(() => game.Me.Grounded, 3, "feet on the ground");
            var kinds = new[] { Beast.Gawper, Beast.Bolter, Beast.Bulwark, Beast.Steeplejack };
            for (int i = 0; i < kinds.Length; i++) Waves.Arrive(kinds[i], SwampWorld.Current.Room(Quaternion.Euler(0, i * 90 + seed * 30, 0) * Vector3.forward * (kinds[i] == Beast.Steeplejack ? 40 : 18), Waves.Girth(kinds[i])), 0);
            int held = 0, tried = 0; var was = new Dictionary<Titan, Titan.Act>();
            yield return Simulate(26f, () =>
            {
                var me = game.Me;
                var c = me.Controls;
                bool Chance(double perSecond) => rng.NextDouble() < perSecond / 60;
                if (me.Holder) held++;
                foreach (var k in Creature.All) if (k is Titan t && (!was.TryGetValue(t, out var a) || a != t.Doing)) { was[t] = t.Doing; if (t.Doing is not (Titan.Act.Walk or Titan.Act.Miss)) tried++; }
                if (Chance(3))
                {
                    var near = Creature.All.Where(k => k.Core).OrderBy(k => (k.Position - me.Position).sqrMagnitude).Skip(rng.Next(2)).FirstOrDefault();
                    var d = near ? near.Parts[rng.Next(near.Parts.Count)].Centre - me.Eye.transform.position : Random.onUnitSphere;
                    aimYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; aimPitch = -Mathf.Atan2(d.y, d.Flat().magnitude) * Mathf.Rad2Deg;
                }
                yaw = Mathf.MoveTowardsAngle(yaw, aimYaw, 9); pitch = Mathf.MoveTowards(pitch, aimPitch, 6);
                me.Face(yaw, pitch);
                if (Chance(2)) c.Move = new Vector2(rng.Next(3) - 1, rng.Next(4) - .6f);
                if (Chance(3)) { c.Fire = true; c.FireHeld = rng.Next(2) == 0; } else if (Chance(3)) c.FireHeld = false;
                if (Chance(1.5)) c.Cast = c.CastHeld = !c.CastHeld;
                if (Chance(.6)) c.Sprint = !c.Sprint;
                if (Chance(1.2)) c.Pick = rng.Next(2);
                if (Chance(.6)) c.Kick = true;
                if (Chance(.4)) c.Tie = true;
                if (Chance(.6)) c.Jump = true;
                if (Chance(.6)) c.Dash = true;
            });
            Debug.Log($"tried {tried} things, held for {held / 60f:0.0} s, health {game.Me.Health:0}, kills {game.Score.Kills}, score {game.Score.Points}, giants {Creature.All.Count}, houses down {SwampWorld.Current.Frails.Count(f => f.Fallen)}, player at {game.Me.Position}");
            Assert.Greater(tried, 6, "they do something about it");
            Assert.IsTrue(game.Me.Position.Finite()); Assert.Less(game.Me.Position.Flat().magnitude, SwampWorld.Radius + 12);
            foreach (var c in Creature.All) Assert.IsTrue(c.Position.Finite(), c.Title);
        }

        // ---- what there is to hear ----

        [UnityTest]
        public IEnumerator You_hear_them_long_before_they_get_to_you()
        {
            yield return Ready();
            yield return Enter();
            game.Wave.Queue.Clear();
            Vector3 Ear() => game.Me.Eye.transform.position;
            var world = SwampWorld.Current;
            foreach (var kind in new[] { Beast.Gawper, Beast.Bolter, Beast.Bulwark, Beast.Steeplejack })
            {
                KillAll();
                game.Me.Body.position = world.Start.at;
                yield return Simulate(.1f);
                var away = (-game.Me.Position.Flat()).normalized;
                var at = world.Room(game.Me.Position + away * 68f, Waves.Girth(kind));
                float far = Maths.FlatDistance(at, game.Me.Position); Assert.Greater(far, 60f, "further than anything in the swamp can be heard");
                var t = (Titan)Waves.Arrive(kind, at, 0);
                Assert.Greater(Heard(Sound.Roar, Ear()), .1f, $"{kind} says it is here"); Assert.AreEqual(0, Loudness(Sound.Splash), "and does not just splash");
                yield return Simulate(4f);
                Assert.Greater(Heard(Sound.Stomp, Ear()), .08f, $"{kind} on its way"); Assert.IsTrue(t.Alive);
                t.Die(Source.Sword);
                Assert.Greater(Heard(Sound.Groan, Ear()), .1f, $"the end of {kind}");
            }
            var house = world.Frails.Where(f => !f.Fallen && f.Size.y > 6f).OrderByDescending(f => Maths.FlatDistance(f.Foot, game.Me.Position)).First(f => Maths.FlatDistance(f.Foot, game.Me.Position) < 80f);
            house.Fall(Vector3.right);
            Assert.Greater(Heard(Sound.Crash, Ear()), .1f, $"a house {Maths.FlatDistance(house.Foot, game.Me.Position):0} m away");
        }

        // ---- what is on the screen ----

        [UnityTest]
        public IEnumerator Everything_fits_in_a_window_of_any_shape()
        {
            yield return Open(false);
            yield return Simulate(.2f);
            Pick("TITAN MODE");
            game.Score.Bonus(123456);
            yield return Fall("STEEPLEJACK"); Fits("death by the big one");
            Pick("TITLE"); yield return Simulate(.2f); Assert.AreEqual(123456, game.Record(Level.Titans).points); Fits("title with a record");
            Pick("TITAN MODE"); yield return Simulate(.5f);
            game.Me.MaxHealth = 160; game.Me.Heal(160);      // as much as there is to be had
            var waves = Enumerable.Range(1, 12).Select(n => Wave.Number(n, new System.Random(n), Level.Titans)).ToList();
            string Longest(IEnumerable<string> all) => all.OrderByDescending(s => Letters.Measure(s, 1)).First();
            game.Hud.Banner(Longest(waves.Select(w => w.Title)), Longest(waves.Select(w => w.Hint)));
            game.Wave.Queue.Clear();
            var big = Waves.Arrive(Beast.Steeplejack, SwampWorld.Current.Room(new Vector3(20, 0, 34), 4f), 200);
            yield return Simulate(.6f);
            Fits("banner and boss"); Assert.IsTrue(big);
            // Behind one of them, and then in its hand.
            var g = (Titan)Waves.Arrive(Beast.Gawper, SwampWorld.Current.Room(new Vector3(0, 0, 9), 2f), 0);
            yield return Simulate(.3f);
            var back = g.Nape.Centre - g.Neck.transform.forward * 7f;
            game.Me.Body.position = back; var d = g.Nape.Centre - game.Me.Eye.transform.position; game.Me.Face(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 0);
            yield return Simulate(.05f);
            Fits("behind the neck");
            for (int i = 0; i < 60 && !game.Me.Holder; i++) { game.Me.Seize(g); yield return Simulate(.05f); }
            Assert.IsTrue(game.Me.Holder); Fits("in the hand");
        }

        /// <summary>The marks for the napes that the screen would show now.</summary>
        List<Hud.Mark> Marks() => Hud.Napes(game.Me).ToList();

        [UnityTest]
        public IEnumerator The_neck_is_marked_when_it_can_be_seen()
        {
            yield return Enter();
            game.Wave.Queue.Clear(); game.Me.MaxHealth = 9999; game.Me.Heal(9999);
            Prey.Current = null;
            var at = SwampWorld.Current.Room(new Vector3(0, 0, -6), 2f);
            foreach (var kind in new[] { Beast.Gawper, Beast.Bulwark })
            {
                KillAll();
                var t = (Titan)Wave.Spawn(kind, at, 40);
                yield return Simulate(1f);
                IEnumerator From(Vector3 way) { game.Me.Body.position = t.Nape.Centre + way * 6f; game.Me.Body.linearVelocity = Vector3.zero; yield return Simulate(1 / 60f); var d = t.Nape.Centre - game.Me.Eye.transform.position; game.Me.Face(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -Mathf.Atan2(d.y, d.Flat().magnitude) * Mathf.Rad2Deg); yield return Simulate(1 / 60f); }
                yield return From(-t.Neck.transform.forward.Flat().normalized);
                Assert.AreEqual(1, Marks().Count, $"{kind} from behind"); Assert.AreEqual(kind == Beast.Bulwark, Marks()[0].Bone); Assert.Less((Marks()[0].At - t.Nape.Centre).magnitude, 1.5f);
                var wall = GameObject.CreatePrimitive(PrimitiveType.Cube); wall.layer = Layers.World; wall.transform.position = Vector3.Lerp(t.Nape.Centre, game.Me.Eye.transform.position, .5f); wall.transform.localScale = Vector3.one * 1.5f; Physics.SyncTransforms();
                Assert.IsEmpty(Marks(), $"{kind} from behind a wall");
                Object.DestroyImmediate(wall);
                yield return From(t.Neck.transform.forward.Flat().normalized);
                Assert.IsEmpty(Marks(), $"{kind} from the front");
            }
        }

        [UnityTest]
        public IEnumerator Nobody_needs_pointing_at_who_stands_right_in_front_of_you()
        {
            yield return Enter();
            game.Wave.Queue.Clear();
            Prey.Current = null;
            var t = (Titan)Wave.Spawn(Beast.Gawper, SwampWorld.Current.Room(new Vector3(0, 0, -6), 2f), 40);
            yield return Simulate(1f);
            game.Me.Body.position = t.Nape.Centre - t.Neck.transform.forward.Flat().normalized * 6f; game.Me.Body.linearVelocity = Vector3.zero;
            yield return Simulate(1 / 60f);
            var d = t.Nape.Centre - game.Me.Eye.transform.position; float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            foreach (var (turn, pitch, plain) in new[] { (0f, 0f, true), (0f, 30f, true), (180f, 0f, false) })
            {
                game.Me.Face(yaw + turn, pitch); yield return null; yield return null;
                Assert.AreEqual(plain, Hud.Fills(game.Me, t), $"turned by {turn}, looking {pitch} down");
            }
            Assert.IsFalse(Hud.Fills(game.Me, (Titan)Wave.Spawn(Beast.Gawper, t.Position + d.Flat().normalized * 60f, 0)), "a long way off");
        }

        [UnityTest]
        public IEnumerator A_cut_neck_is_a_second_wind_to_whoever_has_the_charm_for_it([Values(false, true)] bool taken)
        {
            yield return Enter();
            game.Wave.Queue.Clear();
            Prey.Current = null;
            if (taken) Charm.All.First(c => c.Name == "SECOND WIND").Take(game.Me);
            var t = (Titan)Wave.Spawn(Beast.Gawper, SwampWorld.Current.Room(new Vector3(0, 0, 40), 2f), 40);
            game.Me.Body.position = new Vector3(0, 60, -20); game.Me.Controls.Sprint = true;
            yield return Simulate(1f);
            game.Me.Hurt(60, Vector3.zero, "GAWPER"); yield return Simulate(.1f);
            float health = game.Me.Health, gas = game.Me.Gas.Left; game.Me.Controls.Sprint = false; yield return null;
            Assert.Less(gas, .6f);
            TitanBodyTests.Sever(t.Nape);
            Assert.IsFalse(t.Alive); Assert.AreEqual(taken ? health + 12 : health, game.Me.Health, .1f);
            if (taken) Assert.AreEqual(1f, game.Me.Gas.Left); else Assert.Less(game.Me.Gas.Left, .6f);
        }

        // ---- what it is called ----

        [UnityTest]
        public IEnumerator How_it_died_is_called_out([Values("neck", "fast", "hammer", "head", "chest", "limbs")] string how)
        {
            yield return Enter();
            var said = new List<string>(); void Note(string n, int p) => said.Add(n);
            game.Wave.Queue.Clear();
            Prey.Current = null;
            var t = (Titan)Wave.Spawn(Beast.Gawper, SwampWorld.Current.Room(new Vector3(0, 0, -6), 2f), 40);
            yield return Simulate(1f);
            int before = game.Score.Points;
            Tricks.Called += Note;
            if (how == "fast") { game.Me.Body.position = t.Nape.Centre + Vector3.up * 12f; game.Me.Body.linearVelocity = new Vector3(20, 6, 0); yield return Simulate(1 / 60f); }
            switch (how)
            {
                case "neck": case "fast": TitanBodyTests.Sever(t.Nape); break;
                case "hammer": t.Nape.Hit(new Blow { Point = t.Nape.Centre, Direction = Vector3.forward, Damage = 999, By = Source.Hammer }); break;
                case "head": TitanBodyTests.Sever(t.Neck); break;
                case "chest": t.Chest.Hit(new Blow { Point = t.Chest.Centre, Direction = Vector3.forward, Damage = t.Chest.Health + 1, By = Source.Hammer }); break;
                case "limbs": foreach (int s in new[] { -1, 1 }) { TitanBodyTests.Sever(t.ArmOn(s).Limb.Upper); TitanBodyTests.Sever(t.LegOn(s).Limb.Upper); } break;
            }
            yield return Until(() => !t || !t.Alive, 14, "its end");
            yield return Simulate(.1f);
            Tricks.Called -= Note;
            Assert.Contains(how switch { "neck" => "PAIN IN THE NECK", "fast" => "FLY-BY", "hammer" => "CRICK IN THE NECK", "head" => "OFF WITH ITS HEAD", "chest" => "HEARTBREAKER", _ => "BIT BY BIT" }, said);
            Assert.GreaterOrEqual(game.Score.Points - before, t ? t.Worth : 60);
        }
    }
}
