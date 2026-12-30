using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace SwampMonsters
{
    public enum Sound { Thud, Knock, Crack, Splat, Slice, Clang, Step, Growl, Shriek, Hiss, Boom, Pop, Twang, Latch, Whoosh, Hurt, Splash, Reel, Slam, Bell, Tick, Cast, Gas, Jet, Wind, Rustle, Roar, Stomp, Chomp, Crash, Steam, Groan, Heal }

    /// <summary>Every sound effect, made from noise and sine waves when the game starts.</summary>
    public sealed class Sfx : MonoBehaviour
    {
        const int Voices = 28, Takes = 3;
        static Sfx it;
        static AudioClip[][] clips;
        static Task<float[][][]> baking;
        /// <summary>0 to 1.</summary>
        public static float Volume = .8f;

        /// <summary>A sound without an end.</summary>
        sealed class Drone { public AudioSource Voice; public float Want; }

        AudioSource[] voices;
        readonly Dictionary<Sound, Drone> drones = new();
        int next;
        readonly Dictionary<Sound, float> last = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() { it = null; clips = null; }

        /// <summary>Starts making the sounds in the background. Nothing plays until they are ready, a fraction of a second later.</summary>
        public static void Warm() { if (!it) it = new GameObject("Sounds").AddComponent<Sfx>(); }

        void Awake()
        {
            it = this;
            DontDestroyOnLoad(gameObject);
            baking ??= Task.Run(Bake);
            voices = new AudioSource[Voices];
            for (int i = 0; i < Voices; i++) voices[i] = Voice();
        }

        AudioSource Voice()
        {
            var s = new GameObject("Voice").AddComponent<AudioSource>();
            s.transform.SetParent(transform, false);
            s.playOnAwake = false; s.spatialBlend = .88f; s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = Earshot * .05f; s.maxDistance = Earshot; s.dopplerLevel = 0; s.spread = 40f;
            return s;
        }

        void Update()
        {
            foreach (var d in drones.Values)
            {
                d.Voice.volume = Mathf.MoveTowards(d.Voice.volume, d.Want, Real.Delta * 5f);
                d.Want = 0;
                if (d.Voice.volume <= 0) d.Voice.Stop(); else if (!d.Voice.isPlaying) d.Voice.Play();
            }
            if (clips != null || !baking.IsCompleted) return;
            if (baking.IsFaulted) { Debug.LogException(baking.Exception); enabled = false; return; }
            var raw = baking.Result;
            clips = new AudioClip[raw.Length][];
            for (int s = 0; s < raw.Length; s++)
            {
                clips[s] = new AudioClip[raw[s].Length];
                for (int t = 0; t < raw[s].Length; t++)
                {
                    clips[s][t] = AudioClip.Create(((Sound)s).ToString(), raw[s][t].Length, 1, Synth.Rate, false);
                    clips[s][t].SetData(raw[s][t], 0);
                }
            }
        }

        /// <summary>How far most things carry.</summary>
        public const float Earshot = 58f;

        /// <param name="range">How far off it is when you no longer hear it.</param>
        public static void Play(Sound s, Vector3 at, float volume = 1f, float pitch = 1f, float range = Earshot)
        {
            if (!it || clips == null || volume * Volume < .01f) return;
            // The same sound many times in one instant is just loud, so let one through.
            if (it.last.TryGetValue(s, out float when) && Time.unscaledTime - when < .035f) return;
            it.last[s] = Time.unscaledTime;
            var v = it.voices[it.next];
            it.next = (it.next + 1) % Voices;
            v.transform.position = at;
            v.minDistance = range * .05f; v.maxDistance = range;
            v.clip = clips[(int)s][UnityEngine.Random.Range(0, clips[(int)s].Length)];
            v.volume = volume * Volume;
            v.pitch = pitch * UnityEngine.Random.Range(.94f, 1.06f) * Drag;
            v.Play();
        }

        // Slow motion sounds slow.
        static float Drag => Mathf.Lerp(.55f, 1f, Mathf.Clamp01(Time.timeScale * 1.5f));

        /// <summary>For the sounds that go on, the gas and the wind. They last for as long as this is called every frame, and fade when it is not.</summary>
        public static void Keep(Sound s, float volume, float pitch = 1f)
        {
            if (!it || clips == null) return;
            if (!it.drones.TryGetValue(s, out var d))
            {
                it.drones[s] = d = new Drone { Voice = it.Voice() };
                d.Voice.spatialBlend = 0; d.Voice.loop = true; d.Voice.volume = 0;
                d.Voice.clip = clips[(int)s][0];
            }
            d.Want = volume * Volume;
            d.Voice.pitch = pitch * Drag;
        }

        static float[][][] Bake()
        {
            var all = new float[Enum.GetValues(typeof(Sound)).Length][][];
            Parallel.For(0, all.Length, s =>
            {
                all[s] = new float[Takes][];
                for (int t = 0; t < Takes; t++) all[s][t] = Synth.Make((Sound)s, s * 31 + t + 1);
            });
            return all;
        }

        /// <summary>For tests: the finished waves, without needing a sound card.</summary>
        public static float[][][] BakeNow() => Bake();
    }

    /// <summary>A pocket synthesiser. Only plain maths, so it can run on any thread.</summary>
    public static partial class Synth
    {
        public const int Rate = 44100;
        const float Tau = 6.2831853f;

        /// <summary>One-pole filters and a noise source, bundled so each sound is a few lines.</summary>
        struct Kit
        {
            uint seed;
            float l1, l2, h1, b1, b2;
            public Kit(int s) : this() => seed = (uint)s * 2654435761u + 12345u;
            public float Noise() { seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5; return seed / 2147483648f - 1f; }
            static float K(float hz) => 1f - Mathf.Exp(-Tau * hz / Rate);
            public float Low(float x, float hz) { float k = K(hz); l1 += (x - l1) * k; l2 += (l1 - l2) * k; return l2; }
            public float High(float x, float hz) { h1 += (x - h1) * K(hz); return x - h1; }
            /// <summary>Resonant band-pass.</summary>
            public float Band(float x, float hz, float q)
            {
                float f = 2f * Mathf.Sin(Mathf.PI * Mathf.Min(hz, Rate * .22f) / Rate);
                b1 += f * b2;
                float high = x - b1 - q * b2;
                b2 += f * high;
                return b2;
            }
        }

        static float[] Wave(float seconds, Func<float, float> f)
        {
            var d = new float[(int)(seconds * Rate)];
            for (int i = 0; i < d.Length; i++) d[i] = f(i / (float)Rate);
            return Finish(d, .92f);
        }

        /// <summary>Sets the peak, and rounds off both ends so nothing clicks.</summary>
        static float[] Finish(float[] d, float peak)
        {
            float top = 1e-6f, mean = 0;
            foreach (float x in d) mean += x;
            mean /= d.Length;
            for (int i = 0; i < d.Length; i++) { d[i] -= mean; top = Mathf.Max(top, Mathf.Abs(d[i])); }
            int fade = Mathf.Min(d.Length / 4, Rate / 60);
            for (int i = 0; i < d.Length; i++) d[i] *= peak / top * Mathf.Min(1f, (d.Length - 1 - i) / (float)fade) * Mathf.Min(1f, i / 24f);
            return d;
        }

        /// <summary>A stretch of noise whose end runs on into its beginning.</summary>
        static float[] Endless(float seconds, Func<float, float> f)
        {
            int blend = Rate / 5;
            var d = new float[(int)(seconds * Rate)];
            for (int i = 0; i < d.Length + blend; i++)
            {
                float x = f(i / (float)Rate);
                if (i < d.Length) d[i] = i < blend ? x * Mathf.Sqrt(i / (float)blend) : x;
                else d[i - d.Length] += x * Mathf.Sqrt(1 - (i - d.Length) / (float)blend);
            }
            return Finish2(d, .8f);
        }

        static float Decay(float t, float rate) => Mathf.Exp(-t * rate);
        static float Clip(float x) => x / (1f + Mathf.Abs(x));

        public static float[] Make(Sound s, int seed)
        {
            var k = new Kit(seed);
            var r = new System.Random(seed);
            float R(float a, float b) => a + (float)r.NextDouble() * (b - a);
            float phase = 0, tune = R(.94f, 1.07f);
            float Sweep(float hz) { phase += Tau * hz * tune / Rate; return Mathf.Sin(phase); }
            // Vocal cords, with some of the note an octave below in it.
            float Buzz(float hz, float rough)
            {
                phase += Tau * hz * tune / Rate;
                float turns = phase / Tau;
                return ((Mathf.Repeat(turns, 1f) + Mathf.Repeat(turns * .5f, 1f) * .7f) * 2 - 1.7f) * (1f + .55f * Mathf.Sin(phase / Mathf.Max(1f, hz) * rough));
            }

            switch (s)
            {
                case Sound.Thud: return Wave(.34f, t => Sweep(48 + 110 * Decay(t, 26)) * Decay(t, 11) + k.Low(k.Noise(), 900) * 2.4f * Decay(t, 34));
                case Sound.Knock: return Wave(.2f, t => (Sweep(310 + 90 * Decay(t, 60)) * .7f + Mathf.Sin(t * Tau * 742 * tune) * .35f) * Decay(t, 38) + k.Band(k.Noise(), 1500, .4f) * .5f * Decay(t, 70));
                case Sound.Crack:
                {
                    var hits = new float[7];
                    for (int i = 0; i < hits.Length; i++) hits[i] = i == 0 ? 0 : R(.008f, .2f);
                    return Wave(.5f, t =>
                    {
                        float env = 0;
                        foreach (float h in hits) if (t >= h) env += Decay(t - h, 75) * (h == 0 ? 1f : .55f);
                        return k.Band(k.Noise(), 1700, .5f) * env * 1.3f + Sweep(60 + 140 * Decay(t, 30)) * Decay(t, 12) * .9f;
                    });
                }
                case Sound.Splat:
                {
                    float wob = R(17, 29);
                    return Wave(.36f, t => k.Low(k.Noise(), 380 + 2600 * Decay(t, 19)) * Decay(t, 10) * (1.1f + .7f * Mathf.Sin(t * Tau * wob)) + Sweep(70 + 130 * Decay(t, 35)) * Decay(t, 20) * .45f);
                }
                case Sound.Slice: return Wave(.3f, t => k.Band(k.Noise(), 2600 + 4200 * t / .3f, .35f) * Mathf.Sin(Mathf.Min(1, t / .1f) * Mathf.PI) * .9f + (t > .05f ? k.Low(k.Noise(), 1100) * Decay(t - .05f, 22) * 1.5f : 0));
                case Sound.Clang:
                {
                    float b = R(470, 560);
                    float[] ratio = { 1, 1.51f, 2.32f, 3.17f, 4.43f, 5.93f };
                    return Wave(.9f, t =>
                    {
                        float x = 0;
                        for (int i = 0; i < ratio.Length; i++) x += Mathf.Sin(t * Tau * b * ratio[i]) * Decay(t, 5 + i * 3.4f) / (1 + i * .5f);
                        return x + k.High(k.Noise(), 3000) * Decay(t, 90) * 1.2f;
                    });
                }
                case Sound.Step: return Wave(.17f, t => Sweep(62 + 60 * Decay(t, 40)) * Decay(t, 26) * .8f + k.Low(k.Noise(), 700) * Decay(t, 30) * 1.6f + (t > .04f ? k.Band(k.Noise(), 500 + 900 * t, .25f) * Decay(t - .04f, 45) * .5f : 0));
                case Sound.Growl:
                {
                    float rough = R(23, 31);
                    return Wave(.95f, t =>
                    {
                        float hz = 66 + 16 * Mathf.Sin(t * 7f) - 18 * t;
                        phase += Tau * hz * tune / Rate;
                        float saw = Mathf.Repeat(phase / Tau, 1f) * 2 - 1;
                        float x = saw * (1f + .7f * Mathf.Sin(t * Tau * rough)) + k.Noise() * .25f;
                        return Clip(k.Low(x, 520 + 340 * Mathf.Sin(t * 5f)) * 3.4f) * Mathf.Sin(Mathf.Min(1, t / .95f) * Mathf.PI);
                    });
                }
                case Sound.Shriek: return Wave(.55f, t =>
                {
                    float hz = Mathf.Lerp(720, 330, t / .55f) + 480 * Mathf.Sin(Mathf.Min(1, t / .13f) * Mathf.PI * .5f) * Decay(t, 5) + 40 * Mathf.Sin(t * Tau * 27);
                    phase += Tau * hz * tune / Rate;
                    float saw = Mathf.Repeat(phase / Tau, 1f) * 2 - 1;
                    return Clip(k.Band(saw + k.Noise() * .3f, 1500, .5f) * 2.2f) * Mathf.Min(1, t * 60) * Decay(t, 4.5f);
                });
                case Sound.Hiss: return Wave(.6f, t => k.High(k.Noise(), 2600) * Mathf.Min(1, t * 22) * Decay(t, 5.5f) * (1f + .3f * Mathf.Sin(t * Tau * 19)));
                case Sound.Boom: return Wave(1.5f, t => Clip((Sweep(30 + 75 * Decay(t, 9)) * 1.7f * Decay(t, 2.8f) + k.Low(k.Noise(), 140 + 2600 * Decay(t, 9)) * 3.2f * Decay(t, 3.6f)) * 1.7f));
                case Sound.Pop: return Wave(.13f, t => Sweep(260 + 5200 * t) * Decay(t, 26) + k.Noise() * Decay(t, 160) * .6f);
                case Sound.Twang: return Finish(Pluck(R(118, 150), .8f, .35f, .993f, seed, -.06f), .8f);
                case Sound.Latch: return Wave(.26f, t => k.High(k.Noise(), 1500) * Decay(t, 110) + (Mathf.Sin(t * Tau * 1870 * tune) + Mathf.Sin(t * Tau * 2790 * tune) * .6f) * Decay(t, 24) * .5f + Sweep(180) * Decay(t, 40) * .6f);
                case Sound.Whoosh: return Wave(.3f, t => k.Band(k.Noise(), 420 + 1150 * Mathf.Sin(Mathf.Min(1, t / .3f) * Mathf.PI), .55f) * Mathf.Pow(Mathf.Sin(Mathf.Min(1, t / .3f) * Mathf.PI), 2f));
                case Sound.Hurt: return Wave(.32f, t =>
                {
                    float hz = 165 - 190 * t;
                    phase += Tau * hz * tune / Rate;
                    float voice = Mathf.Repeat(phase / Tau, 1f) * 2 - 1;
                    return Clip(k.Band(voice + k.Noise() * .15f, 640 - 500 * t, .3f) * 2.4f) * Mathf.Min(1, t * 90) * Decay(t, 8) + k.Low(k.Noise(), 500) * Decay(t, 40) * 1.5f;
                });
                case Sound.Splash:
                {
                    float d1 = R(.09f, .16f), d2 = R(.2f, .3f);
                    return Wave(.5f, t => k.Low(k.Noise(), 700 + 3200 * Decay(t, 9)) * Decay(t, 8) * 1.4f + Drip(t - d1, 620) + Drip(t - d2, 880));
                    float Drip(float t, float hz) => t < 0 ? 0 : Mathf.Sin(Tau * (hz * t + 1400 * t * t)) * Decay(t, 34) * .5f;
                }
                case Sound.Reel: return Wave(.055f, t => k.Band(k.Noise(), 2300 * tune, .25f) * Decay(t, 130) + Mathf.Sin(t * Tau * 940 * tune) * Decay(t, 160) * .5f);
                case Sound.Slam: return Wave(1.0f, t => Clip((Sweep(36 + 120 * Decay(t, 20)) * 1.9f * Decay(t, 5) + k.Low(k.Noise(), 260 + 1900 * Decay(t, 28)) * 2.8f * Decay(t, 7)) * 1.6f) + k.Band(k.Noise(), 900, .5f) * Decay(t, 60) * .5f);
                // A slug of air, the click of the catch and wire running off the drum.
                case Sound.Cast: return Wave(.34f, t => k.High(k.Noise(), 900) * Decay(t, 30) * .9f + Sweep(240 + 900 * Decay(t, 45)) * Decay(t, 34) * .8f + k.Band(k.Noise(), 2100 + 2600 * t, .3f) * Mathf.Min(1, t * 30) * Decay(t, 9) * .45f);
                case Sound.Gas: return Wave(.62f, t => k.Band(k.Noise(), 900 + 1700 * Decay(t, 7), .8f) * Mathf.Min(1, t * 70) * Decay(t, 5.5f) * 1.2f + Sweep(48 + 70 * Decay(t, 16)) * Decay(t, 13) * .7f);
                case Sound.Jet: return Endless(1.7f, t => k.High(k.Noise(), 1500) * .8f + k.Band(k.Noise(), 760, .7f) * (.5f + .12f * Mathf.Sin(t * Tau * 31)));
                case Sound.Wind: return Endless(3.1f, t => k.Low(k.Noise(), 620) * 2.2f + k.Band(k.Noise(), 1050 + 260 * Mathf.Sin(t * 5.1f), .1f) * .16f);
                case Sound.Rustle:
                {
                    float slow = R(11, 17), quick = R(31, 47);
                    return Wave(.44f, t => k.High(k.Noise(), 2100) * Mathf.Abs(Mathf.Sin(t * Tau * slow) * Mathf.Sin(t * Tau * quick)) * Mathf.Min(1, t * 40) * Decay(t, 5.5f));
                }
                case Sound.Roar:
                {
                    // A voice, only far too big: a rough buzz an octave and a half too low, through a mouth that opens and shuts.
                    Kit throat = new(seed + 900), nose = new(seed + 901);
                    float rough = R(29, 41), mouth = R(.9f, 1.15f);
                    return Wave(2.3f, t =>
                    {
                        float open = Mathf.Sin(Mathf.Pow(Mathf.Min(1, t / 2.3f), .58f) * Mathf.PI);      // quick to open, slow to shut
                        float x = Buzz(58 + 46 * Mathf.Min(1, t * 1.7f) * (1 - .22f * t) + 5 * Mathf.Sin(t * Tau * 5.3f), rough) + k.Noise() * .5f;
                        return Clip((throat.Band(x, (330 + 380 * open) * mouth, .4f) * 1.2f + nose.Band(x, (820 + 480 * open) * mouth, .35f) * .6f + k.Low(x, 230) * 1.3f) * 1.7f) * Mathf.Min(1, t * 9) * Mathf.Pow(open, .6f);
                    });
                }
                case Sound.Groan:
                {
                    // All the air going out of it.
                    Kit throat = new(seed + 900);
                    float rough = R(15, 22);
                    return Wave(2f, t =>
                    {
                        float gone = t / 2f;
                        float x = Buzz(Mathf.Lerp(98, 40, Mathf.Sqrt(gone)) + 3 * Mathf.Sin(t * Tau * 4.4f), rough) + k.Noise() * (.25f + .7f * gone);
                        return Clip((throat.Band(x, Mathf.Lerp(620, 260, gone), .45f) * 1.3f + k.Low(x, 260) * 1.5f) * 1.7f) * Mathf.Min(1, t * 14) * Mathf.Pow(1 - gone, 1.2f);
                    });
                }
                // The ground takes it, and then the gravel settles.
                case Sound.Stomp: return Wave(1.05f, t => Clip((Sweep(27 + 74 * Decay(t, 17)) * 2.1f * Decay(t, 5.5f) + k.Low(k.Noise(), 130 + 1100 * Decay(t, 32)) * 2.4f * Decay(t, 8)) * 1.6f) + (t > .07f ? k.Band(k.Noise(), 640, .5f) * Decay(t - .07f, 9) * .4f : 0));
                case Sound.Chomp:
                {
                    var hits = new float[6];
                    for (int i = 0; i < hits.Length; i++) hits[i] = i == 0 ? 0 : R(.05f, .26f);
                    return Wave(.5f, t =>
                    {
                        float env = 0;
                        foreach (float h in hits) if (t >= h) env += Decay(t - h, 90) * (h == 0 ? 1f : .4f);
                        return k.Band(k.Noise(), 1250, .4f) * env * 1.2f + Sweep(74 + 190 * Decay(t, 42)) * Decay(t, 15) * 1.1f + Mathf.Sin(t * Tau * 830 * tune) * Decay(t, 70) * .4f;
                    });
                }
                case Sound.Crash:
                {
                    // Beams going one after another, fewer and fewer of them, over a long rumble.
                    var hits = new float[34];
                    for (int i = 0; i < hits.Length; i++) hits[i] = i < 3 ? i * .012f : Mathf.Pow(R(0, 1), 1.7f) * 2.1f;
                    return Wave(2.6f, t =>
                    {
                        float env = 0;
                        foreach (float h in hits) if (t >= h && t - h < .14f) env += Decay(t - h, 58) * (h < .03f ? 1f : .55f - .16f * h);
                        return Clip((k.Low(k.Noise(), 210 + 900 * Decay(t, 3)) * 9f * Mathf.Min(1, t * 16) * Decay(t, 1.35f) + Sweep(31 + 60 * Decay(t, 11)) * 1.4f * Decay(t, 2.6f) + k.Band(k.Noise(), 1150, .45f) * env * 1.5f) * 1.5f);
                    });
                }
                case Sound.Steam: return Wave(1.9f, t => (k.High(k.Noise(), 2300) + k.Band(k.Noise(), 1500 - 420 * t, .6f) * .35f) * Mathf.Min(1, t * 26) * Decay(t, 1.7f) * (1f + .12f * Mathf.Sin(t * Tau * 13)));
                case Sound.Bell: return Wave(2.4f, t => (Mathf.Sin(t * Tau * 196 + 2.4f * Decay(t, 2.5f) * Mathf.Sin(t * Tau * 274)) * Decay(t, 1.7f) + Mathf.Sin(t * Tau * 588) * Decay(t, 3.4f) * .3f));
                case Sound.Tick: return Wave(.06f, t => Mathf.Sin(t * Tau * 1240 * tune) * Decay(t, 95) + k.Noise() * Decay(t, 400) * .3f);
                default:
                {
                    // Three plucks going up.
                    var d = new float[(int)(.9f * Rate)];
                    float[] notes = { 329.6f, 415.3f, 493.9f };
                    for (int i = 0; i < notes.Length; i++) Mix(d, Pluck(notes[i], .6f, .6f, .994f, seed + i), (int)(i * .075f * Rate), .6f);
                    return Finish(d, .8f);
                }
            }
        }

        public static void Mix(float[] into, float[] from, int at, float gain)
        {
            for (int i = 0; i < from.Length; i++) into[(at + i) % into.Length] += from[i] * gain;
        }

        /// <summary>A plucked string (Karplus-Strong). Bend is how far the pitch slides over the note, as a fraction.</summary>
        public static float[] Pluck(float hz, float seconds, float bright, float ring, int seed, float bend = 0, float vibrato = 0)
        {
            var k = new Kit(seed);
            var d = new float[(int)(seconds * Rate)];
            int size = Mathf.CeilToInt(Rate / hz * 1.35f) + 4;
            var loop = new float[size];
            float soft = 0;
            int first = Mathf.CeilToInt(Rate / hz);
            for (int i = 0; i < first && i < size; i++) { soft += (k.Noise() - soft) * bright; loop[i] = soft; }
            float low = 0;
            int write = first % size;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float period = Rate / (hz * (1f + bend * Mathf.Min(1f, t * 5f) + vibrato * Mathf.Sin(t * Tau * 5.6f) * Mathf.Min(1f, t * 3f)));
                float read = write - period;
                while (read < 0) read += size;
                int a = (int)read;
                float x = Mathf.Lerp(loop[a % size], loop[(a + 1) % size], read - a);
                low += (x - low) * (.45f + bright * .5f);
                loop[write] = low * ring;
                write = (write + 1) % size;
                d[i] = x * Mathf.Min(1f, (d.Length - i) / 400f);
            }
            return d;
        }

        // ---- longer pieces ----

        /// <summary>Wind, crickets, frogs and drips, as one seamless loop.</summary>
        public static float[] Ambience(float seconds)
        {
            var d = new float[(int)(seconds * Rate)];
            Kit wind = new(5), chirp = new(9);
            var r = new System.Random(77);
            float loop = Tau / seconds;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float gust = .55f + .25f * Mathf.Sin(t * loop * 2) + .2f * Mathf.Sin(t * loop * 5 + 1);
                float cricket = Mathf.Max(0, Mathf.Sin(t * Tau * 13)) * Mathf.Max(0, Mathf.Sin(t * loop * 9 + 2));
                d[i] = wind.Low(wind.Noise(), 260 + 200 * gust) * gust * .5f + chirp.Band(chirp.Noise(), 4300, .05f) * cricket * .035f;
            }
            // Blend the end into the start so the wind does not jump.
            int blend = Rate / 2;
            for (int i = 0; i < blend; i++) { float k = i / (float)blend; d[d.Length - blend + i] = Mathf.Lerp(d[d.Length - blend + i], d[i], k * k) ; }
            for (int f = 0; f < 26; f++)
            {
                float hz = 95f + (float)r.NextDouble() * 210f, gain = .05f + (float)r.NextDouble() * .11f;
                int croaks = r.Next(1, 4), at = r.Next(d.Length);
                for (int c = 0; c < croaks; c++) Mix(d, Croak(hz, r.Next()), at + (int)(c * .27f * Rate), gain);
            }
            for (int q = 0; q < 14; q++)
            {
                float hz = 700 + (float)r.NextDouble() * 900;
                var drip = new float[Rate / 7];
                for (int i = 0; i < drip.Length; i++) { float t = i / (float)Rate; drip[i] = Mathf.Sin(Tau * (hz * t + 2600 * t * t)) * Decay(t, 38) * Mathf.Min(1, t * 900); }
                Mix(d, drip, r.Next(d.Length), .06f);
            }
            return Finish2(d, .55f);
        }

        static float[] Croak(float hz, int seed)
        {
            var k = new Kit(seed | 1);
            var d = new float[(int)(.22f * Rate)];
            float phase = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                phase += Tau * (hz + 30 * Mathf.Sin(t * 14f)) / Rate;
                float buzz = Mathf.Max(0, Mathf.Sin(t * Tau * 34));
                d[i] = k.Band((Mathf.Repeat(phase / Tau, 1f) * 2 - 1) * buzz, hz * 4.2f, .22f) * Mathf.Sin(Mathf.Min(1, t / .22f) * Mathf.PI);
            }
            return d;
        }

        // Like Finish, but leaves the ends alone because they meet.
        static float[] Finish2(float[] d, float peak)
        {
            float top = 1e-6f;
            foreach (float x in d) top = Mathf.Max(top, Mathf.Abs(x));
            for (int i = 0; i < d.Length; i++) d[i] *= peak / top;
            return d;
        }

        public const float Beat = 60f / 88f;
        public const int Bars = 8;
        public static float SongLength => Bars * 4 * Beat;

        static float Note(int semitonesFromE2) => 82.41f * Mathf.Pow(2, semitonesFromE2 / 12f);

        /// <summary>
        /// Swamp blues in E, as parts of equal length that can be faded in and out over one another:
        /// 0 a lazy slide guitar, 1 stomps and claps, 2 the low riff, 3 a mean top line for the boss.
        /// Each string is 12 steps to the bar (triplets). A letter is a note, a dot is a rest.
        /// </summary>
        public static float[] Part(int part)
        {
            var d = new float[(int)(SongLength * Rate)];
            float step = Beat / 3f;
            // Scale letters: a=E b=G c=A d=Bb e=B f=D, capitals an octave up.
            static int Pitch(char c) { int i = "abcdef".IndexOf(char.ToLowerInvariant(c)); return new[] { 0, 3, 5, 6, 7, 10 }[i] + (char.IsUpper(c) ? 12 : 0); }
            switch (part)
            {
                case 0:
                {
                    string[] bars = { "A.....B..A..", "..........f.", "A..B..C.....", "D..C..B..A..", "A.....B..A..", "..........e.", "f..e..d..c..", "b..a........" };
                    for (int b = 0; b < bars.Length; b++)
                        for (int i = 0; i < 12; i++)
                            if (bars[b][i] != '.')
                            {
                                bool slide = i == 0;
                                Mix(d, Pluck(Note(Pitch(bars[b][i])) * (slide ? .944f : 1f), 2.6f, .42f, .9975f, b * 12 + i + 1, slide ? .059f : 0, .006f), At(b, i), .5f);
                            }
                    return Finish2(d, .6f);
                }
                case 1:
                    for (int b = 0; b < Bars; b++)
                        for (int beat = 0; beat < 4; beat++)
                        {
                            if (beat % 2 == 0) Mix(d, Make(Sound.Thud, 3), At(b, beat * 3), 1f);
                            else { Mix(d, Clap(b * 4 + beat), At(b, beat * 3), .55f); }
                            if (beat == 3 && b % 2 == 1) Mix(d, Make(Sound.Thud, 4), At(b, beat * 3 + 2), .7f);
                            Mix(d, Shake(b * 9 + beat), At(b, beat * 3 + 2), .22f); Mix(d, Shake(b * 9 + beat + 50), At(b, beat * 3), .13f);
                        }
                    return Finish2(d, .8f);
                case 2:
                {
                    string[] bars = { "a.aa..b..a..", "a.aa..d.cb..", "a.aa..b..a..", "f..e..d..b..", "a.aa..b..a..", "a.aa..d.cb..", "c..c..d..e..", "f.fe.edcba.." };
                    for (int b = 0; b < bars.Length; b++)
                        for (int i = 0; i < 12; i++)
                            if (bars[b][i] != '.')
                            {
                                Mix(d, Drive(Pluck(Note(Pitch(bars[b][i])), .5f, .5f, .992f, b * 12 + i + 200), 3f), At(b, i), .4f);
                                Mix(d, Pluck(Note(Pitch(bars[b][i]) - 12), .6f, .2f, .994f, b * 12 + i + 300), At(b, i), .8f);
                            }
                    return Finish2(d, .75f);
                }
                default:
                {
                    string[] bars = { "A..A..B..A..", "D..C..B..A..", "A..A..B..A..", "F..E..D..B..", "A.AA.AB.BA.A", "D.DC.CB.BA.A", "C.CC.CD.DE.E", "F.FE.ED.DB.A" };
                    for (int b = 0; b < bars.Length; b++)
                        for (int i = 0; i < 12; i++)
                            if (bars[b][i] != '.') Mix(d, Drive(Pluck(Note(Pitch(bars[b][i])), .42f, .8f, .991f, b * 12 + i + 400, 0, .004f), 6f), At(b, i), .35f);
                    return Finish2(d, .6f);
                }
            }
            int At(int bar, int i) => (int)((bar * 12 + i) * step * Rate);
        }

        static float[] Drive(float[] d, float gain) { for (int i = 0; i < d.Length; i++) d[i] = Clip(d[i] * gain); return d; }

        static float[] Clap(int seed)
        {
            var k = new Kit(seed + 3);
            var d = new float[(int)(.2f * Rate)];
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate, env = 0;
                for (int c = 0; c < 3; c++) { float at = c * .011f; if (t >= at) env = Mathf.Max(env, Decay(t - at, c < 2 ? 190 : 26)); }
                d[i] = k.Band(k.Noise(), 1250, .55f) * env;
            }
            return d;
        }

        static float[] Shake(int seed)
        {
            var k = new Kit(seed + 11);
            var d = new float[(int)(.07f * Rate)];
            for (int i = 0; i < d.Length; i++) { float t = i / (float)Rate; d[i] = k.High(k.Noise(), 5200) * Mathf.Sin(Mathf.Min(1, t / .07f) * Mathf.PI) ; }
            return d;
        }
    }

    /// <summary>The band. Parts fade in as things heat up: guitar alone while you catch your breath, everything for the boss.</summary>
    public sealed class Music : MonoBehaviour
    {
        /// <summary>0 title and rest, 1 fighting, 2 boss.</summary>
        public static float Heat;
        public static float Volume = .55f;
        /// <summary>Whose tune it is.</summary>
        public static Level Where;
        /// <summary>The music for each place, and the parts that play it.</summary>
        static Task<float[][]>[] scores;
        readonly AudioSource[][] bands = new AudioSource[2][];
        AudioSource air;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() { Heat = 0; Where = Level.Swamp; }

        void Awake()
        {
            if (scores != null) return;
            // The swamp is where everybody starts. The town can wait until that is done, and must not take up the whole computer.
            var swamp = Task.Run(() => Write(Level.Swamp, 5, -1));
            scores = new[] { swamp, swamp.ContinueWith(_ => Write(Level.Titans, 4, 2)) };
        }

        // The fifth is no part of the tune but the wind and the frogs, which are the same everywhere.
        static float[][] Write(Level where, int parts, int atOnce)
        {
            var all = new float[parts][];
            Parallel.For(0, parts, new ParallelOptions { MaxDegreeOfParallelism = atOnce }, i => all[i] = i < 4 ? Synth.Part(i, where) : Synth.Ambience(24f));
            return all;
        }

        void Update()
        {
            foreach (var where in new[] { Level.Swamp, Level.Titans }) if (bands[(int)where] == null && (where == Level.Swamp || where == Where)) TuneUp(where);
            float dt = Time.unscaledDeltaTime * .7f, duck = Feel.Paused ? .35f : 1f;
            float pitch = Mathf.Lerp(.7f, 1f, Mathf.Clamp01(Time.timeScale * 1.4f + (Feel.Paused ? 1 : 0)));
            for (int b = 0; b < bands.Length; b++)
            {
                if (bands[b] is not { } parts) continue;
                float on = b == (int)Where ? Volume * duck : 0;
                Fade(parts[0], Mathf.Lerp(.75f, .4f, Heat) * on, dt * 1.2f);
                Fade(parts[1], Mathf.Clamp01(Heat) * .8f * on, dt);
                Fade(parts[2], Mathf.Clamp01(Heat) * .7f * on, dt);
                Fade(parts[3], Mathf.Clamp01(Heat - 1f) * .55f * on, dt);
                foreach (var p in parts) p.pitch = Mathf.Lerp(p.pitch, pitch, dt * 8f);
            }
            if (air) air.volume = Mathf.MoveTowards(air.volume, Sfx.Volume * .5f, dt);
            static void Fade(AudioSource s, float to, float step) => s.volume = Mathf.MoveTowards(s.volume, to, step);
        }

        void TuneUp(Level where)
        {
            var notes = scores[(int)where];
            if (!notes.IsCompleted) return;
            if (notes.IsFaulted) { Debug.LogException(notes.Exception); enabled = false; return; }
            var parts = bands[(int)where] = new AudioSource[4];
            double when = AudioSettings.dspTime + .15;
            for (int i = 0; i < notes.Result.Length; i++)
            {
                var s = gameObject.AddComponent<AudioSource>();
                s.clip = AudioClip.Create(i == 4 ? "Air" : (where == Level.Titans ? "March " : "Blues ") + i, notes.Result[i].Length, 1, Synth.Rate, false);
                s.clip.SetData(notes.Result[i], 0);
                s.loop = true; s.volume = 0; s.spatialBlend = 0; s.priority = 0;
                s.PlayScheduled(when);
                if (i < 4) parts[i] = s; else air = s;
            }
        }

        void OnDestroy() { foreach (var parts in bands) if (parts != null) foreach (var p in parts) if (p) Destroy(p.clip); if (air) Destroy(air.clip); }
    }
}
