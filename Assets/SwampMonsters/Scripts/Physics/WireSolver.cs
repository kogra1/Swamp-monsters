using System;
using System.Collections.Generic;
using UnityEngine;

namespace SwampMonsters
{
    /// <summary>A capsule the wire cannot pass through, given at the start (0) and end (1) of the physics step.</summary>
    public struct WireObstacle
    {
        public Vector3 A0, B0, A1, B1;
        public float Radius;
        /// <summary>Caller's index for the rigidbody behind this capsule, or -1 for scenery.</summary>
        public int Body;
        /// <summary>Identifies the same capsule from one step to the next.</summary>
        public int Key;
    }

    /// <summary>
    /// The shape of the wire: a chain of points that hangs, drapes and wraps around capsules. It decides only where the wire
    /// runs. How hard it pulls on things is worked out from that path by <see cref="Pulley"/>.
    /// </summary>
    public sealed class WireSolver
    {
        public const float SegmentLength = .28f, Thickness = .03f;
        const int MaxPoints = 180, Substeps = 6;
        const float Margin = .45f, MemoryRange = .25f, MaxFix = .04f;

        public readonly Vector3[] Points = new Vector3[MaxPoints];
        public int Count { get; private set; }
        /// <summary>How much wire is paid out. Points are added or removed at the B end to match, like a reel.</summary>
        public float RestLength;
        public float PathLength { get; private set; }
        /// <summary>Where the wire presses on moving bodies, valid after <see cref="Step"/>.</summary>
        public readonly List<PulleyPoint> Contacts = new();

        public float Gravity = 16f;

        struct Pair { public int Seg, Obs; public Vector3 N; public bool Near; public float S; public bool Touch; }

        readonly Vector3[] prev = new Vector3[MaxPoints];
        readonly float[] load = new float[MaxPoints];
        Pair[] pairs = new Pair[256];
        int pairCount;
        readonly Dictionary<long, Vector3> memory = new();
        WireObstacle[] obstacles;

        public void Reset(Vector3 a, Vector3 b, float length)
        {
            RestLength = length;
            Count = Mathf.Clamp(Mathf.RoundToInt(length / SegmentLength), 1, MaxPoints - 1) + 1;
            for (int i = 0; i < Count; i++) Points[i] = prev[i] = Vector3.Lerp(a, b, i / (Count - 1f));
            memory.Clear();
            Contacts.Clear();
            Measure();
        }

        /// <summary>Puts the wire along a course that has been worked out already, pulled tight.</summary>
        public void Lay(Vector3 a, List<Vector3> corners, Vector3 b)
        {
            RestLength = PathLength = Span.Along(a, corners, b);
            Count = Mathf.Clamp(Mathf.RoundToInt(RestLength / SegmentLength), 1, MaxPoints - 1) + 1;
            Span.Spread(a, corners, b, Points, Count);
            Array.Copy(Points, prev, Count);
            memory.Clear();
            Contacts.Clear();
        }

        /// <summary>Takes the way off the wire, for when a thrown end lands. Otherwise the rest flies on and lands in a heap.</summary>
        public void Settle() { for (int i = 0; i < Count; i++) prev[i] = Vector3.Lerp(Points[i], prev[i], .1f); }

        /// <param name="thrown">Whether the B end is in the air. The rest of the wire follows it.</param>
        public void Step(float dt, Vector3 endA, Vector3 endB, WireObstacle[] obs, int obsCount, Func<float, float, float> ground, bool thrown = false)
        {
            FitPointCount();
            obstacles = obs;
            FindPairs(obsCount, endA, endB);

            int last = Count - 1;
            float rest = RestLength / last, h = dt / Substeps, maxMove = 40f * h;
            var fall = new Vector3(0, -Gravity * h * h, 0);
            Vector3 a0 = Points[0], b0 = Points[last];
            bool taut = PathLength > RestLength;

            for (int k = 1; k <= Substeps; k++)
            {
                float t = k / (float)Substeps, t0 = (k - 1) / (float)Substeps;
                float drag = taut ? .93f : .992f;
                for (int i = 1; i < last; i++)
                {
                    var move = (Points[i] - prev[i]) * drag;
                    if (move.sqrMagnitude > maxMove * maxMove) move = move.normalized * maxMove;
                    prev[i] = Points[i];
                    Points[i] += move + fall;
                }
                Points[0] = Vector3.Lerp(a0, endA, t);
                Points[last] = Vector3.Lerp(b0, endB, t);

                if (thrown) Trail(rest, last);
                else if (!taut) Unkink(last);
                for (int it = 0; it < 3; it++)
                {
                    for (int i = 0; i < last; i++) Stretch(i, rest, last);
                    PushOut(t, last);
                    for (int i = last - 1; i >= 0; i--) Stretch(i, rest, last);
                    PushOut(t, last);
                }
                Grip(t0, t, last);
                for (int i = 1; i < last; i++)
                {
                    float floor = ground(Points[i].x, Points[i].z) + Thickness;
                    if (Points[i].y >= floor) continue;
                    var p = Vector3.Lerp(Points[i], prev[i], .35f);
                    p.y = floor;
                    Points[i] = p;
                }
            }

            memory.Clear();
            for (int i = 0; i < pairCount; i++)
                if (pairs[i].Near) memory[Key(pairs[i].Seg, obs[pairs[i].Obs].Key)] = pairs[i].N;
            Measure();
            CollectContacts(last);
        }

