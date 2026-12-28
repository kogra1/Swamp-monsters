using NUnit.Framework;
using UnityEngine;

namespace SwampMonsters.Tests
{
    public class KnotTests
    {
        // Recorded from the game: a stilt that had been properly walked round, over the first second of reeling in. Each step
        // has how hard the wire pulled, from 0 to 9, and which of the legs it touched. It got away every time.
        static readonly string[] Escapes =
        {
            "0f 9f 0f 0f 0f 0f 0f 0bf 0bf 0bf 0bf 0bf 0f 0f 0f 0f 0bf 0bf 0bf 0f " +
            "9f 0f 0bf 0bf 0bf 0bfh 0bfh 7bfh 9bfh 9fh 0fh 0fh 0bfh 0bfh 9bfh 9fh 9bfh 9fh 9fh 9bfh " +
            "9fh 9fh 9df 9f 0df 9bdf 0df 5bdf 9df 9df 0bdf 8bdf 4df 9df 9bdf 8bdf 7bdf 9bdf 7bdf 9bdf",
            "0dh 9dh 0h 0h 0h 0h 0h 0dh 0dh 0dh 0dh 0dh 0h 0h 0h 0h 0dh 0dh 0dh 0dh " +
            "0dh 0dh 0dfh 0dfh 9dfh 9dfh 0dfh 0dfh 9dfh 0dfh 0dfh 0dfh 9bdfh 0bfh 0bdfh 8bdfh 9dfh 0dfh 9dfh 0bfh " +
            "9bfh 0bh 0bh 0bh 0bh 0bh 4bdh 0bh 4bh 7bdh 9h 0bdh 4bdh 3bdh 4bdh 8bdh 7bh 4bdh 8bdh 0bdh",
            "0h 5h 0h 0h 0h 0h 0h 0h 0h 0h 0h 0h 0h 0h 0h 0h 0h 0h 0h 0fh " +
            "0fh 0fh 0fh 9fh 4dfh 4fh 9dfh 9fh 0fh 0fh 0bdfh 0bdfh 0bdfh 9bdfh 9bfh 9bdfh 0bfh 0bfh 0bh 0bh " +
            "0bdh 9bh 0dh 0h 0h 0bh 9bdh 9h 0h 0bh 0bdh 0bdh 0dh 0dh 0dh 0dh 0dh 0dh 0dh 0dh",
            "0bdfh 0bdfh 0bdfh 0bdfh 0bdfh 0bdfh 0bdfh 0bdfh 0bdfh 1bdfh 0bdfh 0dfh 0bdfh 4bdfh 0bfh 0fh 0f 0fh 0fh 0f " +
            "0bfh 0fh 0bfh 0bfh 0bfh 4bfh 0bfh 0bfh 0bfh 0bfh 0fh 0fh 0fh 0dfh 0dfh 0dfh 0dfh 6dfh 5fh 9fh " +
            "9fh 0fh 0f 0f 0df 0df 0df 0df 0dfh 5dfh 0df 3dfh 0df 4df 0df 0dfh 0f 0f 0f 0fh",
            "0bdfh 0bdfh 0bdfh 0bdfh 0bdfh 0bdfh 0bdfh 0bdfh 0bdfh 0bdfh 0bdfh 0bdfh 0bdfh 2bdfh 2bdfh 0fh 0fh 8fh 0fh 0fh " +
            "0fh 0fh 0fh 0fh 0fh 0fh 0fh 0fh 0fh 0fh 0bfh 0bdfh 4bdfh 0dfh 7dfh 0dfh 5bdfh 0dfh 0dfh 5bdfh " +
            "5dfh 1bdfh 4bdfh 0fh 0fh 0bfh 0bfh 0bfh 5bfh 8bfh 9fh 0h 0bh 0bh 0bh 0bh 0bh 0bh 0bh 0bh",
        };

        static readonly object[] Legs = { new(), new(), new(), new(), new(), new(), new(), new() };

