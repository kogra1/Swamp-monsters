using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace SwampMonsters.Tests
{
    /// <summary>Giants lose limbs at the worst of moments. Whatever they were doing with them, they have to take it in their stride.</summary>
    public class TitanLossTests : Playground
    {
        public enum Loss { ForearmCut, ArmCut, HandSmashed, ForearmSmashed, ArmSmashed, ShinCut, ShinSmashed, ThighSmashed, FootSmashed, FingersSmashed, ArmInPieces, LegInPieces }

        static void Smash(Chunk c) { if (c && c.Health > 0) c.Hit(new Blow { Point = c.Centre, Direction = Vector3.forward, Damage = c.Health + 1, By = Source.Hammer }); }

        /// <summary>Off, and nothing left of the far end either: one stroke of a sword can do that.</summary>
        static void Shred(Limb l) { var end = l.Lower; TitanBodyTests.Sever(l.Upper); if (end) Object.Destroy(end.gameObject); }

        static void Lose(Titan t, Loss what)
        {
            foreach (int s in new[] { -1, 1 })
            {
                var a = t.ArmOn(s); var l = t.LegOn(s).Limb;
                // The arm it is using, or both if it is using neither.
                bool it = a.Busy || !t.ArmOn(-s).Busy;
                switch (what)
                {
                    case Loss.ForearmCut: if (it) TitanBodyTests.Sever(a.Limb.Lower); break;
                    case Loss.ArmCut: if (it) TitanBodyTests.Sever(a.Limb.Upper); break;
                    case Loss.HandSmashed: if (it) Smash(a.Palm); break;
                    case Loss.ForearmSmashed: if (it) Smash(a.Limb.Lower); break;
                    case Loss.ArmSmashed: if (it) Smash(a.Limb.Upper); break;
                    case Loss.FingersSmashed: if (it) foreach (var f in a.Fingers) Smash(f.Child); break;
                    case Loss.ArmInPieces: if (it) Shred(a.Limb); break;
                    case Loss.LegInPieces: if (s > 0) Shred(l); break;
                    case Loss.ShinCut: if (s > 0) TitanBodyTests.Sever(l.Lower); break;
                    case Loss.ShinSmashed: Smash(l.Lower); break;
                    case Loss.ThighSmashed: if (s > 0) Smash(l.Upper); break;
                    case Loss.FootSmashed: Smash(t.LegOn(s).Shoe); break;
                }
            }
        }

        /// <summary>Puts somebody where a giant of the right sort will want to do that, and waits until it does.</summary>
        IEnumerator Get(Titan.Act act, System.Action<Titan> then)
        {
            var kind = act is Titan.Act.Crouch or Titan.Act.Leap ? Beast.Bolter : act == Titan.Act.Hiss ? Beast.Steeplejack : Beast.Gawper;
            float h = Physique.Of(kind).Height;
            var stand = act switch
            {
                Titan.Act.Lift or Titan.Act.Stomp => new Vector3(0, 0, .02f * h), Titan.Act.Crouch or Titan.Act.Leap => new Vector3(0, 0, 13f), Titan.Act.Hiss => new Vector3(0, 0, -.6f * h),
                Titan.Act.Scoop or Titan.Act.Heave => new Vector3(0, 14, 14), _ => new Vector3(0, 0, .42f * h),
            };
            if (stand.y > 0) Block(new Vector3(0, 7, 14), new Vector3(3, 14, 3));
            yield return Arm(1, stand, 180);
            var t = (Titan)Wave.Spawn(kind, Vector3.zero, 0);
            yield return Simulate(.5f);
            if (act is Titan.Act.Cock or Titan.Act.Swat) foreach (int s in new[] { -1, 1 }) Smash(t.ArmOn(s).Palm);      // with no hands it hits out
            Prey.Current = me;
            for (int i = 0; i < 1500 && t.Doing != act; i++)
            {
                if (i % 20 == 0) me.Heal(100);
                if (act is Titan.Act.Lift or Titan.Act.Stomp) me.Body.position = new Vector3(t.Position.x, me.Body.position.y, t.Position.z);
                if (act == Titan.Act.Hiss) { me.Body.position = t.Chest.transform.TransformPoint(new Vector3(t.Frame.ShoulderAt(1).x * .62f, t.Chest.Poly.Bounds.max.y + 1f, 0)); me.Body.linearVelocity = t.Chest.Body.linearVelocity; }
                if (kind == Beast.Bolter && t.Doing == Titan.Act.Walk) me.Body.position = t.Position.Flat() + (me.Position - t.Position).Flat().normalized * 13f + Vector3.up * .95f;
                if (act == Titan.Act.Miss && t.Doing == Titan.Act.Reach) me.Body.position = stand + Vector3.right * 7f;
                yield return Simulate(1 / 60f);
            }
            Assert.AreEqual(act, t.Doing, $"alive {t.Alive}, {Maths.FlatDistance(t.Position, me.Position):0.0} m away, {t.WorkingArms} arms, held {(bool)me.Holder}, me at {me.Position:0.0}");
            yield return Simulate(.1f);
            then(t);
        }

        /// <summary>Whatever happens to its trunk, it is either all there or dead.</summary>
        [UnityTest]
        public IEnumerator There_is_no_such_thing_as_half_a_giant([ValueSource(typeof(TitanBodyTests), nameof(TitanBodyTests.Giants))] Beast kind, [Values("cut", "smashed")] string how, [Values] bool lying)
        {
            foreach (var what in new[] { "hips", "chest", "neck", "head", "jaw", "nape" })
            {
                yield return Clear();
                Prey.Current = prey; prey.At = new Vector3(0, .9f, 60f);      // with somebody on its mind
                var t = (Titan)Wave.Spawn(kind, Vector3.zero, 0);
                yield return Simulate(.3f);
                if (lying) { foreach (int s in new[] { -1, 1 }) TitanBodyTests.Sever(t.LegOn(s).Limb.Upper); yield return Simulate(1.2f); }
                var part = what switch { "hips" => t.Core, "chest" => t.Chest, "neck" => t.Neck, "head" => t.Head, "jaw" => t.Jaw, _ => t.Nape };
                if (how == "cut") TitanBodyTests.Sever(part); else Smash(part);
                void Check(string when) { if (t && t.Alive) foreach (var p in new[] { t.Core, t.Chest, t.Neck, t.Head }) Assert.IsTrue(p && p.Owner == t, $"{what} {how}, {when}: alive with something missing that it cannot do without"); }
                Check("at once");
                yield return Simulate(.1f);
                Check("a moment later");
                if (what is "neck" or "chest" || (what == "head" && how == "smashed")) Assert.IsFalse(t && t.Alive, $"{what} {how}");
                yield return Simulate(.5f);
                Check("later");
            }
        }

        [UnityTest]
        public IEnumerator It_can_lose_anything_in_the_middle_of_anything([Values] Titan.Act act)
        {
            foreach (Loss what in System.Enum.GetValues(typeof(Loss)))
            {
                yield return Clear();
                Titan t = null;
                yield return Get(act, x => t = x);
                Lose(t, what);
                bool on = false;
                // An error on the way fails this by itself.
                yield return Simulate(2.7f, () => { if (Time.frameCount % 20 == 0) me.Heal(100); on |= !t || !t.Alive || t.Doing != act || act == Titan.Act.Walk; if (t) Assert.IsTrue(t.Position.Finite()); });
                Assert.IsTrue(on, $"{what}: still busy with it a good while later");
                Assert.IsTrue(!me.Holder || me.Holder.Holding != null, $"{what}: nobody is left hanging");
            }
        }

        [UnityTest]
        public IEnumerator Every_limb_it_loses_makes_it_slower_and_weaker([ValueSource(typeof(TitanBodyTests), nameof(TitanBodyTests.Giants))] Beast kind)
        {
            Prey.Current = prey; prey.At = new Vector3(0, .9f, 80f);
            var t = TitanBodyTests.Giant(kind);
            yield return Simulate(.5f);
            float vigour = t.Vigour, pace = t.Pace; Assert.AreEqual(1f, vigour);
            foreach (var next in new System.Func<Chunk>[] { () => t.ArmOn(1).Palm, () => t.ArmOn(1).Limb.Upper, () => t.LegOn(1).Limb.Upper, () => t.LegOn(-1).Limb.Upper })
            {
                TitanBodyTests.Sever(next());
                yield return Simulate(.1f);
                Assert.Less(t.Vigour, vigour); Assert.Less(t.Pace, pace);
                (vigour, pace) = (t.Vigour, t.Pace);
            }
            Assert.Greater(pace, .1f, "but it does not give up");
        }

        /// <summary>Somebody runs round and round one that lies on its belly. It must not be able to keep up.</summary>
        [UnityTest]
        public IEnumerator On_its_belly_it_cannot_follow_somebody_running_round_it([ValueSource(typeof(TitanBodyTests), nameof(TitanBodyTests.Giants))] Beast kind, [Values(1, 2)] int legs)
        {
            float h = Physique.Of(kind).Height;
            Prey.Current = prey; prey.At = new Vector3(0, .9f, h);
            var t = TitanBodyTests.Giant(kind);
            yield return Simulate(.5f);
            TitanBodyTests.Sever(t.LegOn(1).Limb.Upper); if (legs == 2) TitanBodyTests.Sever(t.LegOn(-1).Limb.Upper);
            yield return Simulate(4f);
            // Straight behind it all of a sudden.
            Vector3 Lies() => t.Core.transform.up.Flat().normalized;
            Vector3 was = Lies(), last = was; float turned = 0, fastest = 0;
            prey.At = t.Position.Flat() - was * h + Vector3.up * .9f;
            for (int i = 0; i < 12; i++) { yield return Simulate(.25f); float step = Vector3.Angle(last, Lies()); turned += step; fastest = Mathf.Max(fastest, step * 4f); last = Lies(); }
            Debug.Log($"{kind} without {legs}: {turned / 3f:0} degrees a second, {fastest:0} at most, vigour {t.Vigour:0.00}");
            Assert.Less(turned / 3f, 45f, "nothing that size spins round on its belly"); Assert.Greater(turned, 4f, "but it does try");
        }
    }
}
