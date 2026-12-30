using System;
using System.Collections.Generic;
using UnityEngine;

namespace SwampMonsters
{
    public enum Beast : byte { Tick, Stilt, Slab, Wyrm, Bloat, Grandfather, Gawper, Bolter, Bulwark, Steeplejack }

    /// <summary>What turns up in one minute of a run, for as long as that minute lasts.</summary>
    public sealed class Wave
    {
        /// <summary>A run is this many minutes long. When they are over, the boss comes.</summary>
        public const int Minutes = 8;
        public const float Length = 60f;

        public string Title, Hint;
        public Mood Mood;
        /// <summary>These come first, in this order.</summary>
        public readonly List<Beast> Queue = new();
        /// <summary>After that it goes on with any of these. The higher the number, the more often.</summary>
        public (Beast beast, float often)[] Mix;
        /// <summary>They come this many at a time, so many seconds apart, whether or not the last ones are dead.</summary>
        public int Pack = 1;
        public float Every = 1.4f;
        /// <summary>No more than this many about at once. It is there for the sake of the computer, not to give anybody a rest.</summary>
        public int Crowd = 16;
        public bool Boss;

        /// <summary>The first five are composed by hand to introduce one idea each. After that they are dealt, thicker and faster every time.</summary>
        /// <param name="n">Minutes since the beginning, counting from 1 and on through later rounds.</param>
        public static Wave Number(int n, System.Random rng, Level level = Level.Swamp) => level == Level.Titans ? Giants(n, rng) : Beasts(n, rng);

        /// <summary>What comes when the time is up, along with whoever is still about.</summary>
        public static Wave Last(int round, Level level)
        {
            var w = level == Level.Titans
                ? Make("STEEPLEJACK", "THREE TIMES THROUGH THE NECK. DO NOT HANG ABOUT.", Mood.Ember, Mathf.Min(7, 4 + round / 2), 1, 10f, (Beast.Steeplejack, 1 + (round - 1) / 3))
                : Make("GRANDFATHER", "CRACK THE GREAVES. CUT THE ANKLES.", Mood.Blood, Mathf.Min(20, 11 + round), 2, 5f, (Beast.Grandfather, Mathf.Min(4, round)));
            w.Mix = level == Level.Titans ? new[] { (Beast.Bolter, 2f), (Beast.Gawper, 1f) } : new[] { (Beast.Tick, 1f) };
            w.Boss = true;
            return w;
        }

        static Wave Beasts(int n, System.Random rng)
        {
            var w = n switch
            {
                1 => Make("BITERS", "TAP TO SWEEP. HOLD TO SLAM.", Mood.Dusk, 16, 3, 3.2f, (Beast.Tick, 12)),
                2 => Make("LONG LEGS", "CUT THE LEGS, OR WIRE THEM TOGETHER.", Mood.Dusk, 16, 3, 3.6f, (Beast.Stilt, 5), (Beast.Tick, 9)),
                3 => Make("GAS", "HIT THEM AWAY FROM YOU. INTO SOMETHING.", Mood.Murk, 18, 4, 3.9f, (Beast.Bloat, 9), (Beast.Tick, 10), (Beast.Stilt, 3)),
                4 => Make("THICK SKIN", "THE SWORD BOUNCES OFF PLATES. THE HAMMER DOES NOT.", Mood.Murk, 18, 3, 3.4f, (Beast.Slab, 3), (Beast.Tick, 11), (Beast.Bloat, 4)),
                5 => Make("KNOTS", "SHORT PIECES DIE. LONG PIECES DO NOT.", Mood.Night, 18, 4, 4.2f, (Beast.Wyrm, 5), (Beast.Stilt, 4), (Beast.Tick, 6), (Beast.Bloat, 5)),
                _ => null,
            };
            if (w != null) { w.Shuffle(rng); return w; }

            Mood[] moods = { Mood.Dusk, Mood.Murk, Mood.Night };
            string[] titles = { "MORE OF THEM", "THE BOG STIRS", "NO SLEEP", "TEETH", "WET FEET", "THICK FOG", "BAD WATER" };
            return new Wave
            {
                Title = titles[rng.Next(titles.Length)], Hint = "", Mood = moods[n / 2 % 3], Crowd = Mathf.Min(26, 17 + n / 2), Pack = Mathf.Min(7, 3 + n / 2), Every = Mathf.Max(3.2f, 4.1f - n * .06f),
                // Whatever is heavy comes more often as time goes on.
                Mix = new[] { (Beast.Tick, 4f), (Beast.Bloat, 2.5f), (Beast.Stilt, 1f + n * .12f), (Beast.Wyrm, .8f + n * .1f), (Beast.Slab, .4f + n * .09f) },
            };
        }

