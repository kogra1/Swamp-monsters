using System;
using System.Collections.Generic;
using UnityEngine;

namespace SwampMonsters
{
    public enum Beast : byte { Tick, Stilt, Slab, Wyrm, Bloat, Grandfather }

    /// <summary>What turns up and when.</summary>
    public sealed class Wave
    {
        public string Title, Hint;
        public Mood Mood;
        public readonly List<Beast> Queue = new();
        /// <summary>How many may be about at once, and seconds between arrivals.</summary>
        public int Crowd = 7;
        public float Every = 1.4f;
        public bool Boss;

        const int BossEvery = 6;

        /// <summary>The first six are composed by hand to introduce one idea each. After that they are dealt from a growing budget.</summary>
        public static Wave Number(int n, System.Random rng)
        {
            var w = n switch
            {
                1 => Make("BITERS", "TAP TO SWEEP. HOLD TO SLAM.", Mood.Dusk, 7, 1.1f, (Beast.Tick, 7)),
                2 => Make("LONG LEGS", "CUT THE LEGS, OR WIRE THEM TOGETHER.", Mood.Dusk, 6, 2.2f, (Beast.Stilt, 3), (Beast.Tick, 4)),
                3 => Make("GAS", "HIT THEM AWAY FROM YOU. INTO SOMETHING.", Mood.Murk, 8, 1.5f, (Beast.Bloat, 6), (Beast.Tick, 5), (Beast.Stilt, 1)),
                4 => Make("THICK SKIN", "THE SWORD BOUNCES OFF PLATES. THE HAMMER DOES NOT.", Mood.Murk, 6, 2.4f, (Beast.Slab, 2), (Beast.Tick, 5), (Beast.Bloat, 2)),
                5 => Make("KNOTS", "SHORT PIECES DIE. LONG PIECES DO NOT.", Mood.Night, 8, 2.2f, (Beast.Wyrm, 3), (Beast.Stilt, 2), (Beast.Bloat, 3)),
                _ => null,
            };
            if (w != null) { w.Shuffle(rng); return w; }

            if (n % BossEvery == 0)
            {
                w = Make("GRANDFATHER", "CRACK THE GREAVES. CUT THE ANKLES.", Mood.Blood, 9, 4f, (Beast.Grandfather, n / BossEvery));
                for (int i = 0; i < 4 + n / 3; i++) w.Queue.Add(Beast.Tick);
                w.Boss = true;
                return w;
            }

            Mood[] moods = { Mood.Dusk, Mood.Murk, Mood.Night };
            string[] titles = { "MORE OF THEM", "THE BOG STIRS", "NO SLEEP", "TEETH", "WET FEET", "THICK FOG", "BAD WATER" };
            w = new Wave { Title = titles[rng.Next(titles.Length)], Hint = "", Mood = moods[n / 2 % 3], Crowd = Mathf.Min(13, 7 + n / 3), Every = Mathf.Max(.7f, 1.9f - n * .06f) };
            float budget = 9f + n * 2.6f;
            (Beast beast, float cost)[] menu = { (Beast.Tick, 1f), (Beast.Bloat, 1.6f), (Beast.Stilt, 3f), (Beast.Wyrm, 3.4f), (Beast.Slab, 5f) };
            while (budget >= 1f)
            {
                var (beast, cost) = menu[rng.Next(menu.Length)];
                if (cost > budget) continue;
                budget -= cost;
                w.Queue.Add(beast);
            }
            return w;
        }

        static Wave Make(string title, string hint, Mood mood, int crowd, float every, params (Beast beast, int count)[] of)
        {
            var w = new Wave { Title = title, Hint = hint, Mood = mood, Crowd = crowd, Every = every };
            foreach (var (beast, count) in of) for (int i = 0; i < count; i++) w.Queue.Add(beast);
            return w;
        }

        void Shuffle(System.Random rng)
        {
            // The star of the wave comes first; the rest in any order.
            for (int i = Queue.Count - 1; i > 1; i--) { int k = rng.Next(1, i + 1); (Queue[i], Queue[k]) = (Queue[k], Queue[i]); }
        }

        public static Creature Spawn(Beast b, Vector3 at, float yaw) => b switch
        {
            Beast.Tick => Creature.Spawn<Tick>(at, yaw),
            Beast.Stilt => Creature.Spawn<Stilt>(at, yaw),
            Beast.Slab => Creature.Spawn<Slab>(at, yaw),
            Beast.Wyrm => Creature.Spawn<Wyrm>(at, yaw),
            Beast.Bloat => Creature.Spawn<Bloat>(at, yaw),
            Beast.Grandfather => Creature.Spawn<Grandfather>(at, yaw),
            _ => throw new ArgumentOutOfRangeException(nameof(b)),
        };
    }

    /// <summary>Points, and the multiplier that builds while you keep doing clever things.</summary>
    public sealed class Score
    {
        const float Patience = 6f;
        public int Points { get; private set; }
        public int Kills { get; private set; }
        public int Multiplier { get; private set; } = 1;
        /// <summary>1 when fresh, 0 when the multiplier is about to drop.</summary>
        public float Heat { get; private set; }
        public string BestTrick { get; private set; } = "";
        int bestWorth;

        public void Kill(int worth) { Kills++; Add(worth); Heat = 1; }

        public void Trick(string name, int worth)
        {
            if (worth <= 0) return;
            Add(worth);
            if (worth * Multiplier > bestWorth) { bestWorth = worth * Multiplier; BestTrick = name; }
            Multiplier = Mathf.Min(9, Multiplier + 1);
            Heat = 1;
        }

        void Add(int worth) => Points += worth * Multiplier;
        /// <summary>Points that are neither a trick nor multiplied.</summary>
        public void Bonus(int worth) => Points += worth;

        public void Step(float dt)
        {
            if (Multiplier <= 1) { Heat = Mathf.Max(0, Heat - dt / Patience); return; }
            Heat -= dt / Patience;
            if (Heat > 0) return;
            Multiplier--;
            Heat = Multiplier > 1 ? .6f : 0;
        }
    }
}
