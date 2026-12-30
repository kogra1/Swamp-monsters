using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace SwampMonsters.Tests
{
    /// <summary>What changes for monsters and for the hammer when the player is not on the ground.</summary>
    public class HeightTests : Playground
    {
        /// <summary>A platform with the middle of its top here. The land knows about it, as it does about the real ones.</summary>
        static void Ledge(Vector3 top, float width)
        {
            Block(top - Vector3.up * .15f, new Vector3(width, .3f, width));
            var below = Terra.Floor;
            Terra.Floor = p => Mathf.Max(Mathf.Abs(p.x - top.x), Mathf.Abs(p.z - top.z)) < width * .5f && p.y > top.y - .5f ? top.y : below(p);
        }

        IEnumerator Perch(Vector3 at, int weapon = 0, float width = 6f)
        {
            Ledge(at, width);
            yield return Arm(weapon, at, 0, true);
            me.MaxHealth = 9999; me.Heal(9999);
        }

        float Taken => 9999 - me.Health;

        static Chunk Prop(Vector3 at)
        {
            var flesh = Substance.Flesh(Color.red, Color.red, Color.white);
            var c = Chunk.Spawn(new Mold(Hull.FromPoints(Shapes.Box(Vector3.one * .6f), Paint.Plain(Color.red)), flesh.Inside), at + Vector3.up * .3f, Quaternion.identity, flesh, Role.Prop, null, 1000f);
            c.Body.isKinematic = true;
            return c;
        }

        // ---- monsters ----

        [UnityTest]
        public IEnumerator Ticks_jump_up_after_you_as_far_as_a_tick_can_jump([Values(5f, 8f, 13f)] float height)
        {
            yield return Perch(new Vector3(0, height, 0));
            var ticks = Enumerable.Range(0, 5).Select(i => Creature.Spawn<Tick>(Quaternion.Euler(0, i * 72, 0) * Vector3.forward * 6f)).ToList();
            float highest = 0; int landed = 0;
            yield return Simulate(8f, () =>
            {
                foreach (var t in ticks) if (t && t.Core) highest = Mathf.Max(highest, t.Core.Centre.y);
                landed = Mathf.Max(landed, ticks.Count(t => t && t.Standing && t.Position.y > height));
            });
            Debug.Log($"{height} m up: highest tick at {highest:0.0} m, {landed} stood on the platform at once, {Taken} damage, {ticks.Count(t => t && t.Alive)} of 5 alive");
            Assert.AreEqual(5, ticks.Count(t => t && t.Alive), "none the worse for the way down");
            if (height < 10) { Assert.Greater(Taken, 0); Assert.Greater(landed, 0, "and they can stand up there"); Assert.Less(highest, height + 3f, "no higher than they have to"); }
            else { Assert.Less(highest, 3f); Assert.AreEqual(0, Taken); }
        }

        [UnityTest]
        public IEnumerator A_wyrm_lunges_at_what_it_can_reach_and_no_higher([Values(1.5f, 9f)] float height)
        {
            yield return Perch(new Vector3(0, height, 0), 0, 4f);
            var c = Creature.Spawn<Wyrm>(new Vector3(0, 0, 7f), 180);
            float highest = 0;
            yield return Simulate(12f, () => { if (c && c.Core) highest = Mathf.Max(highest, c.Core.Centre.y); });
            Debug.Log($"{height} m up: its head got to {highest:0.0} m, {Taken} damage");
            if (height < 5) Assert.Greater(Taken, 0); else { Assert.AreEqual(0, Taken); Assert.Less(highest, 3f); }
        }

        [UnityTest]
        public IEnumerator Nothing_on_the_ground_hurts_what_is_high_over_its_head([Values(true, false)] bool slab)
        {
            Prey.Current = prey; prey.At = Vector3.up * 13;
            Legged c = slab ? Creature.Spawn<Slab>(Vector3.zero) : Creature.Spawn<Grandfather>(Vector3.zero);
            yield return Simulate(20f, () => { if (c && c.Core) prey.At = c.Position.Flat() + c.Core.transform.forward.Flat().normalized * (slab ? 1.5f : 5f) + Vector3.up * (slab ? 6f : 13f); });
            Assert.AreEqual(0, prey.Taken);
        }

        [UnityTest]
        public IEnumerator A_bloat_drifts_up_to_you_wherever_you_are()
        {
            Prey.Current = prey; prey.At = new Vector3(0, 13, 6);
            var c = Creature.Spawn<Bloat>(Vector3.zero);
            float nearest = 99, fastest = 0;
            yield return Simulate(9f, () => { if (!c || !c.Core) return; nearest = Mathf.Min(nearest, (c.Core.Centre - prey.At).magnitude); fastest = Mathf.Max(fastest, c.Core.Body.linearVelocity.magnitude); });
            Debug.Log($"came within {nearest:0.0} m, never faster than {fastest:0.0} m/s");
            Assert.Less(nearest, 3f); Assert.Less(fastest, 6f, "it drifts");
        }

        [UnityTest]
        public IEnumerator A_stilt_can_reach_the_lowest_ledges([Values(5f, 9f)] float height)
        {
            yield return Perch(new Vector3(0, height, 0), 0, 3f);
            var c = Creature.Spawn<Stilt>(new Vector3(0, 0, 6f), 180);
            yield return Simulate(15f);
            Debug.Log($"{height} m up: {Taken} damage");
            if (height < 6) Assert.Greater(Taken, 0); else Assert.AreEqual(0, Taken);
        }

        // Otherwise the way to beat him is to sit in a tree and wait.
        [UnityTest]
        public IEnumerator Grandfather_sends_ticks_up_to_whoever_is_out_of_his_reach()
        {
            yield return Perch(new Vector3(0, 13, 0));
            Creature.Spawn<Grandfather>(new Vector3(0, 0, 11f), 180);
            int up = 0;
            yield return Simulate(25f, () => up = Mathf.Max(up, Creature.All.Count(c => c is Tick && c.Position.y > 13.2f && Maths.FlatDistance(c.Position, me.Position) < 4f)));
            Debug.Log($"{up} ticks on the platform at once, {Taken} damage");
            Assert.Greater(up, 0);
        }

        // ---- the hammer ----

        /// <summary>Falls from a height with the hammer raised and brings it down.</summary>
        IEnumerator Drop(float height)
        {
            me.Body.position = new Vector3(me.Position.x, height, me.Position.z); me.Body.linearVelocity = Vector3.zero;
            me.Face(0, 50);
            me.Controls.Fire = me.Controls.FireHeld = true;
            yield return Simulate(.25f);
            me.Controls.FireHeld = false;
            for (int i = 0; i < 300 && !me.Grounded; i++) yield return Simulate(1f / 60f);
            yield return Simulate(.3f);
        }

        [UnityTest]
        public IEnumerator The_further_you_fall_the_harder_the_hammer_lands()
        {
            var hurt = new float[3];
            for (int i = 0; i < 3; i++)
            {
                var at = new Vector3(i * 30, 0, 0); var it = Prop(at + new Vector3(2.6f, 0, 1.5f));
                yield return Arm(0, at);
                yield return Drop(new[] { 4f, 14f, 28f }[i]);
                hurt[i] = 1000 - it.Health;
                Object.Destroy(me.gameObject);
                yield return null;
            }
            Debug.Log($"from 4, 14 and 28 m: {string.Join(", ", hurt.Select(h => h.ToString("0.0")))}");
            Assert.Greater(hurt[0], 0); Assert.Greater(hurt[1], hurt[0] * 1.25f); Assert.Greater(hurt[2], hurt[1] * 1.15f); Assert.Less(hurt[2], hurt[0] * 3);
        }

        [UnityTest]
        public IEnumerator However_far_down_it_is_the_blow_waits_for_the_ground()
        {
            var it = Prop(new Vector3(1.5f, 0, 1.5f));
            yield return Arm(0, Vector3.zero);
            float height = 0; bool early = false;
            me.Body.position = new Vector3(0, 60, 0);
            me.Controls.Fire = me.Controls.FireHeld = true;
            yield return Simulate(.25f);
            me.Controls.FireHeld = false;
            for (int i = 0; i < 300 && !me.Grounded; i++) { yield return Simulate(1f / 60f); height = me.Position.y; early |= !me.Grounded && it.Health < 1000; }
            yield return Simulate(.3f);
            Assert.IsFalse(early, $"struck at {height:0} m"); Assert.Less(it.Health, 1000);
        }

        [UnityTest]
        public IEnumerator Bringing_the_hammer_down_lets_go_of_the_wire()
        {
            Block(new Vector3(0, 22, 14), Vector3.one * 4);
            yield return Arm(0, Vector3.zero);
            yield return Haul(new Vector3(0, 21, 12), .7f);
            Assert.IsFalse(me.Grounded); float from = me.Position.y;
            me.Controls.Fire = me.Controls.FireHeld = true;
            yield return Simulate(.25f);
            me.Controls.FireHeld = false;
            yield return Simulate(.1f);
            Assert.IsNull(me.Arsenal.Line);
            for (int i = 0; i < 120 && !me.Grounded; i++) yield return Simulate(1f / 60f);
            Assert.IsTrue(me.Grounded); Assert.Greater(from, 4f);
        }

        [UnityTest]
        public IEnumerator A_platform_shakes_and_the_ground_far_below_it_does_not()
        {
            Ledge(new Vector3(0, 6, 0), 9f);
            var up = Prop(new Vector3(2.4f, 6, 1.5f)); var under = Prop(new Vector3(1f, 0, 1.6f)); var tall = Creature.Spawn<Stilt>(new Vector3(-1f, 0, 2.5f));
            yield return Arm(0, new Vector3(0, 6, 0));
            me.Face(0, 50);
            float life = tall.Vitality;
            yield return Hold(1f);
            Assert.Less(up.Health, 1000, "on the platform"); Assert.AreEqual(1000, under.Health, "on the ground"); Assert.AreEqual(life, tall.Vitality, "standing under it");
        }
    }
}