        void FitPointCount()
        {
            float want = Mathf.Clamp(RestLength / SegmentLength, 1f, MaxPoints - 1f);
            while (Count - 1 < want - .6f && Count < MaxPoints)
            {
                // The point that was in the hand becomes free wire, and a new one takes its place there.
                Points[Count] = Points[Count - 1];
                prev[Count] = prev[Count - 1];
                Count++;
            }
            while (Count - 1 > want + .6f && Count > 2)
            {
                Points[Count - 2] = Points[Count - 1];
                prev[Count - 2] = prev[Count - 1];
                Count--;
            }
        }

        void FindPairs(int obsCount, Vector3 endA, Vector3 endB)
        {
            pairCount = 0;
            for (int o = 0; o < obsCount; o++)
            {
                ref var c = ref obstacles[o];
                float r = c.Radius + Margin;
                var min = Vector3.Min(Vector3.Min(c.A0, c.B0), Vector3.Min(c.A1, c.B1)) - new Vector3(r, r, r);
                var max = Vector3.Max(Vector3.Max(c.A0, c.B0), Vector3.Max(c.A1, c.B1)) + new Vector3(r, r, r);
                for (int i = 0; i + 1 < Count; i++)
                {
                    Vector3 p = Points[i], q = Points[i + 1];
                    if (i == 0) p = Vector3.Lerp(p, endA, .5f);
                    if (i == Count - 2) q = Vector3.Lerp(q, endB, .5f);
                    if ((p.x < min.x && q.x < min.x) || (p.x > max.x && q.x > max.x) || (p.y < min.y && q.y < min.y) ||
                        (p.y > max.y && q.y > max.y) || (p.z < min.z && q.z < min.z) || (p.z > max.z && q.z > max.z)) continue;
                    if (pairCount == pairs.Length) Array.Resize(ref pairs, pairs.Length * 2);
                    var pair = new Pair { Seg = i, Obs = o };
                    pair.Near = memory.TryGetValue(Key(i, c.Key), out pair.N);
                    pairs[pairCount++] = pair;
                }
            }
        }

        static long Key(int seg, int obstacle) => ((long)seg << 32) | (uint)obstacle;

        void Stretch(int i, float rest, int last)
        {
            var d = Points[i + 1] - Points[i];
            float len = d.magnitude;
            if (len < 1e-6f) return;
            float fix = (len - rest) / len;
            if (fix < 0) fix *= .1f;             // a cable resists being pulled far more than being bunched up
            fix = Mathf.Min(fix, MaxFix / len);  // small moves, so PushOut always gets a look before a limb is skipped
            if (i == 0 && last == 1) return;
            if (i == 0) Points[1] -= d * fix;
            else if (i + 1 == last) Points[i] += d * fix;
            else { Points[i] += d * (fix * .5f); Points[i + 1] -= d * (fix * .5f); }
        }

        // Behind a thrown end the wire simply follows, each point the one in front. Relaxing it bit by bit is far too slow for
        // that: it piles up behind the hook in folds.
        void Trail(float rest, int last)
        {
            for (int i = last - 1; i > 0; i--)
            {
                var d = Points[i] - Points[i + 1];
                float len = d.magnitude;
                if (len <= rest) break;
                var move = d * (rest / len - 1f);
                Points[i] += move;
                prev[i] += move;
            }
        }

        // Wire is springy: where there is slack to spare it lies in loops, it does not fold up like string.
        void Unkink(int last)
        {
            for (int i = 1; i < last; i++)
            {
                var d = (Points[i - 1] + Points[i + 1]) * .5f - Points[i];
                Points[i] += d * .3f;
                if (i > 1) Points[i - 1] -= d * .15f;
                if (i + 1 < last) Points[i + 1] -= d * .15f;
            }
        }

