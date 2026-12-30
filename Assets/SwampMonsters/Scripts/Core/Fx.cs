using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SwampMonsters
{
    /// <summary>Everything that flies, splashes or flashes. One call per event; <see cref="FxHost"/> does the drawing.</summary>
    public static class Fx
    {
        static FxHost host;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() { host = null; hissed = thudded = 0; }
        static FxHost Host => host ? host : host = new GameObject("Effects").AddComponent<FxHost>();

        static float hissed, thudded;
        static readonly Color32 Sand = Paint.Hex(0xE8D3A0), Smoke = Paint.Hex(0x6E5A80), Mud = Paint.Hex(0x6B4F4A), Spark = Paint.Hex(0xFFE27A), White = Paint.Hex(0xFFFDEB), Chalk = Paint.Hex(0xE6D2B0, .3f), Haze = Paint.Hex(0xA58E93, .25f);

        public static void Clear() { if (host) host.Clear(); }

        public static void Goo(Vector3 at, Vector3 dir, Substance of, float amount)
        {
            int n = Mathf.Clamp(Mathf.RoundToInt(amount * (of.Hard ? .35f : .65f)), 1, 34);
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.up;
            float force = Mathf.Lerp(2f, 6.5f, Mathf.Clamp01(amount / 40f));
            for (int i = 0; i < n; i++)
            {
                var v = dir * Random.Range(.3f, 1f) * force + Random.insideUnitSphere * (force * .6f) + Vector3.up * Random.Range(.5f, 2.6f);
                float size = Random.Range(.028f, .062f) * (1f + amount * .012f);
                Host.Add(of.Hard ? FxHost.Kind.Chip : FxHost.Kind.Drop, at + Random.insideUnitSphere * .08f, v, size, Random.Range(1.2f, 2.4f), Paint.Vary(of.Goo, v, .12f));
            }
        }

        public static void Thud(Vector3 at, Vector3 normal, float mass, float speed, Substance of)
        {
            float weight = Mathf.Clamp01(mass * speed / 900f);
            if (speed > 4f && Time.time - thudded > .05f)
            {
                thudded = Time.time;
                Sfx.Play(of.Hard ? Sound.Knock : speed > 9f ? Sound.Splat : Sound.Thud, at, .15f + weight * .85f, Mathf.Lerp(1.5f, .7f, weight));
            }
            if (Terra.IsWet(at)) { Ripple(at, .4f + weight); if (weight > .1f) Splash(at, weight); return; }
            if (speed > 5f) Dust(at, .12f + weight * .5f);
            if (!of.Hard && speed > 9f) Goo(at, normal, of, 3f + weight * 14f);
        }

        static void Splash(Vector3 at, float weight)
        {
            at.y = Terra.WaterLevel + .05f;
            for (int i = 0; i < 5 + weight * 14; i++)
            {
                var v = Random.insideUnitSphere * (1.5f + weight * 3f); v.y = Random.Range(2f, 3f + weight * 5f);
                Host.Add(FxHost.Kind.Chip, at, v, Random.Range(.03f, .08f) * (1 + weight), .9f, Paint.Hex(0x9CC6B4));
            }
            Sfx.Play(Sound.Splash, at, .3f + weight * .7f, Mathf.Lerp(1.4f, .8f, weight));
        }

        public static void Dust(Vector3 at, float size)
        {
            int n = Mathf.Clamp(Mathf.RoundToInt(3 + size * 6), 3, 12);
            for (int i = 0; i < n; i++)
            {
                var v = Random.insideUnitSphere * (1.2f + size); v.y = Mathf.Abs(v.y) * .8f + .4f;
                Host.Add(FxHost.Kind.Puff, at + v * .08f, v, size * Random.Range(.3f, .62f) + .05f, Random.Range(.4f, .8f), Paint.Vary(Sand, v, .1f));
            }
        }

        /// <summary>One breath of steam out of the bottles.</summary>
        public static void Steam(Vector3 at, Vector3 move) => Host.Add(FxHost.Kind.Puff, at, move + Random.insideUnitSphere * 1.2f, Random.Range(.09f, .2f), Random.Range(.3f, .6f), White);

        /// <summary>A cloud of it, as big as you like.</summary>
        public static void Puff(Vector3 at, Vector3 move, float size, float life) => Host.Add(FxHost.Kind.Puff, at, move, size, life * Random.Range(.8f, 1.25f), White);

        static readonly Color32[] leaf = { Paint.Hex(0x8DA03E), Paint.Hex(0x5F8F52), Paint.Hex(0xC98A35), Paint.Hex(0xB5562E) };

        /// <summary>What comes off a crown that somebody has just gone through.</summary>
        public static void Leaves(Vector3 at, Vector3 move)
        {
            for (int i = 0; i < 9; i++) Host.Add(FxHost.Kind.Chip, at + Random.insideUnitSphere * .9f, move * Random.Range(.3f, .75f) + Random.insideUnitSphere * 3f, Random.Range(.03f, .075f), Random.Range(.8f, 1.6f), Paint.Vary(leaf[i % leaf.Length], move, .12f));
        }

        public static void Ripple(Vector3 at, float size) => Host.Ring(at);

        public static void Sizzle(Vector3 at)
        {
            for (int i = 0; i < 2; i++) Host.Add(FxHost.Kind.Puff, at + Random.insideUnitSphere * .3f, Vector3.up * Random.Range(1.5f, 3f) + Random.insideUnitSphere, Random.Range(.12f, .26f), .7f, Paint.Hex(i == 0 ? 0xF6F08A : 0xCFE07A, .5f));
            if (Time.time - hissed < .12f) return;
            hissed = Time.time;
            Sfx.Play(Sound.Hiss, at, .4f, Random.Range(.9f, 1.3f));
        }

        public static void Bubble(Vector3 at) => Host.Add(FxHost.Kind.Drop, at, Vector3.up * Random.Range(1.5f, 3.2f) + Random.insideUnitSphere * .5f, Random.Range(.05f, .12f), .8f, Paint.Hex(0xFFE23A, .7f));

        public static void Sparks(Vector3 at, Vector3 dir, int count)
        {
            for (int i = 0; i < count; i++) Host.Add(FxHost.Kind.Spark, at, dir.normalized * Random.Range(1f, 5f) + Random.insideUnitSphere * 5f, Random.Range(.012f, .022f), Random.Range(.18f, .42f), Spark);
            Star(at, .35f);
        }

        /// <summary>A comic-book impact burst, always facing the player.</summary>
        public static void Star(Vector3 at, float size) => Host.Flat(new FxHost.Mark { Kind = FxHost.Shape.Star, At = at, Size = size, Life = .13f, Seed = Random.value * 9f, Color = White, Color2 = Paint.Hex(0xFF8A2A) });

        public static void Slash(Vector3 eye, Vector3 aim, Vector3 along, float reach, float arc, bool strong) => Host.Flat(new FxHost.Mark
        {
            Kind = FxHost.Shape.Slash, At = eye, Aim = aim, Along = along, Size = reach * .8f, Arc = arc * 1.15f, Life = strong ? .26f : .17f, Seed = strong ? 1 : 0, Color = White, Color2 = strong ? Paint.Hex(0x7DF0D0) : Paint.Hex(0xFFE9B0),
        });

        /// <summary>What a point near a blow or a splash is lying on: the platform it is on, all the way to the edge and past it, or the land.</summary>
        internal static float Level(Vector3 p, Vector3 centre)
        {
            float land = Terra.At(p), floor = Terra.Floor(new Vector3(centre.x, centre.y + .3f, centre.z));
            return floor > Terra.At(centre) + 1f ? floor : land;
        }

        public static void Shockwave(Vector3 at, float radius, float power)
        {
            Host.Flat(new FxHost.Mark { Kind = FxHost.Shape.Wave, At = at, Size = radius, Life = .38f, Seed = Random.value * 9f, Color = Paint.Hex(0xFFF3CF), Color2 = Sand });
            int n = Mathf.RoundToInt(14 + power * 14);
            for (int i = 0; i < n; i++)
            {
                float a = (i + Random.value) * Mathf.PI * 2 / n;
                var way = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var p = at + way * (radius * Random.Range(.15f, .5f));
                p.y = Mathf.Max(Level(p, at), Terra.WaterLevel) + .1f;
                bool wet = Terra.IsWet(p) && p.y < Terra.WaterLevel + 1f;
                if (wet) { Host.Add(FxHost.Kind.Chip, p, way * 2f + Vector3.up * Random.Range(3f, 7f), Random.Range(.05f, .12f), 1f, Paint.Hex(0x9CC6B4)); if (i % 5 == 0) Ripple(p, 1f); }
                else
                {
                    Host.Add(FxHost.Kind.Puff, p, way * (radius * Random.Range(1.4f, 2.2f)) + Vector3.up * .8f, Random.Range(.16f, .34f) * (1f + power * .5f), Random.Range(.4f, .7f), Paint.Vary(Sand, way, .1f));
                    Host.Add(FxHost.Kind.Chip, p, way * 2.4f + Vector3.up * Random.Range(3f, 7f), Random.Range(.04f, .11f), 1.4f, Paint.Vary(Mud, way, .15f));
                }
            }
        }

        /// <summary>Something built coming down: dust that rolls out along the ground, and more that stands over the place for a while.</summary>
        public static void Collapse(Vector3 at, float wide, float high)
        {
            float big = Mathf.Clamp(wide * .2f, .3f, 1.3f);
            int n = Mathf.RoundToInt(Mathf.Lerp(8f, 84f, Mathf.InverseLerp(1f, 9f, high)));
            for (int i = 0; i < n; i++)
            {
                var way = Quaternion.Euler(0, Random.value * 360f, 0) * Vector3.forward;
                bool low = i % 2 == 0;
                var p = at + way * (wide * Random.Range(.2f, 1f)) + Vector3.up * (low ? .6f * big : Random.Range(.15f, 1f) * high);
                Host.Add(FxHost.Kind.Puff, p, way * Random.Range(2f, low ? 8f : 3.5f) + Vector3.up * Random.Range(-.5f, 2.2f), Random.Range(.7f, 2.1f) * big, Random.Range(.9f, 2.6f), Paint.Vary(i % 4 == 0 ? Haze : Chalk, way * i, .08f));
                if (low) Host.Add(FxHost.Kind.Chip, p + Vector3.up * high * .4f, way * Random.Range(2f, 9f) + Vector3.up * Random.Range(1f, 7f), Random.Range(.06f, .2f) * (.5f + big), 1.8f, Paint.Vary(Mud, way, .2f));
            }
        }

        public static void Explosion(Vector3 at, float radius)
        {
            Star(at, radius * .75f);
            Host.Flash(at, radius * 2.4f);
            for (int i = 0; i < 20; i++)
            {
                var v = Random.onUnitSphere; v.y = Mathf.Abs(v.y) * .9f;
                var hot = i % 3 == 0 ? Paint.Hex(0xFFF4A8, 1f) : i % 3 == 1 ? Paint.Hex(0xFFB02E, .9f) : Paint.Hex(0xF0502A, .7f);
                Host.Add(FxHost.Kind.Puff, at + v * .3f, v * Random.Range(3f, 9f), radius * Random.Range(.1f, .24f), Random.Range(.25f, .5f), hot);
                Host.Add(FxHost.Kind.Puff, at + v * .5f, v * Random.Range(2f, 5f) + Vector3.up, radius * Random.Range(.07f, .16f), Random.Range(.7f, 1.3f), Paint.Vary(Smoke, v, .15f));
            }
            Sparks(at, Vector3.up, 22);
            var ground = new Vector3(at.x, Terra.Floor(at), at.z);
            if (at.y - ground.y < radius) Shockwave(ground, radius, .6f);
            Feel.ShakeAt(at, .8f, radius * 5f);
            Sfx.Play(Sound.Boom, at, 1f, Random.Range(.9f, 1.1f));
        }

        /// <summary>A few motes rising, for healing and pickups.</summary>
        public static void Glow(Vector3 at, Color32 color, int count)
        {
            for (int i = 0; i < count; i++) Host.Add(FxHost.Kind.Puff, at + Random.insideUnitSphere * .5f, Vector3.up * Random.Range(1f, 3f), Random.Range(.04f, .09f), Random.Range(.5f, 1f), color);
        }
    }

    /// <summary>
    /// Draws every particle in two meshes: small solids lit like the rest of the world, and flat shapes on top. Nothing here
    /// touches the physics engine.
    /// </summary>
    public sealed class FxHost : MonoBehaviour
    {
        public enum Kind : byte { Drop, Chip, Puff, Spark }
        public enum Shape : byte { Star, Slash, Wave }

        struct Bit { public Kind Kind; public Vector3 At, Move, Spin; public float Size, Age, Life; public Color32 Color; }
        public struct Mark { public Shape Kind; public Vector3 At, Aim, Along; public float Size, Arc, Life, Age, Seed; public Color32 Color, Color2; }
        sealed class Splat { public Vector3[] Edge; public Vector3 Centre; public float Born; public Color32 Color; }

        const int MaxBits = 560, MaxSplats = 130;
        const float SplatLife = 26f;

        readonly List<Bit> bits = new(MaxBits);
        readonly List<Mark> marks = new();
        readonly List<Splat> splats = new();
        readonly Vector4[] ripples = new Vector4[24];
        int nextRipple;
        LineArt flat;
        Light flash;
        float flashStrength;
        Mesh solids, stains;

        // One octahedron and one icosahedron, as flat-shaded triangles.
        static Vector3[] dropVerts, dropNormals, puffVerts, puffNormals;
        Vector3[] verts = new Vector3[4096], normals = new Vector3[4096];
        Color32[] colors = new Color32[4096];
        Vector4[] anchors = new Vector4[4096];
        int[] tris = new int[4096];
        int used, trisReady;

        void Awake()
        {
            for (int i = 0; i < ripples.Length; i++) ripples[i] = new Vector4(0, 0, 0, -99);
            Shader.SetGlobalVectorArray("_SwampRipples", ripples);
            if (dropVerts == null)
            {
                Facets(Hull.FromPoints(new List<Vector3> { Vector3.up * 1.3f, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back }, (_, _) => default), out dropVerts, out dropNormals);
                float g = 1.618f;
                Facets(Hull.FromPoints(new List<Vector3> { new Vector3(0, 1, g) / 1.9f, new Vector3(0, -1, g) / 1.9f, new Vector3(0, 1, -g) / 1.9f, new Vector3(0, -1, -g) / 1.9f, new Vector3(1, g, 0) / 1.9f, new Vector3(-1, g, 0) / 1.9f, new Vector3(1, -g, 0) / 1.9f, new Vector3(-1, -g, 0) / 1.9f,
                    new Vector3(g, 0, 1) / 1.9f, new Vector3(-g, 0, 1) / 1.9f, new Vector3(g, 0, -1) / 1.9f, new Vector3(-g, 0, -1) / 1.9f }, (_, _) => default), out puffVerts, out puffNormals);
            }
            solids = Sheet("Bits", Look.Toon);
            stains = Sheet("Stains", Look.Toon);
            flat = LineArt.Make("Flashes", Look.Flat);
            flat.transform.SetParent(transform, false);
            flash = new GameObject("Flash").AddComponent<Light>();
            flash.transform.SetParent(transform, false);
            flash.type = LightType.Point; flash.color = Paint.Hex(0xFFB347); flash.enabled = false;
        }

        Mesh Sheet(string name, Material mat)
        {
            var m = new Mesh { name = name };
            m.MarkDynamic();
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return m;
        }

        static void Facets(ConvexPoly p, out Vector3[] v, out Vector3[] n)
        {
            List<Vector3> vs = new(), ns = new();
            for (int f = 0; f < p.Faces.Length; f++)
            {
                var loop = p.Faces[f].Loop;
                var normal = p.FaceNormal(f);
                for (int i = 1; i + 1 < loop.Length; i++) { vs.Add(p.Verts[loop[0]]); vs.Add(p.Verts[loop[i]]); vs.Add(p.Verts[loop[i + 1]]); ns.Add(normal); ns.Add(normal); ns.Add(normal); }
            }
            v = vs.ToArray(); n = ns.ToArray();
        }

        void OnDestroy() { Destroy(solids); Destroy(stains); }

        public void Clear() { bits.Clear(); marks.Clear(); splats.Clear(); flat.Clear(); }

        public void Add(Kind kind, Vector3 at, Vector3 move, float size, float life, Color32 color)
        {
            if (bits.Count >= MaxBits) bits.RemoveAt(Random.Range(0, bits.Count / 2));
            bits.Add(new Bit { Kind = kind, At = at, Move = move, Size = size, Life = life, Color = color, Spin = Random.insideUnitSphere * 9f });
        }

        public void Flat(Mark m) => marks.Add(m);
        public void Flash(Vector3 at, float range) { flash.transform.position = at + Vector3.up * .4f; flash.range = range; flash.enabled = true; flashStrength = 5f; }

        public void Ring(Vector3 at)
        {
            // Six feet in the same puddle make one set of rings, not six.
            foreach (var r in ripples) if (Time.time - r.w < .4f && (r.x - at.x) * (r.x - at.x) + (r.z - at.z) * (r.z - at.z) < .6f) return;
            ripples[nextRipple] = new Vector4(at.x, Terra.WaterLevel, at.z, Time.time);
            nextRipple = (nextRipple + 1) % ripples.Length;
            Shader.SetGlobalVectorArray("_SwampRipples", ripples);
        }

        void Stain(Vector3 at, float size, Color32 color)
        {
            if (splats.Count >= MaxSplats) splats.RemoveAt(0);
            const int n = 10;
            var s = new Splat { Born = Time.time, Color = color, Edge = new Vector3[n] };
            s.Centre = On(at);
            float spin = Random.value * 6.28f;
            for (int i = 0; i < n; i++)
            {
                // Fat lobes and thin arms, like a dropped egg.
                float a = spin + i * Mathf.PI * 2 / n, r = size * (i % 2 == 0 ? Random.Range(.8f, 1.7f) : Random.Range(.45f, .75f));
                s.Edge[i] = On(at + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r));
            }
            splats.Add(s);
            Vector3 On(Vector3 p) { p.y = Fx.Level(p, at) + .022f; return p; }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            var g = Physics.gravity;
            for (int i = bits.Count - 1; i >= 0; i--)
            {
                var b = bits[i];
                b.Age += dt;
                if (b.Age > b.Life) { bits[i] = bits[^1]; bits.RemoveAt(bits.Count - 1); continue; }
                if (b.Kind == Kind.Puff) { b.Move *= Mathf.Exp(-4.5f * dt); b.Move.y += 1.1f * dt; }
                else b.Move += g * dt;
                b.At += b.Move * dt;
                if (b.Kind is Kind.Drop or Kind.Chip)
                {
                    float floor = Terra.Floor(b.At);
                    if (b.At.y < Terra.WaterLevel && floor < Terra.WaterLevel) { if (b.Size > .05f) Ring(b.At); bits[i] = bits[^1]; bits.RemoveAt(bits.Count - 1); continue; }
                    if (b.At.y < floor)
                    {
                        if (b.Kind == Kind.Drop) { Stain(b.At, b.Size * Random.Range(2.4f, 4.2f), b.Color); bits[i] = bits[^1]; bits.RemoveAt(bits.Count - 1); continue; }
                        b.At.y = floor; b.Move = new Vector3(b.Move.x * .5f, -b.Move.y * .35f, b.Move.z * .5f); b.Spin *= .5f;
                    }
                }
                bits[i] = b;
            }
            if (flash.enabled) { flashStrength -= dt * 16f; flash.intensity = Mathf.Max(0, flashStrength); if (flashStrength <= 0) flash.enabled = false; }
        }

        void LateUpdate()
        {
            DrawSolids();
            DrawStains();
            DrawFlat();
        }

        void Room(int more)
        {
            if (used + more <= verts.Length) return;
            int size = verts.Length * 2;
            System.Array.Resize(ref verts, size); System.Array.Resize(ref normals, size); System.Array.Resize(ref colors, size); System.Array.Resize(ref anchors, size); System.Array.Resize(ref tris, size);
        }

        void Push(Vector3 p, Vector3 n, Color32 c, Vector4 anchor) { verts[used] = p; normals[used] = n; colors[used] = c; anchors[used++] = anchor; }

        void Commit(Mesh m)
        {
            m.Clear();
            if (used == 0) { trisReady = Mathf.Max(trisReady, 0); return; }
            for (; trisReady < used; trisReady++) tris[trisReady] = trisReady;
            m.indexFormat = used > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            m.SetVertices(verts, 0, used); m.SetNormals(normals, 0, used); m.SetColors(colors, 0, used); m.SetUVs(1, anchors, 0, used); m.SetTriangles(tris, 0, used, 0, false);
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 1000f);
        }

        void DrawSolids()
        {
            used = 0;
            foreach (var b in bits)
            {
                if (b.Kind == Kind.Spark) continue;
                bool puff = b.Kind == Kind.Puff;
                var shape = puff ? puffVerts : dropVerts;
                var facing = puff ? puffNormals : dropNormals;
                Room(shape.Length);
                float k = b.Age / b.Life;
                // Puffs swell fast and then shrink away to nothing, like in a drawn cartoon.
                float s = puff ? b.Size * (k < .25f ? Mathf.Lerp(.35f, 1f, k * 4f) : 1f - Mathf.Pow((k - .25f) / .75f, 2f)) : b.Size * Mathf.Clamp01((1f - k) * 5f);
                var turn = b.Kind == Kind.Drop && b.Move.sqrMagnitude > .1f ? Quaternion.FromToRotation(Vector3.up, b.Move.normalized) : Quaternion.Euler(b.Spin * (b.Age * 57f));
                float pull = b.Kind == Kind.Drop ? 1f + Mathf.Min(1.4f, b.Move.magnitude * .12f) : 1f;
                var anchor = new Vector4(b.At.x, b.At.y, b.At.z, 1);
                for (int i = 0; i < shape.Length; i++)
                {
                    var v = shape[i]; v.y *= pull;
                    Push(b.At + turn * (v * s), turn * facing[i], b.Color, anchor);
                }
            }
            Commit(solids);
        }

        void DrawStains()
        {
            used = 0;
            for (int i = splats.Count - 1; i >= 0; i--)
            {
                var s = splats[i];
                float age = Time.time - s.Born;
                if (age > SplatLife) { splats.RemoveAt(i); continue; }
                float k = Mathf.Min(1f, age * 9f) * Mathf.Clamp01((SplatLife - age) * .4f);
                Room(s.Edge.Length * 3);
                var anchor = new Vector4(s.Centre.x, s.Centre.y, s.Centre.z, 1);
                for (int e = 0; e < s.Edge.Length; e++)
                {
                    Push(s.Centre, Vector3.up, s.Color, anchor);
                    Push(Vector3.Lerp(s.Centre, s.Edge[(e + 1) % s.Edge.Length], k), Vector3.up, s.Color, anchor);
                    Push(Vector3.Lerp(s.Centre, s.Edge[e], k), Vector3.up, s.Color, anchor);
                }
            }
            Commit(stains);
        }

        void DrawFlat()
        {
            flat.Clear();
            foreach (var b in bits)
                if (b.Kind == Kind.Spark) flat.Line(b.At, b.At - b.Move * .035f, b.Size * (1 - b.Age / b.Life), 0, b.Color);
            var eye = Player.Current ? Player.Current.Eye.transform : null;
            for (int i = marks.Count - 1; i >= 0; i--)
            {
                var m = marks[i];
                m.Age += Time.deltaTime;
                if (m.Age > m.Life) { marks.RemoveAt(i); continue; }
                marks[i] = m;
                float k = m.Age / m.Life;
                switch (m.Kind)
                {
                    case Shape.Star: if (eye) Star(m, k, eye); break;
                    case Shape.Slash: Slash(m, k); break;
                    case Shape.Wave: Wave(m, k); break;
                }
            }
            flat.Commit();
        }

        void Star(Mark m, float k, Transform eye)
        {
            var at = m.At + (eye.position - m.At).normalized * .25f;
            float size = m.Size * (.55f + .6f * k), hole = Mathf.Clamp01((k - .45f) * 1.8f);
            for (int layer = 0; layer < 2; layer++)
            {
                float outer = size * (layer == 0 ? 1f : .6f);
                var col = layer == 0 ? m.Color2 : m.Color;
                const int n = 9;
                for (int i = 0; i < n; i++)
                {
                    Vector3 P(float a, float r) => at + (eye.right * Mathf.Cos(a) + eye.up * Mathf.Sin(a)) * r;
                    float a0 = m.Seed + i * Mathf.PI * 2 / n, half = Mathf.PI / n, spike = outer * (.75f + .5f * Mathf.Repeat(Mathf.Sin(m.Seed * 31f + i * 17f) * 43f, 1f)), waist = outer * .45f;
                    // The burst opens from the middle, leaving only the tips.
                    flat.Tri(P(a0 - half, waist * Mathf.Max(.02f, hole)), P(a0, spike), P(a0 + half, waist * Mathf.Max(.02f, hole)), col);
                    if (hole > 0) continue;
                    flat.Tri(at, P(a0 - half, waist), P(a0, spike), col);
                    flat.Tri(at, P(a0, spike), P(a0 + half, waist), col);
                }
            }
        }

        void Slash(Mark m, float k)
        {
            const int n = 22;
            // The bright edge races ahead, and the tail catches up and thins out.
            float head = Mathf.Clamp01(k * 2.6f), tail = Mathf.Clamp01((k - .22f) * 1.5f), thick = (m.Seed > .5f ? .62f : .4f) * (1f - k * k);
            var up = Vector3.Cross(m.Aim, m.Along).normalized;
            Vector3 P(float t, float r)
            {
                float a = Mathf.Lerp(-m.Arc, m.Arc, t) * Mathf.Deg2Rad;
                return m.At + (m.Aim * Mathf.Cos(a) + m.Along * Mathf.Sin(a)) * r - up * .02f;
            }
            for (int i = 0; i < n; i++)
            {
                float t0 = Mathf.Lerp(tail, head, i / (float)n), t1 = Mathf.Lerp(tail, head, (i + 1f) / n);
                float w0 = Width(i / (float)n), w1 = Width((i + 1f) / n);
                for (int layer = 0; layer < 2; layer++)
                {
                    float s = layer == 0 ? 1f : .45f;
                    var c = layer == 0 ? m.Color2 : m.Color;
                    c.a = (byte)(layer == 0 ? 190 : 255);
                    Vector3 a = P(t0, m.Size), b = P(t1, m.Size), d = P(t0, m.Size - w0 * s), e = P(t1, m.Size - w1 * s);
                    flat.Tri(a, b, e, c); flat.Tri(a, e, d, c);
                }
            }
            float Width(float x) => thick * Mathf.Sin(Mathf.Pow(x, 1.6f) * Mathf.PI);
        }

        void Wave(Mark m, float k)
        {
            const int n = 40;
            float r = m.Size * (1f - (1f - k) * (1f - k)), w = m.Size * .22f * (1f - k);
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2 / n + m.Seed, b = (i + 1) * Mathf.PI * 2 / n + m.Seed, mid = (a + b) * .5f;
                float spike = w * (i % 2 == 0 ? 1.5f : .7f);
                Vector3 p = On(a, r), q = On(b, r);
                flat.Tri(p, q, On(mid, r + spike), m.Color);
                Vector3 s = On(a, Mathf.Max(0, r - w)), t = On(b, Mathf.Max(0, r - w));
                flat.Tri(p, q, t, m.Color); flat.Tri(p, t, s, m.Color);
            }
            Vector3 On(float a, float d) { var p = m.At + new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d); p.y = Mathf.Max(Fx.Level(p, m.At), Terra.WaterLevel) + .07f; return p; }
        }
    }
}
