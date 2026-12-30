using System;
using System.Collections.Generic;
using UnityEngine;

namespace SwampMonsters
{
    /// <summary>Where a run takes place.</summary>
    public enum Level : byte { Swamp, Titans }

    /// <summary>
    /// Builds the whole swamp from a seed: land, water, giants and what hangs between them, hazards and dressing. What it
    /// builds for the titans instead is in Town.
    /// </summary>
    public sealed partial class SwampWorld : MonoBehaviour
    {
        public static SwampWorld Current { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() => Current = null;

        /// <summary>Dry-ish land ends about here. Beyond it the bog gets deep.</summary>
        public static float Radius => Current && Current.Level == Level.Titans ? TownRadius : 46f;
        /// <summary>How far out somebody can go on this side before it turns them round.</summary>
        public static float Edge(Vector3 at) => Current && Current.Level == Level.Titans ? TownEdge(new Vector2(at.x, at.z)) : Radius;
        public const float WaterLevel = 0f;

        /// <summary>A trunk or pillar: solid to bodies and to the wire.</summary>
        public struct Post { public Vector3 A, B; public float Radius; }

        public int Seed = 11;
        public Level Level { get; private set; }
        public readonly List<Post> Posts = new();
        /// <summary>Somewhere to stand that is not the ground: the middle of its top, and how far out it goes.</summary>
        public struct Deck { public Vector3 At; public float Radius; }
        public readonly List<Deck> Decks = new();
        public readonly List<SulphurPool> Pools = new();
        /// <summary>What can be brought down.</summary>
        public readonly List<Frail> Frails = new();
        public Land Land { get; private set; }
        /// <summary>Where the player begins, and which way they look: between two of the stones, across the fire at the bones.</summary>
        public (Vector3 at, float yaw) Start { get; private set; }

        System.Random rng;
        Vector3 noise;
        Texture2D heights;
        readonly List<UnityEngine.Object> owned = new();
        readonly Dictionary<ConvexPoly, Mesh> shells = new();
        Paths paths;
        readonly List<(Vector2 at, float r)> taken = new();
        readonly Dictionary<(int, int), (MeshPaint solid, MeshPaint soft)> sectors = new();

        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        public static SwampWorld Build(int seed, Level level = Level.Swamp)
        {
            var w = new GameObject(level.ToString()).AddComponent<SwampWorld>();
            w.Seed = seed;
            w.Level = level;
            w.Generate();
            return w;
        }

        void OnDestroy()
        {
            foreach (var o in owned) Destroy(o);
            if (Current == this) { Current = null; Terra.Reset(); }
        }

        void Generate()
        {
            Current = this;
            rng = new System.Random(Seed);
            noise = new Vector3(R(100, 900), R(100, 900), R(100, 900));
            Terra.WaterLevel = WaterLevel;
            if (Level == Level.Titans) Town(); else Swamp();
            foreach (var (key, s) in sectors)
            {
                Solid($"Scenery {key.Item1},{key.Item2}", s.solid.Build(), Look.Toon);
                Solid($"Leaves {key.Item1},{key.Item2}", s.soft.Build(), Look.Leaves);
            }
        }

        void Lay(int cells, float cell, Func<float, float, float> shape, Func<Vector3, Vector3, Color32> paint)
        {
            Land = new Land(cells, cell, shape);
            Terra.Height = Land.At;
            Terra.Steer = Steer;
            Terra.Clear = (from, to, girth) => paths.Clear(from, to, girth);
            Terra.Floor = Floor;
            var ground = Solid("Ground", Land.ToMesh(paint), Look.Toon);
            ground.layer = Layers.Ground;
            ground.AddComponent<MeshCollider>().sharedMesh = ground.GetComponent<MeshFilter>().sharedMesh;
            heights = Land.ToTexture(out var rect);
            owned.Add(heights);
            Shader.SetGlobalTexture("_SwampLand", heights);
            Shader.SetGlobalVector("_SwampLandRect", rect);
        }

        void Swamp()
        {
            StakeOut();
            PlacePools();
            Lay(75, 2f, Shape, GroundPaint);
            BuildWater();
            Shrine();
            const float step = 6.2832f / Stones;
            var p = Polar((Mathf.Round((Mathf.Atan2(-bones.y, -bones.x) - FirstStone) / step - .5f) + .5f) * step + FirstStone, 7.4f);
            Start = (new Vector3(p.x, Land.At(p.x, p.y), p.y), Mathf.Atan2(-p.x, -p.y) * Mathf.Rad2Deg);
            Forest();
            for (int i = 0; i < 5; i++)
                if (Spot(i < 2 ? 12.8f : 25f, i < 2 ? 16f : 38f, 3.4f, -1f, 3f, out var at)) Heights.Stack(this, rng, at, i < 2 ? R(5f, 6.5f) : R(8f, 13f));
            Trees();
            Rocks();
            Lanterns();
            Stakes();
            Puffcaps();
            Clutter();
            paths = new Paths(this);
        }

        GameObject Solid(string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name) { layer = Layers.World, isStatic = false };
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            owned.Add(mesh);
            return go;
        }

