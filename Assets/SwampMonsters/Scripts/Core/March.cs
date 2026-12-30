using UnityEngine;

namespace SwampMonsters
{
    // The tune for the town. The blues of the swamp drags its feet; this one marches.
    public static partial class Synth
    {
        const float MarchBeat = 60f / 126f;
        const int MarchBars = 16;

        /// <summary>One part of the tune that belongs to a place. They have the same jobs everywhere: 0 is for getting your breath back, 1 and 2 are for fighting, and 3 joins in for the boss.</summary>
        public static float[] Part(int part, Level where) => where == Level.Titans ? March(part) : Part(part);

        /// <summary>
        /// A march in D minor: 0 horns over a drone, 1 drums, 2 low strings at a gallop, 3 brass on the off-beats and fiddles above it.
        /// Every string is one bar: eighths for the horns, sixteenths for everybody else. A letter is a note, capitals an octave
        /// up, a dash holds it and a dot is a rest.
        /// </summary>
        static float[] March(int part)
        {
            var d = new float[(int)(MarchBars * 4 * MarchBeat * Rate)];
            const string roots = "ddbcdgaadfcgbcda";
            switch (part)
            {
                case 0:
                {
                    string[] bars = { "d--a----", "g-f-e---", "f--b----", "a-g-----", "a--D----", "C-b-g---", "a------e", "a-------", "D--A----", "G-F-C---", "E--G----", "D-b-g---", "f-g-b-D-", "E---C---", "D-------", "a---e---" };
                    for (int b = 0; b < MarchBars; b++)
                    {
                        for (int i = 0; i < 8; i++)
                        {
                            if (!char.IsLetter(bars[b][i])) continue;
                            int held = 1;
                            while (i + held < 8 && bars[b][i + held] == '-') held++;
                            float hz = Tone(bars[b][i]) * 2f, seconds = held * MarchBeat * .5f * .94f;
                            Mix(d, Section(hz, seconds, .5f, .06f, b * 8 + i + 1), When(b, i * 2), .5f);
                            Mix(d, Section(hz * .5f, seconds, .35f, .08f, b * 8 + i + 200), When(b, i * 2), .3f);
                        }
                        // The drone: the root and the fifth above it, breathing in and out with the bar.
                        float low = Tone(roots[b]) * (roots[b] is 'g' or 'a' or 'b' or 'c' ? .5f : 1f);
                        Mix(d, Section(low, MarchBeat * 3.9f, .16f, .5f, b + 400), When(b, 0), .34f);
                        Mix(d, Section(low * 1.4983f, MarchBeat * 3.9f, .12f, .7f, b + 450), When(b, 0), .22f);
                    }
                    return Finish2(d, .42f);
                }
                case 1:
                {
                    string[] deep = { "X.....X.X...X...", "X.....X.X..XX.X." }, middle = { "...x.x....x...xx", "...x.x....x..xxx" }, rim = { "..s.S.s.s.s.S.ss", "..s.S.s.s.s.S.ss" };
                    for (int b = 0; b < MarchBars; b++)
                        for (int i = 0; i < 16; i++)
                        {
                            // Every eighth bar everybody rolls, louder and louder, into the next eight.
                            bool roll = b % 8 == 7 && i >= 8;
                            float swell = roll ? (i - 7) / 8f : 1f;
                            if (deep[b % 2][i] == 'X' || (roll && i % 2 == 0)) Mix(d, Skin(56f, .62f, b * 16 + i), When(b, i), i == 0 ? 1.1f : .85f * swell);
                            if (middle[b % 2][i] == 'x' || roll) Mix(d, Skin(94f + i % 3 * 7f, .34f, b * 16 + i + 300), When(b, i), .5f * swell);
                            if (rim[b % 2][i] == 'S') Mix(d, Clap(b * 16 + i), When(b, i), .42f);
                            else if (rim[b % 2][i] == 's') Mix(d, Shake(b * 16 + i), When(b, i), .2f);
                        }
                    return Finish2(d, .7f);
                }
                case 2:
                {
                    string[] bars =
                    {
                        "d.ddd.ddd.ddf.ee", "d.ddd.ddd.ddg.ff", "b.bbb.bbb.bbd.cc", "c.ccc.ccc.cce.dd", "d.ddd.ddd.ddf.ee", "g.ggg.ggg.ggB.AA", "a.aaa.aaa.aae.aa", "a.a.e.e.a.a.eeee",
                        "d.ddd.ddd.ddf.ee", "f.fff.fff.ffA.gg", "c.ccc.ccc.cce.dd", "g.ggg.ggg.ggB.AA", "b.bbb.bbb.bbd.ff", "c.ccc.ccc.cce.gg", "d.ddd.ddd.ddd.dd", "a.a.e.e.a.a.eeee",
                    };
                    for (int b = 0; b < MarchBars; b++)
                        for (int i = 0; i < 16; i++)
                        {
                            char c = bars[b][i];
                            if (c == '.') continue;
                            // Small letters from a to c are the ones below the d, to stay down where it growls.
                            float hz = Tone(char.ToLowerInvariant(c)) * (c is 'a' or 'b' or 'c' ? .5f : 1f), hard = i % 4 == 0 ? 1f : .72f;
                            // Short strokes of the bow, with an octave under them, and only a scrape of string at the front.
                            Mix(d, Drive(Section(hz, .085f, .8f, .007f, b * 16 + i + 600), 2.6f), When(b, i), .62f * hard);
                            Mix(d, Section(hz * .5f, .1f, .5f, .01f, b * 16 + i + 900), When(b, i), .7f * hard);
                            Mix(d, Pluck(hz * 2f, .12f, .6f, .98f, b * 16 + i + 1200), When(b, i), .1f * hard);
                        }
                    return Finish2(d, .75f);
                }
                default:
                {
                    const string stabs = "X..X..X.X..X..X.";
                    for (int b = 0; b < MarchBars; b++)
                    {
                        int root = Step(roots[b]), third = roots[b] is 'd' or 'g' ? 3 : 4;      // d and g are minor, the others are not
                        for (int i = 0; i < 16; i++)
                        {
                            if (stabs[i] == 'X') foreach (int up in new[] { 0, third, 7 }) Mix(d, Section(Above(root + up) * 2f, i == 0 ? .3f : .1f, .95f, .012f, b * 16 + i + up * 31 + 1500), When(b, i), .3f);
                            // Up and down the chord, two octaves above.
                            int step = (i % 4) switch { 0 => 0, 1 => third, 2 => 7, _ => third };
                            Mix(d, Drive(Pluck(Above(root + step + 12) * 2f, .16f, .85f, .987f, b * 16 + i + 1900), 5f), When(b, i), i % 4 == 0 ? .2f : .13f);
                        }
                    }
                    return Finish2(d, .6f);
                }
            }

            static int When(int bar, int sixteenth) => (int)((bar * 16 + sixteenth) * MarchBeat * .25f * Rate);
            static int Step(char c) => char.ToLowerInvariant(c) switch { 'd' => 0, 'e' => 2, 'f' => 3, 'g' => 5, 'a' => 7, 'b' => 8, _ => 10 } + (char.IsUpper(c) ? 12 : 0);
            static float Above(int semitones) => 73.42f * Mathf.Pow(2, semitones / 12f);      // counted from the d below the bass clef
            static float Tone(char c) => Above(Step(c));
        }

