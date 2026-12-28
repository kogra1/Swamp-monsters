using System;
using System.Collections.Generic;
using UnityEngine;

namespace SwampMonsters
{
    /// <summary>Builds the whole swamp from a seed: land, water, trees, hazards and dressing.</summary>
    public sealed class SwampWorld : MonoBehaviour
    {
        public static SwampWorld Current { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() => Current = null;

        /// <summary>Dry-ish land ends about here. Beyond it the bog gets deep.</summary>
        public const float Radius = 46f;
        public const float WaterLevel = 0f;

        /// <summary>A trunk or pillar: solid to bodies and to the wire.</summary>
        public struct Post { public Vector3 A, B; public float Radius; }

        public int Seed = 11;
        public readonly List<Post> Posts = new();
        public readonly List<SulphurPool> Pools = new();
        public Land Land { get; private set; }

        System.Random rng;
        Vector3 noise;
        Texture2D heights;
        readonly List<UnityEngine.Object> owned = new();
        readonly List<(Vector2 at, float r)> taken = new();
        readonly Dictionary<(int, int), (MeshPaint solid, MeshPaint soft)> sectors = new();

        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        public static SwampWorld Build(int seed)
        {
            var w = new GameObject("Swamp").AddComponent<SwampWorld>();
            w.Seed = seed;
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

            PlacePools();
            Land = new Land(75, 2f, Shape);
            Terra.Height = Land.At;
            Terra.Steer = Steer;
            var ground = Solid("Ground", Land.ToMesh(GroundPaint), Look.Toon);
            ground.AddComponent<MeshCollider>().sharedMesh = ground.GetComponent<MeshFilter>().sharedMesh;
            heights = Land.ToTexture(out var rect);
            owned.Add(heights);
            Shader.SetGlobalTexture("_SwampLand", heights);
            Shader.SetGlobalVector("_SwampLandRect", rect);

            BuildWater();
            Shrine();
            Trees();
            Rocks();
            Lanterns();
            Stakes();
            Puffcaps();
            Clutter();
            foreach (var (key, s) in sectors)
            {
                Solid($"Scenery {key.Item1},{key.Item2}", s.solid.Build(), Look.Toon);
                Solid($"Leaves {key.Item1},{key.Item2}", s.soft.Build(), Look.Leaves);
            }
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

        (MeshPaint solid, MeshPaint soft) Sector(Vector3 p)
        {
            var key = (Mathf.FloorToInt(p.x / 30f), Mathf.FloorToInt(p.z / 30f));
            if (!sectors.TryGetValue(key, out var s)) sectors[key] = s = (new MeshPaint(), new MeshPaint());
            return s;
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
            foreach (var (at, r, rim) in pools)
            {
                float d = Vector2.Distance(at, new Vector2(x, z));
                if (d > r + 5f) continue;
                h = Mathf.Lerp(rim, h, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(r + .5f, r + 5f, d)));
                if (d < r) h = rim - 1.35f * (1f - d * d / (r * r));
            }
            return h;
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
                if (pools.Exists(p => Vector2.Distance(p.at, at) < 19f)) continue;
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

        internal void AddPost(Vector3 a, Vector3 b, float r, bool collide = true)
        {
            Posts.Add(new Post { A = a, B = b, Radius = r });
            if (!collide) return;
            var go = new GameObject("Post") { layer = Layers.World };
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation((a + b) * .5f, Quaternion.FromToRotation(Vector3.up, b - a));
            var c = go.AddComponent<CapsuleCollider>();
            c.radius = r; c.height = (b - a).magnitude + r * 2;
        }

        void Trees()
        {
            var big = new[]
            {
                Flora.Cypress(Seed + 1, Paint.Hex(0x8DA03E), Paint.Hex(0x4F6B45)), Flora.Cypress(Seed + 2, Paint.Hex(0xC98A35), Paint.Hex(0x8A4F3A)),
                Flora.Cypress(Seed + 3, Paint.Hex(0x5F8F52), Paint.Hex(0x35564F)), Flora.Cypress(Seed + 4, Paint.Hex(0xA9A33F), Paint.Hex(0x5E6B38)), Flora.Cypress(Seed + 5, Paint.Hex(0xB5562E), Paint.Hex(0x6E3340)),
            };
            var dead = new[] { Flora.Dead(Seed + 11), Flora.Dead(Seed + 12), Flora.Dead(Seed + 13) };
            for (int i = 0; i < 26; i++) if (Spot(14f, Radius - 1f, 2.6f, -.7f, 3f, out var p)) Tree(big[rng.Next(big.Length)], p, R(.85f, 1.2f), true);
            for (int i = 0; i < 12; i++) if (Spot(12.5f, Radius, 1.8f, -.7f, 3f, out var p)) Tree(dead[rng.Next(dead.Length)], p, R(.9f, 1.3f), true);
            for (int i = 0; i < 12; i++) if (Spot(13f, Radius - 6f, 1.4f, .1f, 3f, out var p)) Sapling.Plant(transform, p, R(0, 360), rng.Next());
            for (int i = 0; i < 60; i++)
            {
                float a = R(0, 6.283f), d = R(Radius + 5f, 72f);
                var p = new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d);
                p.y = Mathf.Max(-.5f, Land.At(p.x, p.z));
                Tree(big[rng.Next(big.Length)], p, R(1f, 1.7f), false);
            }
        }

        void Tree(Stamp s, Vector3 at, float scale, bool solid)
        {
            var turn = Quaternion.Euler(0, R(0, 360), 0);
            var (wood, leaf) = Sector(at);
            s.Place(wood, leaf, at, turn, scale);
            if (solid) AddPost(at + turn * s.TrunkA * scale, at + turn * s.TrunkB * scale, s.TrunkRadius * scale);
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
                var go = new GameObject("Rock") { layer = Layers.World };
                go.transform.SetParent(transform, false);
                go.transform.SetPositionAndRotation(p, turn);
                go.transform.localScale = Vector3.one * size;
                var shell = k.ToColliderMesh();
                owned.Add(shell);
                var c = go.AddComponent<MeshCollider>();
                c.convex = true; c.sharedMesh = shell;
                AddPost(p, p + Vector3.up * size * .1f, size * .72f, false);
            }
        }

