using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace SwampMonsters.Tests
{
    /// <summary>What the giants are made of: how they stand and walk, what can come off, and what that does to them.</summary>
    public class TitanBodyTests : Arena
    {
        public static readonly Beast[] Giants = { Beast.Gawper, Beast.Bolter, Beast.Bulwark, Beast.Steeplejack };
        public enum Bit { Hand, Forearm, UpperArm, Foot, Shin, Thigh }

        internal static Titan Giant(Beast kind, Vector3 at = default, float yaw = 0) => (Titan)Wave.Spawn(kind, at, yaw);
        internal static float Top(Titan t) => t.Head.Shell.bounds.max.y;

        internal static Chunk Of(Titan t, Bit bit, int side) => bit switch
        {
            Bit.Hand => t.ArmOn(side).Palm, Bit.Forearm => t.ArmOn(side).Limb.Lower, Bit.UpperArm => t.ArmOn(side).Limb.Upper,
            Bit.Foot => t.LegOn(side).Shoe, Bit.Shin => t.LegOn(side).Limb.Lower, _ => t.LegOn(side).Limb.Upper,
        };

        /// <summary>The way a part runs. They are all made hanging down, apart from feet.</summary>
        static Vector3 Along(Chunk c) => c.transform.TransformDirection(Mathf.Abs((c.AxisB - c.AxisA).z) > .01f ? Vector3.forward : Vector3.up);

        /// <summary>Straight across the middle of a part, the way a sword goes through a limb.</summary>
        internal static CutReport Sever(Chunk c)
        {
            var along = Along(c);
            Assert.IsTrue(c.Cut(c.transform.TransformPoint((c.AxisA + c.AxisB) * .5f), along, 1e6f, Source.Sword, out var r), $"{c.name} can be cut");
            return r;
        }

        [Test]
        public void They_are_big()
        {
            // A person is 1.8 m tall.
            Assert.AreEqual(4, Giants.Distinct().Count());
            foreach (var k in Giants) Assert.GreaterOrEqual(Physique.Of(k).Height, 7f, k.ToString());
            Assert.GreaterOrEqual(Physique.Of(Beast.Gawper).Height, 10f, "the common sort looks over a house");
            Assert.GreaterOrEqual(Physique.Of(Beast.Steeplejack).Height, 28f, "the big one looks over everything");
        }

        [UnityTest]
        public IEnumerator Stands_as_tall_as_it_is_meant_to([ValueSource(nameof(Giants))] Beast kind)
        {
            var t = Giant(kind);
            yield return Simulate(3f);
            float low = 1e9f, high = 0, tilt = 1;
            yield return Simulate(2.5f, () => { low = Mathf.Min(low, Top(t)); high = Mathf.Max(high, Top(t)); tilt = Mathf.Min(tilt, t.Core.transform.up.y); });
            Assert.IsTrue(t.InControl);
            Assert.That(low, Is.InRange(t.Height * .9f, t.Height * 1.06f), "never sags");
            Assert.That(high, Is.InRange(t.Height * .93f, t.Height * 1.08f), "never hops");
            Assert.Greater(tilt, .94f, "upright");
            foreach (var p in t.Parts) Assert.Less(Maths.FlatDistance(p.Centre, t.Position), t.Height * .35f, "arms by its sides");
        }

        [UnityTest]
        public IEnumerator Walks_upright_on_two_feet_to_its_prey([ValueSource(nameof(Giants))] Beast kind)
        {
            Prey.Current = prey; prey.At = new Vector3(0, .9f, 90f);
            var t = Giant(kind);
            yield return Simulate(2f);
            var from = t.Position; float tilt = 1, low = 1e9f; int both = 0, steps = 0, n = 0;
            var last = new bool[2];
            yield return Simulate(4f, () =>
            {
                n++; tilt = Mathf.Min(tilt, t.Core.transform.up.y); low = Mathf.Min(low, Top(t));
                for (int i = 0; i < 2; i++) { bool up = t.LegOn(i * 2 - 1).Stepping; if (up && !last[i]) steps++; last[i] = up; }
                if (last[0] && last[1]) both++;
            });
            var gone = t.Position - from;
            Assert.Greater(gone.z / 4f, t.Pace * .7f, "gets along"); Assert.Less(Mathf.Abs(gone.x), gone.z * .15f, "straight");
            Assert.Greater(tilt, .82f, "does not topple"); Assert.Greater(low, t.Height * .82f, "or go down on its knees");
            Assert.GreaterOrEqual(steps, 4, "by taking steps"); Assert.Less(both, n * (kind == Beast.Bolter ? .35f : .1f), "with a foot on the ground, unless it runs");
        }

        // A foot that tries to keep up with a body going faster than legs can run only pulls it along, faster and faster.
        [UnityTest]
        public IEnumerator A_shove_does_not_send_it_over_the_horizon([ValueSource(nameof(Giants))] Beast kind, [Values(10f, 16f, 24f)] float shove)
        {
            GameObject.Find("TestFloor").transform.localScale = new Vector3(1500, 1, 1500); Physics.SyncTransforms();
            var t = Giant(kind);
            yield return Simulate(2f);
            foreach (var p in t.Parts) p.Body.linearVelocity += Vector3.forward * shove;
            float most = 0, limbs = 0;
            yield return Simulate(8f, () => { most = Mathf.Max(most, t.Core.Body.linearVelocity.Flat().magnitude); limbs = Mathf.Max(limbs, t.Parts.Where(p => p).Max(p => p.Body.linearVelocity.magnitude)); });
            float left = t.Core.Body.linearVelocity.magnitude, went = t.Position.Flat().magnitude;
            Debug.Log($"{kind} at {shove} m/s: went {went:0} m, at most {most:0.0} m/s, its limbs {limbs:0} m/s, in the end {left:0.0} m/s");
            Assert.Less(most, shove * 1.25f + 1f, "no faster than it was pushed"); Assert.Less(left, 1.5f, "it comes to rest"); Assert.Less(went, 15f + shove * shove / 9f, "in good time");
        }

        [UnityTest]
        public IEnumerator Any_limb_can_be_cut_off_anywhere([ValueSource(nameof(Giants))] Beast kind, [Values] Bit bit)
        {
            var t = Giant(kind);
            yield return Simulate(1.5f);
            var c = Of(t, bit, 1);
            Vector3 middle = c.transform.TransformPoint((c.AxisA + c.AxisB) * .5f), along = Along(c), root = c.Bonds.First(b => b.Child == c).Joint.transform.TransformPoint(c.Bonds.First(b => b.Child == c).ChildAnchor);
            if (Vector3.Dot(root - middle, along) > 0) along = -along;
            var beyond = c.Bonds.Where(b => b.Parent == c && Vector3.Dot(c.transform.TransformPoint(b.ParentAnchor) - middle, along) > 0).SelectMany(b => Below(b.Child).Prepend(b.Child)).ToList();
            if (bit != Bit.Foot) Assert.IsNotEmpty(beyond);
            var r = Sever(c);
            yield return Simulate(.1f);
            Assert.IsTrue(t.Alive, "that alone does not kill it");
            Assert.IsNotNull(r.Severed); Assert.IsNull(r.Severed.Owner, "the piece is loose");
            Assert.AreSame(t, c.Owner, "the stump is not");
            foreach (var b in beyond) Assert.IsTrue(!b || !b.Owner, "everything further along goes with it");
            Assert.AreEqual(bit > Bit.Foot ? 1 : 2, t.WorkingLegs);
        }

        [UnityTest]
        public IEnumerator Without_a_leg_it_falls_and_crawls_after_you([ValueSource(nameof(Giants))] Beast kind, [Values(-1, 1)] int side)
        {
            Prey.Current = prey; prey.At = new Vector3(10, .9f, 80f);
            var t = Giant(kind);
            yield return Simulate(2f);
            Sever(t.LegOn(side).Limb.Upper);
            yield return Simulate(3.5f);
            Assert.IsTrue(t.Alive); Assert.IsTrue(t.Prone);
            Assert.Less(t.Position.y, t.Height * .2f, "down it goes");
            var from = t.Position; float high = 0, back = 0;
            yield return Simulate(6f, () => { high = Mathf.Max(high, t.Position.y); back = Mathf.Max(back, t.Core.transform.forward.y); });
            var gone = t.Position - from; var way = (prey.At - from).Flat().normalized;
            Assert.Greater(Vector3.Dot(gone, way) / 6f, .9f, "but it keeps coming");
            Assert.Less(high, t.Height * .24f, "on the ground"); Assert.Less(back, .2f, "on its belly, so that its nape is on top");
            Assert.Greater(Vector3.Dot(t.Nape.Centre - t.Neck.Centre, Vector3.up), 0, "in reach of a sword");
        }

        // The land in town is anything but flat, and all of its weight is on the ground now.
        [UnityTest]
        public IEnumerator On_its_belly_it_gets_up_a_bank([ValueSource(nameof(Giants))] Beast kind, [Values(25f, 35f)] float slope)
        {
            const float high = 4f;
            float h = Physique.Of(kind).Height, foot = h * .9f, run = high / Mathf.Tan(slope * Mathf.Deg2Rad), top = foot + run;
            Terra.Height = (_, z) => Mathf.Clamp01((z - foot) / run) * high;
            Lay(new Vector3(0, high * .5f, foot + run * .5f), -slope, new Vector3(80, 4, high / Mathf.Sin(slope * Mathf.Deg2Rad) + .1f));
            Lay(new Vector3(0, high, top + 60f), 0, new Vector3(80, 4, 120));
            Physics.SyncTransforms();
            Assert.IsTrue(Physics.Raycast(new Vector3(0, 9, foot + run * .5f), Vector3.down, out var hit) && Mathf.Abs(hit.point.y - high * .5f) < .02f, "the bank is where the land says it is");

            Prey.Current = prey; prey.At = new Vector3(0, high + 1f, top + h * 3f);
            var t = Giant(kind);
            yield return Simulate(1.5f);
            Sever(t.LegOn(1).Limb.Upper);
            yield return Simulate(3.5f);
            float seconds = (top + h * .3f) / (t.Pace * .6f);
            yield return Simulate(seconds);
            Debug.Log($"{kind}: at {t.Position.z:0.0} m after {seconds:0} s, the top is at {top:0.0} m");
            Assert.IsTrue(t.Prone); Assert.Greater(t.Position.z, top, "up on top");

            static void Lay(Vector3 surface, float tilt, Vector3 size)
            {
                var slab = GameObject.CreatePrimitive(PrimitiveType.Cube); slab.layer = Layers.Ground;
                slab.transform.localScale = size; slab.transform.rotation = Quaternion.Euler(tilt, 0, 0);
                slab.transform.position = surface - slab.transform.up * (size.y * .5f);
            }
        }

        // Carts, walls and stumps are not on the map it finds its way by, because on its feet it steps over them.
        [UnityTest]
        public IEnumerator What_it_would_step_over_does_not_stop_it_on_its_belly([ValueSource(nameof(Giants))] Beast kind, [Values(true, false)] bool open)
        {
            float h = Physique.Of(kind).Height, at = h * 1.3f + 14f;
            // Or it is the end of a house, and the map knows about it.
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube); wall.layer = Layers.World;
            wall.transform.localScale = open ? new Vector3(60, 2.5f, 4f) : new Vector3(60, 30f, 1f); wall.transform.position = new Vector3(0, wall.transform.localScale.y * .5f, at);
            Terra.Clear = (_, _, _) => open;
            Physics.SyncTransforms();
            Prey.Current = prey; prey.At = new Vector3(0, 1f, at + h * 3f);
            var t = Giant(kind);
            yield return Simulate(1.5f);
            Sever(t.LegOn(1).Limb.Upper);
            yield return Simulate(3.5f);
            float waited = 0, still = 0;
            for (float s = 0; s < 30f && t.Position.z < at + 2.5f; s += .25f)
            {
                var from = t.Position;
                yield return Simulate(.25f);
                still = Maths.FlatDistance(t.Position, from) < .25f * .25f * t.Pace ? still + .25f : 0;
                waited = Mathf.Max(waited, still);
            }
            Debug.Log($"{kind}: got to {t.Position.z:0.0} m, the wall is at {at:0.0} m; stood still for {waited:0.0} s");
            Assert.IsTrue(t.Prone); Assert.Greater(t.Position.z, at + 2f, "it gets there in the end");
            if (open) Assert.Less(waited, .5f, "right over it"); else Assert.Greater(waited, .9f, "a house is another matter");
        }

        [UnityTest]
        public IEnumerator With_nothing_left_to_pull_with_it_stays_where_it_is()
        {
            Prey.Current = prey; prey.At = new Vector3(0, .9f, 60f);
            var t = Giant(Beast.Gawper);
            yield return Simulate(1.5f);
            foreach (int s in new[] { -1, 1 }) { Sever(t.LegOn(s).Limb.Upper); Sever(t.ArmOn(s).Limb.Upper); }
            yield return Simulate(4f);
            Assert.IsTrue(t.Alive); Assert.AreEqual(0, t.WorkingArms);
            var from = t.Position;
            yield return Simulate(3f);
            if (t.Alive) Assert.Less(Maths.FlatDistance(t.Position, from), 1.5f);
        }

        [UnityTest]
        public IEnumerator A_cut_nape_kills_it_at_once([ValueSource(nameof(Giants))] Beast kind)
        {
            Source by = Source.None; int deaths = 0;
            Creature.Died += (_, s) => { by = s; deaths++; };
            var t = Giant(kind);
            yield return Simulate(1f);
            if (t.Collar) { t.Collar.Hit(new Blow { Damage = 999, By = Source.Hammer }); yield return Simulate(.05f); }
            if (kind == Beast.Steeplejack) Assert.Greater(t.Lives, 1, "the big one takes more than that"); else Assert.AreEqual(1, t.Lives);
            for (int left = t.Lives; left > 0; left--)
            {
                Assert.IsTrue(t.Alive, "not yet"); Assert.AreEqual(left, t.Lives);
                Sever(t.Nape);
                yield return Simulate(.1f);
                if (left == 1) break;
                Assert.IsFalse(t.InControl, "but it feels it");
                for (int i = 0; i < 100 && !(t.Nape && t.Nape.Owner == t); i++) yield return Simulate(.1f);
                Assert.IsTrue(t.Nape && t.Nape.Owner == t, "and it grows back");
                Assert.LessOrEqual(t.Vitality, t.MaxVitality * (left - 1) / 3f + 1f);
            }
            Assert.IsFalse(t.Alive); Assert.AreEqual(1, deaths); Assert.AreEqual(Source.Sword, by);
        }

        [UnityTest]
        public IEnumerator Smashing_the_nape_does_it_too()
        {
            Source by = Source.None;
            Creature.Died += (_, s) => by = s;
            var t = Giant(Beast.Gawper);
            yield return Simulate(1f);
            t.Nape.Hit(new Blow { Point = t.Nape.Centre, Direction = Vector3.down, Damage = 85, Push = 500, By = Source.Hammer });
            yield return Simulate(.1f);
            Assert.IsFalse(t.Alive); Assert.AreEqual(Source.Hammer, by);
        }

        [UnityTest]
        public IEnumerator So_does_losing_its_head()
        {
            Source by = Source.None;
            Creature.Died += (_, s) => by = s;
            var t = Giant(Beast.Gawper);
            yield return Simulate(1f);
            Sever(t.Neck);
            yield return Simulate(.1f);
            Assert.IsFalse(t.Alive); Assert.AreEqual(Source.Sword, by);
        }

        [UnityTest]
        public IEnumerator Slams_on_the_ground_do_not_make_it_hop([ValueSource(nameof(Giants))] Beast kind)
        {
            var t = Giant(kind);
            yield return Simulate(2f);
            float high = 0, was = Top(t);
            for (int i = 0; i < 3; i++)
            {
                t.Fling(new Vector3(3, 14, 0), Source.Hammer);
                yield return Simulate(.5f, () => high = Mathf.Max(high, Top(t)));
            }
            Assert.Less(high - was, t.Height * .1f);
        }

        [UnityTest]
        public IEnumerator One_knock_is_not_enough_but_several_bring_it_down_and_it_gets_up_again()
        {
            var t = Giant(Beast.Gawper);
            yield return Simulate(2f);
            t.Stagger(.6f);
            float low = 1e9f;
            yield return Simulate(1f, () => low = Mathf.Min(low, t.Core.transform.position.y));
            Assert.Greater(low, t.Frame.Stand * .8f, "it takes one without falling over");
            for (int i = 0; i < 3; i++) { t.Stagger(.8f); yield return Simulate(.1f); }
            yield return Simulate(1.4f);
            Assert.Less(t.Core.transform.position.y, t.Frame.Stand * .5f, "down");
            float fastest = 0, y = t.Core.transform.position.y; int up = 0;
            yield return Simulate(9f, () => { float now = t.Core.transform.position.y; fastest = Mathf.Max(fastest, (now - y) * 60f); y = now; if (t.InControl && now > t.Frame.Stand * .93f) up++; });
            Assert.Greater(up, 120, "back on its feet");
            Assert.Less(fastest, t.Height * .6f, "but something that size does not jump up");
        }

        [UnityTest]
        public IEnumerator Falling_over_does_it_no_harm_by_itself([ValueSource(nameof(Giants))] Beast kind)
        {
            Prey.Current = prey; prey.At = new Vector3(0, .9f, 60f);
            var t = Giant(kind);
            yield return Simulate(1f);
            var leg = t.LegOn(1).Limb.Upper;
            Sever(leg);
            yield return Simulate(.1f);
            float was = t.Vitality; int parts = t.Parts.Count;
            yield return Simulate(8f);
            Assert.AreEqual(was, t.Vitality, .5f); Assert.AreEqual(parts, t.Parts.Count, "nothing breaks off");
        }

        [UnityTest]
        public IEnumerator What_is_cut_off_boils_away([ValueSource(nameof(Giants))] Beast kind)
        {
            var t = Giant(kind);
            yield return Simulate(1f);
            var arm = Sever(t.ArmOn(1).Limb.Upper).Severed;
            Assert.Greater(Scraps.Count, 0);
            float size = arm.transform.localScale.x, lowest = 1e9f;
            for (int i = 0; i < 40 && Scraps.Count > 0; i++) yield return Simulate(.5f, () => { if (arm) { size = Mathf.Min(size, arm.transform.localScale.x); lowest = Mathf.Min(lowest, arm.Shell.enabled ? 1e9f : arm.transform.position.y); } });
            Assert.AreEqual(0, Scraps.Count, "nothing is left lying about"); Assert.Less(size, .2f, "it shrinks to nothing, since it is too big to sink into the mud");
        }

        static IEnumerable<Chunk> Below(Chunk c)
        {
            foreach (var b in c.Bonds) if (b.Parent == c) { yield return b.Child; foreach (var x in Below(b.Child)) yield return x; }
        }
    }

    /// <summary>What the giants do to the real player, and what the player can do about it.</summary>
    public class TitanHandsTests : Playground
    {
        static readonly Beast[] Giants = TitanBodyTests.Giants;
        static Titan Giant(Beast kind, Vector3 at = default, float yaw = 0) => TitanBodyTests.Giant(kind, at, yaw);

        /// <summary>Somebody who stands there and looks up at it until it has them.</summary>
        IEnumerator GetCaught(Beast kind, int weapon, System.Action<Titan> then, List<string> told = null)
        {
            float h = Physique.Of(kind).Height;
            yield return Arm(weapon, new Vector3(0, 0, h * .42f), 180, true);
            var t = Giant(kind);
            float wound = -1;
            for (int i = 0; i < 1500 && !me.Holder && me.Alive; i++)
            {
                LookAt(t.Head.Centre);
                if (t.Doing == Titan.Act.Wind) wound = wound < 0 ? Time.time : wound; else if (t.Doing == Titan.Act.Walk) wound = -1;
                yield return Simulate(1 / 60f);
            }
            Assert.IsTrue(me.Alive, "still alive"); Assert.AreSame(t, me.Holder, "caught"); Assert.AreSame(me, t.Holding);
            told?.Add((Time.time - wound).ToString("0.00"));
            Assert.Greater(Time.time - wound, .4f, "but not without warning");
            me.Heal(100);   // it may have stamped on them first
            then(t);
        }

        [UnityTest]
        public IEnumerator Picks_you_up_takes_you_to_its_mouth_bites_and_throws_you_away([ValueSource(nameof(Giants))] Beast kind)
        {
            Titan t = null;
            yield return GetCaught(kind, 0, x => t = x);
            float health = me.Health, nearest = 1e9f, high = 0; int i = 0;
            Vector3 was = me.Position; float jump = 0; int inside = 0;
            for (; i < 600 && me.Holder; i++)
            {
                yield return Simulate(1 / 60f);
                jump = Mathf.Max(jump, (me.Position - was).magnitude); was = me.Position;
                high = Mathf.Max(high, me.Position.y);
                if (me.Holder && i > 6) foreach (var c in new[] { t.Core, t.Chest }) if (c.Shell.ClosestPoint(me.Position) == me.Position) inside++;
                if (me.Holder) nearest = Mathf.Min(nearest, (me.Position - t.Lips).magnitude);
            }
            Assert.That(i / 60f, Is.InRange(1f, 4.5f), "long enough to do something about it");
            Assert.Greater(high, t.Height * .6f, "up in the air");
            Assert.Less(nearest, 1.6f + t.Height * .03f, "right to the lips");
            Assert.That(health - me.Health, Is.InRange(25f, 60f), "bitten once"); Assert.IsTrue(me.Alive);
            Assert.Less(jump, 1.7f, "carried, not jerked about"); Assert.AreEqual(0, inside, "round its belly and not through it");
            yield return Simulate(.4f);
            Assert.IsNull(me.Holder, "not caught again at once");
            Prey.Current = null;    // or it may well have them again before they are down
            yield return Simulate(2.5f);
            Assert.Greater(me.Position.y, .5f); Assert.IsTrue(me.Body.useGravity); Assert.AreEqual(0, (int)me.Body.excludeLayers);
        }

        // It is bent over them at first, with its chest right above. Whoever went straight up would see it from the inside.
        [UnityTest]
        public IEnumerator Out_from_under_it_first_and_only_then_up([Values(Beast.Bolter, Beast.Bulwark)] Beast kind, [Values(-.1f, 0f, .1f)] float aside, [Values(.3f, .5f)] float ahead)
        {
            float h = Physique.Of(kind).Height;
            yield return Arm(0, new Vector3(aside * h, 0, ahead * h), 180, true);
            var t = Giant(kind);
            for (int i = 0; i < 1800 && !me.Holder; i++) { me.Heal(100); yield return Simulate(1 / 60f); }
            Assert.AreSame(t, me.Holder);
            int inside = 0; float high = 0;
            for (int i = 0; i < 600 && me.Holder; i++)
            {
                yield return Simulate(1 / 60f);
                if (!me.Holder) break;
                high = Mathf.Max(high, me.Position.y);
                foreach (var c in new[] { t.Core, t.Chest }) if (i > 6 && c.Shell.ClosestPoint(me.Position) == me.Position) inside++;
            }
            Assert.AreEqual(0, inside, "steps spent inside it"); Assert.Greater(high, .6f * h);
        }

        [UnityTest]
        public IEnumerator A_sword_through_its_fingers_frees_you([ValueSource(nameof(Giants))] Beast kind)
        {
            Titan t = null;
            yield return GetCaught(kind, 1, x => t = x);
            float health = me.Health; int cuts = 0;
            for (; cuts < 12 && me.Holder; cuts++)
            {
                var hand = t.ArmOn(1).Holds && (t.ArmOn(1).Palm.Centre - me.Position).magnitude < (t.ArmOn(-1).Palm.Centre - me.Position).magnitude ? t.ArmOn(1) : t.ArmOn(-1);
                var next = hand.Fingers.Where(f => f.Joint && f.Child && f.Child.Owner == t).OrderBy(f => (f.Child.Centre - me.Eye.transform.position).magnitude).FirstOrDefault();
                LookAt(next != null ? next.Child.Centre : hand.Palm.Centre);
                me.Controls.Fire = me.Controls.FireHeld = true;
                yield return Simulate(.03f);
                me.Controls.FireHeld = false;
                yield return Simulate(.27f);
            }
            Assert.IsNull(me.Holder, "free"); Assert.AreEqual(health, me.Health, "unbitten"); Assert.LessOrEqual(cuts, 6, "in time");
            Assert.IsTrue(t.Alive);
        }

        [UnityTest]
        public IEnumerator So_does_hitting_the_hand_with_the_hammer()
        {
            Titan t = null;
            yield return GetCaught(Beast.Gawper, 0, x => t = x);
            float health = me.Health; int hits = 0;
            for (; hits < 6 && me.Holder; hits++) { LookAt(t.Holding == null ? t.Head.Centre : (t.ArmOn(1).Palm.Centre - me.Position).magnitude < (t.ArmOn(-1).Palm.Centre - me.Position).magnitude ? t.ArmOn(1).Palm.Centre : t.ArmOn(-1).Palm.Centre); yield return Tap(); }
            Assert.IsNull(me.Holder); Assert.AreEqual(health, me.Health); Assert.LessOrEqual(hits, 3);
        }

        [UnityTest]
        public IEnumerator So_does_kicking_and_struggling([ValueSource(nameof(Giants))] Beast kind)
        {
            Titan t = null;
            yield return GetCaught(kind, 0, x => t = x);
            float health = me.Health; int tries = 0;
            // Somebody hammering a key at a good but human pace.
            for (; tries < 20 && me.Holder; tries++) { me.Controls.Jump = true; yield return Simulate(.15f); }
            Assert.IsNull(me.Holder); Assert.AreEqual(health, me.Health); Assert.That(tries, Is.InRange(5, 11));
        }

        [UnityTest]
        public IEnumerator Nor_is_it_too_late_for_somebody_who_takes_a_moment_to_catch_on([ValueSource(nameof(Giants))] Beast kind)
        {
            Titan t = null;
            yield return GetCaught(kind, 0, x => t = x);
            float health = me.Health;
            yield return Simulate(.6f);
            for (int i = 0; i < 20 && me.Holder; i++) { me.Controls.Jump = true; yield return Simulate(.1667f); }
            Assert.IsNull(me.Holder); Assert.AreEqual(health, me.Health, "out before the bite");
        }

        [UnityTest]
        public IEnumerator Whatever_happens_to_it_you_are_not_left_hanging([Values("dies", "is gone", "loses the arm", "is knocked down")] string what)
        {
            Titan t = null;
            yield return GetCaught(Beast.Gawper, 0, x => t = x);
            yield return Simulate(.3f);
            var a = (t.ArmOn(1).Palm.Centre - me.Position).magnitude < (t.ArmOn(-1).Palm.Centre - me.Position).magnitude ? t.ArmOn(1) : t.ArmOn(-1);
            switch (what)
            {
                case "dies": t.Die(Source.Sword); break;
                case "is gone": foreach (var p in t.Parts.ToArray()) Object.Destroy(p.gameObject); Object.Destroy(t.gameObject); break;
                case "loses the arm": TitanBodyTests.Sever(a.Limb.Upper); break;
                default: for (int i = 0; i < 4; i++) t.Stagger(1f); break;
            }
            yield return Simulate(.1f);
            Assert.IsNull(me.Holder); Assert.IsTrue(me.Alive);
            Prey.Current = null;      // it has another hand
            yield return Simulate(2.5f);
            Assert.IsTrue(me.Grounded, "back on the ground"); Assert.Less(me.Position.y, 1.5f); Assert.IsTrue(me.Body.useGravity);
        }

        [UnityTest]
        public IEnumerator Held_you_can_look_and_strike_but_not_fly()
        {
            Titan t = null;
            yield return GetCaught(Beast.Bulwark, 0, x => t = x);
            me.Controls.Cast = me.Controls.CastHeld = true; me.Controls.Sprint = true; me.Controls.Move = Vector2.up;
            yield return Simulate(.5f);
            Assert.AreSame(t, me.Holder); Assert.IsNull(me.Arsenal.Line, "no wire"); Assert.IsFalse(me.Gas.Burning);
        }

        [UnityTest]
        public IEnumerator Its_teeth_can_be_heard()
        {
            yield return Ready();
            yield return GetCaught(Beast.Gawper, 0, _ => { });
            Assert.AreEqual(0, Loudness(Sound.Chomp));
            for (int i = 0; i < 300 && me.Holder; i++) yield return Simulate(1 / 60f);
            Assert.Less(me.Health, 100f); Assert.Greater(Heard(Sound.Chomp, me.Eye.transform.position), .4f);
        }

        [UnityTest]
        public IEnumerator Only_one_of_them_can_have_you()
        {
            yield return Arm(0, Vector3.zero, 0, true);
            var a = Giant(Beast.Gawper, new Vector3(0, 0, 5), 180); var b = Giant(Beast.Gawper, new Vector3(0, 0, -5));
            int both = 0, held = 0;
            for (int i = 0; i < 900 && me.Alive; i++) { yield return Simulate(1 / 60f); if (a.Holding != null && b.Holding != null) both++; if (me.Holder) held++; }
            Assert.Greater(held, 30); Assert.AreEqual(0, both);
        }

        [UnityTest]
        public IEnumerator Stamps_on_whoever_is_between_its_feet([ValueSource(nameof(Giants))] Beast kind)
        {
            yield return Arm(0, Vector3.zero, 0, true);
            var t = Giant(kind, new Vector3(0, 0, -.5f));
            bool stamped = false; float began = 0, warned = 0;
            for (int i = 0; i < 900 && me.Health == 100; i++)
            {
                if (t.Doing == Titan.Act.Lift && began == 0) began = Time.time;
                if (t.Doing == Titan.Act.Stomp) { stamped = true; warned = Time.time - began; }
                yield return Simulate(1 / 60f);
                if (!stamped) me.Body.position = new Vector3(t.Position.x, me.Body.position.y, t.Position.z);
            }
            Assert.IsTrue(stamped); Assert.Less(me.Health, 100); Assert.Greater(warned, .3f, "the foot goes up first");
        }

        // It stands on the other one meanwhile. A foot held in the air must not pull the rest of it along.
        [UnityTest]
        public IEnumerator Lifting_a_foot_does_not_carry_it_off([ValueSource(nameof(Giants))] Beast kind, [Values(0f, 90f, 180f, 270f)] float where)
        {
            float h = Physique.Of(kind).Height;
            var t = Giant(kind);
            yield return Simulate(1.5f);
            prey.At = t.Position.Flat() + Quaternion.Euler(0, where, 0) * Vector3.forward * (.14f * h);
            Prey.Current = prey;
            int stamps = 0; float fastest = 0, farthest = 0, high = 0; Vector3 stood = default; var was = Titan.Act.Walk;
            yield return Simulate(9f, () =>
            {
                if (t.Doing == Titan.Act.Lift && was != Titan.Act.Lift) stood = t.Position;
                if (t.Doing == Titan.Act.Walk && was == Titan.Act.Stomp) stamps++;
                was = t.Doing;
                if (was is not (Titan.Act.Lift or Titan.Act.Stomp)) return;
                fastest = Mathf.Max(fastest, t.Core.Body.linearVelocity.Flat().magnitude);
                farthest = Mathf.Max(farthest, Maths.FlatDistance(t.Position, stood));
                high = Mathf.Max(high, Mathf.Max(t.LegOn(-1).Limb.Tip.y, t.LegOn(1).Limb.Tip.y));
            });
            Debug.Log($"{kind}, somebody at {where:0} degrees: {stamps} stamps, at most {fastest:0.0} m/s and {farthest:0.0} m, foot {high / h:0.00} of its height up");
            Assert.Greater(stamps, 1); Assert.Less(fastest, 3.5f); Assert.Less(farthest, .12f * h); Assert.Greater(high, .14f * h, "for everybody to see");
        }

        [UnityTest]
        public IEnumerator Put_off_half_way_it_does_not_stand_on_thin_air([ValueSource(nameof(Giants))] Beast kind, [Values] bool hit)
        {
            float h = Physique.Of(kind).Height;
            var t = Giant(kind);
            yield return Simulate(1.5f);
            float Up(int side) { var tip = t.LegOn(side).Limb.Tip; return (tip.y - Terra.At(tip)) / h; }
            float low = Mathf.Max(Up(-1), Up(1));
            // Right below its hip, where the foot would like to be anyway.
            prey.At = t.LegOn(1).Limb.SocketWorld.Flat();
            Prey.Current = prey;
            for (int i = 0; i < 400 && t.Doing != Titan.Act.Lift; i++) yield return Simulate(1 / 60f);
            yield return Simulate(.4f);
            int raised = Up(1) > Up(-1) ? 1 : -1;
            Assert.AreEqual(Titan.Act.Lift, t.Doing); Assert.Greater(Up(raised), low + .08f);
            if (hit) t.Stagger(.3f);
            Prey.Current = null;
            float after = -1;
            for (int i = 0; i < 360 && after < 0; i++) { yield return Simulate(1 / 60f); if (t.InControl && Up(raised) < low + .02f) after = i / 60f; }
            Debug.Log($"{kind}, {(hit ? "hit" : "nobody left to stamp on")}: down again after {after:0.0} s");
            Assert.That(after, Is.InRange(0, hit ? 5f : 2f), "the foot comes down again");
        }

        [UnityTest]
        public IEnumerator Whoever_hacks_at_its_feet_soon_has_one_over_them([Values(Beast.Gawper, Beast.Bolter, Beast.Steeplejack)] Beast kind)
        {
            float h = Physique.Of(kind).Height;
            yield return Arm(1, new Vector3(0, 0, -.22f * h));
            var t = Giant(kind);
            yield return Simulate(1f);
            Prey.Current = me;
            // The first time it takes its time. Then, when it has only just put its foot down, somebody cuts it in the leg.
            float hit = 0, up = 0; bool once = false;
            for (int i = 0; i < 700 && up == 0; i++)
            {
                if (t.Doing == Titan.Act.Stomp) once = true;
                if (once && hit == 0 && t.Doing == Titan.Act.Walk) { var low = t.LegOn(1).Limb.Lower; low.Hit(new Blow { Point = low.Centre, Direction = Vector3.forward, Damage = 5, By = Source.Sword }); hit = Time.time; }
                if (hit > 0 && t.Doing == Titan.Act.Lift) up = Time.time;
                if (i % 30 == 0) me.Heal(100);
                // They keep to its heels.
                var at = t.Position.Flat() - t.Core.transform.forward.Flat().normalized * (.22f * h); me.Body.position = new Vector3(at.x, me.Body.position.y, at.z);
                yield return Simulate(1 / 60f);
            }
            Assert.Greater(up, 0, "the foot goes up"); Assert.That(up - hit, Is.InRange(.1f, kind == Beast.Steeplejack ? 1.4f : .7f), "and soon");
        }
    }

    /// <summary>Flying at the giants, on to them and off them again.</summary>
    public class TitanFlightTests : Playground
    {
        static Titan Giant(Beast kind, Vector3 at = default, float yaw = 0) => TitanBodyTests.Giant(kind, at, yaw);

        [UnityTest]
        public IEnumerator The_hook_hauls_you_to_a_giant_and_lets_go_when_you_do([ValueSource(typeof(TitanBodyTests), nameof(TitanBodyTests.Giants))] Beast kind, [Values("chest", "hand", "shin")] string where)
        {
            yield return Arm(1, new Vector3(0, 0, -20));
            var t = Giant(kind);
            yield return Simulate(1f);
            Chunk Spot() => where switch { "chest" => t.Chest, "hand" => t.ArmOn(1).Palm, _ => t.LegOn(1).Limb.Lower };
            LookAt(Spot().Centre);
            yield return Simulate(.1f);
            Assert.IsTrue(me.Arsenal.Drum.InReach); Assert.IsFalse(me.Arsenal.Drum.Quarry, "it will not come to you");
            float from = (me.Position - Spot().Centre).magnitude, fastest = 0; var stood = t.Position;
            yield return Haul(Spot().Centre);
            Assert.IsTrue(me.Arsenal.Line.Grapple); Assert.IsTrue(me.Arsenal.Line.Hauling, "even with your feet on the ground");
            yield return Simulate(.6f, () => { LookAt(Spot().Centre); fastest = Mathf.Max(fastest, me.Velocity.magnitude); });
            Assert.Greater(fastest, 11f, "off you go"); Assert.Less((me.Position - Spot().Centre).magnitude, from - 5f);
            Assert.IsTrue(t.InControl, "it hardly notices"); Assert.Less(Maths.FlatDistance(t.Position, stood), 1.2f); Assert.Greater(t.Core.transform.up.y, .9f);
            me.Controls.CastHeld = false;
            yield return Simulate(.1f);
            Assert.IsNull(me.Arsenal.Line, "no strings attached");
        }

        [UnityTest]
        public IEnumerator One_press_yanks_you_all_the_way_up_to_it([ValueSource(typeof(TitanBodyTests), nameof(TitanBodyTests.Giants))] Beast kind)
        {
            yield return Arm(1, new Vector3(0, 0, -24f));
            var t = TitanBodyTests.Giant(kind); Prey.Current = null;
            yield return Simulate(.5f);
            LookAt(t.Chest.Centre); yield return Simulate(.05f);
            float far = (t.Chest.Centre - me.Position).magnitude, fastest = 0, took = 0, near = far;
            me.Controls.Zip = true;                     // and nothing is held down
            for (int i = 0; i < 150; i++)
            {
                yield return Simulate(1 / 60f);
                if (i == 40) me.Face(170, 20);          // looking away makes no difference
                fastest = Mathf.Max(fastest, me.Velocity.magnitude); near = Mathf.Min(near, (t.Chest.Centre - me.Position).magnitude);
                if (took == 0 && i > 5 && !me.Arsenal.Drum.Zipping && !me.Arsenal.Line) took = i / 60f;
            }
            Debug.Log($"{kind}: {far:0} m in {took:0.00} s, {fastest:0} m/s at most, got within {near:0.0} m");
            Assert.Greater(fastest, 24f); Assert.That(took, Is.InRange(.2f, 2.1f)); Assert.Less(near, 2.6f + t.Height * .15f); Assert.IsTrue(me.Alive); Assert.IsTrue(t.Alive);
            Assert.IsFalse(me.Arsenal.Drum.Zipping);
        }

        [UnityTest]
        public IEnumerator A_hook_does_not_put_it_off_what_it_is_doing()
        {
            yield return Arm(1, new Vector3(0, 0, 4.4f), 180, true);
            var t = Giant(Beast.Gawper);
            for (int i = 0; i < 400 && t.Doing != Titan.Act.Wind; i++) yield return Simulate(1 / 60f);
            Assert.AreEqual(Titan.Act.Wind, t.Doing);
            yield return Haul(t.Chest.Centre, .05f);
            Assert.That(t.Doing, Is.EqualTo(Titan.Act.Wind).Or.EqualTo(Titan.Act.Reach).Or.EqualTo(Titan.Act.Carry));
        }

        [UnityTest]
        public IEnumerator Both_its_legs_can_still_be_tied_together()
        {
            yield return Arm(1, new Vector3(0, 0, -9));
            var t = Giant(Beast.Bolter);
            yield return Simulate(1f);
            yield return Haul(t.LegOn(-1).Limb.Lower.Centre);
            LookAt(t.LegOn(1).Limb.Lower.Centre);
            me.Controls.Tie = true;
            yield return Simulate(.6f);
            Assert.AreEqual(1, Wire.All.Count); var w = Wire.All[0];
            Assert.IsFalse(w.Held); Assert.AreSame(t, w.Hook.On.Owner); Assert.AreSame(t, w.Tail.On.Owner);
        }

        [UnityTest]
        public IEnumerator Standing_on_its_shoulders_you_go_where_it_goes([Values(Beast.Gawper, Beast.Bulwark, Beast.Steeplejack)] Beast kind)
        {
            yield return Arm(1, new Vector3(0, 0, -30));
            Prey.Current = prey; prey.At = new Vector3(0, .9f, 95);
            var t = Giant(kind);
            yield return Simulate(1.5f);
            float side = t.Frame.ShoulderAt(1).x * .62f;
            var top = t.Chest.transform.TransformPoint(new Vector3(side, t.Chest.Poly.Bounds.max.y + 1.2f, 0));
            me.Body.position = top; me.Body.linearVelocity = t.Chest.Body.linearVelocity;
            yield return Simulate(.6f);
            var from = t.Position; int on = 0, n = 0;
            yield return Simulate(3f, () => { n++; if (me.Position.y > t.Height * .6f) on++; });
            Assert.Greater(Maths.FlatDistance(t.Position, from), t.Pace * 2f, "it has gone a good way");
            Assert.AreEqual(n, on, "and you with it"); Assert.Less(Maths.FlatDistance(me.Position, t.Position), t.Height * .25f);
            // And you can walk about up there.
            Assert.IsTrue(me.Gas.Left >= 1f, "with your bottles full");
        }

        /// <summary>Goes past its forearm at some speed and slashes at it on the way.</summary>
        IEnumerator Pass(Titan t, float speed, bool strong = false)
        {
            var fore = t.ArmOn(1).Limb.Lower;
            var spot = fore.Centre;
            var way = Vector3.forward;
            var line = spot + Vector3.right * 2.1f - Vector3.up * .7f;
            me.Body.useGravity = false;
            me.Body.position = line - way * (speed * .13f);
            me.Body.linearVelocity = way * speed;
            yield return Simulate(.02f);
            LookAt(spot);
            me.Controls.Fire = me.Controls.FireHeld = true;
            for (int i = 0; i < 3; i++) { LookAt(fore ? fore.Centre : spot); yield return Simulate(1 / 60f); }
            me.Controls.FireHeld = false;
            for (int i = 0; i < 8; i++) { LookAt(fore ? fore.Centre : spot); yield return Simulate(1 / 60f); }
            me.Body.useGravity = true;
        }

        [UnityTest]
        public IEnumerator Speed_puts_weight_behind_the_blade()
        {
            yield return Arm(1, new Vector3(20, 0, 0));
            var t = Giant(Beast.Gawper);
            yield return Simulate(1.5f);
            yield return Pass(t, .5f);
            Assert.Greater(t.ArmOn(1).Limb.Lower.Wear + t.ArmOn(1).Palm.Wear, 0, "that did hit it"); Assert.IsTrue(t.ArmOn(1).Holds, "a quick slash from a standstill only bites");
            Object.Destroy(t.gameObject); Creature.All.Clear();
            yield return Simulate(.1f);
            t = Giant(Beast.Gawper);
            yield return Simulate(1.5f);
            yield return Pass(t, 19f);
            Assert.IsFalse(t.ArmOn(1).Holds, "the same slash in full flight takes it off");
        }

        /// <summary>Quick slashes at the ankle of one that stands still, until the foot is off.</summary>
        IEnumerator Hack(float speed, System.Action<int> then)
        {
            yield return Arm(1, new Vector3(30, 0, 0));
            var t = Giant(Beast.Gawper);
            yield return Simulate(1.5f);
            var leg = t.LegOn(1); var low = leg.Limb.Lower; int n = 0;
            me.Body.useGravity = false;
            for (; n < 20 && leg.Able; n++)
            {
                Vector3 Ankle() => low.transform.TransformPoint(new Vector3(0, -t.Frame.Shin * .85f, 0));
                // Past it on the outside, to be right beside it by the time the blade is.
                var beside = Ankle() + Vector3.right * 1.9f; beside.y = .95f;
                me.Body.position = beside - Vector3.forward * (speed * .15f); me.Body.linearVelocity = Vector3.forward * speed;
                for (int i = 0; i < 12; i++) { LookAt(Ankle()); me.Controls.Fire = i == 0; me.Controls.FireHeld = i < 2; yield return Simulate(1 / 60f); if (speed == 0) me.Body.linearVelocity = Vector3.zero; }
                yield return Simulate(.25f, () => me.Body.linearVelocity = Vector3.zero);
            }
            me.Body.useGravity = true;
            then(n);
        }

        [UnityTest]
        public IEnumerator Standing_there_hacking_at_an_ankle_takes_a_while_and_on_the_run_it_does_not()
        {
            int still = 0, running = 0, flying = 0;
            yield return Hack(0, n => still = n); yield return Clear();
            yield return Hack(9.4f, n => running = n); yield return Clear();
            yield return Hack(20f, n => flying = n);
            Debug.Log($"{still} standing still, {running} running past, {flying} flying past");
            Assert.That(still, Is.InRange(4, 8)); Assert.That(running, Is.InRange(2, 3)); Assert.AreEqual(1, flying);
        }

        /// <summary>One quick stroke at its neck from somewhere round it, 0 degrees being straight behind. Sharp enough for the weak spot, and not for a whole neck.</summary>
        IEnumerator Stroke(Titan t, float round, float up)
        {
            var neck = t.Neck.transform; float Cost(Chunk c) => c.CutCost(c.Section(c.Centre, neck.up));
            Perks.Now.BladePower = Mathf.Sqrt(Cost(t.Nape) * Cost(t.Neck)) / (.055f * .5f);
            var way = neck.TransformDirection(Quaternion.Euler(up, round, 0) * Vector3.back); var nape = t.Nape;
            me.Body.useGravity = false; me.Body.excludeLayers = Layers.MonsterMask; var below = me.Body.position - me.Eye.transform.position;
            // Just clear of everything that sticks out on that side.
            Vector3 at = nape.Centre;
            float Out() => new[] { t.Neck, nape, t.Collar }.Where(c => c).Max(c => Vector3.Dot(c.Shell.ClosestPoint(at + way * 20f) - at, way));
            void Hang()
            {
                if (nape) at = nape.Centre;
                me.Body.position = at + way * (Out() + .5f) + below; me.Body.linearVelocity = Vector3.zero;
                LookAt(at);
            }
            yield return Simulate(.2f, Hang);
            Assert.Less((nape.Centre - me.Eye.transform.position).magnitude, 3.4f, "near enough");
            me.Controls.Fire = me.Controls.FireHeld = true; yield return Simulate(.05f, Hang);
            me.Controls.FireHeld = false; yield return Simulate(.3f, Hang);
        }

        [UnityTest]
        public IEnumerator You_have_to_get_behind_it([ValueSource(typeof(TitanBodyTests), nameof(TitanBodyTests.Giants))] Beast kind)
        {
            foreach (float round in new[] { 180f, 0f, 40f, -40f })
            {
                yield return Clear();
                yield return Arm(1, new Vector3(0, 0, -30));
                var t = Giant(kind);
                yield return Simulate(1f);
                if (t.Collar) { t.Collar.Hit(new Blow { Damage = 999, By = Source.Hammer }); yield return Simulate(.05f); }
                int lives = t.Lives;
                yield return Stroke(t, round, 0);
                if (round == 180f) { Assert.IsTrue(t.Alive, "not through its throat"); Assert.AreEqual(lives, t.Lives); Assert.Greater(t.Neck.Wear + t.Head.Wear + t.Jaw.Wear + t.Chest.Wear, 0, "that did hit it"); }
                else Assert.AreEqual(lives - 1, t.Lives, $"the same stroke from behind, {round} degrees round; worn: nape {(t.Nape ? t.Nape.Wear : -1):0.00} neck {t.Neck.Wear:0.00} head {t.Head.Wear:0.00} chest {t.Chest.Wear:0.00}");
            }
        }

        [UnityTest]
        public IEnumerator Bone_keeps_a_neck_safe_whichever_way_you_come([Values(-120f, -75f, -50f, -25f, 0f, 25f, 50f, 75f, 120f)] float round)
        {
            foreach (float up in new[] { -25f, 0f, 25f, 40f })
            {
                yield return Clear();
                yield return Arm(1, new Vector3(0, 0, -30));
                var t = Giant(Beast.Bulwark);
                yield return Simulate(1f);
                yield return Stroke(t, round, up);
                Assert.IsTrue(t.Alive, $"{up} degrees up, {t.Ended}"); Assert.IsTrue(t.Nape && t.Nape.Owner == t && t.Nape.Wear == 0, "not a scratch"); Assert.IsTrue(t.Collar && t.Collar.Owner == t);
            }
        }

        [UnityTest]
        public IEnumerator A_hammer_has_to_crack_the_bone_before_it_gets_at_the_neck([Values(1.2f, 2.2f)] float off, [Values(-30f, 0f, 30f)] float up)
        {
            yield return Arm(0, new Vector3(0, 0, -30));
            var t = Giant(Beast.Bulwark); int rang = 0;
            yield return Simulate(1f);
            me.Body.useGravity = false; me.Body.excludeLayers = Layers.MonsterMask; var below = me.Body.position - me.Eye.transform.position;
            for (int round = -120; round <= 120; round += 30)
            {
                void Hang()
                {
                    var way = t.Neck.transform.TransformDirection(Quaternion.Euler(up, round, 0) * Vector3.back); var at = t.Nape.Centre;
                    float clear = new[] { t.Neck, t.Nape, t.Collar }.Max(c => Vector3.Dot(c.Shell.ClosestPoint(at + way * 20f) - at, way));
                    me.Body.position = at + way * (clear + off) + below; me.Body.linearVelocity = Vector3.zero;
                    LookAt(at);
                }
                yield return Simulate(.15f, Hang);
                me.Controls.Fire = me.Controls.FireHeld = true; yield return Simulate(.05f, Hang);
                me.Controls.FireHeld = false; yield return Simulate(.3f, Hang);
                Assert.AreEqual(t.Nape.MaxHealth, t.Nape.Health, $"through the bone, {round} degrees round");
                if (t.Collar.Health < t.Collar.MaxHealth) { rang++; t.Collar.Health = t.Collar.MaxHealth; }
            }
            if (up >= 0) Assert.Greater(rang, 1, "blows that landed on the bone");
        }

        /// <summary>The neck is at the back, so there has to be a way of getting there. They do turn, but not as fast as somebody flies.</summary>
        [UnityTest]
        public IEnumerator Flying_round_one_you_get_to_see_its_back([Values(Beast.Gawper, Beast.Bulwark, Beast.Steeplejack)] Beast kind, [Values(-1, 1)] int way)
        {
            float far = 8f + .45f * Physique.Of(kind).Height, at = 0, took = 0; const float Speed = 18f;
            Vector3 There() => new Vector3(Mathf.Sin(at) * far, 9f, Mathf.Cos(at) * far);
            Prey.Current = prey; prey.At = There();
            var t = Giant(kind);
            yield return Simulate(1.5f);
            Assert.Less(Vector3.Angle(t.Chest.transform.forward.Flat(), (prey.At - t.Position).Flat()), 25f, "it starts out facing you");
            for (; took < 8f && Vector3.Angle(-t.Chest.transform.forward.Flat(), (prey.At - t.Position).Flat()) > 55f; took += 1 / 60f)
            {
                at += way * Speed / far / 60f; prey.At = t.Position.Flat() + There();
                yield return Simulate(1 / 60f);
            }
            Debug.Log($"{kind}: behind it after {took:0.0} s");
            Assert.Less(took, 4.6f);
        }

        [UnityTest]
        public IEnumerator Flying_into_one_does_not_hurt_it_by_itself()
        {
            yield return Arm(1, new Vector3(0, 0, -20));
            var t = Giant(Beast.Gawper);
            yield return Simulate(1f);
            float was = t.Vitality;
            for (int i = 0; i < 3; i++)
            {
                me.Body.position = t.Nape.Centre - Vector3.forward * 4f; me.Body.linearVelocity = Vector3.forward * 26f;
                yield return Simulate(.5f);
            }
            Assert.IsTrue(t.Alive); Assert.AreEqual(was, t.Vitality, .01f);
        }

        [UnityTest]
        public IEnumerator One_that_falls_on_you_does_not_bury_you([ValueSource(typeof(TitanBodyTests), nameof(TitanBodyTests.Giants))] Beast kind, [Values(-.15f, .2f, .45f)] float ahead)
        {
            yield return Arm(1, new Vector3(0, 0, Physique.Of(kind).Height * ahead));
            var t = Giant(kind);
            yield return Simulate(1.2f);
            float deepest = 1e9f;
            TitanBodyTests.Sever(t.LegOn(1).Limb.Upper); TitanBodyTests.Sever(t.LegOn(-1).Limb.Upper);
            yield return Simulate(4f, () => deepest = Mathf.Min(deepest, me.Position.y));
            Assert.Greater(deepest, .1f, "never through the ground");
            // And there is a way out: whichever way you go, or up over the back of it.
            var from = me.Position; float gone = 0;
            for (int i = 0; i < 8 && gone < 3f; i++)
            {
                me.Face(i * 45f, 0); me.Controls.Move = Vector2.up; me.Controls.Jump = true;
                yield return Simulate(.7f);
                gone = Mathf.Max(gone, (me.Position - from).magnitude);
            }
            Assert.Greater(gone, 2.9f, "and not stuck");
        }
    }
}