        /// <summary>The time at which the legs count as tied, or -1.</summary>
        static float TiedAt(string steps, int needed = 2, float turns = 0)
        {
            var knot = new Knot();
            float t = 0;
            foreach (string s in steps.Split(' '))
            {
                foreach (char leg in s.Substring(1)) knot.Touch(Legs[leg - 'a']);
                if (knot.Step(1f / 60f, (s[0] - '0') / 9f, needed, turns)) return t;
                t += 1f / 60f;
            }
            return -1;
        }

        static string Repeat(string step, int times) => string.Join(" ", System.Linq.Enumerable.Repeat(step, times));

        [Test]
        public void A_wire_round_the_legs_ties_them_although_it_chatters([Values(0, 1, 2, 3, 4)] int which) => Assert.That(TiedAt(Escapes[which]), Is.InRange(.2f, .9f));

        [Test]
        public void A_steady_pull_ties_two_legs_in_about_a_quarter_of_a_second() => Assert.That(TiedAt(Repeat("9ab", 60)), Is.InRange(.2f, .35f));

        // Somebody ran right round it. That is worth more than any amount of tugging.
        [Test]
        public void A_full_turn_round_the_legs_ties_them_at_the_first_good_pull([Values(0, 1, 2, 3, 4)] int which)
        {
            string loose = Repeat("0bdfh", 10) + " ";
            Assert.AreEqual(-1, TiedAt(loose + Repeat("0bdfh", 60), 2, 1.1f), "but not before");
            Assert.That(TiedAt(loose + "1bdfh 0bdfh 0bdfh 2bdfh 2dfh " + Repeat("0fh", 60), 2, 1.1f), Is.InRange(.16f, .4f));
            Assert.That(TiedAt(Escapes[which], 2, 1.1f), Is.InRange(.02f, .5f));
        }

        // A lurching monster swings out of the loop and back. Having been run round a moment ago still counts, for that moment.
        [TestCase(.2f, true), TestCase(1.5f, false)]
        public void A_full_turn_is_remembered_for_a_moment(float later, bool ties)
        {
            var knot = new Knot();
            bool tied = false;
            void Step(float pull, float turns) { knot.Touch(Legs[0]); knot.Touch(Legs[1]); tied |= knot.Step(1f / 60f, pull, 2, turns); }
            for (int i = 0; i < 30; i++) Step(0, 1.15f);
            for (float t = 0; t < later; t += 1f / 60f) Step(0, .4f);
            Step(.4f, .4f);
            for (int i = 0; i < 5; i++) Step(0, .4f);
            Assert.AreEqual(ties, tied);
        }

        [Test]
        public void One_leg_is_never_tied([Values(0f, 2f)] float turns) => Assert.AreEqual(-1, TiedAt(Repeat("9a", 120), 2, turns));

        [Test]
        public void A_loose_wire_ties_nothing() => Assert.AreEqual(-1, TiedAt(Repeat("0abcd", 120)));

        [Test]
        public void A_short_tug_ties_nothing() => Assert.AreEqual(-1, TiedAt(Repeat("9ab", 3) + " " + Repeat("0ab", 60)));

        [Test]
        public void Bigger_things_need_more_legs_in_it()
        {
            Assert.AreEqual(-1, TiedAt(Repeat("9ab", 120), 3));
            Assert.Greater(TiedAt(Repeat("9abc", 60), 3), 0);
        }

        [Test]
        public void Legs_come_free_soon_after_the_wire_goes_slack()
        {
            var knot = new Knot();
            for (int i = 0; i < 60; i++) { knot.Touch(Legs[0]); knot.Touch(Legs[1]); knot.Step(1f / 60f, 1, 2); }
            int left = 0;
            for (int i = 0; i < 60; i++) if (knot.Step(1f / 60f, 0, 2)) left++;
            Assert.Less(left, 20);
        }
    }