        void Shrine()
        {
            taken.Add((Vector2.zero, 9f));
            var m = Sector(Vector3.zero).solid;
            float y = Land.At(0, 0);
            Color32 stone = Paint.Hex(0xA39CA8), dark = Paint.Hex(0x6A6078);
            Func<Vector3, Vector3, Color32> paint = (n, p) => Paint.Vary(n.y > .6f ? Paint.Hex(0xBDB6A8) : p.y < .5f ? dark : stone, p, .09f);
            for (int i = 0; i < 7; i++)
            {
                float a = i * 6.283f / 7f + .3f;
                var p = new Vector3(Mathf.Cos(a) * 6.6f, 0, Mathf.Sin(a) * 6.6f);
                p.y = Land.At(p.x, p.z) - .3f;
                float tall = i == 2 ? 1.1f : R(2f, 3.1f);
                var slab = Hull.FromPoints(Shapes.Loft(5, new Ring(0, .5f, .34f), new Ring(new Vector3(R(-.1f, .1f), tall * .7f, 0), .42f, .28f, .2f), new Ring(new Vector3(R(-.15f, .15f), tall, 0), .22f, .17f)), paint);
                var turn = Quaternion.Euler(R(-7, 7), -a * Mathf.Rad2Deg + 90, R(-7, 7));
                m.Anchor = p;
                m.Solid(slab, p, turn);
                AddPost(p, p + turn * Vector3.up * tall * .85f, .4f);
            }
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
            var dir = want / speed;
            var push = Vector3.zero;
            foreach (var p in Posts) Avoid(p.A, p.Radius + girth);
            foreach (var p in Pools) Avoid(p.transform.position, p.Radius + girth + .8f);
            if (push == Vector3.zero) return want;
            return (dir + push).normalized * speed;

            void Avoid(Vector3 o, float r)
            {
                var to = (o - at).Flat();
                float d = to.magnitude, look = r + 2.6f;
                if (d > look || d < .01f) return;
                float ahead = Vector3.Dot(to / d, dir);
                if (ahead < -.2f && d > r) return;
                float near = 1f - Mathf.Clamp01((d - r) / 2.6f);
                var side = Vector3.Cross(Vector3.up, to / d);
                if (Vector3.Dot(side, dir) < 0) side = -side;
                push += side * (near * 1.6f) - to / d * (near * near * 1.4f);
            }
        }

        /// <summary>A place on the edge of the bog for a monster to climb out of, away from the player.</summary>
        public Vector3 RandomEdge(Vector3 awayFrom, System.Random r)
        {
            Vector3 best = Vector3.forward * (Radius - 6f);
            float score = -1;
            for (int i = 0; i < 14; i++)
            {
                float a = (float)r.NextDouble() * 6.283f, d = Mathf.Lerp(24f, Radius - 4f, (float)r.NextDouble());
                var p = new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d);
                p.y = Land.At(p.x, p.z);
                float far = Maths.FlatDistance(p, awayFrom);
                float s = Mathf.Min(far, 30f) + (p.y < 0 ? 8f : 0) + (float)r.NextDouble() * 6f;
                if (far < 15f || Posts.Exists(o => Maths.FlatDistance(o.A, p) < o.Radius + 2f) || Pools.Exists(o => Maths.FlatDistance(o.transform.position, p) < o.Radius + 2f)) continue;
                if (s > score) { score = s; best = p; }
            }
            return best;
        }
    }
}