        internal (MeshPaint solid, MeshPaint soft) Sector(Vector3 p)
        {
            var key = (Mathf.FloorToInt(p.x / 30f), Mathf.FloorToInt(p.z / 30f));
            if (!sectors.TryGetValue(key, out var s)) sectors[key] = s = (new MeshPaint(), new MeshPaint());
            return s;
        }

        /// <summary>A building is one object of its own, with everything it has to bump into underneath it.</summary>
        internal void Finish(Transform home, MeshPaint paint)
        {
            var mesh = paint.Build(home.name);
            if (!home.TryGetComponent<MeshFilter>(out var look))
            {
                look = home.gameObject.AddComponent<MeshFilter>();
                home.gameObject.AddComponent<MeshRenderer>().sharedMaterial = Look.Toon;
            }
            look.sharedMesh = mesh;
            owned.Add(mesh);
        }

        /// <summary>Forgets what somebody has just knocked down.</summary>
        internal void Cleared(Frail it, List<int> posts, List<Deck> decks)
        {
            // Wires know a post by its place in the list, so the others stay where they are.
            foreach (int i in posts) Posts[i] = new Post { A = Vector3.down * 999f, B = Vector3.down * 999f };
            foreach (var d in decks) Decks.RemoveAll(k => k.At == d.At);
            Physics.SyncTransforms();
            paths?.Again(it.Foot, Mathf.Max(it.Size.x, it.Size.z) * .75f);
        }

        // ---- the big things ----

        const int Inner = 5;
        /// <summary>Where the giant trees stand: first the ones round the clearing, in order, then the ones further out.</summary>
        readonly List<Vector2> giants = new();
        Vector2 bones;

        static Vector2 Polar(float a, float d) => new(Mathf.Cos(a) * d, Mathf.Sin(a) * d);

        // They choose their places first. Everything else, down to the lie of the land, goes round them.
        void StakeOut()
        {
            taken.Add((Vector2.zero, 9f));
            float spin = R(0, 6.283f), first = 0, second = 0;
            for (int i = 0; i < Inner; i++)
            {
                float a = spin + i * 6.2832f / Inner + R(-.16f, .16f);
                if (i == 0) first = a; else if (i == 1) second = a;
                Stand(a, R(17f, 20f));
            }
            // The bones lie between the first two, and look in.
            float gap = (first + second) * .5f;
            bones = Polar(gap, 31.5f);
            foreach (float d in new[] { 36f, 31f, 26f, 20.5f }) taken.Add((Polar(gap, d), d < 22 ? 4f : 5.6f));
            for (int i = 1; i < 9; i++) Stand(gap + i * 6.2832f / 9 + R(-.14f, .14f), R(31f, 41f));

            void Stand(float a, float d)
            {
                giants.Add(Polar(a, d));
                taken.Add((Polar(a, d), 5f));
            }
        }

