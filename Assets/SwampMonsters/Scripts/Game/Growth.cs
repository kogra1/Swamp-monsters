using System.Collections.Generic;
using UnityEngine;

namespace SwampMonsters
{
    /// <summary>The player's level in this run. Every point scored counts towards the next one, and so do the teeth that monsters drop.</summary>
    public sealed class Growth
    {
        /// <summary>What the first level costs, and how steeply it goes up from there.</summary>
        const float First = 60f, Steeper = 1.75f;

        public int Rank { get; private set; } = 1;
        /// <summary>Towards the next level.</summary>
        public int Have { get; private set; }
        public int Need => Cost(Rank);
        public float Share => Mathf.Clamp01(Have / (float)Need);
        /// <summary>Levels gained that nothing has been chosen for yet.</summary>
        public int Owed { get; private set; }

        public static int Cost(int rank) => Mathf.RoundToInt(First * Mathf.Pow(rank, Steeper));

        public void Gain(int experience)
        {
            Have += Mathf.Max(0, experience);
            while (Have >= Need) { Have -= Need; Rank++; Owed++; }
        }

        /// <summary>One of the levels gained has been dealt with.</summary>
        public void Settle() => Owed = Mathf.Max(0, Owed - 1);
    }

    /// <summary>What monsters leave behind: worth experience to whoever comes near enough. They lie about until somebody does.</summary>
    public sealed class Tooth : MonoBehaviour
    {
        /// <summary>From how far off they come to you. In the town there is a lot more room, and you are hardly ever on the ground.</summary>
        const float PullSwamp = 5f, PullTown = 14f;
        /// <summary>More than this many lying about, and new ones are added to those that are there.</summary>
        const int Most = 90;

        static readonly List<Tooth> all = new();
        public static IReadOnlyList<Tooth> All => all;
        static Mesh mesh;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() { mesh = null; all.Clear(); }

        /// <summary>All of them come to you now, from wherever they are.</summary>
        public static void CallAll() { foreach (var t in all) t.coming = true; }

        public int Worth { get; private set; }
        Vector3 velocity;
        float born, homing;
        bool coming, lying;

        public static void Drop(Vector3 at, int worth, int count)
        {
            if (!mesh)
            {
                var m = new MeshPaint();
                m.Solid(Hull.FromPoints(Shapes.Loft(5, new Ring(-.2f, .012f), new Ring(-.02f, .075f), new Ring(.1f, .1f), new Ring(.16f, .06f)), (n, p) => p.y > .06f ? Paint.Hex(0x5CE0C8, .9f) : Paint.Hex(0xFFF6D8, .6f)), Vector3.zero, Quaternion.identity);
                mesh = m.Build("Tooth");
            }
            count = Mathf.Clamp(count, 1, Mathf.Max(1, worth));
            for (int i = 0; i < count; i++)
            {
                int share = worth / count + (i < worth % count ? 1 : 0);
                if (all.Count >= Most) { all[Random.Range(0, all.Count)].Worth += share; continue; }
                var go = new GameObject("Tooth") { layer = Layers.Scrap };
                go.transform.position = at + Random.insideUnitSphere * .4f;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = Look.Toon;
                var t = go.AddComponent<Tooth>();
                t.Worth = share;
                t.velocity = Random.insideUnitSphere * 4f + Vector3.up * 6f;
                t.born = Time.time;
                all.Add(t);
            }
        }

        public static void Clear()
        {
            foreach (var t in all) if (t) Destroy(t.gameObject);
            all.Clear();
        }

        void OnDestroy() => all.Remove(this);

        // It has no body: there can be a great many of these.
        void Update()
        {
            float dt = Time.deltaTime;
            var at = transform.position;
            transform.localScale = Vector3.one * (1f + .3f * Mathf.Min(1f, Worth / 40f));
            transform.rotation = Quaternion.Euler(0, (Time.time - born) * 150f, 12f);

            var p = Player.Current;
            if (p && p.Alive && Time.time - born > .35f)
            {
                var to = p.Position - at;
                float far = to.magnitude, pull = (SwampWorld.Current && SwampWorld.Current.Level == Level.Titans ? PullTown : PullSwamp) * Perks.Now.Magnet;
                coming |= far < pull;
                if (coming)
                {
                    // Faster and faster, so that nobody outruns it.
                    homing += dt;
                    float step = (9f + homing * 45f) * dt;
                    if (far < step + .8f) { Take(p); return; }
                    transform.position = at + to / far * step;
                    lying = false;
                    return;
                }
            }
            if (lying) return;
            velocity += Physics.gravity * dt;
            at += velocity * dt;
            float floor = Mathf.Max(Terra.Floor(at), Terra.WaterLevel) + .3f;
            if (at.y <= floor) { at.y = floor; if (velocity.y < -3f) velocity = new Vector3(velocity.x * .5f, -velocity.y * .35f, velocity.z * .5f); else lying = true; }
            transform.position = at;
        }

        void Take(Player p)
        {
            if (Game.Current) Game.Current.Growth.Gain(Worth);
            Sfx.Play(Sound.Tick, p.Position, .45f, 1.5f + Random.value * .3f);
            Destroy(gameObject);
            all.Remove(this);
        }
    }
}
