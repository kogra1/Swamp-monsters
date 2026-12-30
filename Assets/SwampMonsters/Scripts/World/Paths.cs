using System;
using System.Collections.Generic;
using UnityEngine;

namespace SwampMonsters
{
    /// <summary>
    /// The way to the player on foot. For each size of monster there is a map of how much room there is where, measured from
    /// what really stands there, and distances that spread out from the player across it. A monster walks down those, and cuts
    /// every corner where it can see that there is room.
    /// </summary>
    public sealed class Paths
    {
        const float Refresh = .35f;
        /// <summary>How wide a square of the map is, and how many of them there are each way.</summary>
        readonly float cell;
        readonly int side;

        /// <summary>How much room a kind of monster needs, and between which heights above the ground its body is.</summary>
        readonly struct Size
        {
            public readonly float Girth, Body, Enough, Plenty, Low, High;
            /// <summary>Whether it goes through houses as well as round them.</summary>
            public readonly bool Wades;
            public Size(float girth, float body, float enough, float plenty, float low, float high, bool wades = false) { Girth = girth; Body = body; Enough = enough; Plenty = plenty; Low = low; High = high; Wades = wades; }
        }

        static readonly Size[] beasts =
        {
            new(.6f, .7f, 1f, 1.5f, .1f, .8f),           // wyrms
            new(1f, .7f, 1.1f, 1.8f, .25f, 3.5f),        // ticks and stilts
            new(1.7f, 1.15f, 1.7f, 2.6f, .3f, 1.9f),     // slabs
            new(3.4f, 2.1f, 2.9f, 4f, 2.8f, 7.2f),       // Grandfather, who steps over the rest
        };

        // They step over whatever does not reach their knees.
        static readonly Size[] titans =
        {
            new(1.45f, 1.3f, 2.1f, 3f, 3.4f, 8.5f),      // gawpers and bolters
            new(2f, 1.7f, 2.7f, 3.8f, 3.4f, 12f),        // bulwarks
            new(4f, 2.7f, 3.8f, 5.4f, 3.6f, 14f, true),  // the Steeplejack
        };

        // How much room there is, and what a step there costs. Even no room is not impossible: something may start there. No body
        // is taken to be smaller than a cell, so that nothing thin slips through between two of them.
        const byte Plenty = 0, Enough = 1, Tight = 2, None = 3;
        static readonly int[] price = { 1, 2, 9, 40 };
        /// <summary>What a step costs through something that gives way. Most of the time he would rather take the street.</summary>
        const int Smash = 4;
        const int Straight = 5, Slanted = 7, Swim = 3;

        sealed class Map
        {
            public readonly Size Size;
            public readonly byte[] Room, Cost;
            public readonly int[] Far;
            public int Goal = -1;
            public float Made;
            public Map(Size size, int cells) { Size = size; Room = new byte[cells]; Cost = new byte[cells]; Far = new int[cells]; }
        }

        readonly SwampWorld world;
        readonly Map[] maps;
        readonly List<int>[] ring = new List<int>[Slanted * 40 + 1];

        /// <summary>Takes its measurements at once, so everything has to be in its place.</summary>
        public Paths(SwampWorld world)
        {
            this.world = world;
            bool town = world.Level == Level.Titans;
            (cell, side) = town ? (1.75f, 128) : (1.25f, 84);
            var sizes = town ? titans : beasts;
            maps = new Map[sizes.Length];
            for (int i = 0; i < ring.Length; i++) ring[i] = new List<int>();
            Physics.SyncTransforms();
            for (int i = 0; i < maps.Length; i++)
            {
                var m = maps[i] = new Map(sizes[i], side * side);
                for (int c = 0; c < m.Room.Length; c++) Measure(m, c);
            }
        }

        /// <summary>Takes them again round here, because something has gone.</summary>
        public void Again(Vector3 at, float radius)
        {
            foreach (var m in maps)
            {
                int most = Mathf.CeilToInt((radius + m.Size.Plenty) / cell) + 1, middle = At(Flat(at)), x = middle % side, y = middle / side;
                for (int j = Mathf.Max(0, y - most); j <= Mathf.Min(side - 1, y + most); j++)
                    for (int i = Mathf.Max(0, x - most); i <= Mathf.Min(side - 1, x + most); i++) Measure(m, j * side + i);
                m.Goal = -1;
            }
        }

        void Measure(Map m, int c)
        {
            var at = Centre(c);
            byte room = Measure(m.Size, at);
            int cost = price[room];
            if (m.Size.Wades && room < Tight && Hits(m.Size, On(at), m.Size.Enough, 1 << Layers.Frail)) (room, cost) = (Tight, Smash);
            m.Room[c] = room;
            m.Cost[c] = (byte)Mathf.Min(40, cost * (world.Level == Level.Swamp && at.magnitude > SwampWorld.Radius ? Swim : 1));
        }

        byte Measure(Size s, Vector2 at)
        {
            var p = On(at);
            float shore = 99;
            foreach (var pool in world.Pools) shore = Mathf.Min(shore, Maths.FlatDistance(pool.transform.position, p) - pool.Radius);
            if (shore < s.Body) return None;
            int walls = (s.Wades ? 1 << Layers.World : Layers.Scenery) | Layers.ScrapMask;
            if (!Hits(s, p, s.Plenty, walls)) return shore < s.Enough ? Tight : Plenty;
            if (!Hits(s, p, s.Enough, walls)) return shore < s.Enough ? Tight : Enough;
            return Hits(s, p, s.Body, walls) ? None : Tight;
        }

