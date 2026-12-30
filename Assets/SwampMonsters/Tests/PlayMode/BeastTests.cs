using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace SwampMonsters.Tests
{
    public class SlabTests : Arena
    {
        // Legs in the air, just clear of the floor, so that it is not hurt by a fall.
        static void TurnOver(Creature c, float tilt, float way)
        {
            var mid = c.Core.Centre; var turn = Quaternion.AngleAxis(tilt, Quaternion.Euler(0, way, 0) * c.Core.transform.forward);
            foreach (var p in c.Parts)
            {
                p.transform.SetPositionAndRotation(mid + turn * (p.transform.position - mid), turn * p.transform.rotation);
                p.Body.linearVelocity = p.Body.angularVelocity = Vector3.zero;
            }
            Physics.SyncTransforms();
            float low = c.Parts.Min(p => p.Shell.bounds.min.y) - .05f;
            foreach (var p in c.Parts) p.transform.position += Vector3.down * low;
            Physics.SyncTransforms();
        }

        [UnityTest]
        public IEnumerator On_its_back_it_shows_its_belly_for_a_while_and_then_rolls_over()
        {
            Random.InitState(3);
            var all = Enumerable.Range(0, 12).Select(i => Creature.Spawn<Slab>(new Vector3(i % 4 * 14 - 21, 0, i / 4 * 14 - 14))).ToList();
            yield return Simulate(.5f);
            foreach (var c in all) TurnOver(c, Random.Range(150f, 210f), Random.Range(0f, 360f));
            yield return Simulate(2f);
            Assert.AreEqual(12, all.Count(c => c.Core.transform.up.y < -.5f), "time to get at the belly");
            yield return Simulate(5f);
            Debug.Log(string.Join(", ", all.Select(c => $"{c.Core.transform.up.y:0.0} {(c.Standing ? "up" : "DOWN")} {c.Vitality:0}")));
            Assert.AreEqual(12, all.Count(c => c.Standing && c.Core.transform.up.y > .8f), "back on their feet");
        }

        [UnityTest]
        public IEnumerator Stands_with_all_its_plates()
        {
            var c = Creature.Spawn<Slab>(Vector3.zero);
            yield return Simulate(3f);
            Debug.Log($"height {c.Core.transform.position.y:0.00}, mass {c.TotalMass:0}, upright {c.Core.transform.up.y:0.00}, plates {c.Parts.Count(p => p.Role == Role.Plate)}, vitality {c.Vitality:0}");
            Assert.That(c.Core.transform.position.y, Is.InRange(.75f, 1.35f)); Assert.Greater(c.Core.transform.up.y, .93f);
            Assert.AreEqual(7, c.Parts.Count(p => p.Role == Role.Plate)); Assert.AreEqual(c.MaxVitality, c.Vitality);
            Assert.That(c.TotalMass, Is.InRange(380f, 700f));
        }

        [UnityTest]
        public IEnumerator Does_not_charge_at_you_through_a_tree_it_can_see([Values(false, true)] bool clear)
        {
            Prey.Current = prey; prey.At = new Vector3(0, .9f, 12f); Terra.Clear = (_, _, _) => clear;
            var c = Creature.Spawn<Slab>(Vector3.zero);
            float fastest = 0;
            yield return Simulate(6f, () => { prey.At = c.Position + Vector3.forward * 12f; fastest = Mathf.Max(fastest, c.Core.Body.linearVelocity.Flat().magnitude); });
            if (clear) Assert.Greater(fastest, 9f); else Assert.Less(fastest, 5f);
        }

        // It circles for a good place to charge from. With a rock between you it might go on doing that for ever.
        [UnityTest]
        public IEnumerator Walks_up_to_you_when_there_is_no_run_at_you([Values(false, true)] bool clear)
        {
            Prey.Current = prey; prey.At = new Vector3(0, .9f, 8f); Terra.Clear = (_, _, _) => clear;
            var c = Creature.Spawn<Slab>(Vector3.zero);
            float nearest = 9;
            yield return Simulate(clear ? 1.2f : 5f, () => nearest = Mathf.Min(nearest, Maths.FlatDistance(c.Position, prey.At)));
            Debug.Log($"{(clear ? "clear" : "blocked")}: got within {nearest:0.0} m, damage {prey.Taken}");
            if (clear) Assert.Greater(nearest, 6f, "takes its time"); else { Assert.Less(nearest, 3f); Assert.Greater(prey.Taken, 5f); }
        }

        [UnityTest]
        public IEnumerator Charges_and_gores_whoever_stands_still()
        {
            Prey.Current = prey; prey.At = new Vector3(0, .9f, 12f);
            var c = Creature.Spawn<Slab>(Vector3.zero);
            float fastest = 0, lowest = 9;
            yield return Simulate(7f, () => { if (c && c.Core) { fastest = Mathf.Max(fastest, c.Core.Body.linearVelocity.Flat().magnitude); lowest = Mathf.Min(lowest, c.Core.transform.position.y); } });
            Debug.Log($"fastest {fastest:0.0}, lowest {lowest:0.00}, damage {prey.Taken}, upright {c.Core.transform.up.y:0.00}");
            Assert.Greater(fastest, 9f); Assert.Greater(prey.Taken, 20f); Assert.Greater(c.Vitality, c.MaxVitality * .9f, "without hurting itself much");
        }

        [UnityTest]
        public IEnumerator Knocks_itself_silly_on_a_tree()
        {
            Prey.Current = prey; prey.At = new Vector3(0, .9f, 14f);
            var tree = GameObject.CreatePrimitive(PrimitiveType.Cylinder); tree.transform.position = new Vector3(0, 3, 9); tree.transform.localScale = new Vector3(1.4f, 4, 1.4f);
            var c = Creature.Spawn<Slab>(Vector3.zero);
            float stunned = 0;
            yield return Simulate(7f, () => { if (c) stunned = Mathf.Max(stunned, c.Stunned); });
            Debug.Log($"stunned {stunned:0.0}, vitality {c.Vitality:0}, plates {c.Parts.Count(p => p.Role == Role.Plate)}, at {c.Position}");
            Assert.Greater(stunned, 2f); Assert.Less(c.Vitality, c.MaxVitality);
            Prey.Current = null;    // or it would charge again, into the same tree
            yield return Simulate(8f);
            Debug.Log($"later: upright {c.Core.transform.up.y:0.00}, height {c.Core.transform.position.y:0.00}");
            Assert.Greater(c.Core.transform.up.y, .8f, "it gets up again");
        }

        [UnityTest]
        public IEnumerator Losing_a_plate_leaves_the_rest_alone()
        {
            var c = Creature.Spawn<Slab>(Vector3.zero);
            yield return Simulate(.5f);
            var plate = c.Parts.First(p => p.Role == Role.Plate && p.Bonds[0].Parent == c.Core);
            plate.Hit(new Blow { Point = plate.Centre, Direction = Vector3.down, Damage = 100, Push = 100, By = Source.Hammer });
            yield return Simulate(.5f);
            Assert.IsTrue(c.Alive); Assert.AreEqual(6, c.Parts.Count(p => p.Role == Role.Plate)); Assert.AreEqual(c.MaxVitality, c.Vitality, "plates soak up the whole blow");
        }
    }

    public class WyrmTests : Arena
    {
        [UnityTest]
        public IEnumerator Slithers_to_its_prey_and_bites()
        {
            Prey.Current = prey; prey.At = new Vector3(0, .9f, 12f);
            var c = Creature.Spawn<Wyrm>(Vector3.zero);
            float closest = 99, highest = 0;
            yield return Simulate(9f, () => { closest = Mathf.Min(closest, Maths.FlatDistance(c.Position, prey.At)); highest = Mathf.Max(highest, c.Core.Centre.y); });
            Debug.Log($"mass {c.TotalMass:0}, closest {closest:0.0}, highest {highest:0.0}, damage {prey.Taken}, vitality {c.Vitality:0}/{c.MaxVitality:0}");
            Assert.Less(closest, 2.5f); Assert.Less(highest, 5f); Assert.Greater(prey.Taken, 0);
        }

        [UnityTest]
        public IEnumerator Cut_in_the_middle_becomes_two()
        {
            var c = Creature.Spawn<Wyrm>(Vector3.zero);
            yield return Simulate(.5f);
            var mid = c.Parts[4];
            Assert.IsTrue(mid.Cut(mid.Centre, mid.transform.forward, .5f, Source.Sword, out _));
            yield return Simulate(.3f);
            Assert.AreEqual(2, Creature.All.Count); Assert.IsTrue(Creature.All.All(w => w is Wyrm && w.Alive));
            Debug.Log("pieces " + string.Join(" + ", Creature.All.Select(w => w.Parts.Count)) + ", vitality " + string.Join(" + ", Creature.All.Select(w => w.Vitality)));
            Assert.AreEqual(10, Creature.All.Sum(w => w.Parts.Count), "nine links, one of them in halves");
            Prey.Current = prey; prey.At = new Vector3(0, .9f, 8f);
            yield return Simulate(6f);
            Assert.Greater(prey.Taken, 12f);
        }

        [UnityTest]
        public IEnumerator Short_pieces_die()
        {
            var c = Creature.Spawn<Wyrm>(Vector3.zero);
            yield return Simulate(.5f);
            var second = c.Parts[1];
            second.Cut(second.Centre, second.transform.forward, .5f, Source.Sword, out _);
            yield return Simulate(.3f);
            Assert.AreEqual(1, Creature.All.Count, "the head with half a link is dead, the long rest lives"); Assert.AreEqual(8, Creature.All[0].Parts.Count);
        }

        [UnityTest]
        public IEnumerator A_smashed_link_also_splits_it()
        {
            var c = Creature.Spawn<Wyrm>(Vector3.zero);
            yield return Simulate(.5f);
            c.Parts[4].Hit(new Blow { Point = c.Parts[4].Centre, Direction = Vector3.down, Damage = 60, Push = 50, By = Source.Hammer });
            yield return Simulate(.3f);
            Assert.AreEqual(2, Creature.All.Count);
        }
    }

    public class BloatTests : Arena
    {
        [UnityTest]
        public IEnumerator Floats_over_and_bursts_next_to_you()
        {
            Prey.Current = prey; prey.At = new Vector3(0, .9f, 9f);
            var c = Creature.Spawn<Bloat>(Vector3.zero);
            float lowest = 9;
            yield return Simulate(2f, () => { if (c && c.Core) lowest = Mathf.Min(lowest, c.Core.Centre.y); });
            Debug.Log($"mass {c.TotalMass:0.0}, lowest {lowest:0.0}, at {c.Position}");
            Assert.Greater(lowest, 1f);
            yield return Simulate(6f);
            Assert.AreEqual(0, Creature.All.Count); Assert.Greater(prey.Taken, 5f);
        }

        [UnityTest]
        public IEnumerator Thrown_at_something_it_goes_off_and_takes_neighbours_with_it()
        {
            Creature a = Creature.Spawn<Bloat>(Vector3.zero), t = Creature.Spawn<Tick>(new Vector3(0, 0, 8f)), b = Creature.Spawn<Bloat>(new Vector3(2.5f, 0, 10f));
            yield return Simulate(.4f);
            a.Stagger(2f); a.Fling((t.Position - a.Position).normalized * 17f, Source.Hammer);   // what the hammer does to it
            yield return Simulate(2.5f);
            Assert.AreEqual(0, Creature.All.Count, "a chain reaction");
        }
    }

    public class BattingTests : Playground
    {
        [UnityTest]
        public IEnumerator A_bloat_can_be_batted_into_a_crowd([Values(0, 1)] int way)
        {
            yield return Arm(0, Vector3.zero);
            var b = Creature.Spawn<Bloat>(new Vector3(0, -.9f, 2.1f));
            for (int i = 0; i < 3; i++) Creature.Spawn<Tick>(new Vector3((i - 1) * 1.1f, 0, 10f));
            LookAt(b.Position);
            if (way == 0) yield return Tap(); else me.Controls.Kick = true;
            float health = me.Health;
            yield return Simulate(2f);
            Debug.Log($"left {Creature.All.Count}, player {me.Health}/{health}");
            Assert.IsFalse(b, "it went off");
            Assert.AreEqual(health, me.Health, "but not in your face");
            Assert.LessOrEqual(Creature.All.Count, 1, "and took the others with it");
        }
    }

    /// <summary>A stand-in has no body to get in the way of an attack. These go for the real player.</summary>
    public class AttackTests : Playground
    {
        [UnityTest]
        public IEnumerator Whoever_just_stands_there_is_hurt_and_the_monster_is_not([Values(Beast.Tick, Beast.Stilt, Beast.Slab, Beast.Wyrm, Beast.Grandfather)] Beast kind)
        {
            yield return Arm(0, Vector3.zero, 0, true);
            me.MaxHealth = 9999; me.Heal(9999);
            var c = Wave.Spawn(kind, new Vector3(0, 0, 9f), 180);
            float life = c.Vitality, health = me.Health;
            yield return Simulate(14f);
            Debug.Log($"{kind}: {health - me.Health:0} damage done, {(c ? c.Vitality : 0):0} of {life:0} life left");
            Assert.GreaterOrEqual(health - me.Health, 24f);
            Assert.IsTrue(c && c.Alive, "it should survive its own attacks");
            Assert.Greater(c.Vitality, life * .9f);
        }

        [UnityTest]
        public IEnumerator A_wyrm_reaches_you_with_its_first_lunge([Values(1, 2, 3)] int seed)
        {
            yield return Arm(0, Vector3.zero, 0, true);
            Random.InitState(seed);
            float health = me.Health;
            Creature.Spawn<Wyrm>(new Vector3(0, 0, 9f), 180);
            yield return Simulate(4f);    // there is no time for a second one
            Assert.Less(me.Health, health - 10f);
        }

        [UnityTest]
        public IEnumerator A_bloat_left_alone_goes_off_next_to_you()
        {
            yield return Arm(0, Vector3.zero, 0, true);
            float health = me.Health;
            var c = Creature.Spawn<Bloat>(new Vector3(0, 0, 9f), 180);
            for (int s = 0; s < 14 && c; s++) yield return Simulate(1f);
            Assert.IsFalse(c); Assert.Less(me.Health, health - 10f);
        }

        [UnityTest]
        public IEnumerator Dashing_into_a_tick_squashes_it()
        {
            yield return Arm(0, Vector3.zero);
            var c = Creature.Spawn<Tick>(new Vector3(0, 0, 3.4f), 180);
            me.Controls.Move = new Vector2(0, 1); me.Controls.Dash = true;
            yield return Simulate(.6f);
            Assert.IsFalse(c && c.Alive);
        }
    }

    public class GrandfatherTests : Arena
    {
        [UnityTest]
        public IEnumerator Has_to_be_worn_down_before_he_falls()
        {
            var c = Creature.Spawn<Grandfather>(Vector3.zero);
            yield return Simulate(1.5f);
            c.Stagger(1f);
            float lowest = 99;
            yield return Simulate(1.5f, () => lowest = Mathf.Min(lowest, c.Core.transform.position.y));
            Assert.Greater(lowest, 4.5f, "one slam is not enough");
            for (int i = 0; i < 3; i++) { c.Stagger(1f); yield return Simulate(.6f); }
            bool fell = false;
            yield return Simulate(1.5f, () => fell |= c.Down);
            Assert.IsTrue(fell, "a few in a row are");
        }

        // Tied up or hammered without a pause, he is yours for a few seconds. Then he gets up, whatever you do.
        [UnityTest]
        public IEnumerator Cannot_be_kept_down_for_ever()
        {
            var c = Creature.Spawn<Grandfather>(Vector3.zero);
            yield return Simulate(1.5f);
            float down = 0, longest = 0, up = 0;
            yield return Simulate(16f, () =>
            {
                c.Stagger(.35f);
                down = c.Down ? down + 1f / 60f : 0;
                longest = Mathf.Max(longest, down);
                if (longest > 1f && c.Core.transform.position.y > 4.5f) up += 1f / 60f;
            });
            Debug.Log($"longest time down {longest:0.0} s, then on his feet for {up:0.0} s");
            Assert.That(longest, Is.InRange(3f, 7.5f)); Assert.Greater(up, 1.5f);
        }

        [UnityTest]
        public IEnumerator Stands_tall_and_walks()
        {
            var c = Creature.Spawn<Grandfather>(Vector3.zero);
            float worst = 1;
            yield return Simulate(4f, () => worst = Mathf.Min(worst, c.Core.transform.up.y));
            Debug.Log($"height {c.Core.transform.position.y:0.0}, mass {c.TotalMass:0}, worst upright {worst:0.00}, vitality {c.Vitality}, parts {c.Parts.Count}");
            Assert.That(c.Core.transform.position.y, Is.InRange(4.6f, 6.6f)); Assert.Greater(worst, .85f); Assert.AreEqual(900f, c.Vitality);
            Prey.Current = prey; prey.At = new Vector3(0, .9f, 26f);
            float closest = 99, low = 9;
            yield return Simulate(14f, () => { closest = Mathf.Min(closest, Maths.FlatDistance(c.Position, prey.At)); low = Mathf.Min(low, c.Core.transform.position.y); });
            Debug.Log($"closest {closest:0.0}, lowest {low:0.0}, damage {prey.Taken}, others {Creature.All.Count - 1}");
            Assert.Less(closest, 11f); Assert.Greater(low, 2.6f); Assert.Greater(prey.Taken, 0);
        }

        [UnityTest]
        public IEnumerator Looks_at_you_and_rears_up_before_he_pecks()
        {
            const float Peck = 24;
            Prey.Current = prey; prey.At = new Vector3(0, .9f, 8f);
            var c = Creature.Spawn<Grandfather>(Vector3.zero);
            var head = c.Parts.Find(p => p.Role == Role.Head);
            var heights = new List<float>(); var ahead = new List<float>(); var tops = new List<float>();
            float taken = 0;
            yield return Simulate(1.5f);
            for (int s = 0; s < 60 && tops.Count < 2; s++)
                yield return Simulate(1f, () =>
                {
                    var from = head.transform.position - c.Core.transform.position;
                    heights.Add(from.y); ahead.Add(Vector3.Dot(from, c.Core.transform.forward.Flat().normalized));
                    if (Mathf.Approximately(prey.Taken - taken, Peck)) tops.Add(heights.Skip(heights.Count - 72).Max());
                    taken = prey.Taken;
                });
            Debug.Log($"head {ahead.Average():0.0} in front and {heights.Average():0.0} above the body; before the pecks it went up to {string.Join(", ", tops.Select(t => t.ToString("0.0")))}");
            Assert.Greater(ahead.Average(), 2.4f, "his head should not dangle under him");
            Assert.IsNotEmpty(tops, "he should have pecked");
            foreach (float t in tops) Assert.Greater(t, 2f, "you should see it coming");
        }

        [UnityTest]
        public IEnumerator Falls_when_three_ankles_are_cut_and_can_then_be_killed()
        {
            var c = Creature.Spawn<Grandfather>(Vector3.zero);
            yield return Simulate(1f);
            var shins = c.Parts.Where(p => p.Role == Role.Limb && p.Poly.Bounds.size.y > 5f).Take(3).ToArray();
            Assert.AreEqual(3, shins.Length);
            foreach (var s in shins) Assert.IsTrue(s.Cut(s.transform.TransformPoint(0, -3.3f, 0), s.transform.up, .17f, Source.Sword, out _), "a strong cut gets through an ankle");
            yield return Simulate(4f);
            Debug.Log($"height {c.Core.transform.position.y:0.0}, down {c.Down}, legs {c.WorkingLegs}, vitality {c.Vitality:0}");
            Assert.IsTrue(c.Down);
            for (int i = 0; i < 14 && c && c.Alive; i++) { c.Core.Hit(new Blow { Point = c.Core.Centre, Direction = Vector3.down, Damage = 85, Push = 400, By = Source.Hammer }); yield return Simulate(.2f); }
            Assert.IsTrue(!c || !c.Alive);
        }
    }
}
