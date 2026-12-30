using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace SwampMonsters
{
    /// <summary>
    /// A monster: chunks held together by bonds, with a core that keeps it alive. Whatever the core is no longer joined to
    /// stops being part of the monster, however that came about.
    /// </summary>
    public abstract class Creature : MonoBehaviour
    {
        public static readonly List<Creature> All = new();
        /// <summary>Raised once per death, with what finished it off.</summary>
        public static event Action<Creature, Source> Died;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { All.Clear(); Died = null; }

        public abstract string Title { get; }
        public virtual int Worth => 10;
        public Chunk Core { get; protected set; }
        public readonly List<Chunk> Parts = new();
        public float Vitality { get; protected set; }
        public float MaxVitality { get; protected set; }
        public bool Alive { get; private set; } = true;
        public float TotalMass { get; private set; }
        public Vector3 Position => Core ? Core.Centre : transform.position;
        /// <summary>How far any part of it is from its middle, seen from above.</summary>
        public float Reach { get { float far = 0; foreach (var p in Parts) if (p) far = Mathf.Max(far, Maths.FlatDistance(p.Centre, Position)); return far; } }

        /// <summary>0 is a rag doll, 1 is in full control of its muscles.</summary>
        public float Strength { get; private set; } = 1f;
        /// <summary>Seconds left before it starts to pull itself together.</summary>
        public float Stunned { get; private set; }
        public virtual bool InControl => Alive && Strength > .5f;
        /// <summary>Getting along on its belly, for those that can.</summary>
        protected virtual bool Crawling => false;
        /// <summary>How long it has been dragged, thrown or tripped by the wire, so kills can be credited to it.</summary>
        public float WiredAt = -99f;
        /// <summary>When its legs were last held together by a wire.</summary>
        public float BoundAt = -99f;
        /// <summary>What last sent it flying, and when. Landing badly afterwards is credited to that.</summary>
        public Source FlungBy;
        public float FlungAt = -99f;

        protected float GetUpTime = .8f;
        protected virtual float LimbCost => .1f;
        protected virtual float MaxStrength => 1f;
        protected static IPrey Target => Prey.Current is { Alive: true } p ? p : null;

        protected abstract void Assemble(Vector3 at, Quaternion turn);
        protected abstract void Think(float dt);
        /// <summary>Makes it this many times as fast on its feet, for good.</summary>
        protected virtual void Hurry(float times) { }

        public static T Spawn<T>(Vector3 at, float yaw = 0) where T : Creature
        {
            var c = new GameObject(typeof(T).Name).AddComponent<T>();
            c.Assemble(at, Quaternion.Euler(0, yaw, 0));
            if (Fury.Pace != 1f) c.Hurry(Fury.Pace);
            foreach (var p in c.Parts) p.transform.SetParent(c.transform, true);
            for (int i = 0; i < c.Parts.Count; i++)
                for (int j = i + 1; j < c.Parts.Count; j++) Physics.IgnoreCollision(c.Parts[i].Shell, c.Parts[j].Shell);
            c.Weigh();
            c.Steady();
            All.Add(c);
            return c;
        }

        protected Chunk Add(Mold mold, Vector3 at, Quaternion turn, Substance made, Role role, float health)
        {
            var c = Chunk.Spawn(mold, at, turn, made, role, this, health);
            Parts.Add(c);
            return c;
        }

        /// <summary>A body with limbs hanging off it is harder to spin than its own shape suggests.</summary>
        void Steady()
        {
            Core.Body.ResetInertiaTensor();
            Core.Body.inertiaTensor *= 1f + 1.5f * (TotalMass - Core.Body.mass) / Core.Body.mass;
        }

        /// <summary>For a part that grows later than the rest: makes it belong as much as they do.</summary>
        protected void Settle(Chunk late)
        {
            late.transform.SetParent(transform, true);
            late.Body.excludeLayers = Core.Body.excludeLayers;
            foreach (var p in Parts) if (p && p != late) Physics.IgnoreCollision(p.Shell, late.Shell);
            Weigh();
            Steady();
        }

        void Weigh() { TotalMass = 0; foreach (var p in Parts) TotalMass += p.Body.mass; }

        protected virtual void FixedUpdate()
        {
            if (!Alive || !Core) return;
            float dt = Time.fixedDeltaTime;
            if (Stunned > 0) { Stunned -= dt; Strength = Mathf.MoveTowards(Strength, 0, dt * 10f); }
            else Strength = Mathf.MoveTowards(Strength, MaxStrength, dt / GetUpTime);
            if (Core.transform.position.y < -30f || !Core.transform.position.Finite()) { Die(Source.None); return; }
            Think(dt);
        }

        public virtual void Stagger(float seconds) => Stunned = Mathf.Max(Stunned, seconds);

        /// <summary>What the scenery does not stop. The ground always does.</summary>
        protected enum Pass { Nothing, Limbs, Everything }
        Pass passing;
        Vector3 heldAt;
        float heldSince, squeezeUntil;
        /// <summary>Seconds that takes. Something slow and wide needs longer.</summary>
        protected virtual float SqueezeTime => .8f;

        /// <summary>
        /// Says how much of it goes through trees and rocks from now on. Something that has been trying to get to a player far
        /// away for a while, and has got nowhere, always squeezes past whatever is in the way.
        /// </summary>
        /// <param name="wants">Where it is trying to go, and how fast.</param>
        protected void Squeeze(Pass usual, Vector3 wants)
        {
            if (wants.sqrMagnitude < 1f || !(InControl || Crawling) || Time.time - WiredAt < 1f || Target is not { } prey || Maths.FlatDistance(prey.Position, Position) < 8f || Maths.FlatDistance(Position, heldAt) > .7f) { heldAt = Position; heldSince = Time.time; }
            else if (Time.time - heldSince > 2f) { heldSince = Time.time; squeezeUntil = Time.time + SqueezeTime; }
            var now = Time.time < squeezeUntil ? Pass.Everything : usual;
            if (now == passing) return;
            passing = now;
            foreach (var p in Parts) if (p) p.Body.excludeLayers = now == Pass.Everything || (now == Pass.Limbs && p != Core) ? Layers.Scenery : 0;
        }

        /// <summary>Throws the whole body, limbs and all.</summary>
        public virtual void Fling(Vector3 change)
        {
            foreach (var p in Parts) if (p) p.Body.AddForce(change, ForceMode.VelocityChange);
        }

        /// <summary>A throw somebody gets the credit for.</summary>
        public void Fling(Vector3 change, Source by)
        {
            FlungBy = by; FlungAt = Time.time;
            Fling(change);
        }

        /// <summary>Whether it was sent flying a moment ago and may still be on its way.</summary>
        public bool Flying(float within) => Time.time - FlungAt < within;
        /// <summary>Falls it takes of its own accord do it no harm.</summary>
        public virtual bool Jumps => false;
        /// <summary>As good as scenery: the wire takes you to it, and not the other way round, and it takes speed to cut deep.</summary>
        public virtual bool Giant => false;
        /// <summary>Things that float go where they are hit. Everything else needs to be lofted to get anywhere.</summary>
        public virtual bool Floats => false;

        public virtual void WasHurt(Chunk part, in Blow blow, float damage)
        {
            if (!Alive) return;
            float jolt = blow.Push / Mathf.Max(1f, TotalMass);
            if (jolt > 1.5f) Stagger(.3f + jolt * .11f);
            Drain(damage * Share(part), blow.By);
        }

        /// <summary>How much of the damage done to a part counts against the monster's life.</summary>
        protected virtual float Share(Chunk part) => part.Role switch { Role.Core => 1f, Role.Head => 1.1f, Role.Limb => .35f, _ => 0f };

        /// <summary>A part ran into something at this speed.</summary>
        public virtual void Bumped(Chunk part, Collision hit, float speed) { }

        public void Drain(float amount, Source by)
        {
            if (!Alive || amount <= 0) return;
            Vitality -= amount;
            if (Vitality <= 0) Die(by);
        }

        /// <param name="share">How much of the part's volume came off.</param>
        public virtual void WasCut(Chunk part, Chunk severed, float share, Source by)
        {
            if (severed) Parts.Add(severed);
            if (!Alive) { if (severed) Scraps.Add(severed); return; }
            bool core = part == Core;
            Sfx.Play(Sound.Slice, part.Centre);
            Recheck();
            Stagger(core ? .8f : .25f);
            Drain(MaxVitality * (core ? share * 2.2f : LimbCost), by);
        }

        /// <summary>A part has gone to pieces.</summary>
        public virtual void LostPart(Chunk part)
        {
            Parts.Remove(part);
            if (!Alive) return;
            if (part == Core) Die(Source.None);
            else Recheck();
        }

        /// <summary>Drops every part that is no longer connected to the core.</summary>
        void Recheck()
        {
            var held = new HashSet<Chunk> { Core };
            var queue = new Queue<Chunk>();
            queue.Enqueue(Core);
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                foreach (var b in c.Bonds) if (held.Add(b.Other(c))) queue.Enqueue(b.Other(c));
            }
            List<Chunk> lost = null;
            for (int i = Parts.Count - 1; i >= 0; i--)
            {
                if (Parts[i] && held.Contains(Parts[i])) continue;
                if (Parts[i]) (lost ??= new List<Chunk>()).Add(Parts[i]);
                Parts.RemoveAt(i);
            }
            Weigh();
            Steady();
            if (lost == null) return;
            Severed(lost);
            foreach (var c in lost) if (c && c.Owner == this) LetGo(c, Random.Range(9f, 14f));
        }

        /// <summary>Called with the parts that just came off. Any that are given a new owner here stay alive; the rest become scrap.</summary>
        protected virtual void Severed(List<Chunk> lost) { }

        /// <summary>Makes a new monster out of parts that have come off another.</summary>
        protected static T Found<T>(List<Chunk> parts, Chunk core, float vitality) where T : Creature
        {
            var c = new GameObject(typeof(T).Name).AddComponent<T>();
            c.Core = core;
            c.Vitality = c.MaxVitality = vitality;
            foreach (var p in parts) { p.Owner = c; p.transform.SetParent(c.transform, true); c.Parts.Add(p); }
            for (int i = 0; i < parts.Count; i++)
                for (int j = i + 1; j < parts.Count; j++) Physics.IgnoreCollision(parts[i].Shell, parts[j].Shell);
            c.Weigh();
            c.Steady();
            All.Add(c);
            return c;
        }

        static void LetGo(Chunk c, float life)
        {
            c.transform.SetParent(null, true);
            foreach (var b in c.Bonds) { b.Muscle(.25f); if (!b.Rigid) b.Limit(65f); }
            Scraps.Add(c, life);
            foreach (var t in c.Trimmings) if (t && t.TryGetComponent<Eye>(out var eye)) eye.Dead = true;
        }

        public void Die(Source by)
        {
            if (!Alive) return;
            Alive = false;
            All.Remove(this);
            OnDeath(by);
            var parts = Parts.ToArray();
            Parts.Clear();
            foreach (var c in parts) if (c) LetGo(c, Random.Range(7f, 12f));
            Died?.Invoke(this, by);
            Destroy(gameObject);
        }

        protected virtual void OnDeath(Source by)
        {
            if (!Core) return;
            Fx.Goo(Core.Centre, Vector3.up, Core.Made, 40f);
            Cry();
        }

        /// <summary>The last anybody hears of it.</summary>
        protected virtual void Cry() => Sfx.Play(Sound.Shriek, Core.Centre, 1f, Mathf.Clamp(2.2f - Mathf.Log10(Mathf.Max(1, TotalMass)) * .6f, .5f, 1.8f));

        void OnDestroy() => All.Remove(this);
    }
}
