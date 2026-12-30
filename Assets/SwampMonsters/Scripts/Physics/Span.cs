using System.Collections.Generic;
using UnityEngine;

namespace SwampMonsters
{
    /// <summary>
    /// The course of a wire with somebody's whole weight on it: dead straight, except where it goes round something solid.
    /// The chain in <see cref="WireSolver"/> is right for wire that hangs and wraps, but it trails behind a person flying at
    /// twenty metres a second, and a swing needs to know its radius exactly.
    /// </summary>
    public sealed class Span
    {
        const float Off = .08f, Near = .15f;
        const int Most = 60;

        /// <summary>Where it turns, from the hook outwards.</summary>
        public readonly List<Vector3> Corners = new();
        /// <summary>From the hook to the hand, round every corner.</summary>
        public float Length { get; private set; }
        /// <summary>The far end of the last straight piece: what the hand is hanging from.</summary>
        public Vector3 Bend { get; private set; }

        public void Clear() => Corners.Clear();

        /// <summary>Call once a step with both ends, after they have moved a little.</summary>
        public void Follow(Vector3 hook, Vector3 hand)
        {
            while (Corners.Count > 0 && Open(hand, Corners.Count > 1 ? Corners[^2] : hook, out _)) Corners.RemoveAt(Corners.Count - 1);
            for (int i = 0; i < 6 && Corners.Count < Most; i++)
            {
                var last = Corners.Count > 0 ? Corners[^1] : hook;
                if (Open(hand, last, out var hit)) break;
                var at = hit.point + hit.normal * Off;
                if ((at - last).sqrMagnitude < Off * Off) break;
                Corners.Add(at);
            }
            Bend = Corners.Count > 0 ? Corners[^1] : hook;
            Length = Along(hook, Corners, hand);
        }

        static bool Open(Vector3 hand, Vector3 end, out RaycastHit hit)
        {
            var way = end - hand;
            float far = way.magnitude - Near;      // what an end is stuck in is not in its way
            hit = default;
            return far <= 0 || !Physics.Raycast(hand, way, out hit, far, Layers.WorldMask, QueryTriggerInteraction.Ignore);
        }

        public static float Along(Vector3 a, List<Vector3> corners, Vector3 b)
        {
            float sum = 0;
            for (int i = 0; i <= corners.Count; i++) sum += Vector3.Distance(i == 0 ? a : corners[i - 1], i == corners.Count ? b : corners[i]);
            return sum;
        }

        /// <summary>Puts points along it, evenly spaced, with the first and the last on the ends.</summary>
        public static void Spread(Vector3 a, List<Vector3> corners, Vector3 b, Vector3[] into, int count)
        {
            float gap = Along(a, corners, b) / (count - 1), gone = 0;
            int leg = 0;
            for (int i = 0; i < count - 1; i++)
            {
                Vector3 from, to;
                float length;
                while (true)
                {
                    from = leg == 0 ? a : corners[leg - 1];
                    to = leg == corners.Count ? b : corners[leg];
                    length = Vector3.Distance(from, to);
                    if (i * gap - gone <= length || leg == corners.Count) break;
                    gone += length;
                    leg++;
                }
                into[i] = Vector3.Lerp(from, to, length > 1e-5f ? (i * gap - gone) / length : 0);
            }
            into[count - 1] = b;
        }
    }
}
