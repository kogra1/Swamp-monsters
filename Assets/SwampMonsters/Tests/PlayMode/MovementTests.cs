using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace SwampMonsters.Tests
{
    /// <summary>The wire in the left hand, whatever the right hand is doing.</summary>
    public class DrumTests : Playground
    {
        [UnityTest]
        public IEnumerator Works_with_either_weapon_which_goes_on_working_too([Values(0, 1)] int weapon)
        {
            var far = Creature.Spawn<Slab>(new Vector3(0, 0, 13f)); var near = Creature.Spawn<Tick>(new Vector3(-1.4f, 0, 1.6f));
            yield return Arm(weapon, Vector3.zero);
            Assert.AreEqual(2, me.Arsenal.Rack.Length, "the wire is not one of the weapons");
            yield return Throw(far.Position);
            Assert.IsTrue(me.Arsenal.Line && me.Arsenal.Line.Hook.On && me.Arsenal.Line.Hook.On.Owner == far, "hooked"); Assert.AreEqual(weapon, me.Arsenal.Index);
            me.Controls.CastHeld = true;
            for (int i = 0; i < 3 && near && near.Alive; i++) { LookAt(near.Position); yield return Tap(); }
            Assert.IsTrue(!near || near.Vitality < near.MaxVitality, "struck while reeling");
            Assert.IsTrue(me.Arsenal.Line, "and the wire holds");
        }

        // This is what the claws on the screen go by.
        [UnityTest]
        public IEnumerator Knows_what_a_press_of_the_button_would_catch()
        {
            var slab = Creature.Spawn<Slab>(new Vector3(0, 0, 11f));
            Block(new Vector3(0, 14, 14), Vector3.one * 4); Block(new Vector3(16, 16, 10), Vector3.one * 4);
            yield return Arm(0, Vector3.zero);
            var drum = me.Arsenal.Drum;
            LookAt(new Vector3(0, 13, 12)); yield return Simulate(.05f);
            Assert.IsTrue(drum.Ready); Assert.IsFalse(drum.Quarry, "it is scenery");
            LookAt(new Vector3(-20, 20, -20)); yield return Simulate(.05f);
            Assert.IsFalse(drum.Ready, "there is nothing up there");
            LookAt(slab.Position); yield return Simulate(.05f);
            Assert.IsTrue(drum.Ready); Assert.IsTrue(drum.Quarry);
            yield return Throw(slab.Position);
            Assert.IsTrue(me.Arsenal.Line && me.Arsenal.Line.Latched); LookAt(slab.Position); yield return Simulate(.05f);
            Assert.IsFalse(drum.Ready, "now it would reel");
            drum.LetGo();
            yield return Haul(new Vector3(0, 13, 12), .3f);
            LookAt(new Vector3(15, 15, 9)); yield return Simulate(.05f);
            Assert.IsTrue(drum.Ready, "the next hook, while still on this one"); Assert.IsFalse(drum.Quarry);
        }

        [UnityTest]
        public IEnumerator A_crowd_does_not_hide_the_branch_behind_it([Values(18f, 24f, 30f)] float far)
        {
            int parts = 0;
            for (int i = 0; i < 16; i++) parts += Creature.Spawn<Tick>(new Vector3(i % 2 == 0 ? -.9f : .9f, 0, 10.5f + i / 2 * 2.4f)).GetComponentsInChildren<Chunk>().Length;
            var branch = Block(new Vector3(.8f, 2.7f, far), Vector3.one * .4f);
            yield return Arm(0, Vector3.zero);
            LookAt(new Vector3(0, 2f, far)); yield return Simulate(.05f);
            var drum = me.Arsenal.Drum;
            Assert.IsTrue(drum.InReach && drum.Beside, $"nothing in reach, with {parts} parts of monsters in front"); Assert.AreSame(branch, drum.Target.gameObject);
        }

        [UnityTest]
        public IEnumerator The_wheel_goes_back_and_forth_between_two_weapons()
        {
            yield return Arm(0, Vector3.zero);
            foreach (int now in new[] { 1, 0, 1 }) { me.Controls.Cycle = 1; yield return Simulate(.3f); Assert.AreEqual(now, me.Arsenal.Index); }
        }

        [UnityTest]
        public IEnumerator Letting_go_of_the_button_lets_go_of_scenery()
        {
            Block(new Vector3(0, 12, 14), Vector3.one * 4);
            yield return Arm(0, Vector3.zero);
            yield return Haul(new Vector3(0, 12, 12), .6f);
            Assert.IsTrue(me.Arsenal.Line.Reeling);
            var before = me.Velocity;
            Assert.Greater(before.magnitude, 9f);
            me.Controls.CastHeld = false;
            yield return Simulate(.05f);
            Assert.IsNull(me.Arsenal.Line); Assert.Greater(me.Velocity.magnitude, before.magnitude * .9f, "and keeps all its speed");
        }

        [UnityTest]
        public IEnumerator Can_be_thrown_again_the_moment_it_is_let_go()
        {
            Block(new Vector3(0, 12, 14), Vector3.one * 4); Block(new Vector3(14, 14, 14), Vector3.one * 4);
            yield return Arm(0, Vector3.zero);
            yield return Haul(new Vector3(0, 12, 12), .5f);
            me.Controls.CastHeld = false;
            yield return Simulate(1f / 60f);
            LookAt(new Vector3(13, 13, 13));
            me.Controls.Cast = me.Controls.CastHeld = true;
            float t = 0, caught = -1;
            yield return Simulate(.6f, () => { t += 1f / 60f; if (caught < 0 && me.Arsenal.Line && me.Arsenal.Line.Latched) caught = t; });
            Assert.That(caught, Is.InRange(0, .3f), "seconds to the next hook"); Assert.Greater(me.Arsenal.Line.Hook.World.x, 9f);
        }

        // Somebody flying at twenty metres a second still wants the hook to go where they are looking.
        [UnityTest]
        public IEnumerator Hits_what_you_look_at_even_at_full_speed([Values(-20f, 20f)] float speed)
        {
            Block(new Vector3(0, 9, 20), Vector3.one);
            yield return Arm(0, Vector3.zero);
            me.Body.position = new Vector3(-speed * .1f, 9, 0); me.Body.linearVelocity = new Vector3(speed, 0, 0);
            yield return Simulate(.1f);
            LookAt(new Vector3(0, 9, 19.5f));
            yield return Simulate(.02f);
            me.Controls.Cast = me.Controls.CastHeld = true;
            yield return Simulate(.4f);
            Assert.IsTrue(me.Arsenal.Line && me.Arsenal.Line.Grapple); Assert.Less((me.Arsenal.Line.Hook.World - new Vector3(0, 9, 19.5f)).magnitude, .6f);
        }

        [TestCase(1.1f, true, ExpectedResult = null)]
        [TestCase(5f, false, ExpectedResult = null)]
        [UnityTest]
        public IEnumerator Finds_a_branch_close_to_the_crosshair_and_says_so(float off, bool finds)
        {
            Block(new Vector3(0, 10, 15), new Vector3(12, .3f, .3f));
            yield return Arm(0, Vector3.zero);
            LookAt(new Vector3(0, 10 + off, 15));
            yield return Simulate(.1f);
            Assert.AreEqual(finds, me.Arsenal.Drum.InReach, "what the crosshair says");
            if (finds) Assert.Less((me.Arsenal.Drum.Goal - new Vector3(0, 10, 15)).magnitude, .5f);
            me.Controls.Cast = me.Controls.CastHeld = true;
            yield return Simulate(.5f);
            Assert.AreEqual(finds, me.Arsenal.Line && me.Arsenal.Line.Latched);
        }

        // Treetops are what you fly through. Brushing past one, you mean what is behind it.
        [TestCase(1.5f, false, ExpectedResult = null)]
        [TestCase(8f, true, ExpectedResult = null)]
        [UnityTest]
        public IEnumerator Leaves_catch_the_hook_unless_they_are_right_in_your_face(float away, bool holds)
        {
            Block(new Vector3(0, 8, 18), Vector3.one * 5);
            yield return Arm(0, Vector3.zero);
            LookAt(new Vector3(0, 8, 15.4f));
            yield return Simulate(.05f);
            Vector3 eye = me.Eye.transform.position, way = me.Aim;
            var leaves = GameObject.CreatePrimitive(PrimitiveType.Cube); leaves.layer = Layers.Leaves;
            leaves.transform.SetPositionAndRotation(eye + way * (away + .5f), Quaternion.LookRotation(way)); leaves.transform.localScale = new Vector3(6, 6, 1);
            yield return Simulate(.05f);
            Assert.IsTrue(me.Arsenal.Drum.InReach); Assert.AreEqual(holds ? away : 15.5f, (me.Arsenal.Drum.Goal - eye).magnitude, 2f, "what the crosshair is on");
            me.Controls.Cast = me.Controls.CastHeld = true;
            yield return Simulate(.25f);
            Assert.IsTrue(me.Arsenal.Line && me.Arsenal.Line.Latched);
            Assert.AreEqual(holds, Physics.CheckSphere(me.Arsenal.Line.Hook.World, .1f, Layers.LeavesMask), "caught in the leaves");
        }

        [UnityTest]
        public IEnumerator On_foot_a_second_press_reels_in_the_catch_and_in_mid_air_it_is_for_flying([Values(false, true)] bool flying)
        {
            var c = Creature.Spawn<Stilt>(new Vector3(0, 0, 9f));
            Block(new Vector3(-14, 9, 0), Vector3.one * 5);
            yield return Arm(0, Vector3.zero);
            yield return Throw(c.Position);
            Assert.IsTrue(me.Arsenal.Line && me.Arsenal.Line.Hook.On && me.Arsenal.Line.Hook.On.Owner == c, "hooked");
            if (flying) { me.Body.position += Vector3.up * 5; yield return Simulate(.1f); Assert.IsFalse(me.Grounded); }
            LookAt(new Vector3(-12, 9, 0));
            yield return Simulate(.05f);
            me.Controls.Cast = me.Controls.CastHeld = true;
            yield return Simulate(.4f);
            Assert.IsTrue(me.Arsenal.Line && me.Arsenal.Line.Latched); Assert.AreEqual(flying, me.Arsenal.Line.Grapple); Assert.IsTrue(me.Arsenal.Line.Reeling);
        }

        [UnityTest]
        public IEnumerator Something_heavy_drags_you_to_it_once_you_are_off_the_ground([Values(false, true)] bool flying)
        {
            var c = Creature.Spawn<Slab>(new Vector3(0, 0, 16f));
            yield return Arm(1, Vector3.zero);
            yield return Throw(c.Position);
            Assert.IsTrue(me.Arsenal.Line && me.Arsenal.Line.Latched, "hooked");
            if (flying) { me.Body.position += Vector3.up * 7; yield return Simulate(.1f); }
            var from = me.Position; float fastest = 0;
            me.Controls.CastHeld = true;
            yield return Simulate(.7f, () => { LookAt(c.Position); fastest = Mathf.Max(fastest, me.Velocity.magnitude); });
            Debug.Log($"{(flying ? "in the air" : "on foot")}: moved {Maths.FlatDistance(from, me.Position):0.0} m, top speed {fastest:0.0}");
            if (flying) Assert.Greater(Maths.FlatDistance(from, me.Position), 4f); else Assert.Less(Maths.FlatDistance(from, me.Position), 2f);
        }
    }

    /// <summary>What flying about on the wire is like.</summary>
    public class SwingTests : Playground
    {
        /// <summary>Puts the player in the air with this velocity.</summary>
        IEnumerator Float(Vector3 at, Vector3 velocity = default)
        {
            me.Body.position = at; me.Body.linearVelocity = velocity;
            yield return Simulate(1f / 30f);
        }

        [UnityTest]
        public IEnumerator Is_wound_in_while_you_look_at_the_hook_and_swings_when_you_look_away([Values(true, false)] bool at)
        {
            Block(new Vector3(0, 26, 12), Vector3.one * 2);
            var hook = new Vector3(0, 25, 12);
            yield return Arm(0, Vector3.zero);
            yield return Float(new Vector3(0, 13, 0));
            yield return Haul(hook, .1f);
            float before = (me.Position - hook).magnitude, longest = before;
            if (!at) me.Face(0, 50);
            yield return Simulate(.9f, () => { if (at) LookAt(hook); longest = Mathf.Max(longest, (me.Position - hook).magnitude); });
            float after = (me.Position - hook).magnitude;
            Debug.Log($"{(at ? "looking at it" : "looking away")}: {before:0.0} -> {after:0.0} m, longest {longest:0.0}, speed {me.Velocity.magnitude:0.0}");
            Assert.Less(longest, before + .8f, "the wire does not give");
            if (at) Assert.Less(after, before - 7f); else Assert.Greater(after, before - 1.5f);
            Assert.Greater(me.Velocity.magnitude, 8f);
        }

        // Falling past a hook, a real rope would jerk most of the speed out of you. This one turns it into a swing.
        [UnityTest]
        public IEnumerator A_fall_caught_by_the_wire_becomes_a_swing()
        {
            Block(new Vector3(0, 41, 11), Vector3.one * 2);
            yield return Arm(0, Vector3.zero);
            yield return Float(new Vector3(0, 32, 0), Vector3.down * 16);
            LookAt(new Vector3(0, 40, 11));
            me.Controls.Cast = me.Controls.CastHeld = true;
            yield return Simulate(.2f);
            Assert.IsTrue(me.Arsenal.Line && me.Arsenal.Line.Latched);
            me.Face(0, 60);
            // What is left of the energy, heights and all. A real rope would leave half of it at this angle.
            float before = me.Velocity.sqrMagnitude * .5f, high = me.Position.y, speed = me.Velocity.magnitude;
            yield return Simulate(.25f);
            float kept = (me.Velocity.sqrMagnitude * .5f + 16f * (me.Position.y - high)) / before;
            Debug.Log($"{speed:0.0} m/s caught, {me.Velocity.magnitude:0.0} a moment later, {me.Velocity.z:0.0} of it forwards: {kept:P0} of the energy is left");
            Assert.That(kept, Is.InRange(.7f, 1.15f)); Assert.Greater(me.Velocity.z, 8f);
        }

        // Back and forth like a pendulum, with nobody pushing. A swing that dies away has to be paid for with gas every time.
        [UnityTest]
        public IEnumerator A_swing_comes_up_nearly_as_high_as_it_started()
        {
            Block(new Vector3(0, 41, 0), Vector3.one * 2);
            yield return Arm(0, Vector3.zero);
            yield return Float(new Vector3(0, 32, -14));
            yield return Haul(new Vector3(0, 40, 0));
            float t = 0, far = -99, high = 0, low = 99, start = me.Position.y;
            yield return Simulate(3.2f, () =>
            {
                me.Face(180, 60);
                low = Mathf.Min(low, me.Position.y); t += 1f / 60f;
                if (me.Position.z > far) { far = me.Position.z; high = me.Position.y; }
            });
            Debug.Log($"from {start:0.0} down to {low:0.0} and up to {high:0.0} m, {far:0.0} m past the middle");
            Assert.Greater(far, 9f); Assert.Greater(high - low, (start - low) * .8f); Assert.Less(high, start + 1.5f, "but nothing comes from nothing");
        }

        [UnityTest]
        public IEnumerator A_swing_does_not_drag_you_through_the_mud()
        {
            Block(new Vector3(0, 13, 16), Vector3.one * 2);
            yield return Arm(0, Vector3.zero);
            yield return Float(new Vector3(0, 11, 0), Vector3.forward * 8);
            yield return Haul(new Vector3(0, 12.4f, 15));
            float low = 99, fast = 0; int down = 0;
            yield return Simulate(1.6f, () => { me.Face(0, 75); low = Mathf.Min(low, me.Position.y - .9f); fast = Mathf.Max(fast, me.Velocity.z); if (me.Grounded) down++; });
            Debug.Log($"feet came down to {low:0.0} m, going {fast:0.0} m/s");
            Assert.AreEqual(0, down, "steps on the ground"); Assert.Greater(low, .2f); Assert.Greater(fast, 10f);
        }

        [UnityTest]
        public IEnumerator Goes_round_a_post_it_swings_into()
        {
            Block(new Vector3(0, 26, 20), Vector3.one * 2);
            Block(new Vector3(0, 15, 10), new Vector3(1, 30, 1));
            yield return Arm(0, Vector3.zero);
            yield return Float(new Vector3(-7, 20, 0), Vector3.right * 15);
            yield return Haul(new Vector3(0, 25, 19));
            Assert.Less((me.Arsenal.Line.Bend - me.Arsenal.Line.Hook.World).magnitude, .1f, "straight, to begin with");
            float bent = 0, across = -99;
            yield return Simulate(.9f, () => { me.Face(120, 60); across = Mathf.Max(across, me.Position.x); if (me.Arsenal.Line) bent = Mathf.Max(bent, (me.Arsenal.Line.Bend - me.Arsenal.Line.Hook.World).magnitude); });
            Debug.Log($"got to {across:0.0} m past the post, the wire turns {bent:0.0} m from the hook");
            Assert.Greater(across, 2f); Assert.That(bent, Is.InRange(7f, 14f), "at the post");
        }

        [UnityTest]
        public IEnumerator Space_jumps_off_the_wire()
        {
            Block(new Vector3(0, 16, 16), Vector3.one * 4);
            yield return Arm(0, Vector3.zero);
            yield return Haul(new Vector3(0, 16, 14), .5f);
            float up = me.Velocity.y;
            me.Controls.Jump = true;
            yield return Simulate(.06f);
            Assert.IsNull(me.Arsenal.Line, "let go, although the button is still down"); Assert.Greater(me.Velocity.y, up + 4f);
            yield return Simulate(.4f);
            Assert.IsNull(me.Arsenal.Line, "and stays that way until it is pressed again");
        }

        [UnityTest]
        public IEnumerator Hauled_to_the_rim_of_a_ledge_you_end_up_on_it([Values(-6f, 0f, 6f)] float side)
        {
            Block(new Vector3(0, 4, 14), new Vector3(8, 8, 8));
            yield return Arm(0, new Vector3(side, 0, 0));
            LookAt(new Vector3(0, 7.8f, 10));
            yield return Simulate(.05f);
            me.Controls.Cast = me.Controls.CastHeld = true;
            me.Controls.Move = Vector2.up;
            yield return Simulate(2.5f, () => { if (me.Arsenal.Line) LookAt(new Vector3(0, 7.8f, 10)); if (me.Position.y > 8.6f) me.Controls.Move = Vector2.zero; });
            Debug.Log($"ended at {me.Position}");
            Assert.Greater(me.Position.y, 8.5f, "on top"); Assert.IsTrue(me.Grounded);
        }

        // Eaves, platforms, ledges on a wall: most of what there is to hook sticks out over nothing. Keep the button down and you
        // are to stand on it, and not to hang underneath, whatever else you press.
        [UnityTest]
        public IEnumerator Hauled_to_a_ledge_that_sticks_out_you_end_up_on_it([Values(false, true)] bool pressing, [Values(6f, 13f)] float far, [Values("face", "underside")] string part)
        {
            const float High = 14f, Front = 14f;
            Block(new Vector3(0, 15, Front + 3.45f), new Vector3(12, 30, 4)); Block(new Vector3(0, High - .3f, Front + .8f), new Vector3(12, .6f, 1.6f));
            yield return Arm(0, new Vector3(1.5f, 0, Front - far));
            yield return Onto(part == "face" ? new Vector3(0, High - .25f, Front) : new Vector3(0, High - .6f, Front + .7f), High, pressing);
        }

        [UnityTest]
        public IEnumerator Hauled_to_a_platform_you_end_up_on_it([Values(false, true)] bool pressing, [Values(5f, 9f, 15f)] float far, [Values(-3f, 1.2f)] float side)
        {
            const float High = 9f, Front = 16f;
            Block(new Vector3(0, High - .15f, Front + 2), new Vector3(4, .3f, 4));
            yield return Arm(0, new Vector3(side, 0, Front - far));
            yield return Onto(new Vector3(.4f, High - .1f, Front), High, pressing);
        }

        // Up a wall with one ledge above the other, the lower one sticking out a little further.
        [UnityTest]
        public IEnumerator A_ledge_you_brush_on_the_way_up_does_not_cost_you_the_wire([Values(false, true)] bool pressing, [Values(2.2f, 3f, 5f, 8f)] float far)
        {
            Block(new Vector3(0, 20, 16), new Vector3(16, 40, 4)); Block(new Vector3(0, 8.7f, 13.2f), new Vector3(16, .6f, 1.6f)); Block(new Vector3(0, 20.7f, 13.4f), new Vector3(16, .6f, 1.2f));
            yield return Arm(0, new Vector3(.8f, 0, 12.4f - far));
            yield return Onto(new Vector3(0, 20.75f, 12.8f), 21, pressing);
        }

        /// <summary>Hooks something and keeps the button down until standing, but no longer than it should take.</summary>
        IEnumerator Onto(Vector3 hook, float high, bool pressing)
        {
            LookAt(hook);
            yield return Simulate(.05f);
            me.Controls.Cast = me.Controls.CastHeld = true;
            if (pressing) me.Controls.Move = Vector2.up;
            float took = 0; var caught = Vector3.zero;
            bool On() => me.Grounded && me.Position.y > high + .6f;
            for (; took < 2.6f && !On(); took += 1f / 60f) { yield return Simulate(1f / 60f); if (me.Arsenal.Line && me.Arsenal.Line.Latched) caught = me.Arsenal.Line.Hook.World; }
            Debug.Log($"{took:0.00} s, now at {me.Position}, hooked at {caught}");
            Assert.Less((caught - hook).magnitude, .4f, "hooked where it was meant to"); Assert.IsTrue(On(), $"on top, and not at {me.Position}");
            me.Controls.Move = Vector2.zero;
            yield return Simulate(.4f);
            Assert.IsTrue(On(), $"and still there, and not at {me.Position}");
        }

        // Past the corner of a roof with your eyes on something else, and the wire in it only to go round.
        [UnityTest]
        public IEnumerator But_swinging_past_an_edge_you_swing_past_it()
        {
            Block(new Vector3(0, 19.85f, 12), new Vector3(6, .3f, 4));
            yield return Arm(0, Vector3.zero);
            yield return Float(new Vector3(-4.5f, 18.4f, 8.6f), Vector3.right * 15);
            yield return Haul(new Vector3(0, 19.85f, 10));
            float near = 99, slow = 99;
            yield return Simulate(.5f, () => { me.Face(120, 40); near = Mathf.Min(near, (me.Position - new Vector3(0, 19.85f, 10)).magnitude); slow = Mathf.Min(slow, me.Velocity.magnitude); });
            Debug.Log($"{near:0.0} m from it, never slower than {slow:0.0} m/s, now at {me.Position}");
            Assert.Less(near, 2.6f, "close by"); Assert.Greater(slow, 9f); Assert.Less(me.Position.y, 19.9f, "not on top of it");
        }

        [UnityTest]
        public IEnumerator Nobody_is_put_where_there_is_no_room_to_stand()
        {
            Block(new Vector3(0, 8.85f, 14), new Vector3(4, .3f, 4)); Block(new Vector3(0, 13.25f, 14), new Vector3(4, 6, 4));     // 1.25 m between the two
            yield return Arm(0, new Vector3(0, 0, 3));
            yield return Haul(new Vector3(.4f, 8.9f, 12), 1.8f, () => me.Controls.Move = Vector2.up);
            Debug.Log($"at {me.Position}");
            Assert.Less(me.Position.y, 9.2f, "still below"); Assert.IsTrue(me.Arsenal.Line && me.Arsenal.Line.Latched, "and still on the wire");
            Assert.IsFalse(Physics.CheckCapsule(me.Position + Vector3.up * .5f, me.Position - Vector3.up * .5f, .3f, Layers.WorldMask, QueryTriggerInteraction.Ignore), $"stuck in something at {me.Position}");
            Assert.Less(me.Velocity.magnitude, 12f, "not thrown about either");
        }

        [UnityTest]
        public IEnumerator Climbs_onto_what_is_chest_high_but_not_up_a_wall([Values(1.7f, 2.4f, 4f)] float high)
        {
            Block(new Vector3(0, high * .5f, 4), new Vector3(6, high, 4));
            yield return Arm(0, Vector3.zero);
            me.Face(0, 0);
            me.Controls.Move = Vector2.up;
            yield return Simulate(.25f);
            me.Controls.Jump = true;
            yield return Simulate(1f, () => { if (me.Position.y > high + .8f) me.Controls.Move = Vector2.zero; });
            Assert.AreEqual(high < 3, me.Position.y > high + .8f, $"at {me.Position} beside something {high} m high");
        }

        [UnityTest]
        public IEnumerator Landing_at_speed_you_slide_on_if_you_keep_going_and_stop_if_you_do_not([Values(true, false)] bool going)
        {
            yield return Arm(0, Vector3.zero);
            me.Face(0, 0);
            if (going) me.Controls.Move = Vector2.up;
            yield return Float(new Vector3(0, 1.6f, 0), new Vector3(0, -2, 20));
            for (int i = 0; i < 60 && !me.Grounded; i++) yield return Simulate(1f / 60f);
            yield return Simulate(.25f);
            if (going) Assert.Greater(me.FlatSpeed, 13f); else Assert.Less(me.FlatSpeed, 4f);
        }

        [UnityTest]
        public IEnumerator A_dash_in_flight_changes_your_course_and_not_your_speed()
        {
            yield return Arm(0, Vector3.zero);
            me.Face(0, 0);
            yield return Float(new Vector3(0, 12, 0), new Vector3(0, 4, 22));
            me.Controls.Move = Vector2.right; me.Controls.Dash = true;
            yield return Simulate(.25f);
            Assert.Greater(me.FlatSpeed, 20f); Assert.Greater(me.Velocity.x, 15f);
        }
    }

    /// <summary>The bottles on the hips.</summary>
    public class BoostTests : Playground
    {
        IEnumerator Lift(float height)
        {
            me.Body.position = new Vector3(0, height, 0); me.Body.linearVelocity = Vector3.zero;
            yield return Simulate(1f / 30f);
            Assert.IsFalse(me.Grounded);
        }

        [UnityTest]
        public IEnumerator Pushes_you_where_you_look_until_it_runs_out_and_fills_up_on_the_ground()
        {
            yield return Arm(0, Vector3.zero);
            yield return Lift(60);
            me.Face(0, 0);
            me.Controls.Sprint = true;
            yield return Simulate(.5f);
            Assert.Greater(me.Velocity.z, 14f); Assert.IsTrue(me.Gas.Burning);
            yield return Simulate(1.6f);
            Assert.AreEqual(0, me.Gas.Left, .01f); Assert.IsFalse(me.Gas.Burning);
            me.Controls.Sprint = false;
            yield return Simulate(.6f);
            Assert.IsFalse(me.Grounded); Assert.AreEqual(0, me.Gas.Left, .01f, "nothing comes back in the air");
            for (int i = 0; i < 400 && !me.Grounded; i++) yield return Simulate(1f / 60f);
            yield return Simulate(1.3f);
            Assert.AreEqual(1, me.Gas.Left, .01f);
        }

        [UnityTest]
        public IEnumerator Every_burst_begins_with_a_kick()
        {
            yield return Arm(0, Vector3.zero);
            yield return Lift(40);
            me.Face(0, 0);
            me.Controls.Sprint = true;
            yield return Simulate(.05f);
            float first = me.Velocity.z;
            yield return Simulate(.05f);
            Debug.Log($"{first:0.0} m/s after three steps, {me.Velocity.z:0.0} after three more");
            Assert.Greater(first, 2.5f * (me.Velocity.z - first));
        }

        [UnityTest]
        public IEnumerator Goes_the_way_the_keys_say([Values(-1, 0, 1)] int sideways, [Values(-1, 1)] int ahead)
        {
            yield return Arm(0, Vector3.zero);
            yield return Lift(40);
            me.Face(90, -30);                            // facing +X and somewhat up
            me.Controls.Move = new Vector2(sideways, ahead).normalized; me.Controls.Sprint = true;
            yield return Simulate(.4f);
            // Steering alone would get to 9 m/s and would do nothing about falling.
            Assert.Greater(new Vector2(me.Velocity.x, me.Velocity.z).magnitude, 11f);
            Assert.AreEqual(ahead, Mathf.Sign(me.Velocity.x)); Assert.Greater(Mathf.Abs(me.Velocity.x), 6f);
            if (sideways != 0) { Assert.AreEqual(-sideways, Mathf.Sign(me.Velocity.z)); Assert.Greater(Mathf.Abs(me.Velocity.z), 6f); }
            else Assert.Less(Mathf.Abs(me.Velocity.z), 1f);
            if (ahead > 0) Assert.Greater(me.Velocity.y, 0, "up where you look"); else Assert.That(me.Velocity.y, Is.InRange(-4f, 0f), "but not down when you back off");
        }

        [UnityTest]
        public IEnumerator There_is_a_limit_to_how_fast_it_gets_you()
        {
            yield return Arm(0, Vector3.zero);
            Perks.Now.GasTank = 5;
            yield return Lift(150);
            me.Face(0, -25);
            me.Controls.Sprint = true;
            float fastest = 0;
            yield return Simulate(4f, () => fastest = Mathf.Max(fastest, me.Velocity.magnitude));
            Assert.That(fastest, Is.InRange(22f, 33f));
        }

        // Sprinting and jumping is not flying, and should not cost anything.
        [UnityTest]
        public IEnumerator A_jump_out_of_a_sprint_burns_nothing_but_the_wire_lights_it()
        {
            Block(new Vector3(0, 14, 26), Vector3.one * 4);
            yield return Arm(0, Vector3.zero);
            me.Controls.Move = Vector2.up; me.Controls.Sprint = true;
            yield return Simulate(.4f);
            me.Controls.Jump = true;
            float least = 1;
            yield return Simulate(.4f, () => least = Mathf.Min(least, me.Gas.Left));
            Assert.IsFalse(me.Grounded); Assert.AreEqual(1, least, .001f, "in the jump");
            yield return Simulate(.6f);
            yield return Haul(new Vector3(0, 14, 24), .4f);
            Assert.IsFalse(me.Grounded); Assert.Less(me.Gas.Left, .9f, "on the wire");
        }

        [UnityTest]
        public IEnumerator On_the_wire_it_makes_you_faster([Values(false, true)] bool gas)
        {
            Block(new Vector3(0, 22, 20), Vector3.one * 4);
            yield return Arm(0, Vector3.zero);
            me.Controls.Sprint = gas;
            float fastest = 0;
            yield return Haul(new Vector3(0, 21, 18), .8f, () => fastest = Mathf.Max(fastest, me.Velocity.magnitude));
            Debug.Log($"{(gas ? "with" : "without")} gas: {fastest:0.0} m/s");
            if (gas) Assert.Greater(fastest, 20f); else Assert.That(fastest, Is.InRange(13f, 19f));
        }
    }
}
