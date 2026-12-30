using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace SwampMonsters.Tests
{
    public class RulesTests
    {
        static float Weight(Wave w) => w.Queue.Sum(b => b switch { Beast.Tick => 1f, Beast.Bloat => 1.6f, Beast.Stilt => 3f, Beast.Wyrm => 3.4f, Beast.Slab => 5f, _ => 25f });

        [Test]
        public void Waves_keep_coming_and_get_heavier()
        {
            float early = 0, late = 0;
            for (int n = 1; n <= 40; n++)
            {
                var w = Wave.Number(n, new System.Random(n));
                Assert.IsNotEmpty(w.Queue, "wave " + n); Assert.IsNotEmpty(w.Title);
                Assert.Greater(w.Crowd, 3); Assert.Greater(w.Every, .3f);
                Assert.AreEqual(n % 6 == 0, w.Boss, "wave " + n); Assert.AreEqual(w.Boss, w.Queue.Contains(Beast.Grandfather), "wave " + n);
                if (n <= 5) early += Weight(w) / 5; else if (n is > 12 and < 18) late += Weight(w) / 5;
            }
            Assert.Greater(late, early * 2f);
        }

        [Test]
        public void The_first_waves_bring_one_new_monster_each()
        {
            var met = new HashSet<Beast>();
            for (int n = 1; n <= 6; n++)
            {
                var fresh = Wave.Number(n, new System.Random(1)).Queue.Where(met.Add).ToList();
                Assert.AreEqual(1, fresh.Count, "wave " + n);
                Assert.AreEqual(fresh[0], Wave.Number(n, new System.Random(1)).Queue[0], "and it comes first");
            }
        }

        static float Size(Beast b) => b switch { Beast.Gawper => 1f, Beast.Bolter => 1.3f, Beast.Bulwark => 2.4f, Beast.Steeplejack => 9f, _ => throw new System.ArgumentException(b + " has no business in the town") };

        [Test]
        public void Giants_keep_coming_and_get_heavier()
        {
            float early = 0, late = 0;
            for (int n = 1; n <= 40; n++)
            {
                var w = Wave.Number(n, new System.Random(n), Level.Titans);
                Assert.IsNotEmpty(w.Queue, "wave " + n); Assert.IsNotEmpty(w.Title);
                Assert.That(w.Crowd, Is.InRange(2, 6), "wave " + n); Assert.Greater(w.Every, 1f);
                Assert.AreEqual(n % 6 == 0, w.Boss, "wave " + n); Assert.AreEqual(w.Boss, w.Queue.Contains(Beast.Steeplejack), "wave " + n);
                if (n <= 5) early += w.Queue.Sum(Size) / 5; else if (n is > 12 and < 18) late += w.Queue.Sum(Size) / 5;
            }
            Assert.Greater(late, early * 1.7f);
        }

        [Test]
        public void The_first_giants_are_the_common_sort_and_the_others_come_one_at_a_time()
        {
            var met = new HashSet<Beast>(); int kinds = 0;
            for (int n = 1; n <= 6; n++)
            {
                var w = Wave.Number(n, new System.Random(1), Level.Titans);
                var fresh = w.Queue.Where(met.Add).ToList();
                Assert.LessOrEqual(fresh.Count, 1, "wave " + n); kinds += fresh.Count;
                if (fresh.Count == 1) Assert.AreEqual(fresh[0], w.Queue[0], "and it comes first");
                if (n == 1) Assert.AreEqual(Beast.Gawper, fresh[0]);
                Assert.IsNotEmpty(w.Hint);
            }
            Assert.AreEqual(4, kinds);
        }

        [Test]
        public void Giants_can_be_seen_a_long_way_off_whatever_the_light()
        {
            for (int n = 1; n <= 30; n++)
            {
                var m = Wave.Number(n, new System.Random(n), Level.Titans).Mood;
                Assert.Less(m.Mist(60), .55f, "wave " + n); Assert.Greater(m.Mist(200), .8f, "but not for ever, wave " + n); Assert.AreEqual(28f, m.SunYaw, .1f, "the sun is in the breach");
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
            said.AddRange(Hud.Says);
            said.Add("0123456789 +OLÉ X - . , ' ! ? % :");
            foreach (var text in said) foreach (char c in text) Assert.IsTrue(c == ' ' || Letters.Has(c), $"'{c}' in \"{text}\"");
        }
    }
}
