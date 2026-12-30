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

    /// <summary>Everything there is to carry in the right hand. Two of them at a time.</summary>
    public enum Tool : byte { Hammer, Sword, Katana, Mace, Knives, Revolver, Shotgun, Scepter }

    /// <summary>One of the things in the player's right hand. Runs once per frame while it is out.</summary>
    public abstract class Weapon
    {
        protected Arsenal Arms { get; private set; }
        protected Player Me => Arms.Me;
        public Transform Model { get; protected set; }
        public readonly Motion Motion = new();

        public abstract Tool Kind { get; }
        public abstract string Title { get; }
        public abstract Pose Rest { get; }
        public virtual bool Busy => !Motion.Idle;
        /// <summary>Where it is while nothing is being done with it, or while the button is down.</summary>
        public virtual Pose Hold() => Rest;
        /// <summary>In the middle of getting ready for something. The game does not interrupt that.</summary>
        public virtual bool Charging => false;
        /// <summary>From 0 to 1, how ready it is for what it does when the button is let go.</summary>
        public virtual float Power => 0;
        /// <summary>Rounds in it, or knives in the hand, and how many there can be. Nothing for what needs none.</summary>
        public virtual (int have, int of) Load => (0, 0);
        /// <summary>From 0 to 1, for what runs down and fills up again. Less than 0 for what does not.</summary>
        public virtual float Reserve => -1f;

        public static Weapon Make(Tool kind) => kind switch
        {
            Tool.Hammer => new Hammer(), Tool.Sword => new Sword(), Tool.Katana => new Katana(), Tool.Mace => new Mace(),
            Tool.Knives => new Knives(), Tool.Revolver => new Revolver(), Tool.Shotgun => new Shotgun(), Tool.Scepter => new Scepter(),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };

        protected abstract Transform Build(Transform rig);
        public abstract void Tick(Controls c, float dt);
        /// <summary>Drops whatever was being charged or aimed.</summary>
        public virtual void Cancel() { }

        public void Join(Arsenal arms, Transform rig) { Arms = arms; Model = Build(rig); }

        /// <summary>
        /// How much harder a blow lands for the speed behind it. That only counts against giants: standing still you scratch
        /// them, at a run it is an ordinary blow, and in full flight you go right through.
        /// </summary>
        protected float Rush(Chunk c) => Rush(Me, c);
        static float Rush(Player Me, Chunk c)
        {
            if (!c.Owner || !c.Owner.Giant || Me.Holder) return 1f;      // whoever is being held has no way of moving, and good reason to hit hard
            float speed = (Me.Velocity - c.Body.GetPointVelocity(Me.Position)).magnitude / 8f;
            return speed < 1f ? Mathf.Lerp(.5f, 1f, speed) : 1f + (speed - 1f) * Perks.Now.Momentum;
        }

        /// <summary>A stab, a bullet or a spell going into something. What it does to a giant depends on speed as well, and from far away it does little.</summary>
        public static void Wound(Player by, Chunk c, Vector3 at, Vector3 way, float damage, float push, Source with)
        {
            if (!c || c.Health <= 0) return;
            if (c.Owner && c.Owner.Giant) damage *= Mathf.Min(2.5f, Rush(by, c)) * Mathf.Lerp(1f, .35f, Mathf.InverseLerp(12f, 40f, (at - by.Position).magnitude));
            if (c.Made.Hard) Fx.Sparks(at, -way, 5); else Fx.Goo(at, -way, c.Made, 7f);
            c.Hit(new Blow { Point = at, Direction = way, Damage = damage, Push = Mathf.Min(push, c.Body.mass * 4f), By = with });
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
