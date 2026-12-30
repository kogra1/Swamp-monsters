using System.Collections.Generic;
using UnityEngine;

namespace SwampMonsters
{
    /// <summary>A stone on its way to somebody. Whatever it hits first, that is the end of it. Unless you send it back.</summary>
    public sealed class Boulder : MonoBehaviour
    {
        static readonly Substance Granite = Substance.Shell(Paint.Hex(0x9A90A0), 55f);

        static readonly List<Boulder> flying = new();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Forget() => flying.Clear();
        static readonly Collider[] met = new Collider[24];

        Chunk stone;
        float damage, near, left = 5f;
        bool returned;
        Titan by;

        void OnEnable() => flying.Add(this);
        void OnDisable() => flying.Remove(this);

        /// <summary>One to hold in a hand, for somebody this tall.</summary>
        public static Chunk Dig(float height, Vector3 at)
        {
            float r = Mathf.Clamp(height * .036f, .36f, 1.1f);
            var mold = Molds.Get("boulder" + Mathf.RoundToInt(r * 20), Granite, () => (n, p) => Paint.Vary(n.y > .5f ? Paint.Hex(0x7E8F3A) : n.y > -.3f ? Paint.Hex(0x9A90A0) : Paint.Hex(0x655C70), p, .1f), () => Shapes.Rock(new Vector3(r, r * .85f, r * .95f), 14, 7, .25f));
            var c = Chunk.Spawn(mold, at, Random.rotation, Granite, Role.Scrap, null, 26f);
            Scraps.Add(c, 14f);
            c.Body.isKinematic = true;
            c.Body.excludeLayers = Layers.MonsterMask;
            return c;
        }

        /// <summary>How near its middle has to get to somebody's to hit them.</summary>
        static float Touching(Chunk stone) => stone.Poly.Bounds.extents.magnitude * .6f + .8f;

        /// <summary>Whether it would get to somebody there, thrown like this, without running into anything else first.</summary>
        public static bool Open(Chunk stone, Vector3 velocity, float seconds, Vector3 there)
        {
            const int steps = 14;
            float r = stone.Poly.Bounds.extents.x * .9f, near = Touching(stone), dt = seconds / steps;
            var at = stone.Centre;
            for (int i = 0; i < steps && (at - there).magnitude > near + velocity.magnitude * dt * .5f; i++)
            {
                var step = velocity * dt + Physics.gravity * (.5f * dt * dt);
                if (Physics.SphereCast(at, r, step.normalized, out _, step.magnitude, Layers.WorldMask, QueryTriggerInteraction.Ignore)) return false;
                at += step;
                velocity += Physics.gravity * dt;
            }
            return true;
        }

        public static void Throw(Chunk stone, Vector3 velocity, float damage, Titan by)
        {
            stone.Body.isKinematic = false;
            stone.Body.linearVelocity = velocity;
            stone.Body.angularVelocity = Random.insideUnitSphere * 9f;
            var b = stone.gameObject.AddComponent<Boulder>();
            b.stone = stone; b.damage = damage; b.by = by; b.near = Touching(stone);
        }

        /// <summary>Knocks back a stone that is coming in, if there is one this near and more or less in front.</summary>
        public static bool Return(Vector3 eye, Vector3 aim, float reach)
        {
            foreach (var b in flying)
            {
                var to = b.stone.Centre - eye;
                if (b.returned || to.magnitude > reach || Vector3.Angle(aim, to) > 60f) continue;
                b.GoBack(aim);
                return true;
            }
            return false;
        }

        /// <summary>To whoever threw it, if that is anything like the way you are facing.</summary>
        void GoBack(Vector3 aim)
        {
            returned = true;
            left = 4f;
            var from = stone.Centre;
            var way = aim * 26f + Vector3.up * 3f;
            if (by && by.Alive && by.Head)
            {
                var to = by.Head.Centre - from;
                if (Vector3.Angle(aim.Flat(), to.Flat()) < 40f) way = Maths.Lob(from, by.Head.Centre, Mathf.Clamp(to.magnitude / 34f, .3f, 2f));
            }
            stone.Body.excludeLayers = 0;
            stone.Body.linearVelocity = way;
            stone.Thrown = Time.time;
        }

        /// <summary>Looks for somebody in the way and does not wait to touch them, because by then the stone may be in pieces.</summary>
        void Arrive(Vector3 v)
        {
            int n = Physics.OverlapSphereNonAlloc(stone.Centre + v * Time.fixedDeltaTime, stone.Poly.Bounds.extents.x * 1.3f, met, Layers.MonsterMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (!met[i].TryGetComponent<Chunk>(out var part) || part.Owner is not Titan { Alive: true } t) continue;
                var at = stone.Centre;
                Tricks.Call(t == by ? "RETURN TO SENDER" : "WRONG ADDRESS", 50);
                Fx.Star(at, 2.2f); Feel.Stop(.06f); Feel.ShakeAt(at, .6f, 60f);
                Sfx.Play(Sound.Slam, at, 1f, .8f);
                part.Hit(new Blow { Point = at, Direction = v.normalized, Damage = damage * 4f, Push = 400f, By = Source.Hammer });
                if (t.Alive) t.Stagger(9f);      // off its feet, whatever its size
                stone.Shatter(new Blow { Point = at, Direction = v.normalized, Push = 60f, By = Source.Impact });
                Destroy(this);
                return;
            }
        }

        void FixedUpdate()
        {
            var v = stone.Body.linearVelocity;
            left -= Time.fixedDeltaTime;
            if (left < 0 || v.sqrMagnitude < 25f || stone.Health <= 0) { stone.Body.excludeLayers = 0; Destroy(this); return; }
            if (Random.value < .5f) Fx.Dust(stone.Centre, .05f);
            if (returned) { Arrive(v); return; }
            if (Prey.Current is not { Alive: true } prey || (prey.Position - stone.Centre).sqrMagnitude > near * near) return;
            prey.Hurt(damage, v.normalized * 11f + Vector3.up * 4.5f, by.Title);
            stone.Shatter(new Blow { Point = stone.Centre, Direction = v.normalized, Push = 60f, By = Source.Impact });
        }
    }
}