    public class WireTests
    {
        const float Dt = 1f / 60f;
        static readonly System.Func<float, float, float> NoGround = (_, _) => -100f;

        static WireObstacle Post(float x, float z, float r = .1f, int body = 7) => new()
        { A0 = new(x, -5, z), B0 = new(x, 5, z), A1 = new(x, -5, z), B1 = new(x, 5, z), Radius = r, Body = body, Key = body };

        // Thrown at the speed the game throws it, from the hand and, to tie two things together, from the far end.
        [Test]
        public void A_thrown_end_takes_the_wire_with_it_without_folding_it_up([Values(true, false)] bool hook)
        {
            var w = new WireSolver();
            Vector3 still = new(0, 1.3f, 0), thrown = still;
            w.Reset(thrown, still, .4f);
            float straight = 0, longest = 0;
            for (int i = 0; i < 22; i++)
            {
                thrown += new Vector3(.05f, .01f, .86f);
                straight = (thrown - still).magnitude;
                w.RestLength = Mathf.Max(w.RestLength, straight * 1.01f + .05f, w.PathLength);
                w.Step(Dt, hook ? thrown : still, hook ? still : thrown, System.Array.Empty<WireObstacle>(), 0, NoGround, hook ? 1 : -1);
            }
            for (int k = 0; k + 1 < w.Count; k++) longest = Mathf.Max(longest, (w.Points[k] - w.Points[k + 1]).magnitude);
            Assert.Less(w.PathLength, straight * 1.04f + .1f); Assert.Less(longest, .45f);
        }

        // The hook sits on a leg, with others swinging about next to it, so something is nearly always touching the wire there.
        [Test]
        public void A_leg_brushing_the_wire_beside_the_hook_does_not_fling_it([Values(.02f, .06f, .15f)] float ahead)
        {
            var w = new WireSolver();
            Vector3 hook = new(0, 1, 0), hand = new(0, 1.3f, 6);
            w.Reset(hook, hand, 6.1f);
            float longest = 0;
            for (int i = 0; i < 180; i++)
            {
                WireObstacle leg = Post(Mathf.Sin(i * .35f) * .12f, ahead, .07f), before = Post(Mathf.Sin((i - 1) * .35f) * .12f, ahead, .07f);
                leg.A0 = before.A1; leg.B0 = before.B1;
                w.Step(Dt, hook, hand, new[] { leg }, 1, NoGround);
                for (int k = 0; k + 1 < w.Count; k++) longest = Mathf.Max(longest, (w.Points[k] - w.Points[k + 1]).magnitude);
            }
            Assert.Less(longest, .7f, "longest piece, of about .28");
        }

        [Test]
        public void Knows_how_far_round_something_it_goes()
        {
            var w = new WireSolver();
            w.Reset(new Vector3(0, 0, -3), new Vector3(0, 0, 3), 7);
            Assert.AreEqual(Mathf.Atan2(3, .5f) / Mathf.PI, Mathf.Abs(w.Turns(new Vector3(.5f, 0, 0))), .002f, "passing close by is nearly half a turn");
            var points = w.Points;
            for (int i = 0; i < w.Count; i++) { float a = Mathf.PI * 2 * 1.25f * i / (w.Count - 1f); points[i] = new Vector3(Mathf.Sin(a) * 2, i * .02f, Mathf.Cos(a) * 2); }
            Assert.AreEqual(1.25f, Mathf.Abs(w.Turns(Vector3.zero)), .01f); Assert.AreEqual(0, w.Turns(new Vector3(9, 0, 0)), .1f);
        }

        // Signed turns the wire makes around a vertical post.
        static float Turns(WireSolver w, float x, float z)
        {
            float a = 0;
            for (int i = 0; i + 1 < w.Count; i++)
                a += Vector2.SignedAngle(new Vector2(w.Points[i].x - x, w.Points[i].z - z), new Vector2(w.Points[i + 1].x - x, w.Points[i + 1].z - z));
            return a / 360f;
        }