        /// <summary>For the town. There are fewer of them, and there is a great deal more of each.</summary>
        static Wave Giants(int n, System.Random rng)
        {
            var w = n switch
            {
                1 => Make("GAWPERS", "GET BEHIND THEM. CUT THE NECK AT FULL SPEED.", Mood.Dawn, 3, 1, 6f, (Beast.Gawper, 3)),
                2 => Make("BOLTERS", "WHEN THEY CROUCH, GET OUT OF THE WAY.", Mood.Noon, 4, 1, 5.5f, (Beast.Bolter, 3), (Beast.Gawper, 2)),
                3 => Make("HEADS UP", "SIT STILL AND THEY THROW THINGS. HAMMER THEM BACK.", Mood.Brass, 5, 1, 5f, (Beast.Gawper, 5), (Beast.Bolter, 2)),
                4 => Make("BONE COLLARS", "HAMMER THE BONE OFF THE NECK. THEN CUT.", Mood.Moon, 5, 1, 5.5f, (Beast.Bulwark, 2), (Beast.Gawper, 3)),
                5 => Make("ALL HANDS", "NO FINGERS, NO GRABBING. NO LEG, NO WALKING.", Mood.Noon, 6, 1, 5f, (Beast.Bulwark, 2), (Beast.Bolter, 3), (Beast.Gawper, 3)),
                _ => null,
            };
            if (w != null) { w.Shuffle(rng); return w; }

            Mood[] moods = { Mood.Dawn, Mood.Brass, Mood.Noon, Mood.Moon };
            string[] titles = { "TALL ORDER", "BIG FEET", "HEAD AND SHOULDERS", "KNEES AND TOES", "THE GROUND SHAKES", "ALL THOSE TEETH", "STILL HUNGRY" };
            return new Wave
            {
                Title = titles[rng.Next(titles.Length)], Hint = "", Mood = moods[n % 4], Crowd = Mathf.Min(8, 5 + n / 5), Pack = 2, Every = Mathf.Max(4.4f, 8f - n * .2f),
                Mix = new[] { (Beast.Gawper, 3f), (Beast.Bolter, 2f + n * .08f), (Beast.Bulwark, .8f + n * .1f) },
            };
        }

        /// <summary>Whoever comes next. It never runs out.</summary>
        public Beast Next(System.Random rng)
        {
            if (Queue.Count > 0) { var first = Queue[0]; Queue.RemoveAt(0); return first; }
            float all = 0;
            foreach (var (_, often) in Mix) all += often;
            float at = (float)rng.NextDouble() * all;
            foreach (var (beast, often) in Mix) if ((at -= often) < 0) return beast;
            return Mix[0].beast;
        }

        static Wave Make(string title, string hint, Mood mood, int crowd, int pack, float every, params (Beast beast, int count)[] of)
        {
            var w = new Wave { Title = title, Hint = hint, Mood = mood, Crowd = crowd, Pack = pack, Every = every, Mix = Array.ConvertAll(of, o => (o.beast, (float)o.count)) };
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
            Beast.Gawper => Creature.Spawn<Gawper>(at, yaw),
            Beast.Bolter => Creature.Spawn<Bolter>(at, yaw),
            Beast.Bulwark => Creature.Spawn<Bulwark>(at, yaw),
            Beast.Steeplejack => Creature.Spawn<Steeplejack>(at, yaw),
            _ => throw new ArgumentOutOfRangeException(nameof(b)),
        };
    }

    /// <summary>How worked up they all are. It grows with every minute. What they do before an attack, so that you can see it coming, takes as long as ever.</summary>
    public static class Fury
    {
        /// <summary>How many times as fast they get over their last attack, and how many times as fast those who turn up now can walk.</summary>
        public static float Haste { get; private set; } = 1f;
        public static float Pace { get; private set; } = 1f;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] public static void Calm() => Haste = Pace = 1f;

        /// <param name="n">Minutes since the beginning, counting from 1.</param>
        public static void Rise(int n, Level level)
        {
            Haste = Mathf.Min(2.2f, 1.25f + (n - 1) * .08f);
            // A giant's stride is as long as a house. It does not take much more of it.
            Pace = level == Level.Titans ? Mathf.Min(1.2f, 1.04f + (n - 1) * .015f) : Mathf.Min(1.35f, 1.08f + (n - 1) * .025f);
        }
    }

    /// <summary>Kill enough of them quickly enough, and for a few seconds nothing can keep up with you.</summary>
    public sealed class Frenzy
    {
        public const float Lasts = 5f, Speed = 1.25f, Heals = 8f;
        readonly int needs;
        readonly float patience;
        int run;
        float fresh;

        /// <param name="needs">Kills in a row.</param>
        /// <param name="patience">Seconds there may be between one and the next.</param>
        public Frenzy(int needs, float patience) { this.needs = needs; this.patience = patience; }
        public static Frenzy In(Level level) => level == Level.Titans ? new Frenzy(2, 12f) : new Frenzy(4, 2.5f);

        /// <summary>Seconds of it left.</summary>
        public float Left { get; private set; }
        public bool On => Left > 0;

        /// <returns>True when this was the one that set it off, or that made it start afresh.</returns>
        public bool Kill()
        {
            run = fresh > 0 ? run + 1 : 1;
            fresh = patience;
            if (run < needs) return false;
            run = 0;
            Left = Lasts;
            return true;
        }

        public void Step(float dt) { fresh -= dt; Left = Mathf.Max(0, Left - dt); }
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
