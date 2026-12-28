using System.Collections.Generic;
using UnityEngine;

namespace SwampMonsters
{
    /// <summary>Molten sulphur. Dissolves monsters and players alike, which makes it the best place to drag something.</summary>
    public sealed class SulphurPool : MonoBehaviour
    {
        const float MonsterBurn = 26f, PlayerBurn = 22f;
        public float Radius { get; private set; }
        float nextBubble;

        public static SulphurPool Build(Transform parent, Vector3 at, float radius)
        {
            var m = new MeshPaint();
            for (int i = 0; i < 14; i++)
            {
                float a = i * 6.2832f / 14, b = (i + 1) * 6.2832f / 14;
                m.Tri(Vector3.zero, new Vector3(Mathf.Cos(b), 0, Mathf.Sin(b)) * radius * 1.06f, new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * radius * 1.06f, Color.white);
            }
            var go = new GameObject("Sulphur pool");
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            go.AddComponent<MeshFilter>().sharedMesh = m.Build("Sulphur");
            var mat = Look.Make("Water");
            mat.SetVector("_Deep", Paint.Lin(0xF2A81D)); mat.SetVector("_Shallow", Paint.Lin(0xFFE23A)); mat.SetVector("_Foam", Paint.Lin(0xFFFFC8));
            mat.SetFloat("_Glow", .8f); mat.SetFloat("_Level", at.y); mat.SetFloat("_Depth", 1.0f); mat.SetFloat("_Speed", 1.8f);
            var view = go.AddComponent<MeshRenderer>();
            view.sharedMaterial = mat;
            view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var p = go.AddComponent<SulphurPool>();
            p.Radius = radius;
            SwampWorld.Lamp(at + Vector3.up * 1.3f, Paint.Hex(0xFFD92E), radius * 2.6f, 1.1f, go.transform);
            return p;
        }

        public bool Contains(Vector3 p, float above = .1f) => p.y < transform.position.y + above && p.y > transform.position.y - 3f && Maths.FlatDistance(p, transform.position) < Radius;

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            for (int i = Creature.All.Count - 1; i >= 0; i--)
            {
                var c = Creature.All[i];
                if (Maths.FlatDistance(c.Position, transform.position) > Radius + 4f) continue;
                Chunk hit = null;
                foreach (var part in c.Parts)
                    if (part && Contains(part.Centre, part.AxisRadius)) { hit = part; if (part == c.Core) break; }
                if (!hit) continue;
                if (hit == c.Core) c.Drain(MonsterBurn * dt * Mathf.Max(1f, c.MaxVitality / 60f), Source.Sulphur);
                else hit.Hit(new Blow { Point = hit.Centre, Damage = MonsterBurn * .6f * dt, By = Source.Sulphur });
                if (Random.value < dt * 9f) Fx.Sizzle(hit.Centre);
            }
            if (Prey.Current is { Alive: true } prey && Contains(prey.Position + Vector3.down * .8f, .12f)) prey.Hurt(PlayerBurn * dt, Vector3.up * .6f, "SULPHUR");
            if (Time.time > nextBubble)
            {
                nextBubble = Time.time + Random.Range(.15f, .5f);
                var q = Random.insideUnitCircle * Radius * .8f;
                Fx.Bubble(transform.position + new Vector3(q.x, 0, q.y));
            }
        }