        static readonly (int top, int under, int cap, int glow)[] foliage =
        {
            (0x8DA03E, 0x4F6B45, 0xE07B45, 0xFFB45A), (0xC98A35, 0x8A4F3A, 0x3FA08F, 0x3FE0C5), (0x5F8F52, 0x35564F, 0xD8586A, 0xFF8A9A), (0xA9A33F, 0x5E6B38, 0xC9793A, 0xFFD25A), (0xB5562E, 0x6E3340, 0x4C9C86, 0x6AF0B8),
        };

        Stamp Giant(int i, float keep, float reach)
        {
            var (top, under, cap, glow) = foliage[i % foliage.Length];
            return Giants.Grow(Seed + 100 + i, Paint.Hex(top), Paint.Hex(under), Paint.Hex(cap), Paint.Hex(glow, .85f), keep, reach);
        }

        void Forest()
        {
            var plain = new List<Stamp>();
            var middle = new Vector3[Inner];
            var trunk = new float[Inner];
            var ways = new List<float>[Inner];
            for (int i = 0; i < giants.Count; i++)
            {
                var at = new Vector3(giants[i].x, Land.At(giants[i].x, giants[i].y), giants[i].y);
                bool inner = i < Inner, house = !inner && (i - Inner) % 3 == 1;
                float keep = inner ? R(13f, 13.8f) - at.y : house ? R(8f, 11f) : 0;    // the inner ones level with each other, for the bridges
                Stamp s;
                if (keep > 0 || plain.Count < 3) s = Giant(i, keep, inner ? 6.5f : 9f);
                else s = plain[rng.Next(plain.Count)];
                if (keep == 0 && !plain.Contains(s)) plain.Add(s);
                var turn = Plant(s, at, keep > 0 ? 1f : R(.9f, 1.1f), true);
                if (keep == 0) continue;
                var (c, r) = s.TrunkAt(keep);
                var deck = at + turn * c;
                if (house) Heights.House(this, rng, deck, r);
                else { middle[i] = deck; trunk[i] = r; ways[i] = new List<float>(); }
            }
            // Bridges on three of the five gaps, never over the bones.
            int missing = rng.Next(1, Inner);
            for (int i = 1; i < Inner; i++)
            {
                if (i == missing) continue;
                int k = (i + 1) % Inner;
                var way = (middle[k] - middle[i]).Flat().normalized;
                Heights.Bridge(this, rng, middle[i] + way * (trunk[i] + 1.8f), middle[k] - way * (trunk[k] + 1.8f));
                ways[i].Add(Mathf.Atan2(way.z, way.x));
                ways[k].Add(Mathf.Atan2(-way.z, -way.x));
            }
            for (int i = 0; i < Inner; i++) Heights.Platform(this, rng, middle[i], trunk[i], trunk[i] + 1.9f, ways[i].ToArray());
            Heights.Bones(this, rng, new Vector3(bones.x, Mathf.Max(0, Land.At(bones.x, bones.y)), bones.y), Mathf.Atan2(-bones.x, -bones.y) * Mathf.Rad2Deg);
            // More of them out in the fog.
            for (int i = 0; i < 14; i++)
            {
                var p = Polar((i + R(.1f, .9f)) * 6.2832f / 14, R(57f, 75f));
                Plant(plain[rng.Next(plain.Count)], new Vector3(p.x, Mathf.Max(-.5f, Land.At(p.x, p.y)), p.y), R(.95f, 1.4f), false);
            }
        }

        // ---- land ----

        readonly List<(Vector2 at, float r, float rim)> pools = new();

