using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace SwampMonsters.Tests
{
    public class RulesTests
    {
        static float Weight(Beast b) => b switch { Beast.Tick => 1f, Beast.Bloat => 1.6f, Beast.Stilt => 3f, Beast.Wyrm => 3.4f, Beast.Slab => 5f, Beast.Gawper => 1f, Beast.Bolter => 1.3f, Beast.Bulwark => 2.4f, _ => throw new System.ArgumentException(b + " only comes at the end") };
        /// <summary>How much of it would turn up in a minute if nobody were in the way.</summary>
        static float Weight(Wave w) { float all = w.Mix.Sum(m => m.often); return w.Mix.Sum(m => Weight(m.beast) * m.often / all) * w.Pack * Wave.Length / w.Every; }

        [Test]
        public void Every_minute_brings_more_and_it_never_runs_out([Values] Level where)
        {
            float early = 0, late = 0;
            for (int n = 1; n <= 40; n++)
            {
                var rng = new System.Random(n);
                var w = Wave.Number(n, rng, where);
                Assert.IsNotEmpty(w.Title); Assert.IsFalse(w.Boss); Assert.Greater(w.Every, .3f);
                Assert.That(w.Crowd, where == Level.Titans ? Is.InRange(3, 8) : Is.InRange(14, 26), "minute " + n);
                var came = Enumerable.Range(0, 200).Select(_ => w.Next(rng)).ToList();
                foreach (var b in came) Assert.AreEqual(where == Level.Titans, b >= Beast.Gawper, b.ToString());
                foreach (var (b, _) in w.Mix) Assert.Contains(b, came, "minute " + n);
                if (n <= 5) early += Weight(w) / 5; else if (n is > 16 and < 22) late += Weight(w) / 5;
            }
            Assert.Greater(late, early * 1.5f);
        }

        /// <summary>Before this there were 27 in the first minute of the swamp, and 37 in the eighth. The town had 8 and 10.</summary>
        [Test]
        public void They_come_in_numbers_and_ever_more_of_them()
        {
            float In(int n, Level where) { var w = Wave.Number(n, new System.Random(n), where); return w.Pack * Wave.Length / w.Every; }
            Assert.That(In(1, Level.Swamp) / 27f, Is.InRange(1.8f, 2.4f)); Assert.That(In(8, Level.Swamp) / 37f, Is.InRange(2.7f, 3.5f));
            Assert.That(In(1, Level.Titans) / 7.5f, Is.InRange(1.2f, 1.6f)); Assert.That(In(8, Level.Titans) / 10.3f, Is.InRange(1.5f, 2.2f));
        }

        [Test]
        public void They_get_angrier_up_to_a_point([Values] Level where)
        {
            try
            {
                float haste = 1, pace = 1;
                for (int n = 1; n < 40; n++) { Fury.Rise(n, where); Assert.GreaterOrEqual(Fury.Haste, haste); Assert.GreaterOrEqual(Fury.Pace, pace); haste = Fury.Haste; pace = Fury.Pace; }
                Assert.LessOrEqual(haste, 2.2f); Assert.LessOrEqual(pace, 1.35f); Assert.Greater(pace, 1.1f);
            }
            finally { Fury.Calm(); }
        }

        [Test]
        public void Quick_kills_make_a_frenzy_and_slow_ones_do_not()
        {
            var f = new Frenzy(4, 2.5f);
            for (int i = 0; i < 12; i++) { Assert.IsFalse(f.Kill()); f.Step(3f); }
            for (int i = 0; i < 3; i++) { Assert.IsFalse(f.Kill(), "kill " + i); f.Step(1f); }
            Assert.IsFalse(f.On); Assert.IsTrue(f.Kill()); Assert.IsTrue(f.On);
            f.Step(Frenzy.Lasts - .1f); Assert.IsTrue(f.On); f.Step(.2f); Assert.IsFalse(f.On);
        }

        [Test]
        public void Upgrades_are_for_what_you_carry()
        {
            var rng = new System.Random(5);
            List<string> Seen(params Tool[] carried) => Enumerable.Range(0, 200).SelectMany(_ => Charm.Draw(rng, new Dictionary<Charm, int>(), 3, Level.Swamp, carried)).Select(c => c.Name).Distinct().ToList();
            var start = Seen(Tool.Hammer, Tool.Sword);
            Assert.Contains("AFTERSHOCK", start); Assert.Contains("STEADY HAND", start); Assert.IsFalse(start.Contains("HOT LEAD")); Assert.IsFalse(start.Contains("FORKED"));
            var far = Seen(Tool.Revolver, Tool.Scepter);
            Assert.Contains("HOT LEAD", far); Assert.Contains("FORKED", far); Assert.IsFalse(far.Contains("AFTERSHOCK")); Assert.IsFalse(far.Contains("SPLITTER"));
            foreach (Tool a in System.Enum.GetValues(typeof(Tool)))
            {
                Assert.AreEqual(1, Charm.Weapons.Count(c => c.Shows == a), a.ToString());
                Assert.IsTrue(Charm.All.Any(c => c.For != null && c.For.Contains(a)), "something to make it better: " + a);
                foreach (Tool b in System.Enum.GetValues(typeof(Tool))) for (int i = 0; i < 20 && a != b; i++) Assert.That(Charm.Arm(rng, new[] { a, b }).Shows, Is.Not.EqualTo(a).And.Not.EqualTo(b));
            }
        }

        [Test]
        public void There_is_mostly_something_plain_in_a_chest_and_now_and_then_a_weapon()
        {
            var got = Enumerable.Range(0, 1000).Select(i => Chest.Roll(i / 1000f)).GroupBy(p => p).ToDictionary(g => g.Key, g => g.Count());
            Assert.AreEqual(4, got.Count); Assert.AreEqual(got.Values.Min(), got[Chest.Prize.Weapon]); Assert.Greater(got[Chest.Prize.Teeth], 300);
        }

        [Test]
        public void The_first_minutes_bring_one_new_monster_each([Values] Level where)
        {
            var met = new HashSet<Beast>();
            for (int n = 1; n <= 5; n++)
            {
                var w = Wave.Number(n, new System.Random(1), where);
                var fresh = w.Queue.Where(met.Add).ToList();
                Assert.LessOrEqual(fresh.Count, 1, "minute " + n); if (where == Level.Swamp) Assert.AreEqual(1, fresh.Count, "minute " + n);
                if (fresh.Count == 1) Assert.AreEqual(fresh[0], w.Queue[0], "and it comes first");
                Assert.IsNotEmpty(w.Hint);
            }
        }

        [Test]
        public void At_the_end_there_is_a_boss_and_later_more_of_them([Values] Level where)
        {
            var boss = where == Level.Titans ? Beast.Steeplejack : Beast.Grandfather;
            for (int round = 1; round < 12; round++) { var w = Wave.Last(round, where); Assert.IsTrue(w.Boss); Assert.IsNotEmpty(w.Queue); Assert.IsTrue(w.Queue.All(b => b == boss)); Assert.IsFalse(w.Mix.Any(m => m.beast == boss)); }
            Assert.AreEqual(1, Wave.Last(1, where).Queue.Count); Assert.Greater(Wave.Last(4, where).Queue.Count, 1);
        }

        [Test]
        public void Levels_get_dearer_and_nothing_gained_is_lost()
        {
            for (int r = 1; r < 50; r++) Assert.Greater(Growth.Cost(r + 1), Growth.Cost(r));
            var g = new Growth();
            g.Gain(Growth.Cost(1) + Growth.Cost(2) + 7);
            Assert.AreEqual(3, g.Rank); Assert.AreEqual(2, g.Owed); Assert.AreEqual(7, g.Have);
            g.Settle(); g.Settle(); g.Settle(); Assert.AreEqual(0, g.Owed);
        }

        [Test]
        public void Giants_can_be_seen_a_long_way_off_whatever_the_light()
        {
            for (int n = 1; n <= 30; n++)
            {
                var m = (n == 30 ? Wave.Last(1, Level.Titans) : Wave.Number(n, new System.Random(n), Level.Titans)).Mood;
                Assert.Less(m.Mist(60), .55f, "minute " + n); Assert.Greater(m.Mist(200), .8f, "but not for ever, minute " + n); Assert.AreEqual(28f, m.SunYaw, .1f, "the sun is in the breach");
            }
            Assert.Greater(Enumerable.Range(1, 12).Select(n => Wave.Number(n, new System.Random(n), Level.Titans).Mood.FogFar).Distinct().Count(), 3, "different lights");
        }

        [Test]
        public void What_is_on_offer_is_of_use_where_it_is_offered()
        {
            string[] catching = { "HOT WIRE", "STRONG ARM", "CHEESE CUTTER", "SPARE SPOOLS", "HOME RUN", "VOLATILE" };
            foreach (Level where in System.Enum.GetValues(typeof(Level)))
            {
                var rng = new System.Random(3);
                var taken = new Dictionary<Charm, int>(); var seen = new HashSet<Charm>();
                for (int i = 0; i < 60; i++)
                {
                    var hand = Charm.Draw(rng, taken, 3, where);
                    foreach (var c in hand) { seen.Add(c); Assert.IsTrue(c.Only == null || c.Only == where, c.Name); }
                    if (i < 5) Assert.AreEqual(3, hand.Select(c => c.Branch).Distinct().Count(), "three different kinds while there is plenty to choose from");
                    if (hand.Count > 0) taken[hand[0]] = taken.GetValueOrDefault(hand[0]) + 1;
                }
                Assert.IsEmpty(Charm.Draw(rng, taken, 3, where));
                Assert.GreaterOrEqual(seen.Count, 14, "enough to choose from");
                foreach (var name in catching) Assert.AreEqual(where == Level.Swamp, seen.Any(c => c.Name == name), $"{name} in {where}");
            }
        }

        [Test]
        public void There_is_a_charm_for_everything_a_charm_can_change()
        {
            var perks = typeof(Perks).GetFields().Where(f => !f.IsStatic).ToList();
            var changed = new HashSet<string>();
            foreach (var c in Charm.All)
            {
                Perks.Reset();
                var before = perks.Select(f => f.GetValue(Perks.Now)).ToList();
                try { c.Take(null); } catch (System.NullReferenceException) { continue; }      // that one is for the player directly
                for (int i = 0; i < perks.Count; i++) if (!perks[i].GetValue(Perks.Now).Equals(before[i])) changed.Add(perks[i].Name);
            }
            Perks.Reset();
            Assert.IsEmpty(perks.Select(f => f.Name).Except(changed));
        }

        [Test]
        public void Charms_on_offer_differ_and_leave_out_what_you_have_enough_of()
        {
            var rng = new System.Random(4);
            var taken = new Dictionary<Charm, int>();
            for (int i = 0; i < 60; i++)
            {
                var hand = Charm.Draw(rng, taken);
                Assert.AreEqual(hand.Count, hand.Distinct().Count());
                foreach (var c in hand) Assert.Less(taken.GetValueOrDefault(c), c.Most, c.Name);
                if (i < 5) Assert.AreEqual(3, hand.Select(c => c.Branch).Distinct().Count(), "three different kinds while there is plenty to choose from");
                if (hand.Count > 0) taken[hand[0]] = taken.GetValueOrDefault(hand[0]) + 1;
            }
            Assert.IsEmpty(Charm.Draw(rng, taken), "nothing left after taking everything");
        }

        [Test]
        public void Tricks_build_a_multiplier_that_wears_off()
        {
            var s = new Score();
            s.Kill(10);
            Assert.AreEqual(10, s.Points); Assert.AreEqual(1, s.Multiplier);
            s.Trick("A", 20); s.Trick("B", 20);
            Assert.AreEqual(10 + 20 + 40, s.Points); Assert.AreEqual(3, s.Multiplier); Assert.AreEqual("B", s.BestTrick);
            s.Kill(10);
            Assert.AreEqual(100, s.Points);
            for (int i = 0; i < 60 * 30; i++) s.Step(1 / 60f);
            Assert.AreEqual(1, s.Multiplier); Assert.AreEqual(100, s.Points);
            for (int i = 0; i < 40; i++) s.Trick("C", 1);
            Assert.AreEqual(9, s.Multiplier, "and it has a ceiling");
        }

        // Somebody swinging through the trees goes from one tip to the other every second.
        [Test]
        public void A_tip_goes_away_after_a_while_however_often_it_was_interrupted()
        {
            string[] a = { "A", "B" }, b = { "C", "D" };
            var tips = new Tips(); float seen = 0, last = 0;
            for (int i = 0; i < 60 * 60; i++) if (tips.Show(i / 60 % 2 == 0 ? a : b, 1 / 60f) > 0 && i / 60 % 2 == 0) { seen += 1 / 60f; last = i / 60f; }
            Assert.That(seen, Is.InRange(8f, 16f)); Assert.Less(last, 34);
            tips.Clear();
            Assert.Greater(tips.Show(a, 1 / 60f), 0);
        }

        [Test]
        public void The_lettering_can_write_everything_the_game_says()
        {
            var said = new List<string>(Charm.All.SelectMany(c => new[] { c.Name, c.Line }));
            foreach (Level where in System.Enum.GetValues(typeof(Level))) for (int n = 1; n < 40; n++) { var w = Wave.Number(n, new System.Random(n), where); said.Add(w.Title); said.Add(w.Hint); }
            foreach (Level where in System.Enum.GetValues(typeof(Level))) { said.Add(Wave.Last(1, where).Title); said.Add(Wave.Last(1, where).Hint); }
            foreach (var (_, name, about) in Game.Places) { said.Add(name); said.Add(about); }
            said.AddRange(Hud.Says);
            said.Add("0123456789 +OLÉ X - . , ' ! ? % :");
            foreach (var text in said) foreach (char c in text) Assert.IsTrue(c == ' ' || Letters.Has(c), $"'{c}' in \"{text}\"");
        }
    }
}