        void OnDestroy() { Destroy(GetComponent<MeshFilter>().sharedMesh); Destroy(GetComponent<MeshRenderer>().sharedMaterial); }
    }

    /// <summary>Sharpened logs. Harmless to walk around, not to be thrown onto.</summary>
    public sealed class StakeBed : MonoBehaviour
    {
        const float Speed = 4.5f;
        readonly Dictionary<Chunk, float> cooldown = new();

        public static void Build(Transform parent, MeshPaint m, Vector3 at, System.Random rng)
        {
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            Color32 wood = Paint.Hex(0x9C7257), tip = Paint.Hex(0xE8CFA0);
            m.Anchor = at;
            float yaw = R(0, 360);
            for (int i = 0; i < 6; i++)
            {
                var foot = at + Quaternion.Euler(0, yaw, 0) * new Vector3((i - 2.5f) * .5f, 0, R(-.25f, .25f));
                foot.y = Terra.At(foot) - .3f;
                var dir = Quaternion.Euler(0, yaw, 0) * new Vector3(R(-.15f, .15f), 1f, (i % 2 == 0 ? 1 : -1) * R(.55f, .8f)).normalized;
                Vector3 neck = foot + dir * R(1.3f, 1.6f), end = neck + dir * .5f;
                m.Solid(Flora.Beam(foot, neck, .11f, .1f, 5, Paint.Plain(wood, .12f), i), Vector3.zero, Quaternion.identity);
                m.Solid(Flora.Beam(neck, end, .1f, .004f, 5, Paint.Plain(tip, .06f), i), Vector3.zero, Quaternion.identity);
            }
            var go = new GameObject("Stakes") { layer = Layers.World };
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(at + Vector3.up * .7f, Quaternion.Euler(0, yaw, 0));
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(3.2f, 1.8f, 2f);
            go.AddComponent<StakeBed>();
        }

        void OnTriggerEnter(Collider other)
        {
            var c = other.GetComponent<Chunk>();
            if (!c || !c.Owner || c.Owner.InControl || c.Role == Role.Plate) return;
            float v = c.Body.linearVelocity.magnitude;
            if (v < Speed || (cooldown.TryGetValue(c, out float until) && Time.time < until)) return;
            cooldown[c] = Time.time + 1f;
            var dir = c.Body.linearVelocity.normalized;
            c.Body.linearVelocity *= .15f;
            Fx.Goo(c.Centre, -dir, c.Made, 26f);
            Sfx.Play(Sound.Splat, c.Centre);
            c.Hit(new Blow { Point = c.Centre, Direction = dir, Damage = 18f + v * 3.5f, By = Source.Stake });
        }
    }

    /// <summary>A bulging mushroom full of swamp gas. Hit it and stand back.</summary>
    public sealed class Puffcap : MonoBehaviour
    {
        const float BlastRadius = 5.5f, BlastDamage = 34f, BlastSpeed = 11f;
        static Substance skin;
        Chunk cap;
        float fuse = -1;
        Vector3 home;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() => skin = null;

        public static Puffcap Grow(Vector3 at, float size)
        {
            skin ??= new Substance { Name = "puffcap", Density = 30f, CutResistance = .05f, Goo = Paint.Hex(0xFFD23A), Inside = new CutStyle { Rind = Paint.Hex(0xE0592B), Flesh = Paint.Hex(0xFFE97A, .6f), RindWidth = .1f } };
            var mold = Molds.Get("puffcap", skin, () => (n, p) => n.y < -.45f ? Paint.Hex(0xFFE9B0, .3f) : Mathf.Repeat(p.x * 2.3f + p.z * 3.1f + p.y, 1f) < .3f ? Paint.Hex(0xFFE97A, .55f) : Paint.Vary(Paint.Hex(0xEE5A32), p, .08f),
                () => Shapes.Rock(new Vector3(.62f, .46f, .62f), 24, 5, .08f));
            var stem = Molds.Get("puffstem", skin, () => Paint.Plain(Paint.Hex(0xF1DDB4)), () => Shapes.Loft(6, new Ring(0, .24f), new Ring(.55f, .17f)));
            var foot = Chunk.Spawn(stem, at + Vector3.down * .08f, Quaternion.identity, skin, Role.Prop, null, 8f);
            foot.Body.isKinematic = true;
            var c = Chunk.Spawn(mold, at + Vector3.up * .72f, Quaternion.Euler(0, at.x * 90, 0), skin, Role.Prop, null, 6f);
            c.Body.isKinematic = true;
            var p = c.gameObject.AddComponent<Puffcap>();
            p.cap = c; p.home = at;
            c.Broken += p.Light;
            c.transform.SetParent(SwampWorld.Current ? SwampWorld.Current.transform : null, true);
            foot.transform.SetParent(c.transform.parent, true);
            return p;
        }

        void Light(Blow blow) { if (fuse < 0) fuse = blow.By == Source.Blast ? .16f : .03f; }

        void FixedUpdate()
        {
            float swell = fuse >= 0 ? 1.25f : 1f + Mathf.Sin(Time.time * 2f + home.x) * .03f;
            transform.localScale = Vector3.one * swell;
            if (fuse < 0) return;
            fuse -= Time.fixedDeltaTime;
            if (fuse <= 0) { fuse = 99; Blast.At(cap.Centre, BlastRadius, BlastDamage, BlastSpeed, Source.Blast); Respawner.Later(home, 28f); cap.Remove(); }
        }
    }

    /// <summary>Regrows puffcaps, so the arena does not run dry.</summary>
    public sealed class Respawner : MonoBehaviour
    {
        static readonly List<(Vector3 at, float when)> waiting = new();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() => waiting.Clear();
        public static void Later(Vector3 at, float seconds)
        {
            var w = SwampWorld.Current;
            if (!w) return;
            if (!w.GetComponent<Respawner>()) w.gameObject.AddComponent<Respawner>();
            waiting.Add((at, Time.time + seconds));
        }

        void Update()
        {
            for (int i = waiting.Count - 1; i >= 0; i--)
                if (Time.time > waiting[i].when) { Puffcap.Grow(waiting[i].at, 1f); Fx.Dust(waiting[i].at, .6f); waiting.RemoveAt(i); }
        }

        void OnDestroy() => waiting.Clear();
    }

    public static class Blast
    {
        static readonly Collider[] found = new Collider[256];

        /// <summary>A stamp on the ground by something big. Hurts whoever is standing nearby, unless they jumped.</summary>
        public static void Tremor(Vector3 at, float radius, float power)
        {
            Fx.Shockwave(at, radius, power);
            Sfx.Play(Sound.Slam, at, 1f, .7f);
            if (Prey.Current is not { Alive: true } prey) return;
            var away = (prey.Position - at).Flat();
            float near = 1f - away.magnitude / radius;
            if (near <= 0 || prey.Position.y - Terra.At(prey.Position) > 1.5f) return;
            prey.Hurt((8f + 12f * near) * power, away.normalized * (5f * power) + Vector3.up * (4f * power), "TREMOR");
        }

        /// <summary>Throws and hurts everything nearby. Each creature is flung once, however many parts it has.</summary>
        public static void At(Vector3 at, float radius, float damage, float speed, Source by, bool hurtsPlayer = true)
        {
            Fx.Explosion(at, radius);
            var flung = new HashSet<Creature>();
            int n = Physics.OverlapSphereNonAlloc(at, radius, found, Layers.Solid, QueryTriggerInteraction.Ignore);
            var chunks = new List<Chunk>();
            for (int i = 0; i < n; i++) if (found[i].TryGetComponent<Chunk>(out var c)) chunks.Add(c);
            foreach (var c in chunks)
            {
                if (!c || c.Health <= 0) continue;
                var away = c.Centre - at;
                float k = 1f - Mathf.Clamp01(away.magnitude / radius);
                var dir = (away.normalized + Vector3.up * .7f).normalized;
                var owner = c.Owner;
                if (owner && flung.Add(owner))
                {
                    float heavy = Mathf.Clamp(120f / owner.TotalMass, .12f, 1.2f);
                    owner.Stagger(1.1f);
                    owner.Fling(dir * (speed * (.45f + k * .55f) * heavy));
                }
                else if (!owner && !c.Body.isKinematic) c.Body.AddForce(dir * (speed * (.5f + k)), ForceMode.VelocityChange);
                c.Hit(new Blow { Point = c.Centre - away.normalized * .1f, Direction = dir, Damage = damage * (.35f + k * .65f) * (owner && c != owner.Core ? .5f : 1f), By = by });
            }
            if (hurtsPlayer && Prey.Current is { Alive: true } prey)
            {
                var away = prey.Position - at;
                float k = 1f - away.magnitude / radius;
                if (k > 0) prey.Hurt(damage * .6f * k + 4f, (away.normalized + Vector3.up * .5f) * (speed * (.4f + k * .6f)), "BLAST");
            }
        }
    }

    /// <summary>A thin tree the sword can fell. It drops where you would expect, on whoever is standing there.</summary>
    public static class Sapling
    {
        public static void Plant(Transform parent, Vector3 at, float yaw, int seed)
        {
            string key = "sapling" + seed % 4;
            var turn = Quaternion.Euler(0, yaw, 0);
            var trunk = Molds.Get(key, Substance.Wood, () => (n, p) => Paint.Vary(Mathf.Repeat(p.y, 1.1f) < .25f ? Paint.Hex(0x8A6A66) : Paint.Hex(0xC9B39A), p, .06f),
                () => Shapes.Loft(6, new Ring(-.5f, .17f), new Ring(1.2f, .155f), new Ring(new Vector3(.05f, 2.9f, .02f), .14f, .14f), new Ring(new Vector3(.1f, 5.2f, 0), .07f, .07f)));
            var c = Chunk.Spawn(trunk, at, turn, Substance.Wood, Role.Prop, null, 45f);
            c.Rooted = new Vector3(0, -.4f, 0);
            c.Body.isKinematic = true;
            c.gameObject.layer = Layers.World;
            c.transform.SetParent(parent, true);
            // Three tiers, each smaller and tipped a different way.
            for (int i = 0; i < 3; i++)
            {
                float r = 1.45f - i * .42f;
                int kind = seed % 4 * 3 + i;
                var leaves = Molds.Get("saplingleaf" + kind, Leaf, () => (n, p) => Paint.Vary(n.y > .1f ? Paint.Hex(kind % 4 < 2 ? 0xD9A93A : 0xC7B53F) : Paint.Hex(0xA0662E), p, .1f), () => Shapes.Loft(7,
                    new Ring(new Vector3(0, -.1f, 0), r * .62f, r * .6f, kind), new Ring(new Vector3(0, .1f, 0), r, r * .86f, kind), new Ring(new Vector3(.08f, .5f, 0), r * .5f, r * .46f, kind), new Ring(new Vector3(.05f, .78f, .05f), .08f, .08f)));
                var spot = at + turn * new Vector3(.08f, 3.7f + i * .78f, 0);
                var top = Chunk.Spawn(leaves, spot, turn * Quaternion.Euler(i * 5 - 6, i * 70, 7 - i * 6), Leaf, Role.Prop, null, 20f);
                top.gameObject.layer = Layers.Scrap;
                top.transform.SetParent(parent, true);
                top.BondTo(c, spot, 0);
            }
        }

        static readonly Substance Leaf = new() { Name = "leaf", Density = 6f, CutResistance = .1f, Goo = Paint.Hex(0xD9A93A), Inside = new CutStyle { Rind = Paint.Hex(0xA0662E), Flesh = Paint.Hex(0xE8C25A), RindWidth = .2f } };
    }

    /// <summary>A lamp that swings on its post when something knocks it.</summary>
    public sealed class Lantern : MonoBehaviour
    {
        static readonly Substance Iron = new() { Name = "iron", Density = 90f, CutResistance = float.PositiveInfinity, Hard = true, Goo = Paint.Hex(0xFFB347), Inside = new CutStyle { Rind = Paint.Hex(0x3A3048), Flesh = Paint.Hex(0xFFB347, .5f), RindWidth = .2f } };

        public static void Build(SwampWorld world, MeshPaint m, Vector3 at, float yaw)
        {
            var turn = Quaternion.Euler(0, yaw, 0);
            m.Anchor = at;
            Vector3 top = at + turn * new Vector3(.12f, 3.1f, 0), arm = top + turn * new Vector3(.85f, .12f, 0);
            var wood = Paint.Plain(Paint.Hex(0x6B4C58), .1f);
            m.Solid(Flora.Beam(at + Vector3.down * .4f, top, .12f, .08f, 5, wood), Vector3.zero, Quaternion.identity);
            m.Solid(Flora.Beam(top + turn * new Vector3(-.2f, -.1f, 0), arm, .065f, .045f, 4, wood), Vector3.zero, Quaternion.identity);
            m.Solid(Flora.Beam(at + turn * new Vector3(.08f, 2.3f, 0), top + turn * new Vector3(.45f, .05f, 0), .045f, .04f, 4, wood), Vector3.zero, Quaternion.identity);
            world.AddPost(at + Vector3.down * .3f, top, .13f);
            var mold = Molds.Get("lantern", Iron, () => (n, p) => Mathf.Abs(n.y) < .5f && p.y > -.55f && p.y < -.2f ? Paint.Hex(0xFFC45A, .95f) : Paint.Hex(0x3A3048),
                () => Shapes.Loft(6, new Ring(-.12f, .06f), new Ring(-.22f, .19f), new Ring(-.54f, .16f), new Ring(-.62f, .1f)));
            var c = Chunk.Spawn(mold, arm + Vector3.down * .06f, turn, Iron, Role.Prop, null, 22f);
            var j = c.gameObject.AddComponent<ConfigurableJoint>();
            j.anchor = Vector3.zero;
            j.xMotion = j.yMotion = j.zMotion = ConfigurableJointMotion.Locked;
            c.Body.angularDamping = .5f;
            c.transform.SetParent(world.transform, true);
            var l = SwampWorld.Lamp(c.transform.TransformPoint(0, -.4f, 0), Paint.Hex(0xFFA646), 11f, 1.35f, c.transform);
            c.Trimmings.Add(l.transform);
            c.Body.angularVelocity = Random.insideUnitSphere;
        }
    }

    public sealed class Flicker : MonoBehaviour
    {
        Light lamp;
        float strength, seed;
        void Awake() { lamp = GetComponent<Light>(); seed = Random.value * 99f; }
        void Start() => strength = lamp.intensity;
        void Update() => lamp.intensity = strength * (.9f + .1f * Mathf.Sin(Time.time * 9f + seed) + .08f * Mathf.Sin(Time.time * 23f + seed * 3f));
    }
}
