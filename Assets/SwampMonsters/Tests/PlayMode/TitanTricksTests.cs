using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace SwampMonsters.Tests
{
    /// <summary>What only some of the giants do, and what they do about somebody they cannot get hold of.</summary>
    public class TitanTricksTests : Playground
    {
        static Titan Giant(Beast kind, Vector3 at = default, float yaw = 0) => TitanBodyTests.Giant(kind, at, yaw);

        IEnumerator Until(System.Func<bool> done, float seconds, System.Action each = null)
        {
            for (int i = 0; i < seconds * 60 && !done(); i++) { each?.Invoke(); yield return Simulate(1 / 60f); }
        }

        // ---- the leap ----

        [UnityTest]
        public IEnumerator The_quick_one_leaps_at_you_and_then_lies_there([Values(10f, 15f)] float far)
        {
            yield return Arm(0, new Vector3(0, 0, far), 180);
            var t = Giant(Beast.Bolter); float life = t.Vitality, ducked = 0, leapt = 0;
            yield return Simulate(1.5f);
            Prey.Current = me;
            yield return Until(() => t.Doing == Titan.Act.Crouch, 12f); ducked = Time.time;
            Assert.AreEqual(Titan.Act.Crouch, t.Doing, "gets ready first");
            var stood = me.Position;
            yield return Until(() => t.Doing == Titan.Act.Leap, 2f); leapt = Time.time;
            Assert.AreEqual(Titan.Act.Leap, t.Doing); Assert.That(leapt - ducked, Is.InRange(.35f, .9f), "time to see it coming");
            float high = 0;
            yield return Until(() => t.Doing != Titan.Act.Leap, 2f, () => high = Mathf.Max(high, t.LegOn(1).Limb.Tip.y));
            Assert.Greater(high, 1f, "off the ground"); Assert.That(me.Health, Is.InRange(60f, 85f), "whoever stands still is hit"); Assert.Less(Maths.FlatDistance(t.Position, stood), 5f);
            int flat = 0;
            yield return Simulate(1f, () => { if (!t.InControl) flat++; });
            Assert.Greater(flat, 50, "flat on its face for a while");
            Prey.Current = null;
            yield return Until(() => t.InControl, 7f);
            Assert.IsTrue(t.InControl, "and up again"); Assert.Greater(t.Vitality, life * .99f, "none the worse for it");
        }

        [UnityTest]
        public IEnumerator Whoever_gets_out_of_the_way_is_not_hit([Values(-1, 1)] int side)
        {
            yield return Arm(0, new Vector3(0, 0, 13), 180, true);
            var t = Giant(Beast.Bolter);
            yield return Until(() => t.Doing == Titan.Act.Leap, 14f);
            me.Controls.Move = new Vector2(side, 0); me.Controls.Dash = true;
            yield return Until(() => t.Doing != Titan.Act.Leap, 2f);
            Assert.AreEqual(100f, me.Health);
        }

        [UnityTest]
        public IEnumerator A_roof_is_not_too_high_for_it()
        {
            Block(new Vector3(0, 4.7f, 16), new Vector3(7, 9.4f, 7));
            yield return Arm(0, new Vector3(0, 9.4f, 14), 180, true);
            Giant(Beast.Bolter);
            yield return Until(() => me.Health < 100, 16f);
            Assert.Less(me.Health, 100f);
        }

        // ---- throwing things ----

        [UnityTest]
        public IEnumerator Whoever_stays_out_of_reach_gets_something_thrown_at_them([Values(Beast.Gawper, Beast.Bulwark, Beast.Steeplejack)] Beast kind)
        {
            float h = Physique.Of(kind).Height, up = h * 1.5f;
            Block(new Vector3(0, up * .5f, h * 1.3f), new Vector3(3, up, 3));
            yield return Arm(0, new Vector3(0, up, h * 1.3f), 180, true);
            var t = Giant(kind); float began = -1, let = -1; Chunk rock = null;
            Assert.Greater(me.Position.y, up);
            yield return Until(() => me.Health < 100, 22f, () =>
            {
                if (t.Doing == Titan.Act.Scoop && began < 0) began = Time.time;
                if (t.Rock) rock = t.Rock; else if (rock && let < 0) let = Time.time;
            });
            Assert.Greater(began, 0, "bends down for one"); Assert.IsNotNull(rock, "and has it in its hand"); Assert.Greater(let - began, .8f, "all of which you can see");
            Assert.That(me.Health, Is.InRange(65f, 95f)); yield return Simulate(.6f);
            Assert.Greater((me.Position - new Vector3(0, up + .9f, h * 1.3f)).magnitude, 1.2f, "knocked off");
        }

        [UnityTest]
        public IEnumerator Nothing_is_thrown_at_somebody_it_can_get_hold_of()
        {
            yield return Arm(0, new Vector3(0, 0, 24), 180, true);
            var t = Giant(Beast.Gawper); int bent = 0;
            yield return Until(() => me.Holder || me.Health < 100, 12f, () => { if (t.Doing == Titan.Act.Scoop) bent++; });
            Assert.AreEqual(0, bent);
        }

        [UnityTest]
        public IEnumerator Behind_something_solid_you_are_safe_from_it()
        {
            // One wall would not do: it goes round until it can see you.
            Block(new Vector3(0, 9, 14), new Vector3(4.2f, 18, 4.2f));
            foreach (int s in new[] { -1, 1 }) { Block(new Vector3(0, 19.5f, 14 + s * 1.9f), new Vector3(4.2f, 5, .5f)); Block(new Vector3(s * 1.9f, 19.5f, 14), new Vector3(.5f, 5, 4.2f)); }
            yield return Arm(0, new Vector3(0, 18, 14), 180, true);
            Giant(Beast.Gawper);
            yield return Simulate(15f);
            Assert.AreEqual(100f, me.Health);
        }

        [UnityTest]
        public IEnumerator A_knock_makes_it_drop_the_stone()
        {
            Block(new Vector3(0, 8, 14), new Vector3(3, 16, 3));
            yield return Arm(0, new Vector3(0, 16, 14), 180, true);
            var t = Giant(Beast.Gawper);
            yield return Until(() => t.Rock, 20f);
            Assert.IsTrue(t.Rock); var rock = t.Rock;
            t.Stagger(.5f);
            yield return Simulate(1.5f);
            Assert.IsFalse(t.Rock); if (rock) Assert.Less(rock.Centre.y, 3f, "on the ground"); Assert.AreEqual(100f, me.Health);
        }

        /// <summary>Somebody on a platform with a stone coming, who swings when it is this near.</summary>
        IEnumerator Bat(int weapon, float swingAt, float turn, System.Action<Titan, bool> then)
        {
            var t = Giant(Beast.Gawper);
            Block(new Vector3(0, 7, 21), new Vector3(3, 14, 3));
            yield return Arm(weapon, new Vector3(0, 14, 21), 180);
            LookAt(t.Head.Centre); var aim = me.Eye.transform.eulerAngles; me.Face(aim.y + turn, 5);
            var stone = Boulder.Dig(t.Height, t.Head.Centre + Vector3.forward * 2f + Vector3.up * 3f);
            yield return Simulate(.02f);
            float time = (me.Position - stone.Centre).magnitude / 30f;
            Boulder.Throw(stone, Maths.Lob(stone.Centre, me.Position, time), 17f, t);
            Prey.Current = me;
            bool swung = false; float floored = 0, life = t.Vitality;
            for (int i = 0; i < 150; i++)
            {
                if (!swung && stone && (stone.Centre - me.Position).magnitude < swingAt) { swung = true; me.Controls.Fire = me.Controls.FireHeld = true; } else me.Controls.FireHeld = false;
                yield return Simulate(1 / 60f);
                if (t.Stunned > 0) floored += 1 / 60f;
            }
            Assert.IsTrue(swung); Assert.LessOrEqual(t.Vitality, life);
            then(t, floored > .3f);
        }

        [UnityTest]
        public IEnumerator A_stone_can_be_sent_back([Values(-18f, 0f, 18f)] float turn, [Values(6.5f, 8.5f)] float swingAt)
        {
            var said = new List<string>(); void Note(string n, int p) => said.Add(n);
            Tricks.Called += Note;
            yield return Bat(0, swingAt, turn, (t, floored) => { Assert.AreEqual(100f, me.Health, "not hit"); Assert.IsTrue(floored, "and who threw it is"); });
            Tricks.Called -= Note;
            Assert.Contains("RETURN TO SENDER", said);
        }

        [UnityTest]
        public IEnumerator Swinging_too_late_or_at_nothing_does_not_help([Values("late", "away", "sword")] string how) => Bat(how == "sword" ? 1 : 0, how == "late" ? 1.6f : 7f, how == "away" ? 90f : 0, (t, floored) => { Assert.Less(me.Health, 100f); Assert.IsFalse(floored); });

        // ---- steam ----

        [UnityTest]
        public IEnumerator The_big_one_blows_off_whoever_clings_to_him()
        {
            yield return Arm(1, new Vector3(0, 0, -30));
            Prey.Current = null;
            var t = Giant(Beast.Steeplejack);
            yield return Simulate(1.5f);
            var top = t.Chest.transform.TransformPoint(new Vector3(t.Frame.ShoulderAt(1).x * .62f, t.Chest.Poly.Bounds.max.y + 1.2f, 0));
            me.Body.position = top; me.Body.linearVelocity = Vector3.zero; Prey.Current = me;
            var line = Wire.Throw(top + Vector3.up, Vector3.down, me.Body, () => me.Eye.transform.position);
            float began = -1, burst = -1, health = 0;
            yield return Until(() => burst > 0, 14f, () =>
            {
                if (t.Doing == Titan.Act.Hiss && began < 0) began = Time.time;
                if (began > 0 && t.Doing != Titan.Act.Hiss) burst = Time.time;
                if (burst < 0) health = me.Health;
                // Whatever else he does, they stay where they are.
                if (burst < 0 && !me.Holder) { var at = t.Chest.transform.TransformPoint(new Vector3(t.Frame.ShoulderAt(1).x * .62f, t.Chest.Poly.Bounds.max.y + 1f, 0)); if ((me.Position - at).magnitude > 2.5f) { me.Body.position = at; me.Body.linearVelocity = t.Chest.Body.linearVelocity; } }
            });
            Assert.Greater(began, 0, "hisses"); Assert.That(burst - began, Is.InRange(.7f, 2f), "for long enough to get away");
            Assert.IsFalse(line.Live, "no hook holds through that");
            float far = 0;
            yield return Simulate(1f, () => far = Mathf.Max(far, (me.Position - t.Neck.Centre).magnitude));
            Assert.Greater(far, 11f, "off"); Assert.That(health - me.Health, Is.InRange(4f, 16f), "it smarts, and no more than that");
        }

        // ---- the end of it ----

        [UnityTest]
        public IEnumerator With_no_limbs_left_it_goes_up_in_steam([ValueSource(typeof(TitanBodyTests), nameof(TitanBodyTests.Giants))] Beast kind)
        {
            Creature died = null; Source by = Source.None; void Note(Creature c, Source s) { died = c; by = s; }
            var t = Giant(kind);
            yield return Simulate(1f);
            Creature.Died += Note;
            foreach (int s in new[] { -1, 1 }) { TitanBodyTests.Sever(t.ArmOn(s).Limb.Upper); TitanBodyTests.Sever(t.LegOn(s).Limb.Upper); }
            yield return Simulate(1.5f);
            Assert.IsTrue(t.Alive, "not at once");
            yield return Until(() => died, 13f);
            Creature.Died -= Note;
            Assert.AreSame(t, died); Assert.AreEqual(Source.Sword, by, "whoever cut them off gets the credit");
        }

        [UnityTest]
        public IEnumerator One_arm_is_enough_to_go_on_with()
        {
            var t = Giant(Beast.Gawper);
            yield return Simulate(1f);
            TitanBodyTests.Sever(t.ArmOn(1).Limb.Upper); foreach (int s in new[] { -1, 1 }) TitanBodyTests.Sever(t.LegOn(s).Limb.Upper);
            float life = t.Vitality;
            yield return Simulate(12f);
            Assert.IsTrue(t.Alive); Assert.AreEqual(life, t.Vitality, 1f);
        }

        // ---- charms ----

        static void Take(string charm) => Charm.All.First(c => c.Name == charm).Take(null);

        [UnityTest]
        public IEnumerator The_winch_and_the_jets_make_you_faster()
        {
            var speeds = new List<float>();
            foreach (var charm in new[] { "", "FAST WINCH", "BIG JETS" })
                foreach (bool wire in new[] { true, false })
                {
                    yield return Clear();
                    yield return Arm(1, new Vector3(0, 0, -14));
                    if (charm != "") Take(charm);
                    float top = 0;
                    if (wire) { Block(new Vector3(0, 14, 14), new Vector3(6, 6, 1)); yield return Haul(new Vector3(0, 14, 13.5f)); yield return Simulate(1.1f, () => top = Mathf.Max(top, me.Velocity.magnitude)); me.Controls.CastHeld = false; }
                    else { me.Body.position = new Vector3(0, 30, -14); me.Face(0, 0); me.Controls.Sprint = false; yield return Simulate(.05f); me.Controls.Sprint = true; yield return Simulate(1.2f, () => top = Mathf.Max(top, me.Velocity.Flat().magnitude)); }
                    speeds.Add(top);
                }
            Debug.Log(string.Join(", ", speeds.Select(s => $"{s:0.0}")));
            Assert.Greater(speeds[2], speeds[0] * 1.15f, "wound in faster"); Assert.Greater(speeds[5], speeds[1] * 1.08f, "pushed harder"); Assert.AreEqual(speeds[1], speeds[3], .5f);
        }

        [UnityTest]
        public IEnumerator Greased_you_are_out_in_half_the_time([Values(false, true)] bool greased)
        {
            yield return Arm(1, new Vector3(0, 0, 8), 180, true);
            if (greased) Take("GREASED");
            var t = Giant(Beast.Gawper);
            yield return Until(() => t.Holding != null, 14f);
            Assert.IsNotNull(t.Holding); int kicks = 0;
            for (; me.Holder && kicks < 12; kicks++) { me.Controls.Jump = true; yield return Simulate(.06f); }
            Assert.That(kicks, greased ? Is.InRange(3, 5) : Is.InRange(7, 10)); Assert.AreEqual(100f, me.Health);
        }

        [UnityTest]
        public IEnumerator It_takes_fewer_blows_to_floor_one_with_the_charm_for_it()
        {
            var blows = new List<int>();
            for (int taken = 0; taken < 3; taken += 2)
            {
                yield return Clear();
                yield return Arm(0, new Vector3(0, 0, -3.4f));
                for (int i = 0; i < taken; i++) Take("KNOCKOUT");
                var t = Giant(Beast.Gawper);
                yield return Simulate(1.2f);
                int n = 0;
                for (; n < 14 && t.Stunned <= 0; n++) { var shin = t.LegOn(-1).Limb.Lower; me.Body.position = new Vector3(shin.Centre.x, me.Body.position.y, shin.Shell.bounds.min.z - 1.4f); me.Body.linearVelocity = Vector3.zero; LookAt(shin.Centre); yield return Tap(); }
                blows.Add(n);
            }
            Debug.Log(string.Join(", ", blows));
            Assert.Less(blows[1], blows[0]);
        }

        // ---- the hammer ----

        [UnityTest]
        public IEnumerator The_hammer_need_not_be_that_near()
        {
            yield return Arm(0, new Vector3(0, 0, -3.9f));
            var t = Giant(Beast.Gawper);
            yield return Simulate(1.2f);
            var shin = t.LegOn(-1).Limb.Lower; me.Body.position = new Vector3(shin.Centre.x, me.Body.position.y, shin.Shell.bounds.min.z - 3f);
            yield return Simulate(.1f);
            LookAt(shin.Centre); float was = t.Vitality;
            yield return Tap();
            yield return Simulate(.4f);
            Assert.Less(t.Vitality, was);
        }
    }
}
