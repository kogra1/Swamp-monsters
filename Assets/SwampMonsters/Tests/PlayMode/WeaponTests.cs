using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace SwampMonsters.Tests
{
    /// <summary>Plays with the real player and real weapons, pressing buttons through <see cref="Controls"/>.</summary>
    public abstract class Playground : Arena
    {
        protected Player me;

        /// <param name="hunted">Whether monsters go for the player. Off by default, so targets stay where they were put.</param>
        protected IEnumerator Arm(int weapon, Vector3 at, float yaw = 0, bool hunted = false)
        {
            Perks.Reset();
            Feel.Ensure();
            me = Player.Create(at, yaw);
            me.Controls.Scripted = true;
            me.Active = true;
            if (!hunted) Prey.Current = null;
            yield return Simulate(.4f);
            if (weapon != 0) { me.Controls.Pick = weapon; yield return Simulate(.4f); }
            Assert.AreEqual(weapon, me.Arsenal.Index);
        }

        protected void LookAt(Vector3 p)
        {
            var d = p - me.Eye.transform.position;
            me.Face(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -Mathf.Atan2(d.y, d.Flat().magnitude) * Mathf.Rad2Deg);
        }

        protected IEnumerator Tap()
        {
            me.Controls.Fire = me.Controls.FireHeld = true;
            yield return Simulate(.05f);
            me.Controls.FireHeld = false;
            yield return Simulate(.35f);
        }

        /// <summary>Taps the wire button at something. What bites stays on the hook, unless it is scenery.</summary>
        protected IEnumerator Throw(Vector3 at) { LookAt(at); yield return Simulate(.05f); me.Controls.Cast = true; yield return Simulate(.75f); }

        /// <summary>Presses the wire button at something and keeps it down until the hook bites, and a little longer if asked.</summary>
        protected IEnumerator Haul(Vector3 at, float seconds = 0, System.Action each = null)
        {
            LookAt(at);
            yield return Simulate(.05f);
            me.Controls.Cast = me.Controls.CastHeld = true;
            for (int i = 0; i < 40 && !(me.Arsenal.Line && me.Arsenal.Line.Latched); i++) yield return Simulate(1f / 60f, each);
            Assert.IsTrue(me.Arsenal.Line && me.Arsenal.Line.Latched, "hooked");
            if (seconds > 0) yield return Simulate(seconds, each);
        }

        protected static GameObject Block(Vector3 at, Vector3 size)
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
            b.transform.position = at; b.transform.localScale = size;
            return b;
        }

        protected IEnumerator Hold(float seconds, System.Action each = null)
        {
            me.Controls.Fire = me.Controls.FireHeld = true;
            yield return Simulate(seconds, each);
            me.Controls.FireHeld = false;
            yield return Simulate(.35f);
        }
    }

    public class PlayerTests : Playground
    {
        [UnityTest]
        public IEnumerator Walks_sprints_jumps_and_dashes()
        {
            yield return Arm(0, Vector3.zero);
            Assert.IsTrue(me.Grounded);
            me.Controls.Move = Vector2.up;
            yield return Simulate(1f);
            Assert.AreEqual(6.4f, me.FlatSpeed, .4f);
            me.Controls.Sprint = true;
            yield return Simulate(.6f);
            Assert.AreEqual(9.4f, me.FlatSpeed, .5f);
            me.Controls.Move = Vector2.zero;
            yield return Simulate(.5f);
            Assert.Less(me.FlatSpeed, .3f, "stops when you let go");
            float floor = me.Position.y, top = 0;
            me.Controls.Jump = true;
            yield return Simulate(1.2f, () => top = Mathf.Max(top, me.Position.y - floor));
            Assert.That(top, Is.InRange(1f, 2f)); Assert.IsTrue(me.Grounded);
            var from = me.Position;
            me.Controls.Move = Vector2.right; me.Controls.Dash = true;
            yield return Simulate(.2f);
            Assert.Greater(me.Position.x - from.x, 2f);
        }

        [UnityTest]
        public IEnumerator Falling_out_of_the_world_puts_you_back()
        {
            yield return Arm(0, Vector3.zero);
            me.Body.position = new Vector3(300, -20, 0);
            yield return Simulate(1.5f);
            Assert.Greater(me.Position.y, -.5f); Assert.Less(me.Position.magnitude, 20f);
        }

        [UnityTest]
        public IEnumerator Takes_damage_with_a_moment_of_grace_and_dies_once()
        {
            yield return Arm(0, Vector3.zero);
            int deaths = 0; me.Died += _ => deaths++;
            me.Hurt(30, Vector3.zero, "TEST"); me.Hurt(30, Vector3.zero, "TEST");
            Assert.AreEqual(70, me.Health, .01f, "the second blow in the same instant is ignored");
            yield return Simulate(.6f);
            me.Hurt(500, Vector3.zero, "TEST"); me.Hurt(500, Vector3.zero, "TEST");
            yield return Simulate(.6f);
            Assert.IsFalse(me.Alive); Assert.AreEqual(1, deaths);
        }
    }

    public class HammerTests : Playground
    {
        [UnityTest]
        public IEnumerator Tap_sends_a_tick_flying()
        {
            var t = Creature.Spawn<Tick>(new Vector3(0, 0, 2f));
            yield return Arm(0, Vector3.zero);
            LookAt(t.Position);
            float top = 0;
            var body = t.Core;
            me.Controls.Fire = me.Controls.FireHeld = true;
            yield return Simulate(.05f);
            me.Controls.FireHeld = false;
            yield return Simulate(.9f, () => { if (body) top = Mathf.Max(top, body.Body.linearVelocity.magnitude); });
            Debug.Log($"tick: top speed {top:0.0}, ended {(body ? body.Centre.ToString("0.0") : "gone")}, alive {t && t.Alive}");
            Assert.Greater(top, 12f);
            Assert.Less(t ? t.Vitality : 0, 14f);
        }

        [UnityTest]
        public IEnumerator Slam_knocks_down_everything_near_it()
        {
            var near = Creature.Spawn<Tick>(new Vector3(2.4f, 0, 3f)); var far = Creature.Spawn<Tick>(new Vector3(0, 0, 14f)); var stilt = Creature.Spawn<Stilt>(new Vector3(-2.6f, 0, 3.4f));
            yield return Arm(0, Vector3.zero);
            LookAt(new Vector3(0, 0, 2f));
            float before = stilt.Vitality, stunned = 0;
            yield return Hold(1f, () => { });
            stunned = Mathf.Max(stilt.Stunned, stunned);
            Debug.Log($"stilt stunned {stunned:0.00} vitality {stilt.Vitality:0}/{before:0}; near tick {(near ? near.Vitality : 0):0}; far tick {far.Vitality:0}");
            Assert.Greater(stunned, .2f); Assert.Less(stilt.Vitality, before);
            Assert.IsTrue(!near || near.Vitality < near.MaxVitality);
            Assert.AreEqual(far.MaxVitality, far.Vitality, "out of range");
        }

        [UnityTest]
        public IEnumerator Slam_shatters_a_plate()
        {
            var stone = Substance.Shell(Color.gray);
            var c = Chunk.Spawn(new Mold(Hull.FromPoints(Shapes.Box(new Vector3(.9f, .3f, .9f)), Paint.Plain(Color.gray)), stone.Inside), new Vector3(0, .2f, 1.8f), Quaternion.identity, stone, Role.Plate, null, 60f);
            yield return Arm(0, Vector3.zero);
            LookAt(c.Centre);
            yield return Hold(1f);
            Assert.IsTrue(c == null); Assert.GreaterOrEqual(Scraps.Count, 3);
        }
    }

    public class SwordTests : Playground
    {
        Chunk Pole(Vector3 at, float width, Substance s = null, bool rooted = true)
        {
            s ??= Substance.Flesh(Color.red, Color.red, Color.white);
            var c = Chunk.Spawn(new Mold(Hull.FromPoints(Shapes.Box(new Vector3(width, 2.4f, width)), Paint.Plain(Color.red)), s.Inside), at + Vector3.up * 1.2f, Quaternion.identity, s, Role.Prop, null, 1000f);
            c.Rooted = new Vector3(0, -1f, 0); c.Body.isKinematic = true;
            return c;
        }

        [UnityTest]
        public IEnumerator Tap_cuts_a_thin_pole_and_only_notches_a_thick_one()
        {
            var thin = Pole(new Vector3(0, 0, 2f), .15f); var thick = Pole(new Vector3(20, 0, 2f), .5f);
            float whole = thin.Poly.Volume, fat = thick.Poly.Volume;
            yield return Arm(1, Vector3.zero);
            LookAt(new Vector3(0, 1.3f, 2f));
            yield return Tap();
            Assert.Less(thin.Poly.Volume, whole * .8f);
            me.Body.position = new Vector3(20, me.Position.y, 0);
            yield return Simulate(.2f);
            LookAt(new Vector3(20, 1.3f, 2f));
            yield return Tap();
            Assert.AreEqual(fat, thick.Poly.Volume, 1e-4f); Assert.Greater(thick.Wear, 0);
        }

        // The reticle is forgiving: it finds what is within a hand's breadth of the crosshair. So the blade has to be as well.
        [UnityTest]
        public IEnumerator Cuts_what_the_reticle_says_it_will_even_just_past_the_end_of_it([Values(false, true)] bool aimed)
        {
            var c = Pole(new Vector3(0, 0, 2f), .15f); float whole = c.Poly.Volume;
            yield return Arm(1, Vector3.zero);
            LookAt(new Vector3(0, 2.46f, 1.93f));
            yield return Simulate(.3f);
            Assert.AreEqual(Sword.Look.Cuts, me.Arsenal.Sword.Sight, "the reticle promises a cut");
            if (aimed) yield return Hold(.5f); else yield return Tap();
            Assert.Less(c.Poly.Volume, whole * .9999f);
        }

        [UnityTest]
        public IEnumerator Holding_slows_time_and_the_released_cut_goes_deeper()
        {
            var c = Pole(new Vector3(0, 0, 2.2f), .36f); float whole = c.Poly.Volume, slowest = 1;
            yield return Arm(1, Vector3.zero);
            LookAt(new Vector3(0, 1.3f, 2.2f));
            yield return Hold(.7f, () => slowest = Mathf.Min(slowest, Time.timeScale));
            Assert.Less(slowest, .4f); Assert.Less(c.Poly.Volume, whole * .8f);
            yield return Simulate(.5f);
            Assert.AreEqual(1f, Time.timeScale, .01f, "time returns to normal"); Assert.Less(me.Arsenal.Sword.Meter, 1f);
        }

        [UnityTest]
        public IEnumerator Aimed_cut_finds_the_thin_way_through_a_leg([Values(1, 2, 3)] int seed)
        {
            Random.InitState(seed);
            var s = Creature.Spawn<Stilt>(new Vector3(0, 0, 3.4f));
            yield return Arm(1, Vector3.zero);
            var shin = s.Parts.Where(p => p.Role == Role.Limb && p.Poly.Bounds.size.y > 2.4f).OrderBy(p => (p.Centre - me.Position).magnitude).First();
            float whole = shin.Poly.Volume;
            yield return Hold(.5f, () => { if (shin) LookAt(shin.transform.TransformPoint(0, -.9f, 0)); });
            Debug.Log($"shin {whole:0.0000} -> {shin.Poly.Volume:0.0000}, angle {me.Arsenal.Sword.Angle:0}, wear {shin.Wear:0.00}, vitality {s.Vitality}");
            Assert.Less(shin.Poly.Volume, whole * .9f);
        }

        /// <summary>Everything outlined in green, corner by corner, going by what is drawn on the screen.</summary>
        List<List<Vector3>> Outlines()
        {
            var mesh = me.Arsenal.Guide.GetComponent<MeshFilter>().sharedMesh;
            var at = mesh.vertices; var color = mesh.colors32;
            var all = new List<List<Vector3>>(); var end = Vector3.positiveInfinity;
            // Every line has two corners where it starts and two where it ends. An outline is lines that follow on from each other.
            for (int i = 0; i + 3 < at.Length; i += 4)
            {
                if (!color[i].Equals(new Color32(150, 255, 160, 255))) continue;
                var start = (at[i] + at[i + 1]) * .5f;
                if (!((start - end).sqrMagnitude < 1e-7f)) all.Add(new List<Vector3>());
                all[^1].Add(start);
                end = (at[i + 2] + at[i + 3]) * .5f;
            }
            return all;
        }

        /// <summary>The parts with an outline on them. An outline is on the part whose skin it fits best.</summary>
        List<Chunk> Green(IEnumerable<Chunk> among)
        {
            float Off(Chunk c, Vector3 p) { p = c.transform.InverseTransformPoint(p); return Mathf.Abs(Enumerable.Range(0, c.Poly.Faces.Length).Max(f => Vector3.Dot(c.Poly.FaceNormal(f), p - c.Poly.FaceCentre(f)))); }
            return Outlines().Select(o => among.Where(c => c).OrderBy(c => o.Max(p => Off(c, p))).First()).Distinct().ToList();
        }

        // Otherwise the way to a high score is to stand over the leftovers and keep chopping.
        [UnityTest]
        public IEnumerator Several_parts_in_one_swing_pay_only_if_they_were_alive([Values(true, false)] bool alive)
        {
            int swings = 0, points = 0, most = 0; float meter = 0; bool cut = false;
            void Count(string name, int worth) { points += worth; most = Mathf.Max(most, worth); }
            void Split(Chunk kept, Chunk severed, Vector3 n, float d, bool above) => cut = true;
            for (int i = 0; i < 6; i++)
            {
                Random.InitState(i);
                var s = Creature.Spawn<Stilt>(new Vector3(0, 0, 2.6f));
                yield return Arm(1, Vector3.zero);
                if (alive) s.Stagger(9f); else s.Die(Source.Impact);
                yield return Simulate(1.5f);
                Tricks.Called += Count; Chunk.WasSplit += Split;
                for (int k = 0; k < 6; k++)
                {
                    var near = Object.FindObjectsByType<Chunk>(FindObjectsSortMode.None).Where(p => p.Health > 0 && !p.Made.Hard && (bool)p.Owner == alive).OrderBy(p => (p.Centre - me.Eye.transform.position).magnitude).FirstOrDefault();
                    if (!near) break;
                    LookAt(near.Centre); yield return Simulate(.1f);
                    cut = false; me.Arsenal.Sword.Meter = 0;
                    yield return Tap();
                    if (cut) { swings++; meter = Mathf.Max(meter, me.Arsenal.Sword.Meter); }
                }
                Tricks.Called -= Count; Chunk.WasSplit -= Split;
                Object.Destroy(me.gameObject); if (s) Object.Destroy(s.gameObject);
                foreach (var p in Object.FindObjectsByType<Chunk>(FindObjectsSortMode.None)) Object.Destroy(p.gameObject);
                Creature.All.Clear(); yield return null;
            }
            Debug.Log($"{(alive ? "alive" : "dead")}: {swings} swings went through something, {points} points, {most} at most, meter {meter:0.00}");
            Assert.Greater(swings, 5); Assert.Less(most, 300, "one lucky swing should not be worth a whole wave");
            if (alive) Assert.Greater(points, 0); else Assert.AreEqual(0, points);
            if (alive) Assert.Greater(meter, .1f); else Assert.Less(meter, .1f, "nor does it buy slow time");
        }

        // Time is slow while aiming but not after letting go, and nothing waits for the blade to arrive.
        [UnityTest]
        public IEnumerator Cuts_where_the_outline_was_even_if_it_has_moved_on()
        {
            var pole = Pole(new Vector3(0, .9f, 2f), .15f); pole.Rooted = null; float whole = pole.Poly.Volume;
            yield return Arm(1, Vector3.zero);
            void Fall() => pole.Body.position += Vector3.down * (6f * Time.deltaTime);
            me.Controls.Fire = me.Controls.FireHeld = true;
            yield return Simulate(.5f, () => { Fall(); LookAt(pole.transform.TransformPoint(0, 1.05f, 0)); });
            Assert.IsNotEmpty(Outlines()); float outlined = pole.transform.InverseTransformPoint(Outlines()[0][0]).y;
            me.Controls.FireHeld = false;
            yield return Simulate(.35f, Fall);
            Assert.Less(pole.Poly.Volume, whole * .99f, "the blade went over the top of it");
            Assert.AreEqual(outlined, pole.Poly.Bounds.max.y, .01f);
        }

        [UnityTest]
        public IEnumerator Everything_outlined_in_green_comes_off_a_monster_on_the_move()
        {
            int outlined = 0; var missed = new List<string>();
            for (int i = 0; i < 12; i++)
            {
                Random.InitState(i);
                var s = Creature.Spawn<Stilt>(new Vector3(0, 0, 6f), i * 30f);
                yield return Arm(1, Vector3.zero, 0, true);
                me.MaxHealth = 9999; me.Heal(9999);
                yield return Simulate(1.2f + i * .1f, () => LookAt(s.Position));
                var leg = s.Parts.Where(p => p.Role == Role.Limb && p.Poly.Bounds.size.y > 2f).OrderBy(p => (p.Centre - me.Position).magnitude).First();
                me.Controls.Fire = me.Controls.FireHeld = true;
                yield return Simulate(.6f, () => { if (leg) LookAt(leg.transform.TransformPoint(0, i * .15f - 1.1f, 0)); });
                var green = Green(s.Parts); var whole = green.ToDictionary(c => c, c => c.Poly.Volume);
                me.Controls.FireHeld = false;
                yield return Simulate(.35f);
                outlined += green.Count;
                missed.AddRange(green.Where(c => c && c.Poly.Volume >= whole[c]).Select(c => $"{i}: {c.Role}"));
                Object.Destroy(me.gameObject); if (s) Object.Destroy(s.gameObject); Creature.All.Clear();
                Scraps.Clear();                          // or the next round's outlines include what is left of this one
                yield return null;
            }
            Debug.Log($"{outlined} parts outlined, {missed.Count} of them missed: {string.Join(", ", missed)}");
            Assert.Greater(outlined, 12); Assert.IsEmpty(missed);
        }

        // A flick of the mouse decides which way a quick slash goes, and this is only thin one way.
        [UnityTest]
        public IEnumerator The_dot_knows_which_way_a_quick_slash_will_go([Values(true, false)] bool across)
        {
            var pole = Pole(new Vector3(0, 0, 2f), .15f); float whole = pole.Poly.Volume;
            yield return Arm(1, Vector3.zero);
            // Swinging the view past the pole or down along it, so that the crosshair ends up on it either way.
            LookAt(across ? new Vector3(-.75f, 1.2f, 2f) : new Vector3(0, 1.95f, 2f));
            void Flick() => me.Controls.Look = across ? new Vector2(1.9f, 0) : new Vector2(0, -1.9f);
            yield return Simulate(.15f, Flick);
            me.Controls.Fire = me.Controls.FireHeld = true;
            yield return Simulate(.05f, Flick);
            var dot = me.Arsenal.Sword.Sight;
            me.Controls.FireHeld = false;
            yield return Simulate(.35f, () => me.Controls.Look = Vector2.zero);
            Assert.AreEqual(across ? Sword.Look.Cuts : Sword.Look.NeedsMore, dot); Assert.AreEqual(across, pole.Poly.Volume < whole);
        }

        [UnityTest]
        public IEnumerator A_green_dot_means_a_quick_slash_will_cut()
        {
            int green = 0; var missed = new List<string>();
            for (int i = 0; i < 24; i++)
            {
                Random.InitState(i);
                var s = Creature.Spawn<Stilt>(new Vector3(0, 0, 4f), i * 40f);
                yield return Arm(1, Vector3.zero, 0, true);
                me.MaxHealth = 9999; me.Heal(9999);
                Chunk leg = null;
                void Aim()
                {
                    leg = s.Parts.Where(p => p.Role == Role.Limb && p.Poly.Bounds.size.y > 2f).OrderBy(p => (p.Centre - me.Position).magnitude).First();
                    LookAt(leg.transform.TransformPoint(0, i % 11 * .15f - 1.1f, 0));
                }
                for (int f = 0; f < 240 && me.Arsenal.Sword.Sight != Sword.Look.Cuts; f++) yield return Simulate(1 / 60f, Aim);
                me.Controls.Fire = me.Controls.FireHeld = true;
                yield return Simulate(.05f, Aim);
                bool promised = me.Arsenal.Sword.Sight == Sword.Look.Cuts; var whole = s.Parts.ToDictionary(p => p, p => p.Poly.Volume);
                me.Controls.FireHeld = false;
                yield return Simulate(.35f);
                if (promised) { green++; if (whole.All(p => p.Key && p.Key.Poly.Volume >= p.Value)) missed.Add($"{i}"); }
                Object.Destroy(me.gameObject); if (s) Object.Destroy(s.gameObject); Creature.All.Clear();
                yield return null;
            }
            Debug.Log($"{green} green dots, {missed.Count} of them wrong: {string.Join(", ", missed)}");
            Assert.Greater(green, 15); Assert.IsEmpty(missed);
        }

        // The long stroke goes from right to left.
        [UnityTest]
        public IEnumerator Nothing_behind_armour_is_outlined_in_green([Values(true, false)] bool armourFirst)
        {
            float side = armourFirst ? 1 : -1;
            var pole = Pole(new Vector3(0, 0, 2f), .15f); var shield = Pole(new Vector3(side * .8f, 0, 2f), .4f, Substance.Shell(Color.gray)); float whole = pole.Poly.Volume;
            yield return Arm(1, Vector3.zero);
            me.Controls.Fire = me.Controls.FireHeld = true;
            yield return Simulate(.5f, () => LookAt(new Vector3(0, 1.3f, 2f)));
            var green = Green(new[] { pole, shield });
            me.Controls.FireHeld = false;
            yield return Simulate(.35f);
            Assert.AreEqual(!armourFirst, pole.Poly.Volume < whole, "cut");
            Assert.AreEqual(!armourFirst, green.Contains(pole), "outlined in green"); Assert.IsFalse(green.Contains(shield));
        }

        [UnityTest]
        public IEnumerator Plates_stop_the_blade()
        {
            var shield = Pole(new Vector3(0, 0, 1.6f), .6f, Substance.Shell(Color.gray)); float whole = shield.Poly.Volume;
            yield return Arm(1, Vector3.zero);
            LookAt(new Vector3(0, 1.3f, 1.6f));
            yield return Tap();
            Assert.AreEqual(whole, shield.Poly.Volume, 1e-5f);
        }

        [UnityTest]
        public IEnumerator The_blow_that_kills_a_tick_cuts_it_in_two()
        {
            var t = Creature.Spawn<Tick>(new Vector3(0, 0, 1.9f));
            yield return Arm(1, Vector3.zero);
            float volume = t.Core.Poly.Volume; var core = t.Core;
            for (int i = 0; i < 3 && t && t.Alive; i++) { LookAt(t.Position); yield return Tap(); }
            Assert.IsTrue(!t || !t.Alive);
            Assert.IsTrue(!core || core.Poly.Volume < volume * .95f);
        }

        [UnityTest]
        public IEnumerator The_wheel_turns_the_blade_even_with_nothing_in_front()
        {
            yield return Arm(1, Vector3.zero);
            me.Face(0, -60);
            me.Controls.Fire = me.Controls.FireHeld = true;
            yield return Simulate(.4f);
            Assert.IsTrue(me.Arsenal.Sword.Aiming);
            float before = me.Arsenal.Sword.Angle;
            for (int i = 0; i < 2; i++) { me.Controls.Cycle = 1; yield return Simulate(.2f); }
            Assert.AreEqual(30f, Mathf.Abs(Mathf.DeltaAngle(before, me.Arsenal.Sword.Angle)), 4f);
            Assert.AreEqual(1, me.Arsenal.Index, "and does not change weapon");
        }

        [UnityTest]
        public IEnumerator A_felled_sapling_comes_down()
        {
            Sapling.Plant(null, new Vector3(0, 0, 2f), 0, 1);
            yield return Arm(1, Vector3.zero);
            int before = Scraps.Count;
            for (int i = 0; i < 4 && Scraps.Count == before; i++) { LookAt(new Vector3(0, 1.1f, 2f)); yield return Hold(.45f); }
            Assert.Greater(Scraps.Count, before, "the trunk is through");
            yield return Simulate(3f);
            var trunk = Object.FindObjectsByType<Chunk>(FindObjectsSortMode.None).Where(c => c.Role == Role.Scrap && c.Made == Substance.Wood).OrderByDescending(c => c.Body.mass).First();
            Assert.Less(Mathf.Abs(trunk.transform.up.y), .6f, "and it has fallen over");
        }
    }

    public class WireTestsInPlay : Playground
    {
        [UnityTest]
        public IEnumerator There_is_never_more_wire_out_than_there_is_wire()
        {
            var c = Creature.Spawn<Slab>(new Vector3(0, 0, 14f));
            yield return Arm(0, Vector3.zero);
            yield return Throw(c.Position);
            Assert.IsTrue(me.Arsenal.Line && me.Arsenal.Line.Latched);
            me.Face(180, -30);
            float most = 0;
            me.Controls.Tie = true;
            yield return Simulate(1.5f, () => { foreach (var w in Wire.All) most = Mathf.Max(most, w.PaidOut); });
            Debug.Log($"most paid out {most:0.0}");
            Assert.That(most, Is.InRange(15f, Wire.MaxLength + 2f)); Assert.IsNull(me.Arsenal.Line); Assert.IsEmpty(Wire.All, "thrown at nothing, it is thrown away");
        }

        // Walking pulls less steadily than sprinting. The wire goes tight and slack many times a second.
        [UnityTest]
        public IEnumerator A_wire_in_something_lifeless_lets_go_of_someone_leaving([Values(110f, 135f, 180f, 225f)] float way, [Values(false, true)] bool sprint)
        {
            var log = Chunk.Spawn(new Mold(Hull.FromPoints(Shapes.Box(new Vector3(1.4f, 1f, 1.4f)), Paint.Plain(Color.gray)), Substance.Wood.Inside), new Vector3(0, .55f, 6f), Quaternion.identity, Substance.Wood, Role.Prop, null, 900f);
            log.Body.mass = 900f;
            yield return Arm(0, Vector3.zero);
            yield return Throw(log.Centre);
            Assert.IsTrue(me.Arsenal.Line && me.Arsenal.Line.Hook.On == log, "hooked");
            me.Face(way, 0);
            me.Controls.Move = Vector2.up; me.Controls.Sprint = sprint;
            float held = 0;
            yield return Simulate(sprint ? 7f : 10f, () => { if (me.Arsenal.Line && me.Arsenal.Line.PaidOut > Wire.MaxLength - .5f) held += 1f / 60f; });
            Assert.IsNull(me.Arsenal.Line); Assert.Less(held, 1.2f, "seconds at the end of the wire");
        }

        [UnityTest]
        public IEnumerator Hooks_a_tick_and_reels_it_in()
        {
            var t = Creature.Spawn<Tick>(new Vector3(0, 0, 9f));
            yield return Arm(0, Vector3.zero);
            yield return Throw(t.Position);
            var line = me.Arsenal.Line;
            Assert.IsNotNull(line); Assert.IsTrue(line.Latched); Assert.IsNotNull(line.Hook.On);
            // It arrives fast enough to bounce off, so what counts is how near it came.
            float before = Maths.FlatDistance(t.Position, me.Position), nearest = before;
            me.Controls.CastHeld = true;
            yield return Simulate(1.3f, () => { if (t && t.Core) nearest = Mathf.Min(nearest, Maths.FlatDistance(t.Position, me.Position)); });
            Debug.Log($"line {(me.Arsenal.Line ? "holds" : "lost")}; tick {before:0.0} -> {nearest:0.0} m");
            Assert.Less(nearest, 3f);
            me.Controls.CastHeld = false;
            yield return Simulate(.3f);
            Assert.IsTrue(me.Arsenal.Line, "stays on the hook with the button up");
        }

        [UnityTest]
        public IEnumerator Reeling_on_something_fixed_pulls_the_player()
        {
            Block(new Vector3(0, 4, 16), new Vector3(6, 9, 1));
            yield return Arm(0, Vector3.zero);
            float top = 0;
            yield return Haul(new Vector3(0, 6, 15.4f), 1.4f, () => top = Mathf.Max(top, me.Position.y));
            Debug.Log($"player at {me.Position}, top {top:0.0}");
            Assert.Greater(me.Position.z, 9f); Assert.Greater(top, 2.5f);
        }

        [UnityTest]
        public IEnumerator Does_not_pull_at_all_until_you_reel()
        {
            var s = Creature.Spawn<Stilt>(new Vector3(0, 0, 6f));
            yield return Arm(0, Vector3.zero);
            var shin = s.Parts.Where(p => p.Role == Role.Limb && p.Poly.Bounds.size.y > 2.4f).OrderBy(p => (p.Centre - me.Position).magnitude).First();
            yield return Throw(shin.transform.TransformPoint(0, -1.2f, 0));
            Assert.IsTrue(me.Arsenal.Line && me.Arsenal.Line.Latched, "hooked");
            // Round and round at a sprint, in both directions.
            float most = 0, t = 0, angle = 180;
            me.Controls.Sprint = true;
            yield return Simulate(6f, () =>
            {
                t += 1f / 60f;
                angle += t < 4 ? 1.6f : -1.6f;
                LookAt(s.Position.Flat() + Quaternion.Euler(0, angle, 0) * Vector3.forward * 4.8f + Vector3.up);
                me.Controls.Move = Vector2.up;
                if (me.Arsenal.Line) most = Mathf.Max(most, me.Arsenal.Line.Tension);
            });
            Assert.IsTrue(me.Arsenal.Line, "still holding it");
            Assert.AreEqual(0, most, 1f, "tension"); Assert.AreEqual(4, s.WorkingLegs);
        }

        [UnityTest]
        public IEnumerator Pulls_the_moment_you_reel_with_no_loose_wire_to_wind_in_first([Values(6f, 13f, 20f)] float away)
        {
            var c = Creature.Spawn<Slab>(new Vector3(0, 0, away));
            yield return Arm(0, Vector3.zero);
            yield return Throw(c.Position);
            var line = me.Arsenal.Line;
            Assert.IsTrue(line && line.Latched, "hooked");
            float straight = (line.Hook.World - line.Tail.World).magnitude, wire = line.PaidOut, wait = -1, t = 0;
            Assert.Less(wire, straight * 1.12f + .5f, "wire paid out");
            me.Controls.CastHeld = true;
            yield return Simulate(1f, () => { t += 1f / 60f; if (wait < 0 && line && line.Tension > 300) wait = t; });
            Debug.Log($"{wire:0.0} m of wire for {straight:0.0} m, pulls after {wait:0.00} s");
            Assert.That(wait, Is.InRange(0f, .2f));
        }

        // The heavier, the slower, but half a ton still comes at a walking pace, and the wire does not let go of it.
        [UnityTest]
        public IEnumerator Drags_in_things_much_heavier_than_you([Values(typeof(Stilt), typeof(Slab))] System.Type kind, [Values(7f, 13f)] float away)
        {
            Random.InitState(4);
            var at = new Vector3(0, 0, away);
            Creature c = kind == typeof(Stilt) ? Creature.Spawn<Stilt>(at) : Creature.Spawn<Slab>(at);
            yield return Arm(0, Vector3.zero);
            yield return Throw(c.Position);
            Assert.IsTrue(me.Arsenal.Line && me.Arsenal.Line.Latched, "hooked");
            float before = Maths.FlatDistance(c.Position, me.Position), nearest = before, held = 0;
            me.Controls.CastHeld = true;
            yield return Simulate(4f, () =>
            {
                if (me.Arsenal.Line) held += 1f / 60f;
                if (c && c.Core) nearest = Mathf.Min(nearest, Maths.FlatDistance(c.Position, me.Position));
            });
            Debug.Log($"{c.Title} {c.TotalMass:0} kg: {before:0.0} -> {nearest:0.0} m, held for {held:0.0} of 4 s");
            Assert.Less(nearest, Mathf.Max(3.5f, before - 6.5f)); Assert.Greater(held, 3.9f);
        }

        [UnityTest]
        public IEnumerator Walking_round_a_stilt_and_reeling_brings_it_down()
        {
            var s = Creature.Spawn<Stilt>(new Vector3(0, 0, 6f));
            int praised = 0;
            Tricks.Called += (name, _) => { if (name == "HOGTIED") praised++; };
            yield return Arm(0, Vector3.zero);
            var shin = s.Parts.Where(p => p.Role == Role.Limb && p.Poly.Bounds.size.y > 2.4f).OrderBy(p => (p.Centre - me.Position).magnitude).First();
            yield return Throw(shin.transform.TransformPoint(0, -1.2f, 0));
            Assert.IsTrue(me.Arsenal.Line && me.Arsenal.Line.Latched, "hooked");
            // Once and a bit around, at a run.
            float a = Mathf.Atan2(me.Position.x - s.Position.x, me.Position.z - s.Position.z), went = 0;
            me.Controls.Sprint = true;
            yield return Simulate(5.5f, () =>
            {
                if (went > 7.5f) { me.Controls.Move = Vector2.zero; return; }
                var centre = s.Position.Flat();
                float now = Mathf.Atan2(me.Position.x - centre.x, me.Position.z - centre.z);
                went += Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, now * Mathf.Rad2Deg)) * Mathf.Deg2Rad; a = now;
                var goal = centre + new Vector3(Mathf.Sin(now + .5f), 0, Mathf.Cos(now + .5f)) * 4.6f;
                LookAt(goal + Vector3.up); me.Controls.Move = Vector2.up;
            });
            float height = s.Core.transform.position.y, lowest = 9, most = 0;
            me.Controls.Move = Vector2.zero; me.Controls.Sprint = false;
            LookAt(s.Position);
            me.Controls.CastHeld = true;
            yield return Simulate(3.5f, () => { if (s && s.Core) lowest = Mathf.Min(lowest, s.Core.transform.position.y); if (me.Arsenal.Line) most = Mathf.Max(most, me.Arsenal.Line.Tension); });
            Assert.AreEqual(1, praised, "said once, not over and over");
            Debug.Log($"went round {went / 6.283f:0.0} times; height {height:0.00} -> lowest {lowest:0.00}; most tension {most:0}; legs {(s ? s.WorkingLegs : 0)}; line {(me.Arsenal.Line ? "holds" : "lost")}");
            Assert.Less(lowest, 1.6f);
        }

        [UnityTest]
        public IEnumerator Grandfather_tears_the_wire_off_when_he_has_had_enough()
        {
            var c = Creature.Spawn<Grandfather>(new Vector3(0, 0, 12f));
            yield return Arm(0, Vector3.zero);
            yield return Simulate(1f);
            yield return Throw(c.Position);
            Assert.IsTrue(me.Arsenal.Line && me.Arsenal.Line.Hook.On && me.Arsenal.Line.Hook.On.Owner == c, "hooked");
            float held = 0;
            me.Controls.CastHeld = true;
            // Stands in for a loop round three of his legs.
            yield return Simulate(9f, () => { if (!me.Arsenal.Line) return; held += 1f / 60f; c.BoundAt = Time.time; c.Stagger(.35f); });
            Assert.That(held, Is.InRange(3f, 7.5f));
        }

        [UnityTest]
        public IEnumerator The_tip_says_what_to_do_with_what_the_hook_is_in()
        {
            var s = Creature.Spawn<Stilt>(new Vector3(0, 0, 8f));
            yield return Arm(0, Vector3.zero);
            Assert.That(Hud.Lesson(me.Arsenal), Does.Contain("SLAM")); Assert.That(Hud.Lesson(me.Arsenal), Does.Contain("WIRE"));
            yield return Throw(s.Position);
            Assert.IsTrue(me.Arsenal.Line && me.Arsenal.Line.Latched, "hooked the stilt");
            Assert.That(Hud.Lesson(me.Arsenal), Does.Contain("ROUND ITS LEGS")); Assert.That(Hud.Lesson(me.Arsenal), Does.Contain("REEL IN"));
            me.Face(180, -60); me.Controls.Tie = true;
            yield return Simulate(.7f);
            Assert.That(Hud.Lesson(me.Arsenal), Does.Contain("SLAM"));
            Block(new Vector3(0, 12, -14), Vector3.one * 3);
            yield return Haul(new Vector3(0, 12, -13));
            Assert.That(Hud.Lesson(me.Arsenal), Does.Contain("FLY ON"));
            me.Controls.CastHeld = false; me.Controls.Pick = 1;
            yield return Simulate(.4f);
            Assert.That(Hud.Lesson(me.Arsenal), Does.Contain("SLASH")); Assert.That(Hud.Lesson(me.Arsenal), Does.Contain("WIRE"));
        }

        [UnityTest]
        public IEnumerator Throwing_the_other_end_ties_two_monsters_together()
        {
            Creature a = Creature.Spawn<Tick>(new Vector3(-4, 0, 8f)), b = Creature.Spawn<Tick>(new Vector3(4, 0, 8f));
            yield return Arm(0, Vector3.zero);
            yield return Throw(a.Position);
            Assert.IsTrue(me.Arsenal.Line && me.Arsenal.Line.Latched);
            LookAt(b.Position); yield return Simulate(.05f); me.Controls.Tie = true; yield return Simulate(.75f);
            Assert.IsNull(me.Arsenal.Line, "out of our hands"); Assert.AreEqual(1, Wire.All.Count); Assert.IsFalse(Wire.All[0].Held);
            float closest = 99;
            yield return Simulate(2f, () => { if (a && b) closest = Mathf.Min(closest, (a.Position - b.Position).magnitude); });
            Debug.Log($"closest {closest:0.0}, alive {(bool)a} {(bool)b}");
            Assert.Less(closest, 1.6f, "they meet, hard");
        }

        [UnityTest]
        public IEnumerator Lets_go_when_what_it_holds_is_destroyed_and_follows_the_right_half_of_a_cut()
        {
            var t = Creature.Spawn<Tick>(new Vector3(0, 0, 6f));
            yield return Arm(0, Vector3.zero);
            yield return Throw(t.Position);
            var on = me.Arsenal.Line.Hook.On;
            Assert.IsNotNull(on);
            var hook = me.Arsenal.Line.Hook.World;
            var n = (hook - on.Centre).normalized;
            on.Cut(on.Centre + n * .02f, n, 99f, Source.Sword, out var r);
            yield return Simulate(.1f);
            Assert.IsTrue(me.Arsenal.Line, "still attached to one of the halves");
            var now = me.Arsenal.Line.Hook;
            Assert.Less((now.On.Shell.ClosestPoint(now.World) - now.World).magnitude, .06f, "and it is the half the hook was in");
            now.On.Remove();
            yield return Simulate(.1f);
            Assert.IsNull(me.Arsenal.Line);
        }
    }
}
