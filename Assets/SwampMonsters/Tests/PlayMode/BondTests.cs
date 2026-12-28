using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace SwampMonsters.Tests
{
    public class BondTests : Arena
    {
        static Chunk Bar(Vector3 at, Quaternion turn)
        {
            var m = new Mold(Hull.FromPoints(Molds.Segment(1f, .1f, .08f), Paint.Plain(Color.white)), Substance.Wood.Inside);
            var c = Chunk.Spawn(m, at, turn, Substance.Wood, Role.Prop);
            c.Body.useGravity = false;
            return c;
        }

        [UnityTest]
        public IEnumerator Muscles_turn_a_limb_to_the_angle_asked_for(
            [Values("x", "y", "z", "mixed")] string axis, [Values(false, true)] bool turnedAtBirth)
        {
            var born = turnedAtBirth ? Quaternion.Euler(40, 70, -20) : Quaternion.identity;
            var root = Bar(new Vector3(0, 5, 0), Quaternion.Euler(0, turnedAtBirth ? 35 : 0, 0));
            root.Body.isKinematic = true;
            var arm = Bar(new Vector3(0, 4, 0), born);
            var bond = arm.BondTo(root, new Vector3(0, 4, 0), 175f);
            var turn = axis switch { "x" => Quaternion.Euler(50, 0, 0), "y" => Quaternion.Euler(0, 50, 0), "z" => Quaternion.Euler(0, 0, 50), _ => Quaternion.Euler(35, -40, 25) };
            var want = turn * born;
            bond.Muscle(6f);
            yield return Simulate(.7f, () => bond.Aim(want, root.transform.rotation));
            Assert.Less(Quaternion.Angle(arm.transform.rotation, want), 9f);
        }

        [UnityTest]
        public IEnumerator Muscles_keep_up_with_a_moving_target()
        {
            var root = Bar(new Vector3(0, 5, 0), Quaternion.identity); root.Body.isKinematic = true;
            var arm = Bar(new Vector3(0, 4, 0), Quaternion.identity);
            var bond = arm.BondTo(root, new Vector3(0, 4, 0), 175f);
            bond.Muscle(6.5f);
            float t = 0, worst = 0;
            yield return Simulate(1.5f, () =>
            {
                var want = Quaternion.Euler(Mathf.Sin(t * 6f) * 40f, 0, 0);
                // The body, not the transform: that is smoothed for display, and trails by up to a step more.
                if (t > .3f) worst = Mathf.Max(worst, Quaternion.Angle(arm.Body.rotation, want));
                t += 1 / 60f;
                bond.Aim(Quaternion.Euler(Mathf.Sin(t * 6f) * 40f, 0, 0), root.transform.rotation);
            });
            Debug.Log("worst lag " + worst);
            Assert.Less(worst, 14f);
        }
    }
}
