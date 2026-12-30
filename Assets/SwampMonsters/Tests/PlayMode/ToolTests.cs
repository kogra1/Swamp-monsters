using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace SwampMonsters.Tests
{
    /// <summary>The weapons there are besides the hammer and the sword.</summary>
    public class ToolTests : Playground
    {
        static readonly Tool[] fresh = { Tool.Katana, Tool.Mace, Tool.Knives, Tool.Revolver, Tool.Shotgun, Tool.Scepter };

        IEnumerator Take(Tool it, Vector3 at = default, float yaw = 0)
        {
            yield return Arm(0, at, yaw);
            me.Arsenal.Swap(0, it);
            yield return Simulate(.4f);
            Assert.AreEqual(it, me.Arsenal.Held.Kind);
        }

        [UnityTest]
        public IEnumerator Two_are_carried_and_one_goes_for_another()
        {
            yield return Arm(0, Vector3.zero);
            var arms = me.Arsenal;
            arms.Swap(1, Tool.Revolver);
            Assert.AreEqual(2, arms.Rack.Length); Assert.IsTrue(arms.Carries(Tool.Hammer)); Assert.IsFalse(arms.Carries(Tool.Sword)); Assert.AreEqual(Tool.Revolver, arms.Held.Kind);
            arms.Swap(0, Tool.Revolver); Assert.IsTrue(arms.Carries(Tool.Hammer), "not two of the same");
            var gun = arms.Held;
            arms.Swap(1, Tool.Scepter); arms.Swap(1, Tool.Revolver); Assert.AreSame(gun, arms.Held);
            me.Controls.Pick = 0; yield return Simulate(.4f); Assert.AreEqual(Tool.Hammer, arms.Held.Kind);
            Assert.AreEqual(1, arms.Rack.Count(w => w.Model.gameObject.activeSelf));
            arms.Swap(0, Tool.Sword); Assert.IsFalse(arms.Hammer.Model.gameObject.activeSelf);
        }

        /// <summary>A tick two steps ahead, for tapping at; all of it anybody needs to do with one.</summary>
        [UnityTest]
        public IEnumerator Every_one_of_them_kills_with_a_tap([ValueSource(nameof(fresh))] Tool it)
        {
            yield return Take(it);
            var t = Creature.Spawn<Tick>(new Vector3(0, 0, 1.9f), 180);
            yield return Simulate(.1f);
            int taps = 0;
            for (; taps < 12 && t && t.Alive; taps++) { LookAt(t.Position); yield return Simulate(.03f); yield return Tap(); if (t && t.Alive && (t.Position - me.Position).magnitude > 2.4f && it is Tool.Katana or Tool.Mace or Tool.Knives) me.Body.position = t.Position - (t.Position - me.Position).Flat().normalized * 1.9f + Vector3.up * .5f; }
            Debug.Log($"{it}: {taps} taps");
            Assert.IsTrue(!t || !t.Alive, $"{it} after {taps} taps"); Assert.LessOrEqual(taps, 6);
        }

        [UnityTest]
        public IEnumerator Every_one_of_them_does_something_else_when_held([ValueSource(nameof(fresh))] Tool it)
        {
            yield return Take(it);
            var all = Enumerable.Range(0, 4).Select(i => (Creature)Creature.Spawn<Tick>(new Vector3((i - 1.5f) * .9f, 0, 2.6f + i % 2), 180)).ToArray();
            yield return Simulate(.1f);
            float before = all.Sum(t => t.Vitality);
            LookAt(new Vector3(.2f, .4f, 3.6f));
            bool ready = false;
            yield return Hold(.6f, () => ready |= me.Arsenal.Held.Charging);
            yield return Simulate(1.2f);
            float after = all.Where(t => t && t.Alive).Sum(t => t.Vitality);
            Debug.Log($"{it}: {before} to {after}, {all.Count(t => t && t.Alive)} of 4 left");
            Assert.Less(after, before - 10f, it.ToString());
            if (it != Tool.Revolver) Assert.IsTrue(ready, "and it can be seen coming");
        }

        [UnityTest]
        public IEnumerator Every_one_of_them_finishes_a_giant_through_the_neck([ValueSource(nameof(fresh))] Tool it)
        {
            yield return Take(it, new Vector3(0, 0, -30));
            var t = Creature.Spawn<Gawper>(Vector3.zero, 0);
            yield return Simulate(1f);
            me.Body.useGravity = false;
            int taps = 0;
            for (; taps < 25 && t && t.Alive; taps++)
            {
                void Hang()
                {
                    if (!t || !t.Alive || !t.Nape) return;
                    // Right behind it and a little above, coming in.
                    var back = -t.Neck.transform.forward.Flat().normalized;
                    me.Body.position = t.Nape.Centre + back * 1.7f + Vector3.up * -.1f;
                    me.Body.linearVelocity = -back * 9f;
                    LookAt(t.Nape.Centre);
                }
                me.Controls.Fire = me.Controls.FireHeld = true; yield return Simulate(.05f, Hang); me.Controls.FireHeld = false; yield return Simulate(.4f, Hang);
            }
            Debug.Log($"{it}: a giant in {taps} taps, {(t ? t.Ended.ToString() : "gone")}");
            Assert.IsTrue(!t || !t.Alive, $"{it}: nape {(t && t.Nape ? t.Nape.Health : 0)}");
        }

        [UnityTest]
        public IEnumerator Bone_and_plates_break_under_a_mace_and_not_under_a_knife()
        {
            yield return Take(Tool.Mace);
            var plate = Substance.Shell(new Color32(200, 200, 200, 255));
            Chunk Put() { var c = Chunk.Spawn(new Mold(Hull.FromPoints(Shapes.Box(Vector3.one * .5f), Paint.Plain(new Color32(200, 200, 200, 255))), plate.Inside), new Vector3(0, 1.4f, 1.6f), Quaternion.identity, plate, Role.Plate, null, 60f, true); c.Body.isKinematic = true; return c; }
            var one = Put(); LookAt(one.Centre); yield return Tap(); yield return Tap();
            Assert.IsTrue(!one || one.Health <= 0, "mace");
            me.Arsenal.Swap(0, Tool.Knives); yield return Simulate(.4f);
            var two = Put(); LookAt(two.Centre); yield return Tap(); yield return Tap();
            Assert.Greater(two.Health, 50f, "knife"); Assert.Less(two.Health, 60f, "but it did hit");
        }

        [UnityTest]
        public IEnumerator Guns_load_themselves_even_when_put_away()
        {
            yield return Take(Tool.Revolver);
            var gun = me.Arsenal.Held;
            Assert.AreEqual((6, 6), gun.Load);
            yield return Tap(); Assert.AreEqual((5, 6), gun.Load);
            me.Controls.Fire = me.Controls.FireHeld = true; yield return Simulate(.95f); me.Controls.FireHeld = false;
            Assert.AreEqual(0, gun.Load.have, "all of them, if you hold on");
            me.Controls.Pick = 1; yield return Simulate(1.4f);
            Assert.AreEqual((6, 6), gun.Load);
            me.Arsenal.Swap(1, Tool.Scepter); yield return Simulate(.4f);
            var staff = me.Arsenal.Held;
            yield return Hold(.6f); Assert.Less(staff.Reserve, .8f);
            me.Controls.Pick = 0; yield return Simulate(4f); Assert.AreEqual(1f, staff.Reserve, .01f);
        }

        [UnityTest]
        public IEnumerator Thrown_knives_come_back_from_whatever_they_hit()
        {
            yield return Take(Tool.Knives);
            Block(new Vector3(0, 2, 14), new Vector3(8, 4, 1));
            var hand = me.Arsenal.Held;
            for (int i = 0; i < 3; i++)
            {
                me.Face(i * 120f, 0);                     // one into the wall and two into nothing
                me.Controls.Fire = me.Controls.FireHeld = true; yield return Simulate(.25f); me.Controls.FireHeld = false; yield return Simulate(.1f);
            }
            Assert.Less(hand.Load.have, 3); Assert.IsNotEmpty(Shot.All);
            yield return Simulate(2.5f);
            Assert.AreEqual(3, hand.Load.have); Assert.IsEmpty(Shot.All);
        }

        [UnityTest]
        public IEnumerator What_is_in_your_face_is_hit_as_well([Values(Tool.Knives, Tool.Scepter)] Tool it)
        {
            yield return Take(it);
            var plank = Chunk.Spawn(new Mold(Hull.FromPoints(Shapes.Box(Vector3.one * .5f), Paint.Plain(Color.white)), Substance.Wood.Inside), me.Eye.transform.position + Vector3.forward * .4f, Quaternion.identity, Substance.Flesh(Color.red, Color.red, Color.red), Role.Prop, null, 200f, true);
            plank.Body.isKinematic = true; plank.gameObject.layer = Layers.Monster;
            me.Face(0, 0);
            if (it == Tool.Knives) yield return Hold(.3f); else yield return Tap();
            Assert.Less(plank.Health, 180f);
        }

        [UnityTest]
        public IEnumerator A_katana_goes_through_a_crowd_and_comes_out_on_the_other_side()
        {
            yield return Take(Tool.Katana);
            for (int i = 0; i < 3; i++) Creature.Spawn<Tick>(new Vector3(0, 0, 2f + i * 1.2f), 180);
            yield return Simulate(.1f);
            me.Face(0, 10);
            yield return Hold(.5f);
            Assert.Greater(me.Position.z, 4.5f); Assert.LessOrEqual(Creature.All.Count, 1);
            Assert.AreEqual(0, me.Body.excludeLayers.value, "and is solid again");
            Assert.Less(((Katana)me.Arsenal.Held).Meter, .9f);
        }

        [UnityTest]
        public IEnumerator Both_barrels_throw_you_back()
        {
            yield return Take(Tool.Shotgun);
            me.Face(0, 50);
            float top = 0;
            me.Controls.Fire = me.Controls.FireHeld = true; yield return Simulate(.35f); me.Controls.FireHeld = false;
            yield return Simulate(.6f, () => top = Mathf.Max(top, me.Position.y));
            Assert.Less(me.Position.z, -1f); Assert.Greater(top, 1.6f);
        }

        [UnityTest]
        public IEnumerator Fury_makes_them_faster()
        {
            float[] gone = new float[2];
            for (int k = 0; k < 2; k++)
            {
                Creature.All.Clear();
                if (k == 1) for (int n = 1; n < 9; n++) Fury.Rise(n, Level.Swamp);
                Prey.Current = prey; prey.At = new Vector3(0, 1, 60);
                var t = Creature.Spawn<Tick>(new Vector3(k * 6, 0, 0));
                yield return Simulate(3f);
                gone[k] = t.Position.z;
            }
            Fury.Calm();
            Debug.Log($"{gone[0]:0.0} m, then {gone[1]:0.0}");
            Assert.Greater(gone[1], gone[0] * 1.1f);
        }
    }

    /// <summary>Cards, chests and numbers, in the whole game.</summary>
    public class SpoilsTests : InGame
    {
        [UnityTest]
        public IEnumerator The_first_level_offers_a_weapon_and_asks_what_goes()
        {
            yield return Open(true, 11, false);
            game.Quiet = true;
            yield return Simulate(.3f);
            game.Score.Bonus(game.Growth.Need); yield return null; yield return null;
            var first = game.Choice; Assert.IsNotNull(first); Assert.AreEqual(3, first.Cards.Count);
            var arm = first.Cards[2]; Assert.IsNotNull(arm.Shows); Assert.IsFalse(game.Me.Arsenal.Carries(arm.Shows.Value));
            Fits("a weapon among the cards");
            first.Take(2); Assert.AreEqual(3, game.Choice.Cards.Count); Fits("which one goes");
            game.Choice.Take(2); CollectionAssert.AreEqual(first.Cards, game.Choice.Cards, "back to the cards");
            game.Choice.Take(2); game.Choice.Take(0); game.Me.Controls.Scripted = true;
            Assert.IsNull(game.Choice);
            Assert.AreEqual(arm.Shows.Value, game.Me.Arsenal.Held.Kind); Assert.IsTrue(game.Me.Arsenal.Carries(Tool.Sword)); Assert.IsFalse(game.Me.Arsenal.Carries(Tool.Hammer));
            yield return Simulate(.5f); Assert.IsTrue(game.Me.Active); Assert.AreEqual(1f, Time.timeScale);
            foreach (Tool t in System.Enum.GetValues(typeof(Tool))) { game.Me.Arsenal.Swap(0, t); yield return Simulate(.05f); Fits(t.ToString()); }
            game.Begin(); yield return null; yield return null; Assert.IsTrue(game.Me.Arsenal.Carries(Tool.Hammer), "a new run begins with the old ones");
        }

        [UnityTest]
        public IEnumerator Chests_stand_where_you_can_get_at_them_and_open_when_you_do([Values] Level where)
        {
            yield return Open(false);
            game.Begin(where); game.Me.Controls.Scripted = true; game.Quiet = true;
            yield return Simulate(.3f);
            var rng = new System.Random(3);
            for (int i = 0; i < 20; i++) Chest.Hide(game.Me.Position, rng);
            Assert.AreEqual(Chest.Most, Chest.All.Count);
            foreach (var c in Chest.All)
            {
                var at = c.transform.position;
                Assert.Greater(Maths.FlatDistance(at, game.Me.Position), 6f); Assert.Less(at.Flat().magnitude, SwampWorld.Edge(at) + 2f);
                foreach (var it in Physics.OverlapSphere(at + Vector3.up * 1f, .5f, Layers.Scenery, QueryTriggerInteraction.Ignore)) Assert.Fail($"in {it.name} at {at}");
            }
            foreach (var c in Chest.All.ToArray())
            {
                int points = Tooth.All.Count;
                game.Me.Body.position = c.transform.position + Vector3.up * 1.2f + Vector3.right * .5f; game.Me.Body.linearVelocity = Vector3.zero;
                yield return Simulate(.3f);
                Assert.IsTrue(c.Open);
            }
            Assert.IsEmpty(Chest.All);
            game.Begin(); yield return null; Assert.IsEmpty(Object.FindObjectsByType<Chest>(FindObjectsSortMode.None));
        }

        [UnityTest]
        public IEnumerator What_is_in_them([Values] Chest.Prize what)
        {
            yield return Open(true, 11, false);
            game.Quiet = true; game.Me.Hurt(60, Vector3.zero, "TICK");
            float health = game.Me.Health;
            game.Found(what, game.Me.Position + Vector3.forward * 12f);
            yield return null; yield return null;
            switch (what)
            {
                case Chest.Prize.Teeth: Assert.Greater(Tooth.All.Sum(t => t.Worth), 15); Assert.IsNull(game.Choice); break;
                case Chest.Prize.Healing: Assert.AreEqual(health + 35, game.Me.Health, 1f); Assert.IsNull(game.Choice); break;
                case Chest.Prize.Upgrade: Assert.AreEqual(3, game.Choice.Cards.Count); Assert.AreEqual(1, game.Growth.Rank); game.Choice.Take(0); break;
                case Chest.Prize.Weapon: Assert.IsNotNull(game.Choice.Cards[0].Shows); game.Choice.Take(2); Assert.IsTrue(game.Me.Arsenal.Carries(Tool.Hammer)); Assert.IsTrue(game.Me.Arsenal.Carries(Tool.Sword)); break;
            }
            yield return null; yield return null;
            Assert.IsNull(game.Choice); Assert.IsFalse(Feel.Paused);
        }

        [UnityTest]
        public IEnumerator Nobody_waits_for_the_last_lot_to_die()
        {
            yield return Open();
            Perks.Now.DamageTaken = 0;
            float most = 0;
            yield return Simulate(24f, () => most = Mathf.Max(most, Creature.All.Count));
            Debug.Log($"{most} about after 24 seconds of doing nothing");
            Assert.That(most, Is.InRange(13, game.Wave.Crowd));
            int left = Chest.All.Count; Assert.Greater(left, 0, "and there is a chest somewhere");
            for (int i = 0; i < 4; i++) Creature.All[0].Die(Source.Hammer);
            Assert.IsTrue(game.Frenzy.On); yield return null; yield return null; Assert.AreEqual(Frenzy.Speed, game.Me.Hurry);
        }
    }
}
