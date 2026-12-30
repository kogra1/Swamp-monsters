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
    }
}