        static float Clearance(WireSolver w, float x, float z)
        {
            float best = 99;
            for (int i = 0; i + 1 < w.Count; i++)
            {
                WireSolver.ClosestSegments(w.Points[i], w.Points[i + 1], new(x, -5, z), new(x, 5, z), out _, out _, out var a, out var b);
                best = Mathf.Min(best, Vector3.Distance(a, b));
            }
            return best;
        }

        [Test]
        public void Slack_wire_sags_and_keeps_its_length()
        {
            var w = new WireSolver(); Vector3 a = Vector3.zero, b = new(4, 0, 0);
            w.Reset(a, b, 6f);
            for (int i = 0; i < 180; i++) w.Step(Dt, a, b, null, 0, NoGround);
            Assert.Less(w.Points[w.Count / 2].y, -1f);
            Assert.AreEqual(6f, w.PathLength, .15f);
        }

        [Test]
        public void Taut_wire_is_a_straight_line()
        {
            var w = new WireSolver(); Vector3 a = Vector3.zero, b = new(8, 0, 0);
            w.Reset(a, b, 7.6f);
            for (int i = 0; i < 120; i++) w.Step(Dt, a, b, null, 0, NoGround);
            for (int i = 0; i < w.Count; i++) Assert.Less(Mathf.Abs(w.Points[i].y) + Mathf.Abs(w.Points[i].z), .05f, "point " + i);
            Assert.AreEqual(.4f, w.PathLength - w.RestLength, .03f);
        }

        // 0 = just taut. 0.3 = a tethered monster has been hit by the hammer and the wire is badly overstretched.
        [TestCase(0f), TestCase(.3f)]
        public void Running_past_a_thin_post_bends_the_wire_around_it(float overstretch)
        {
            var w = new WireSolver(); var post = new[] { Post(3, 0) }; Vector3 a = Vector3.zero, b = new(6, 0, -3), at = new(3, 0, 0);
            w.Reset(a, b, 7f);
            for (int i = 0; i < 60; i++) w.Step(Dt, a, b, post, 1, NoGround);
            for (int i = 0; i < 90; i++)
            {
                b += new Vector3(-.02f, 0, 8f * Dt);
                w.RestLength = Mathf.Max(7f, ((at - a).magnitude + (b - at).magnitude) / (1.02f + overstretch));
                w.Step(Dt, a, b, post, 1, NoGround);
            }
            Assert.Greater(Clearance(w, 3, 0), .09f);
            Assert.Greater(Mathf.Abs(Turns(w, 3, 0)), .5f, "the wire still passes on the side it started on");
        }

        [Test]
        public void Circling_a_post_winds_the_wire_and_reeling_keeps_the_turns()
        {
            var w = new WireSolver(); var post = new[] { Post(0, 0) }; Vector3 a = new(-3, 0, .1f), b = new(3, 0, .2f);
            w.Reset(a, b, 6.2f);
            float ang = 0;
            for (int i = 0; i < 420; i++)
            {
                ang = Mathf.Min(ang + 2.2f * Dt * 60f / 60f, 4 * Mathf.PI);
                b = new Vector3(Mathf.Cos(ang) * 3, 0, Mathf.Sin(ang) * 3);
                w.RestLength = 8.5f; w.Step(Dt, a, b, post, 1, NoGround);
            }
            float before = Turns(w, 0, 0);
            Assert.AreEqual(2f, Mathf.Abs(before), .65f, "two laps leave about two turns");
            for (int i = 0; i < 120; i++) { w.RestLength = Mathf.Max(w.RestLength - 3f * Dt, 5f); w.Step(Dt, a, b, post, 1, NoGround); }
            Assert.AreEqual(before, Turns(w, 0, 0), .1f);
            Assert.Greater(Clearance(w, 0, 0), .085f);
        }

