using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace SwampMonsters.Tests
{
    public class PilotTests : Playground
    {
        /// <summary>Round the whole swamp from the ground up, as somebody would who has the hang of it.</summary>
        [UnityTest]
        public IEnumerator Somebody_who_has_the_hang_of_it_hardly_touches_the_ground([Values(11, 1011, 2011, 3011)] int seed)
        {
            Object.Destroy(GameObject.Find("TestFloor"));
            yield return null;
            var swamp = SwampWorld.Build(seed);
            yield return Arm(0, swamp.Start.at, swamp.Start.yaw);
            var pilot = new Pilot(me, swamp.Start.yaw);
            float first = Mathf.Atan2(me.Position.x, me.Position.z);
            var round = Enumerable.Range(1, 6).Select(i => first + i * Mathf.PI / 3).Select(a => new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * 27f).ToArray();
            int next = 0; float t = 0, ground = 0, travelled = 0, top = 0, highest = 0; var before = me.Position;
            while (next < round.Length && t < 40)
            {
                yield return Simulate(1f / 60f, () => pilot.Step(round[next], 1f / 60f));
                t += 1f / 60f; if (me.Grounded) ground += 1f / 60f;
                travelled += (me.Position - before).magnitude; before = me.Position;
                top = Mathf.Max(top, me.Velocity.magnitude); highest = Mathf.Max(highest, me.Position.y - Terra.At(me.Position));
                if (Maths.FlatDistance(me.Position, round[next]) < 9f) next++;
            }
            Debug.Log($"{next} of {round.Length} places in {t:0.0} s: {travelled / t:0.0} m/s on average, {top:0.0} at most, {ground / t:P0} of the time on the ground, up to {highest:0} m above it");
            Assert.AreEqual(round.Length, next, "got all the way round"); Assert.Less(ground / t, .2f); Assert.Greater(travelled / t, 11f);
        }
    }
}