        float RawHeight(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            float broad = Mathf.PerlinNoise(x * .036f + noise.x, z * .036f + noise.y), fine = Mathf.PerlinNoise(x * .13f + noise.y, z * .13f + noise.z);
            float land = .5f + (broad - .32f) * 2.9f + (fine - .5f) * .8f;
            float channel = Mathf.Abs(Mathf.PerlinNoise(x * .027f + noise.z, z * .027f + noise.x) - .5f) * 2f;
            land = Mathf.Lerp(-.7f, land, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.04f, .2f, channel)));
            land = Mathf.Lerp(.85f + (fine - .5f) * .22f, land, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(9f, 17f, r)));
            land = Mathf.Lerp(land, -2.7f, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(Radius - 4f, Radius + 9f, r)));
            // Islets out in the fog, only ever seen from afar.
            land += Mathf.Max(0, broad - .5f) * 14f * Mathf.InverseLerp(Radius + 12f, Radius + 20f, r);
            return land;
        }

        float Shape(float x, float z)
        {
            float h = RawHeight(x, z);
            var here = new Vector2(x, z);
            foreach (var g in giants) Raise(g, .8f, 3.6f, 8f);
            Raise(bones, .2f, 6f, 11f);
            foreach (var (at, r, rim) in pools)
            {
                float d = Vector2.Distance(at, here);
                if (d > r + 5f) continue;
                h = Mathf.Lerp(rim, h, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(r + .5f, r + 5f, d)));
                if (d < r) h = rim - 1.35f * (1f - d * d / (r * r));
            }
            return h;

            // Trees grow on the dry bits, or the dry bits are where the trees are.
            void Raise(Vector2 at, float least, float inner, float outer)
            {
                float d = Vector2.Distance(at, here);
                if (d < outer) h = Mathf.Lerp(Mathf.Max(h, least), h, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(inner, outer, d)));
            }
        }

        Color32 GroundPaint(Vector3 c, Vector3 n)
        {
            float patch = Mathf.PerlinNoise(c.x * .09f + 40, c.z * .09f + 80), path = c.Flat().magnitude;
            Color32 col;
            if (c.y < -.05f) col = Paint.Hex(0x4A4656);
            else if (c.y < .28f) col = Paint.Hex(0x7A5F66);
            else if (n.y < .86f) col = Paint.Hex(0x9A6A4E);
            else if (path < 7.5f + patch * 4f) col = Paint.Hex(0xB58F63);
            else col = patch < .4f ? Paint.Hex(0x7F8F3C) : patch < .62f ? Paint.Hex(0x99A345) : Paint.Hex(0x6B8045);
            foreach (var (at, r, _) in pools) if (Vector2.Distance(at, new Vector2(c.x, c.z)) < r + 1.4f) col = Paint.Hex(0xC9A43A);
            return Paint.Vary(col, c, .09f);
        }

        // ---- liquid ----

        void PlacePools()
        {
            for (int tries = 0; pools.Count < 4 && tries < 400; tries++)
            {
                float a = R(0, 6.283f), d = R(17f, 36f), r = R(2.9f, 4.3f);
                var at = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
                if (pools.Exists(p => Vector2.Distance(p.at, at) < 19f) || !Free(at, r + .6f)) continue;
                pools.Add((at, r, Mathf.Max(.55f, RawHeight(at.x, at.y))));
                taken.Add((at, r + 2.2f));
            }
        }

        void BuildWater()
        {
            var sheet = new MeshPaint();
            const float s = 260;
            sheet.Quad(new Vector3(-s, WaterLevel, -s), new Vector3(-s, WaterLevel, s), new Vector3(s, WaterLevel, s), new Vector3(s, WaterLevel, -s), Color.white);
            var mat = Look.Make("Water");
            owned.Add(mat);
            Solid("Water", sheet.Build(), mat).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            foreach (var (at, r, rim) in pools) Pools.Add(SulphurPool.Build(transform, new Vector3(at.x, rim - .16f, at.y), r));
        }

        // ---- placing things ----

        bool Free(Vector2 at, float r) => !taken.Exists(t => Vector2.Distance(t.at, at) < t.r + r);

        /// <summary>Finds an empty spot between two distances from the centre, in a range of ground heights.</summary>
        bool Spot(float inner, float outer, float room, float low, float high, out Vector3 at)
        {
            for (int i = 0; i < 40; i++)
            {
                float a = R(0, 6.283f), d = Mathf.Sqrt(R(inner * inner, outer * outer));
                var p = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
                float h = Land.At(p.x, p.y);
                if (h < low || h > high || !Free(p, room)) continue;
                taken.Add((p, room));
                at = new Vector3(p.x, h, p.y);
                return true;
            }
            at = default;
            return false;
        }

        internal void AddPost(Vector3 a, Vector3 b, float r, bool collide = true, Transform home = null, int layer = Layers.World)
        {
            Posts.Add(new Post { A = a, B = b, Radius = r });
            if (!collide) return;
            var go = new GameObject("Post") { layer = layer };
            go.transform.SetParent(home ? home : transform, false);
            go.transform.SetPositionAndRotation((a + b) * .5f, Quaternion.FromToRotation(Vector3.up, b - a));
            var c = go.AddComponent<CapsuleCollider>();
            c.radius = r; c.height = (b - a).magnitude + r * 2;
        }

        /// <summary>Something to bump into, or to hook, in exactly the shape that is drawn.</summary>
        internal void Shell(ConvexPoly shape, Vector3 at, Quaternion turn, float scale, int layer, Transform home = null)
        {
            if (!shells.TryGetValue(shape, out var mesh)) owned.Add(shells[shape] = mesh = shape.ToColliderMesh());
            var go = new GameObject("Shell") { layer = layer };
            go.transform.SetParent(home ? home : transform, false);
            go.transform.SetPositionAndRotation(at, turn);
            go.transform.localScale = Vector3.one * scale;
            var c = go.AddComponent<MeshCollider>();
            c.convex = true; c.sharedMesh = mesh;
        }

        void Trees()
        {
            var big = new[]
            {
                Flora.Cypress(Seed + 1, Paint.Hex(0x8DA03E), Paint.Hex(0x4F6B45)), Flora.Cypress(Seed + 2, Paint.Hex(0xC98A35), Paint.Hex(0x8A4F3A)),
                Flora.Cypress(Seed + 3, Paint.Hex(0x5F8F52), Paint.Hex(0x35564F)), Flora.Cypress(Seed + 4, Paint.Hex(0xA9A33F), Paint.Hex(0x5E6B38)), Flora.Cypress(Seed + 5, Paint.Hex(0xB5562E), Paint.Hex(0x6E3340)),
            };
            var dead = new[] { Flora.Dead(Seed + 11), Flora.Dead(Seed + 12), Flora.Dead(Seed + 13) };
            for (int i = 0; i < 11; i++) if (Spot(15f, Radius - 1f, 2.4f, -.7f, 3f, out var p)) Plant(big[rng.Next(big.Length)], p, R(.8f, 1.15f), true);
            for (int i = 0; i < 9; i++) if (Spot(12.5f, Radius, 1.8f, -.7f, 3f, out var p)) Plant(dead[rng.Next(dead.Length)], p, R(.9f, 1.3f), true);
            for (int i = 0; i < 10; i++) if (Spot(13f, Radius - 6f, 1.4f, .1f, 3f, out var p)) Sapling.Plant(transform, p, R(0, 360), rng.Next());
            for (int i = 0; i < 60; i++)
            {
                float a = R(0, 6.283f), d = R(Radius + 5f, 72f);
                var p = new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d);
                p.y = Mathf.Max(-.5f, Land.At(p.x, p.z));
                Plant(big[rng.Next(big.Length)], p, R(1f, 1.7f), false);
            }
        }

        // Returns which way round it came to stand. The ones out past the edge are there to be hooked, but nobody will ever stand on one.
        Quaternion Plant(Stamp s, Vector3 at, float scale, bool near)
        {
            var turn = Quaternion.Euler(0, R(0, 360), 0);
            var (wood, leaf) = Sector(at);
            s.Place(wood, leaf, at, turn, scale);
            foreach (var (a, b, r) in s.Limbs) AddPost(at + turn * a * scale, at + turn * b * scale, r * scale);
            foreach (var crown in s.Crowns) Shell(crown, at, turn, scale, Layers.Leaves);
            if (!near) return turn;
            foreach (var (shape, deck) in s.Ledges)
            {
                Shell(shape, at, turn, scale, Layers.World);
                Decks.Add(new Deck { At = at + turn * deck.At * scale, Radius = deck.Radius * scale });
            }
            return turn;
        }

        void Rocks()
        {
            var kinds = new ConvexPoly[5];
            for (int i = 0; i < kinds.Length; i++) kinds[i] = Flora.Rock(Seed + 20 + i, 1f);
            for (int i = 0; i < 34; i++)
            {
                float size = i < 12 ? R(.9f, 1.7f) : R(.25f, .7f);
                if (!Spot(11.5f, Radius + 2f, size * .9f, -1.2f, 3f, out var p)) continue;
                var k = kinds[rng.Next(kinds.Length)];
                var turn = Quaternion.Euler(R(-15, 15), R(0, 360), R(-15, 15));
                var m = Sector(p).solid;
                m.Anchor = p;
                p.y += size * .15f;
                m.Solid(k, p, turn, size);
                if (size < .5f) continue;
                Shell(k, p, turn, size, Layers.World);
                AddPost(p, p + Vector3.up * size * .1f, size * .72f, false);
            }
        }

        const int Stones = 7;
        const float FirstStone = .3f;

        void Shrine()
        {
            var m = Sector(Vector3.zero).solid;
            Color32 stone = Paint.Hex(0xA39CA8), dark = Paint.Hex(0x6A6078);
            Func<Vector3, Vector3, Color32> paint = (n, p) => Paint.Vary(n.y > .6f ? Paint.Hex(0xBDB6A8) : p.y < .5f ? dark : stone, p, .09f);
            for (int i = 0; i < Stones; i++)
            {
                float a = i * 6.283f / Stones + FirstStone;
                var p = new Vector3(Mathf.Cos(a) * 6.6f, 0, Mathf.Sin(a) * 6.6f);
                p.y = Land.At(p.x, p.z) - .3f;
                float tall = i == 2 ? 1.1f : R(2f, 3.1f);
                var slab = Hull.FromPoints(Shapes.Loft(5, new Ring(0, .5f, .34f), new Ring(new Vector3(R(-.1f, .1f), tall * .7f, 0), .42f, .28f, .2f), new Ring(new Vector3(R(-.15f, .15f), tall, 0), .22f, .17f)), paint);
                var turn = Quaternion.Euler(R(-7, 7), -a * Mathf.Rad2Deg + 90, R(-7, 7));
                m.Anchor = p;
                m.Solid(slab, p, turn);
                AddPost(p, p + turn * Vector3.up * tall * .85f, .4f);
            }
            Fire();
        }

        void Fire()
        {
            var m = Sector(Vector3.zero).solid;
            float y = Land.At(0, 0);
            Color32 stone = Paint.Hex(0xA39CA8), dark = Paint.Hex(0x6A6078);
            Func<Vector3, Vector3, Color32> paint = (n, p) => Paint.Vary(n.y > .6f ? Paint.Hex(0xBDB6A8) : p.y < .5f ? dark : stone, p, .09f);
            m.Anchor = Vector3.up * y;
            m.Solid(Hull.FromPoints(Shapes.Loft(8, new Ring(-.2f, 1.5f), new Ring(.16f, 1.35f)), paint), Vector3.up * y, Quaternion.identity);
            m.Solid(Hull.FromPoints(Shapes.Loft(6, new Ring(0, .3f), new Ring(.55f, .22f)), paint), Vector3.up * (y + .1f), Quaternion.identity);
            m.Solid(Hull.FromPoints(Shapes.Loft(8, new Ring(.55f, .3f), new Ring(.85f, .62f), new Ring(.95f, .6f)), (n, p) => n.y > .9f ? Paint.Hex(0xFF8A2A, 1f) : Paint.Vary(dark, p, .1f)), Vector3.up * (y + .1f), Quaternion.identity);
            AddPost(Vector3.up * y, Vector3.up * (y + .75f), .5f);
            Lamp(Vector3.up * (y + 1.7f), Paint.Hex(0xFF9A3D), 9f, 1.5f, transform);
        }

        internal static Light Lamp(Vector3 at, Color32 color, float range, float strength, Transform parent)
        {
            var l = new GameObject("Lamp").AddComponent<Light>();
            l.transform.SetParent(parent, false);
            l.transform.position = at;
            l.type = LightType.Point; l.color = color; l.range = range; l.intensity = strength; l.shadows = LightShadows.None;
            l.gameObject.AddComponent<Flicker>();
            return l;
        }

        void Lanterns()
        {
            for (int i = 0; i < 8; i++)
                if (Spot(i < 3 ? 9.5f : 16f, i < 3 ? 14f : Radius - 6f, 1.2f, .2f, 3f, out var p)) Lantern.Build(this, Sector(p).solid, p, R(0, 360));
        }

        void Stakes()
        {
            for (int i = 0; i < 6; i++) if (Spot(15f, Radius - 7f, 2.1f, .15f, 3f, out var p)) StakeBed.Build(transform, Sector(p).solid, p, rng);
        }

        void Puffcaps()
        {
            for (int i = 0; i < 11; i++) if (Spot(13f, Radius - 6f, 1.3f, .1f, 3f, out var p)) Puffcap.Grow(p, R(.8f, 1.15f));
        }

        void Clutter()
        {
            for (int i = 0; i < 230; i++)
            {
                float a = R(0, 6.283f), d = R(12f, Radius + 8f);
                var p = new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d);
                p.y = Land.At(p.x, p.z);
                if (p.y is < -.75f or > .4f || !Free(new Vector2(p.x, p.z), 0)) continue;
                Flora.Reeds(Sector(p).soft, p, rng, R(.8f, 1.3f));
            }
            for (int i = 0; i < 110; i++)
            {
                float a = R(0, 6.283f), d = R(14f, Radius + 14f);
                var p = new Vector3(Mathf.Cos(a) * d, WaterLevel + .025f, Mathf.Sin(a) * d);
                if (Land.At(p.x, p.z) < -.25f) Flora.LilyPad(Sector(p).solid, p, R(.3f, .75f), rng);
            }
            Color32[] caps = { Paint.Hex(0x3FE0C5, .75f), Paint.Hex(0xFF6A8A, .6f), Paint.Hex(0x8AF07A, .7f) };
            for (int i = 0; i < 20; i++)
            {
                if (!Spot(11f, Radius - 2f, .8f, .1f, 3f, out var p)) continue;
                var m = Sector(p).solid;
                m.Anchor = p;
                int kind = rng.Next(caps.Length);
                for (int k = rng.Next(3, 7); k > 0; k--)
                {
                    var q = p + new Vector3(R(-.55f, .55f), 0, R(-.55f, .55f));
                    q.y = Land.At(q.x, q.z) - .04f;
                    Flora.Mushroom(m, q, R(.18f, .6f), rng, caps[kind]);
                }
                if (i % 2 == 0) Lamp(p + Vector3.up * .7f, new Color32(caps[kind].r, caps[kind].g, caps[kind].b, 255), 5.5f, .7f, transform);
            }
            Color32 plank = Paint.Hex(0xA9805E), grave = Paint.Hex(0x8C8796);
            for (int i = 0; i < 9; i++)
            {
                if (!Spot(11f, Radius - 5f, 1f, .3f, 3f, out var p)) continue;
                var m = Sector(p).solid;
                m.Anchor = p;
                var turn = Quaternion.Euler(R(-12, 12), R(0, 360), R(-14, 14));
                if (i % 2 == 0) m.Solid(Hull.FromPoints(Shapes.Loft(6, new Ring(-.3f, .42f, .12f), new Ring(.75f, .4f, .11f), new Ring(1.05f, .16f, .09f)), Paint.Plain(grave, .1f)), p, turn);
                else
                {
                    m.Solid(Hull.FromPoints(Shapes.Box(new Vector3(.13f, 1.7f, .1f)), Paint.Plain(plank)), p + Vector3.up * .5f, turn);
                    m.Solid(Hull.FromPoints(Shapes.Box(new Vector3(.8f, .13f, .08f)), Paint.Plain(plank)), p + turn * Vector3.up * .55f + Vector3.up * .5f, turn);
                }
            }
        }

        // ---- moving about ----

        Vector3 Steer(Vector3 at, Vector3 want, float girth)
        {
            float speed = want.magnitude;
            if (speed < .1f) return want;
            if (Prey.Current is { } prey)
            {
                // On the way to the player it goes round what is in the way, with whatever it adds to that by itself.
                var there = (prey.Position - at).Flat();
                float far = there.magnitude;
                if (far > 1.5f && Vector3.Dot(there, want) > .3f * far * speed)
                    return Quaternion.AngleAxis(Vector3.SignedAngle(there, paths.Way(at, prey.Position, girth), Vector3.up), Vector3.up) * want;
            }
            return paths.Round(at, want, girth);
        }

        // The land, or the highest platform that is not above this point. Feet may have sunk in a little, so half a metre is forgiven.
        float Floor(Vector3 p)
        {
            float best = Land.At(p.x, p.z);
            if (p.y < best + 2f) return best;
            foreach (var d in Decks) if (d.At.y > best && d.At.y < p.y + .5f && Maths.FlatDistance(d.At, p) < d.Radius) best = d.At.y;
            return best;
        }

        /// <summary>How far it is from one place to another on foot, for something this wide. Tight spots count for more.</summary>
        public float Walk(Vector3 from, Vector3 to, float girth) => paths.Walk(from, to, girth);

        // Legs need some room as well.
        bool Fits(Vector3 p, float girth) => paths.Roomy(p, girth) && paths.Roomy(p, 1.7f);

        /// <summary>The nearest place to this one with room for something this wide.</summary>
        public Vector3 Room(Vector3 near, float girth = 1f)
        {
            var p = near;
            for (int i = 0; i < 400; i++)
            {
                p = near + Quaternion.Euler(0, i * 137.5f, 0) * Vector3.forward * (.6f * Mathf.Sqrt(i));      // in ever wider rounds
                if (Fits(p, girth)) break;
            }
            p.y = Land.At(p.x, p.z);
            return p;
        }

        static bool Taken(Vector3 p, float girth)
        {
            foreach (var c in Creature.All) if (c.Core && Maths.FlatDistance(c.Position, p) < c.Reach + girth * 1.2f + .6f) return true;
            return false;
        }

        /// <summary>A place on the edge of the bog for a monster to climb out of, away from the player and from other monsters.</summary>
        /// <param name="girth">How wide it is.</param>
        /// <param name="length">How far it reaches behind itself.</param>
        public Vector3 RandomEdge(Vector3 player, System.Random r, float girth = 1f, float length = 0)
        {
            Vector3 best = Vector3.forward * (Radius - 6f);
            float score = -1;
            for (int i = 0, found = 0; i < 90 && found < 14; i++)
            {
                float a = (float)r.NextDouble() * 6.283f, d = Mathf.Lerp(24f, Radius - 4f, (float)r.NextDouble());
                var p = new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d);
                p.y = Land.At(p.x, p.z);
                float far = Maths.FlatDistance(p, player);
                float s = Mathf.Min(far, 30f) + (p.y < 0 ? 8f : 0) + (float)r.NextDouble() * 6f;
                if (far < 17f || !Fits(p, girth) || Taken(p, girth)) continue;
                var back = (p - player).Flat().normalized;
                if (length > 0 && !(Free(p + back * (length * .5f)) && Free(p + back * length))) continue;
                found++;
                s -= Mathf.Max(0, paths.Walk(p, player, girth) - far * 1.35f);      // nobody likes to wait for a monster that is lost
                if (s > score) { score = s; best = p; }
            }
            return best;

            bool Free(Vector3 at) => paths.Roomy(at, girth) && !Taken(at, girth);
        }
    }
}
