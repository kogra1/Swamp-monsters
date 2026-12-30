using System.Collections.Generic;
using UnityEngine;

namespace SwampMonsters
{
    /// <summary>Lines that hang in the air for a moment: where a bullet went, and where lightning struck.</summary>
    public sealed class Trace : MonoBehaviour
    {
        struct Line { public Vector3 A, B; public float Width, Born, Life; public Color32 Color; }

        static Trace it;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() => it = null;
        readonly List<Line> lines = new();
        LineArt art;

        static Trace It
        {
            get
            {
                if (it) return it;
                it = new GameObject("Traces").AddComponent<Trace>();
                it.art = LineArt.Make("Trace lines", Look.Flat);
                it.art.transform.SetParent(it.transform, false);
                return it;
            }
        }

        public static void Add(Vector3 a, Vector3 b, float width, float life, Color32 color) => It.lines.Add(new Line { A = a, B = b, Width = width, Born = Time.time, Life = life, Color = color });

        /// <summary>The same with corners in it.</summary>
        public static void Lightning(Vector3 a, Vector3 b, float width, float life, Color32 color)
        {
            int n = Mathf.Clamp(Mathf.RoundToInt((b - a).magnitude / .8f), 3, 24);
            for (int strand = 0; strand < 2; strand++)
            {
                var last = a;
                for (int i = 1; i <= n; i++)
                {
                    var next = Vector3.Lerp(a, b, i / (float)n) + (i < n ? Random.insideUnitSphere * (strand == 0 ? .28f : .5f) : Vector3.zero);
                    Add(last, next, strand == 0 ? width : width * .4f, life * Random.Range(.7f, 1f), color);
                    last = next;
                }
            }
        }

        public static void Clear() { if (it) { it.lines.Clear(); it.art.Clear(); } }

        void LateUpdate()
        {
            art.Clear();
            for (int i = lines.Count - 1; i >= 0; i--)
            {
                var l = lines[i];
                float left = 1f - (Time.time - l.Born) / l.Life;
                if (left <= 0) { lines.RemoveAt(i); continue; }
                var c = l.Color; c.a = (byte)(c.a * left);
                art.Line(l.A, l.B, l.Width * left, c);
            }
            art.Commit();
        }
    }

    /// <summary>Something on its way through the air that has no body of its own: a thrown knife, which comes back, or a ball of fire, which does not.</summary>
    public sealed class Shot : MonoBehaviour
    {
        const float KnifeSpeed = 44f, BackSpeed = 40f, KnifeSize = .13f, KnifeFar = 34f;
        const float FireSpeed = 38f, FireSize = .22f, FireFar = 60f, FireSplash = 2.4f;

        static readonly List<Shot> all = new();
        public static IReadOnlyList<Shot> All => all;
        static readonly Collider[] near = new Collider[96];
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() => all.Clear();

        Player from;
        Knives knives;
        Vector3 velocity;
        float damage, gone, size, far;
        bool returning;

        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);

        public static void Clear() { foreach (var s in all.ToArray()) if (s) Destroy(s.gameObject); all.Clear(); }

        static Shot Make(Transform look, Player from, Vector3 dir, float speed, float damage)
        {
            look.SetPositionAndRotation(from.Eye.transform.position + dir * .3f, Quaternion.LookRotation(dir));
            var s = look.gameObject.AddComponent<Shot>();
            s.from = from; s.velocity = dir * speed; s.damage = damage;
            return s;
        }

        public static void Knife(Player from, Knives knives, Vector3 dir, float damage)
        {
            var s = Make(Models.ThrownKnife(), from, dir, KnifeSpeed, damage);
            s.knives = knives; s.size = KnifeSize; s.far = KnifeFar;
        }

        public static void Fire(Player from, Vector3 dir, float damage)
        {
            var s = Make(Models.Fireball(), from, dir, FireSpeed, damage);
            s.size = FireSize; s.far = FireFar;
        }

        void Update()
        {
            if (!from || !from.Alive) { Destroy(gameObject); return; }
            float dt = Time.deltaTime;
            if (dt <= 0) return;
            if (returning) { Return(dt); return; }
            float step = velocity.magnitude * dt;
            // A cast does not see what it begins inside of, and that is where somebody is who is in your face.
            if (gone == 0 && Physics.OverlapSphereNonAlloc(transform.position, size, near, Layers.MonsterMask, QueryTriggerInteraction.Ignore) > 0) { Arrive(near[0], transform.position); return; }
            if (Physics.SphereCast(transform.position, size, velocity.normalized, out var hit, step, Layers.Solid, QueryTriggerInteraction.Ignore)) { Arrive(hit.collider, hit.distance > 0 ? hit.point : transform.position); return; }
            transform.position += velocity * dt;
            gone += step;
            if (knives != null) transform.rotation = Quaternion.LookRotation(velocity) * Quaternion.Euler(Time.time * 1700f, 0, 0);
            else if (Random.value < dt * 50f) Fx.Glow(transform.position, Paint.Hex(0xFFB02E, 1f), 1);
            if (gone < far) return;
            if (knives != null) returning = true; else Destroy(gameObject);
        }

        void Arrive(Collider it, Vector3 at)
        {
            var way = velocity.normalized;
            it.TryGetComponent<Chunk>(out var c);
            if (knives != null) Stab(c, at, way); else Burst(c, at, way);
        }

        void Stab(Chunk c, Vector3 at, Vector3 way)
        {
            returning = true;
            if (!c || c.Health <= 0) { Fx.Sparks(at, -way, 6); Sfx.Play(Sound.Clang, at, .5f, 1.6f); return; }
            Weapon.Wound(from, c, at, way, damage, 60f, Source.Sword);
            Sfx.Play(c.Made.Hard ? Sound.Clang : Sound.Slice, at, .8f, 1.3f);
            if (Perks.Now.Leech > 0) from.Heal(Perks.Now.Leech);
        }

        void Burst(Chunk struck, Vector3 at, Vector3 way)
        {
            if (struck && struck.Health > 0) Weapon.Wound(from, struck, at, way, damage, 90f, Source.Spell);
            var hot = new HashSet<Creature>();
            var first = struck ? struck.Owner : null;
            int n = Physics.OverlapSphereNonAlloc(at, FireSplash, near, Layers.MonsterMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (near[i].TryGetComponent<Chunk>(out var c) && c.Owner && c.Owner != first) hot.Add(c.Owner);
            foreach (var it in hot) if (it && it.Alive) { it.Stagger(.35f); if (it.Core) it.Core.Flash(.8f); it.Drain(damage * .45f, Source.Spell); }
            Fx.Star(at, 1.1f); Fx.Glow(at, Paint.Hex(0xFF8A2A, 1f), 12); Fx.Sparks(at, -way, 8);
            Sfx.Play(Sound.Boom, at, .4f, 1.9f);
            Destroy(gameObject);
        }

        // Nothing is in its way on the way back.
        void Return(float dt)
        {
            var to = from.Position + Vector3.up * .3f - transform.position;
            float step = BackSpeed * dt;
            transform.rotation = Quaternion.Euler(Time.time * 1700f, transform.eulerAngles.y, 0);
            if (to.magnitude > step + .6f) { transform.position += to.normalized * step; return; }
            knives.Catch();
            Destroy(gameObject);
        }
    }
}
