using NUnit.Framework;

namespace SwampMonsters.Tests
{
    public class GasTests
    {
        const float Step = 1f / 60f;
        Gas gas;

        [SetUp] public void Fresh() { Perks.Reset(); gas = new Gas(); }

        /// <returns>For how many seconds of this it burned.</returns>
        float Run(float seconds, bool held, bool grounded, bool flying = false)
        {
            float burned = 0;
            for (int i = 0; i < seconds * 60; i++) { gas.Step(held, grounded, flying, Step); if (gas.Burning) burned += Step; }
            return burned;
        }

        [Test]
        public void A_tank_lasts_between_one_and_two_seconds()
        {
            Run(.1f, false, false);
            Assert.That(Run(5, true, false), Is.InRange(1.2f, 2.2f)); Assert.AreEqual(0, gas.Left);
        }

        [Test]
        public void It_fills_up_on_the_ground_and_nowhere_else()
        {
            Run(5, false, false); Run(5, true, false);
            Run(5, false, false); Assert.AreEqual(0, gas.Left);
            Run(.5f, false, true); Assert.That(gas.Left, Is.InRange(.3f, .7f), "a short stop is worth something");
            Run(1f, true, true); Assert.AreEqual(1, gas.Left, 1e-4f, "even while sprinting");
        }

        [Test]
        public void Holding_the_button_from_the_ground_up_lights_it_only_on_the_wire()
        {
            Run(1, true, true);
            Assert.AreEqual(0, Run(1, true, false)); Assert.AreEqual(1, gas.Left);
            Assert.Greater(Run(.5f, true, false, true), .4f);
            Assert.Greater(Run(.2f, true, false), .1f, "and it stays lit after letting go of the wire");
        }

        [Test]
        public void Tapping_costs_no_less_than_holding()
        {
            Run(.1f, false, false);
            float burned = 0;
            for (int i = 0; i < 60; i++) { burned += Run(Step, true, false); burned += Run(Step * 3, false, false); }
            Assert.Less(burned, .5f, "a burst costs a little extra"); Assert.AreEqual(0, gas.Left);
        }

        [Test]
        public void Says_so_when_it_is_asked_for_what_it_has_not_got()
        {
            Run(.1f, false, false); Assert.IsFalse(gas.Dry);
            Run(.5f, true, false); Assert.IsFalse(gas.Dry, "burning");
            Run(5, true, false); Assert.IsTrue(gas.Dry);
            Run(.1f, false, false); Assert.IsFalse(gas.Dry, "nobody is asking");
            Run(.1f, true, true); Assert.IsFalse(gas.Dry, "that is sprinting");
        }

        [Test]
        public void A_bigger_tank_lasts_longer()
        {
            Run(.1f, false, false); float once = Run(9, true, false);
            Perks.Now.GasTank = 1.5f; gas = new Gas();
            Run(.1f, false, false); Assert.AreEqual(1.5f, Run(9, true, false) / once, .1f);
        }
    }
}
