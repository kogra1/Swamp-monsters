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
            for (int n = 1; n < 40; n++) { var w = Wave.Number(n, new System.Random(n)); said.Add(w.Title); said.Add(w.Hint); }
            said.AddRange(Hud.Says);
            said.Add("0123456789 +OLÉ X - . , ' ! ? % :");
            foreach (var text in said) foreach (char c in text) Assert.IsTrue(c == ' ' || Letters.Has(c), $"'{c}' in \"{text}\"");
        }
    }
}