        [Test]
        public void A_fast_limb_cannot_pass_through_a_taut_wire()
        {
            var w = new WireSolver(); Vector3 a = Vector3.zero, b = new(6, 0, 0); w.Reset(a, b, 6.8f);
            float z = -2; for (int i = 0; i < 60; i++) w.Step(Dt, a, b, null, 0, NoGround);
            for (int i = 0; i < 24; i++)
            {
                var p = Post(3, z); z += 10f * Dt; var q = Post(3, z);
                var o = new WireObstacle { A0 = p.A0, B0 = p.B0, A1 = q.A0, B1 = q.B0, Radius = .1f, Body = 1, Key = 1 };
                w.Step(Dt, a, b, new[] { o }, 1, NoGround);
            }
            Assert.Greater(z, 1.5f);
            Assert.Greater(w.Points[w.Count / 2].z, z - .3f, "the wire was carried along in front of the limb");
        }

        [Test]
        public void Contacts_say_which_body_the_wire_presses_on()
        {
            var w = new WireSolver(); var posts = new[] { Post(3, .0f, .2f, 11), Post(3, 4f, .2f, 22) }; Vector3 a = new(0, 0, -1), b = new(6, 0, -1);
            w.Reset(a, b, 6f);
            a.z = b.z = -.9f;
            for (int i = 0; i < 120; i++) { a.z = b.z = Mathf.MoveTowards(a.z, 1.5f, 3 * Dt); w.RestLength = 6.2f; w.Step(Dt, a, b, posts, 2, NoGround); }
            bool hit11 = false, hit22 = false; var push = Vector3.zero;
            foreach (var c in w.Contacts) { hit11 |= c.Body == 11; hit22 |= c.Body == 22; if (c.Body == 11) push += c.Pull; }
            Assert.IsTrue(hit11); Assert.IsFalse(hit22);
            Assert.Greater(push.z, .5f, "tension pushes the post toward the wire's ends");
        }

        [Test]
        public void Wire_rests_on_the_ground()
        {
            var w = new WireSolver(); Vector3 a = new(0, 1, 0), b = new(3, 1, 0); w.Reset(a, b, 8f);
            for (int i = 0; i < 240; i++) w.Step(Dt, a, b, null, 0, (_, _) => 0f);
            for (int i = 0; i < w.Count; i++) Assert.GreaterOrEqual(w.Points[i].y, -1e-3f);
            Assert.Less(w.Points[w.Count / 2].y, .1f, "the slack has fallen onto the ground");
        }

        [Test]
        public void Slack_wire_lies_in_curves_not_zigzags()
        {
            var w = new WireSolver(); Vector3 a = new(-2, .5f, 0), b = new(2, .5f, 0); w.Reset(a, b, 4f);
            for (int i = 0; i < 160; i++) { if (i < 40) w.RestLength += .1f; w.Step(Dt, a, b, null, 0, (_, _) => 0f); }
            float sharpest = 0, sum = 0;
            for (int i = 1; i + 1 < w.Count; i++) { float bend = Vector3.Angle(w.Points[i] - w.Points[i - 1], w.Points[i + 1] - w.Points[i]); sharpest = Mathf.Max(sharpest, bend); sum += bend / (w.Count - 2); }
            Debug.Log($"sharpest bend {sharpest:0}, average {sum:0}, path {w.PathLength:0.0} of {w.RestLength:0.0}");
            Assert.Less(sharpest, 80f); Assert.Less(sum, 40f);
        }

        [Test]
        public void Changing_length_adds_and_removes_points_without_a_jump()
        {
            var w = new WireSolver(); Vector3 a = Vector3.zero, b = new(3, 0, 0); w.Reset(a, b, 4f);
            for (int i = 0; i < 60; i++) w.Step(Dt, a, b, null, 0, NoGround);
            int n0 = w.Count; var p0 = w.Points[3];
            for (int i = 0; i < 60; i++) { w.RestLength += 4f * Dt; b.x += 4f * Dt; w.Step(Dt, a, b, null, 0, NoGround); }
            Assert.Greater(w.Count, n0 + 8);
            for (int i = 0; i < 200; i++) { w.RestLength = Mathf.Max(.5f, w.RestLength - 5f * Dt); b.x = Mathf.Max(.4f, b.x - 5f * Dt); w.Step(Dt, a, b, null, 0, NoGround); }
            Assert.Less(w.Count, 6); Assert.Less((w.Points[w.Count - 1] - b).magnitude, 1e-4f);
        }
    }