        /// <summary>A few players on the same note, none of them quite on it. The louder they are, the brighter they sound.</summary>
        public static float[] Section(float hz, float seconds, float bright, float attack, int seed)
        {
            const int Players = 4;
            const float Tail = .22f;
            var k = new Kit(seed);
            var at = new float[Players];
            for (int v = 0; v < Players; v++) at[v] = (k.Noise() + 1f) * .5f;
            var d = new float[(int)((seconds + Tail) * Rate)];
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float loud = Mathf.Min(1f, t / attack) * (t < seconds ? 1f - .25f * t / seconds : .75f * Decay(t - seconds, 17f)) * Mathf.Min(1f, (d.Length - 1 - i) / 300f);
                float turn = hz * (1f + .0035f * Mathf.Sin(t * Tau * 5.1f) * Mathf.Min(1f, t * 2f)) / Rate, x = 0;
                for (int v = 0; v < Players; v++)
                {
                    at[v] = Mathf.Repeat(at[v] + turn * (1f + (v - 1.5f) * .0032f), 1f);
                    x += at[v] * 2f - 1f;
                }
                d[i] = k.Low(x / Players, Mathf.Min(9000f, hz * (1.2f + 7f * bright * loud))) * loud;
            }
            return d;
        }

        /// <summary>A big drum.</summary>
        static float[] Skin(float hz, float seconds, int seed)
        {
            var k = new Kit(seed + 17);
            var d = new float[(int)(seconds * Rate)];
            float phase = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                phase += Tau * hz * (1f + 1.2f * Decay(t, 30f)) / Rate;
                d[i] = (Mathf.Sin(phase) * Decay(t, 4.2f / seconds) + k.Low(k.Noise(), 1500f) * Decay(t, 62f) * 1.7f) * Mathf.Min(1f, (d.Length - 1 - i) / 200f);
            }
            return d;
        }
    }
}