        Vector3 On(Vector2 at) => new(at.x, world.Land.At(at.x, at.y), at.y);

        // Sharpened stakes are only a trigger, and nobody walks through those by choice.
        static bool Hits(in Size s, Vector3 p, float r, int walls) => Physics.CheckBox(p + Vector3.up * ((s.Low + s.High) * .5f), new Vector3(r * .9f, (s.High - s.Low) * .5f, r * .9f), Quaternion.identity, walls, QueryTriggerInteraction.Collide);

        Vector2 Centre(int c) => new((c % side - side * .5f + .5f) * cell, (c / side - side * .5f + .5f) * cell);
        int At(Vector2 p) => Mathf.Clamp(Mathf.FloorToInt(p.x / cell + side * .5f), 0, side - 1) + side * Mathf.Clamp(Mathf.FloorToInt(p.y / cell + side * .5f), 0, side - 1);
        static Vector2 Flat(Vector3 p) => new(p.x, p.z);

        Map For(float girth)
        {
            foreach (var m in maps) if (m.Size.Girth > girth - .05f) return m;
            return maps[^1];
        }

        /// <summary>Whether there is room to spare here.</summary>
        public bool Roomy(Vector3 at, float girth) => For(girth).Room[At(Flat(at))] == Plenty;

        /// <summary>How far it is to the player from here for something this wide, in metres. Tight spots count for more.</summary>
        public float Walk(Vector3 from, Vector3 player, float girth)
        {
            var m = For(girth);
            int goal = At(Flat(player));
            if (m.Goal != goal) Spread(m, goal);
            return m.Far[At(Flat(from))] * (cell / Straight);
        }

        /// <summary>Whether something this wide can walk straight there.</summary>
        public bool Clear(Vector3 from, Vector3 to, float girth) => Clear(For(girth), Flat(from), Flat(to));

        bool Clear(Map m, Vector2 a, Vector2 b)
        {
            float length = Vector2.Distance(a, b);
            for (float d = 0; d < length; d += .6f) if (m.Room[At(Vector2.Lerp(a, b, d / length))] > Enough) return false;
            return m.Room[At(b)] <= Enough;
        }

        /// <summary>Which way something this wide should set off, to get from one place to the other.</summary>
        public Vector3 Way(Vector3 from, Vector3 to, float girth)
        {
            var m = For(girth);
            Vector2 a = Flat(from), b = Flat(to), best = b;
            if (!Clear(m, a, b))
            {
                int c = At(a);
                Seek(m, At(b));
                for (int i = 0; i < 16 && m.Far[c] > 0; i++)
                {
                    int next = Next(m, c);
                    if (next == c) break;
                    c = next;
                    var p = Centre(c);
                    if (i == 0 || Clear(m, a, p)) best = p;
                }
            }
            return new Vector3(best.x - a.x, 0, best.y - a.y).normalized;
        }

        /// <summary>The direction nearest to the one wanted that does not lead into anything.</summary>
        public Vector3 Round(Vector3 from, Vector3 want, float girth)
        {
            var m = For(girth);
            var way = want.Flat().normalized;
            for (int most = Enough; most < Mathf.Max(Tight, m.Room[At(Flat(from))]); most++)
                for (int i = 0; i < 10; i++)
                {
                    var turned = Quaternion.Euler(0, (i + 1) / 2 * (i % 2 == 0 ? 30 : -30), 0);
                    if (m.Room[At(Flat(from + turned * way * 1.6f))] <= most) return turned * want;
                }
            return want;
        }

        void Seek(Map m, int goal)
        {
            if (m.Goal < 0 || (m.Goal != goal && Time.time - m.Made > Refresh) || Time.time < m.Made) Spread(m, goal);
        }

        int Next(Map m, int c)
        {
            int x = c % side, y = c / side, best = c;
            for (int j = Mathf.Max(0, y - 1); j <= Mathf.Min(side - 1, y + 1); j++)
                for (int i = Mathf.Max(0, x - 1); i <= Mathf.Min(side - 1, x + 1); i++)
                    if (m.Far[j * side + i] < m.Far[best] && !Pinched(m, x, y, i, j)) best = j * side + i;
            return best;
        }

        // A slanted step between two cells that are both full.
        bool Pinched(Map m, int x, int y, int i, int j) => i != x && j != y && m.Room[y * side + i] == None && m.Room[j * side + x] == None;

        // Works outwards from the goal in order of distance. There are only so many distances ahead that a step can lead to,
        // so a ring of lists does for a queue.
        void Spread(Map m, int goal)
        {
            m.Goal = goal; m.Made = Time.time;
            Array.Fill(m.Far, int.MaxValue);
            m.Far[goal] = 0;
            ring[0].Add(goal);
            for (int d = 0, waiting = 1; waiting > 0; d++)
            {
                var now = ring[d % ring.Length];
                foreach (int c in now)
                {
                    waiting--;
                    if (m.Far[c] != d) continue;         // a shorter way was found since
                    int x = c % side, y = c / side;
                    for (int j = Mathf.Max(0, y - 1); j <= Mathf.Min(side - 1, y + 1); j++)
                        for (int i = Mathf.Max(0, x - 1); i <= Mathf.Min(side - 1, x + 1); i++)
                        {
                            int n = j * side + i, far = d + (i != x && j != y ? Slanted : Straight) * m.Cost[n];
                            if (far >= m.Far[n] || Pinched(m, x, y, i, j)) continue;
                            m.Far[n] = far;
                            ring[far % ring.Length].Add(n);
                            waiting++;
                        }
                }
                now.Clear();
            }
        }
    }
}