    public class PulleyTests
    {
        const float Dt = 1f / 60f;
        static PulleyBody Ball(float mass, Vector3 at, Vector3 v) => new() { Com = at, Velocity = v, InvMass = 1f / mass, InvInertia = Vector3.one / (mass * .1f), Rotation = Quaternion.identity };

        static float Rate(PulleyBody[] b, PulleyPoint[] p)
        {
            float r = 0; foreach (var q in p) r -= Vector3.Dot(q.Pull, b[q.Body].Velocity + Vector3.Cross(b[q.Body].AngularVelocity, q.Point - b[q.Body].Com)); return r;
        }

        static (PulleyBody[], PulleyPoint[]) Pair(float m1, float m2, float separating) => (
            new[] { Ball(m1, Vector3.zero, Vector3.left * separating), Ball(m2, Vector3.right * 5, Vector3.zero) },
            new[] { new PulleyPoint { Body = 0, Point = Vector3.zero, Pull = Vector3.right }, new PulleyPoint { Body = 1, Point = Vector3.right * 5, Pull = Vector3.left } });

        [Test]
        public void Slack_wire_pulls_nobody()
        {
            var (b, p) = Pair(10, 10, 0);
            Assert.AreEqual(0f, Pulley.Solve(b, 2, p, 2, stretch: -1f, reelSpeed: 0, Dt, 1e6f));
        }

        [Test]
        public void Taut_wire_stops_its_ends_from_separating()
        {
            var (b, p) = Pair(10, 40, 6f);
            Pulley.Solve(b, 2, p, 2, 0f, 0f, Dt, 1e6f); Pulley.Apply(b, 2);
            Assert.AreEqual(0f, Rate(b, p), 1e-3f);
        }

        [Test]
        public void Pull_conserves_momentum_and_moves_the_light_body_more()
        {
            var (b, p) = Pair(10, 90, 0f);
            Pulley.Solve(b, 2, p, 2, 0f, reelSpeed: 5f, Dt, 1e6f); Pulley.Apply(b, 2);
            Assert.Less((b[0].Velocity * 10 + b[1].Velocity * 90).magnitude, 1e-3f);
            Assert.AreEqual(4.5f, b[0].Velocity.x, 1e-2f); Assert.AreEqual(-.5f, b[1].Velocity.x, 1e-2f);
        }

        [Test]
        public void Tension_never_exceeds_the_limit()
        {
            var (b, p) = Pair(500, 500, 20f);
            Assert.AreEqual(1500f, Pulley.Solve(b, 2, p, 2, 1f, 5f, Dt, 1500f), 1e-2f);
            Pulley.Apply(b, 2);
            Assert.AreEqual(1500f * Dt / 500f, b[1].Velocity.magnitude, 1e-4f);
        }

        [Test]
        public void A_body_in_the_bend_is_squeezed_towards_both_ends()
        {
            var b = new[] { Ball(20, Vector3.zero, Vector3.zero), Ball(1e9f, Vector3.one, Vector3.zero) };
            var pull = (new Vector3(1, 0, 1).normalized + new Vector3(-1, 0, 1).normalized);
            var p = new[] { new PulleyPoint { Body = 0, Point = Vector3.zero, Pull = pull } };
            Pulley.Solve(b, 2, p, 1, 0f, 4f, Dt, 1e6f); Pulley.Apply(b, 2);
            Assert.Greater(b[0].Velocity.z, 1f); Assert.AreEqual(0f, b[0].Velocity.x, 1e-4f);
        }
    }
}
