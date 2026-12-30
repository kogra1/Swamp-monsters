using System.Collections.Generic;
using UnityEngine;

namespace SwampMonsters
{
    /// <summary>A box with something in it, under a beam of light. Walk up to it and it opens.</summary>
    public sealed class Chest : MonoBehaviour
    {
        public enum Prize : byte { Teeth, Healing, Upgrade, Weapon }

        /// <summary>How often somebody who dies leaves one behind.</summary>
        public const float FromSmall = .04f, FromGiant = .25f;
        /// <summary>How near you have to come, how many may stand about, and how high the light goes.</summary>
        const float Near = 2.1f, Up = 2.4f, Beam = 26f;
        public const int Most = 7;

        static readonly List<Chest> all = new();
        public static IReadOnlyList<Chest> All => all;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() => all.Clear();

        Transform lid;
        LineArt beam;
        float opened = -1f;
        public bool Open => opened >= 0;

        /// <summary>All of them, and those that have just been opened as well.</summary>
        public static void Clear() { foreach (var c in FindObjectsByType<Chest>(FindObjectsSortMode.None)) Destroy(c.gameObject); all.Clear(); }

        /// <summary>Puts one down on the nearest bit of open ground. Null if there are enough of them already.</summary>
        public static Chest Place(Vector3 near)
        {
            if (all.Count >= Most) return null;
            var at = SwampWorld.Current ? SwampWorld.Current.Room(near) : near;
            at.y = Mathf.Max(Terra.At(at), Terra.WaterLevel - .1f);
            var c = Models.Chest(out var lid).gameObject.AddComponent<Chest>();
            c.lid = lid;
            c.transform.SetPositionAndRotation(at, Quaternion.Euler(0, Random.value * 360f, 0));
            c.Shine();
            Sfx.Play(Sound.Latch, at, .8f, .6f);
            return c;
        }

        /// <summary>Somewhere on the map, some way off from the player.</summary>
        public static Chest Hide(Vector3 player, System.Random rng)
        {
            var best = Vector3.forward * 20f;
            float score = float.MinValue;
            for (int i = 0; i < 12; i++)
            {
                var way = Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0) * Vector3.forward;
                var p = way * (Mathf.Sqrt((float)rng.NextDouble()) * (SwampWorld.Edge(way * 10f) - 8f));
                // Not at your feet, and not next to another.
                float far = Mathf.Min(Maths.FlatDistance(p, player), 25f);
                foreach (var c in all) far = Mathf.Min(far, Maths.FlatDistance(c.transform.position, p));
                if (far > score) { score = far; best = p; }
            }
            return Place(best);
        }

        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);

        void Shine()
        {
            beam = LineArt.Make("Beam", Look.Flat);
            beam.transform.SetParent(transform, false);
            Color32 low = new(255, 60, 170, 170), high = new(255, 60, 170, 0);
            for (int i = 0; i < 3; i++)
            {
                var side = Quaternion.Euler(0, i * 60f, 0) * Vector3.right * .3f;
                Vector3 a = side + Vector3.up * .5f, b = -side + Vector3.up * .5f, up = Vector3.up * Beam;
                beam.Tri(a, b, b + up, low, low, high);
                beam.Tri(a, b + up, a + up, low, high, high);
            }
            beam.Commit();
        }

        void Update()
        {
            if (Open)
            {
                float t = Time.time - opened;
                lid.localRotation = Quaternion.Euler(-110f * Mathf.Clamp01(t * 5f), 0, 0);
                transform.localScale = Vector3.one * Mathf.Clamp01((2.2f - t) * 2f);
                if (t > 2.2f) Destroy(gameObject);
                return;
            }
            if (Random.value < Time.deltaTime * 3f) Fx.Glow(transform.position + Vector3.up * .6f, Paint.Hex(0xFF3CAA, 1f), 1);
            var p = Player.Current;
            if (!p || !p.Alive || !p.Active || p.Holder || !Game.Current) return;
            var to = p.Position - transform.position;
            if (to.Flat().magnitude < Near && to.y > -1f && to.y < Up) Unlock();
        }

        void Unlock()
        {
            opened = Time.time;
            all.Remove(this);                            // it no longer takes up room
            beam.gameObject.SetActive(false);
            var at = transform.position + Vector3.up * .7f;
            Fx.Star(at, 1.4f); Fx.Glow(at, Paint.Hex(0xFFD23A, 1f), 16);
            Sfx.Play(Sound.Latch, at, 1f, .7f); Sfx.Play(Sound.Bell, at, .5f, 1.9f);
            Game.Current.Found(Roll(Random.value), at);
        }

        /// <param name="luck">From 0 to 1.</param>
        public static Prize Roll(float luck) => luck < .45f ? Prize.Teeth : luck < .7f ? Prize.Healing : luck < .9f ? Prize.Upgrade : Prize.Weapon;
    }
}