        void PushOut(float t, int last)
        {
            for (int k = 0; k < pairCount; k++)
            {
                ref var pair = ref pairs[k];
                ref var c = ref obstacles[pair.Obs];
                Vector3 a = Vector3.LerpUnclamped(c.A0, c.A1, t), b = Vector3.LerpUnclamped(c.B0, c.B1, t);
                int i = pair.Seg;
                ClosestSegments(Points[i], Points[i + 1], a, b, out float s, out _, out var on, out var core);
                var gap = on - core;
                float dist = gap.magnitude, reach = c.Radius + Thickness;
                pair.S = s;
                pair.Touch = false;

                float depth;
                if (pair.Near && dist < reach + MemoryRange && Vector3.Dot(gap, pair.N) < 0)
                {
                    // The segment jumped to the far side since we last looked. Send it back the way it came, or thin limbs
                    // would slip through a tight wire.
                    depth = reach - Vector3.Dot(gap, pair.N);
                }
                else
                {
                    if (dist > 1e-5f) pair.N = gap / dist;
                    else if (!pair.Near) continue;
                    pair.Near = dist < c.Radius + MemoryRange;
                    depth = reach - dist;
                }
                if (depth <= 0) { pair.Touch = depth > -.01f; continue; }
                pair.Touch = true;

                float wa = i == 0 ? 0 : 1 - s, wb = i + 1 == last ? 0 : s;
                // Right beside a pinned end, moving the free point hardly moves the wire where it is touched. Dividing by how
                // little would throw that point metres away, so there it does what it reasonably can and no more.
                float sum = Mathf.Max(wa * wa + wb * wb, .25f);
                Points[i] += pair.N * (depth * wa / sum);
                Points[i + 1] += pair.N * (depth * wb / sum);
            }
        }

        // Along a limb the wire grips, so loops do not slide off the end. Around it the wire runs freely, so reeling in
        // one end still tightens the whole loop.
        void Grip(float t0, float t1, int last)
        {
            for (int k = 0; k < pairCount; k++)
            {
                if (!pairs[k].Touch) continue;
                ref var c = ref obstacles[pairs[k].Obs];
                var axis = (c.B1 - c.A1).normalized;
                var carried = ((c.A1 - c.A0) + (c.B1 - c.B0)) * (.5f * (t1 - t0));
                for (int e = 0; e < 2; e++)
                {
                    int i = pairs[k].Seg + e;
                    if (i == 0 || i == last) continue;
                    var slip = Points[i] - prev[i] - carried;
                    float along = Vector3.Dot(slip, axis);
                    float w = e == 0 ? 1 - pairs[k].S : pairs[k].S;
                    Points[i] -= axis * (along * .8f * w);
                    prev[i] += (slip - axis * along) * (.1f * w);
                }
            }
        }

        /// <summary>How many times the wire goes round an upright line through this point. Which way round gives the sign.</summary>
        public float Turns(Vector3 around)
        {
            float sum = 0;
            for (int i = 0; i + 1 < Count; i++)
            {
                Vector3 p = Points[i] - around, q = Points[i + 1] - around;
                sum += Mathf.Atan2(p.z * q.x - p.x * q.z, p.x * q.x + p.z * q.z);
            }
            return sum / (Mathf.PI * 2);
        }

        void Measure()
        {
            float sum = 0;
            for (int i = 0; i + 1 < Count; i++) sum += Vector3.Distance(Points[i], Points[i + 1]);
            PathLength = sum;
        }

        void CollectContacts(int last)
        {
            Contacts.Clear();
            Array.Clear(load, 0, Count);
            for (int k = 0; k < pairCount; k++)
            {
                if (!pairs[k].Touch) continue;
                load[pairs[k].Seg] += 1 - pairs[k].S;
                load[pairs[k].Seg + 1] += pairs[k].S;
            }
            for (int k = 0; k < pairCount; k++)
            {
                if (!pairs[k].Touch || obstacles[pairs[k].Obs].Body < 0) continue;
                for (int e = 0; e < 2; e++)
                {
                    int i = pairs[k].Seg + e;
                    float w = e == 0 ? 1 - pairs[k].S : pairs[k].S;
                    if (i == 0 || i == last || w < .01f) continue;
                    var pull = (Points[i + 1] - Points[i]).normalized + (Points[i - 1] - Points[i]).normalized;
                    Contacts.Add(new PulleyPoint { Body = obstacles[pairs[k].Obs].Body, Point = Points[i], Pull = pull * (w / Mathf.Max(1f, load[i])) });
                }
            }
        }

        /// <summary>Closest points between segments p1-q1 and p2-q2 (Ericson, Real-Time Collision Detection 5.1.9).</summary>
        public static void ClosestSegments(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2, out float s, out float t, out Vector3 c1, out Vector3 c2)
        {
            Vector3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
            float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r);
            const float Eps = 1e-9f;
            if (a <= Eps) { s = 0; t = e <= Eps ? 0 : Mathf.Clamp01(f / e); }
            else
            {
                float c = Vector3.Dot(d1, r);
                if (e <= Eps) { t = 0; s = Mathf.Clamp01(-c / a); }
                else
                {
                    float b = Vector3.Dot(d1, d2), denom = a * e - b * b;
                    s = denom > Eps ? Mathf.Clamp01((b * f - c * e) / denom) : .5f;
                    t = (b * s + f) / e;
                    if (t < 0) { t = 0; s = Mathf.Clamp01(-c / a); }
                    else if (t > 1) { t = 1; s = Mathf.Clamp01((b - c) / a); }
                }
            }
            c1 = p1 + d1 * s;
            c2 = p2 + d2 * t;
        }
    }
}
