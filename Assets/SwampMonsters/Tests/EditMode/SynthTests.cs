using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SwampMonsters.Tests
{
    public class SynthTests
    {
        static float Rms(float[] d) => Mathf.Sqrt(d.Average(x => x * x));

        /// <summary>Pitch by counting how far the wave has to slide to match itself again.</summary>
        static float Pitch(float[] d, int from, float low, float high)
        {
            int best = 0; float top = float.MinValue;
            for (int lag = (int)(Synth.Rate / high); lag <= Synth.Rate / low; lag++)
            {
                float sum = 0;
                for (int i = 0; i < 4096; i++) sum += d[from + i] * d[from + i + lag];
                if (sum > top) { top = sum; best = lag; }
            }
            return Synth.Rate / (float)best;
        }

        [Test]
        public void Every_sound_is_audible_clean_and_ends_in_silence()
        {
            var all = Sfx.BakeNow();
            for (int s = 0; s < all.Length; s++)
                foreach (var d in all[s])
                {
                    string name = ((Sound)s).ToString();
                    Assert.IsTrue(d.All(float.IsFinite), name + " has broken samples");
                    Assert.LessOrEqual(d.Max(Mathf.Abs), 1f, name); Assert.Greater(Rms(d), .02f, name + " is nearly silent");
                    if ((Sound)s is Sound.Jet or Sound.Wind)
                    {
                        // These go round and round. The step from the last sample to the first is one like any other.
                        float most = 0;
                        for (int i = 1; i < d.Length; i++) most = Mathf.Max(most, Mathf.Abs(d[i] - d[i - 1]));
                        Assert.LessOrEqual(Mathf.Abs(d[0] - d[^1]), most, name + " clicks each time round"); Assert.Greater(d.Length, Synth.Rate, name + " is so short that you hear it repeat");
                        continue;
                    }
                    Assert.Less(Mathf.Abs(d[0]), .05f, name + " starts with a click"); Assert.Less(Mathf.Abs(d[^1]), .02f, name + " ends with a click");
                }
        }

        [Test]
        public void No_two_things_sound_the_same()
        {
            var all = Enum.GetValues(typeof(Sound)).Cast<Sound>().ToArray();
            var made = all.Select(s => Synth.Make(s, 5)).ToArray();
            for (int a = 0; a < all.Length; a++)
                for (int b = 0; b < a; b++)
                    Assert.IsFalse(made[a].Length == made[b].Length && made[a].SequenceEqual(made[b]), $"{all[a]} and {all[b]}");
        }

        /// <summary>How much of it is below a pitch, from 0 to 1.</summary>
        static float Below(float[] d, float hz)
        {
            float k = 1f - Mathf.Exp(-6.2831853f * hz / Synth.Rate), a = 0, b = 0, low = 0, all = 0;
            foreach (float x in d) { a += (x - a) * k; b += (a - b) * k; low += b * b; all += x * x; }
            return low / all;
        }

        [Test]
        public void Giants_sound_big()
        {
            float Low(Sound s, float hz) => Enumerable.Range(1, 3).Average(i => Below(Synth.Make(s, i), hz));
            Assert.Greater(Low(Sound.Stomp, 150), .5f, "stomp"); Assert.Greater(Low(Sound.Stomp, 150), Low(Sound.Step, 150) * 1.2f, "next to anybody else's");
            Assert.Greater(Low(Sound.Roar, 900), .5f, "roar"); Assert.Less(Low(Sound.Roar, 150), .6f, "and it has a voice"); Assert.Greater(Low(Sound.Groan, 900), .5f, "groan");
            Assert.Less(Low(Sound.Steam, 900), .3f, "steam is all hiss"); Assert.Greater(Low(Sound.Crash, 400), .35f, "crash");
            foreach (var s in new[] { Sound.Roar, Sound.Crash, Sound.Groan, Sound.Steam }) Assert.Greater(Synth.Make(s, 1).Length, Synth.Rate * 1.5f, $"{s} goes on for a while");
        }

        [TestCase(82.4f)] [TestCase(110f)] [TestCase(196f)]
        public void A_plucked_string_is_in_tune(float hz)
        {
            var d = Synth.Pluck(hz, 1f, .5f, .996f, 3);
            Assert.AreEqual(hz, Pitch(d, 6000, hz * .8f, hz * 1.25f), hz * .015f);
        }

        [Test]
        public void The_parts_of_the_song_line_up()
        {
            int length = -1;
            for (int i = 0; i < 4; i++)
            {
                var d = Synth.Part(i);
                if (length < 0) length = d.Length;
                Assert.AreEqual(length, d.Length); Assert.IsTrue(d.All(float.IsFinite)); Assert.LessOrEqual(d.Max(Mathf.Abs), 1f); Assert.Greater(Rms(d), .03f, "part " + i);
            }
            var air = Synth.Ambience(24f);
            Assert.Greater(Rms(air), .02f); Assert.Less(Mathf.Abs(air[0] - air[^1]), .1f, "loops without a jump");
        }

        [Test]
        public void The_town_has_a_tune_of_its_own()
        {
            int length = -1;
            for (int i = 0; i < 4; i++)
            {
                float[] d = Synth.Part(i, Level.Titans), blues = Synth.Part(i);
                if (length < 0) length = d.Length;
                Assert.AreEqual(length, d.Length); Assert.IsTrue(d.All(float.IsFinite)); Assert.LessOrEqual(d.Max(Mathf.Abs), 1f); Assert.IsFalse(d.Take(9999).SequenceEqual(blues.Take(9999)), "its own");
                Assert.That(Rms(d) / Rms(blues), Is.InRange(.6f, 1.7f), $"part {i} is about as loud as the one it takes the place of");
                float most = 0;
                for (int k = 1; k < d.Length; k++) most = Mathf.Max(most, Mathf.Abs(d[k] - d[k - 1]));
                Assert.LessOrEqual(Mathf.Abs(d[0] - d[^1]), most, $"part {i} clicks each time round");
            }
            Assert.Greater(length, Synth.Rate * 20, "it is a while before it comes round again");
        }

        [TestCase(98f)] [TestCase(146.8f)] [TestCase(293.7f)]
        public void Horns_are_in_tune_and_come_in_together(float hz)
        {
            var d = Synth.Section(hz, 1f, .5f, .05f, 3);
            Assert.AreEqual(hz, Pitch(d, 12000, hz * .8f, hz * 1.25f), hz * .02f);
            Assert.Less(Mathf.Abs(d[0]), .02f); Assert.Less(Mathf.Abs(d[^1]), .02f); Assert.LessOrEqual(d.Max(Mathf.Abs), 1.2f);
        }
    }
}
