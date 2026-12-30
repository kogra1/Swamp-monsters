using System;
using System.Collections.Generic;
using UnityEngine;

namespace SwampMonsters
{
    public enum Ease { Smooth, In, Out, Linear }

    /// <summary>A short hand-written animation: poses relative to the camera, with things to do on the way.</summary>
    public sealed class Motion
    {
        struct Key { public Pose To; public float Time; public Ease Ease; public Action Then; }
        readonly List<Key> keys = new();
        Pose from;
        float t;

        public Pose Now = new(Vector3.down, Quaternion.identity);
        public bool Idle => keys.Count == 0;

        /// <summary>A pose for something held: where the grip is, which way the shaft points, and which way it strikes.</summary>
        public static Pose Grip(Vector3 at, Vector3 shaft, Vector3 strike) => new(at, Quaternion.LookRotation(Vector3.ProjectOnPlane(strike, shaft), shaft));

        public static Pose Mix(in Pose a, in Pose b, float t) => new(Vector3.LerpUnclamped(a.position, b.position, t), Quaternion.SlerpUnclamped(a.rotation, b.rotation, t));

        public Motion Start() { keys.Clear(); from = Now; t = 0; return this; }
        public Motion To(Pose p, float seconds, Ease ease = Ease.Smooth, Action then = null) { keys.Add(new Key { To = p, Time = Mathf.Max(.001f, seconds), Ease = ease, Then = then }); return this; }

        public void Step(Pose rest, float dt)
        {
            if (Idle) { Now = Mix(Now, rest, Maths.Damp(13f, dt)); return; }
            t += dt;
            while (keys.Count > 0 && t >= keys[0].Time)
            {
                var k = keys[0];
                keys.RemoveAt(0);
                t -= k.Time;
                from = Now = k.To;
                k.Then?.Invoke();
            }
            if (Idle) return;
            float x = Mathf.Clamp01(t / keys[0].Time);
            x = keys[0].Ease switch { Ease.In => x * x, Ease.Out => 1 - (1 - x) * (1 - x), Ease.Linear => x, _ => x * x * (3 - 2 * x) };
            Now = Mix(from, keys[0].To, x);
        }
    }

    /// <summary>One of the three tools. Runs once per frame while in hand.</summary>
    public abstract class Weapon
    {
        protected Arsenal Arms { get; private set; }
        protected Player Me => Arms.Me;
        public Transform Model { get; protected set; }
        public readonly Motion Motion = new();

        public abstract string Title { get; }
        public abstract Pose Rest { get; }
        public virtual bool Busy => !Motion.Idle;

        protected abstract Transform Build(Transform rig);
        public abstract void Tick(Controls c, float dt);
        /// <summary>Drops whatever was being charged or aimed.</summary>
        public virtual void Cancel() { }

        public void Join(Arsenal arms, Transform rig) { Arms = arms; Model = Build(rig); }

        /// <summary>
        /// How much harder a blow lands for the speed behind it. That only counts against giants: standing still you scratch
        /// them, at a run it is an ordinary blow, and in full flight you go right through.
        /// </summary>
        protected float Rush(Chunk c)
        {
            if (!c.Owner || !c.Owner.Giant || Me.Holder) return 1f;      // whoever is being held has no way of moving, and good reason to hit hard
            float speed = (Me.Velocity - c.Body.GetPointVelocity(Me.Position)).magnitude / 8f;
            return speed < 1f ? Mathf.Lerp(.5f, 1f, speed) : 1f + (speed - 1f) * Perks.Now.Momentum;
        }

        // ---- shared aiming ----

        protected static readonly Collider[] Near = new Collider[192];

        protected struct Struck { public Chunk Chunk; public Vector3 Point; public float Off; }
        static readonly List<Struck> struck = new();

        /// <summary>Everything in a ball in front of the player that is not behind a wall, nearest to the crosshair first. A giant's neck is safe behind the rest of it as well.</summary>
        protected List<Struck> InFront(float distance, float radius, float cone)
        {
            struck.Clear();
            Vector3 eye = Me.Eye.transform.position, aim = Me.Aim;
            int n = Physics.OverlapSphereNonAlloc(eye + aim * distance, radius, Near, Layers.Solid, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (!Near[i].TryGetComponent<Chunk>(out var c) || c.Health <= 0) continue;
                // The spot on it nearest to where the player is looking.
                float along = Mathf.Clamp(Vector3.Dot(c.Centre - eye, aim), .2f, distance + radius);
                var p = Near[i].ClosestPoint(eye + aim * along);
                var to = p - eye;
                float off = Vector3.Angle(aim, to);
                if (to.magnitude > .5f && off > cone) continue;
                if (Physics.Linecast(eye, p, out var wall, Layers.WorldMask, QueryTriggerInteraction.Ignore) && wall.collider != Near[i] && (wall.point - p).sqrMagnitude > .04f) continue;
                if (c.Owner is Titan giant && giant.Vital(c) && giant.Covers(c, eye, p)) continue;
                struck.Add(new Struck { Chunk = c, Point = p, Off = off + to.magnitude * 6f });
            }
            struck.Sort((a, b) => a.Off.CompareTo(b.Off));
            return struck;
        }
    }
}
