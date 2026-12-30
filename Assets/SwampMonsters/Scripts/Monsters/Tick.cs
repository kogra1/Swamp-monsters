using UnityEngine;

namespace SwampMonsters
{
    /// <summary>Small, quick, and jumps at your face. Also makes a fine projectile.</summary>
    public sealed class Tick : Legged
    {
        public override string Title => "TICK";
        public override int Worth => 10;
        protected override float LimbCost => .06f;

        static readonly Color32 Red = Paint.Hex(0xD9304F), Deep = Paint.Hex(0x8E1B45), Cream = Paint.Hex(0xF7C98B), Shank = Paint.Hex(0x4A2A5E);
        static readonly Substance Meat = Substance.Flesh(Paint.Hex(0xB8E04A), Paint.Hex(0x8E1B45), Paint.Hex(0xF2FFB0), 210f, .3f);

        public override bool Jumps => true;
        /// <summary>How far up it can leap. The lower platforms are in reach; the ones between the big trees are not.</summary>
        const float Highest = 9.5f;

        float cooldown, circle, leapEnds;
        bool crouched, bit;

        protected override void Assemble(Vector3 at, Quaternion turn)
        {
            StandHeight = .46f; WalkSpeed = 5.6f; Stride = .3f; StepTime = .11f; StepHeight = .16f; LegHertz = 9f; LegsNeeded = 4; TurnRate = 420f; Accel = 30f;
            Skitters = true; GetUpTime = .45f;
            Vitality = MaxVitality = 14f;
            Facing = turn * Vector3.forward;
            cooldown = Random.Range(.6f, 2f);
            circle = Random.Range(-1f, 1f);
            const float l1 = .36f, l2 = .52f;

            var body = Molds.Get("tick.body", Meat, () => Paint.Beast(Red, Deep, Cream), () => Shapes.Loft(7,
                new Ring(new Vector3(0, -.17f, 0), .16f, .22f), new Ring(new Vector3(0, -.02f, -.03f), .3f, .4f, .2f), new Ring(new Vector3(0, .17f, -.08f), .2f, .27f), new Ring(new Vector3(0, .24f, -.1f), .05f, .07f)));
            var fang = Molds.Get("tick.fang", Meat, () => Paint.Plain(Cream), () => Shapes.Loft(4, new Ring(0, .05f), new Ring(-.2f, 0f)).Turned(-60, 0, 0));
            var thigh = Molds.Get("tick.thigh", Meat, () => Paint.Plain(Shank), () => Molds.Segment(l1, .045f, .03f, 4));
            var shin = Molds.Get("tick.shin", Meat, () => Paint.Sock(Shank, Red, -l2 * .55f), () => Molds.Segment(l2, .035f, .014f, 4, .55f));

            at.y = Floor(at) + StandHeight;
            Core = Add(body, at, turn, Meat, Role.Core, 14f);
            for (int i = 0; i < 6; i++)
            {
                float x = i % 2 == 0 ? -1 : 1, z = 1 - i / 2;
                AddLeg(Core, new Vector3(x * .22f, -.03f, z * .2f), new Vector3(x * (z == 0 ? .66f : .55f), 0, z * .5f), thigh, shin, l1, l2, Meat, 5f, (i / 2 + i % 2) % 2);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                var f = Add(fang, Core.transform.TransformPoint(s * .09f, -.08f, .34f), turn, Meat, Role.Head, 4f);
                f.BondTo(Core, f.transform.position, 0);
                Eye.Add(Core, new Vector3(s * .13f, .1f, .24f), new Vector3(s * .35f, .3f, 1f), .19f);
            }
        }

        /// <summary>Thrown clear of whatever it was sitting on.</summary>
        public void Leap(Vector3 velocity, float seconds = .7f)
        {
            AirborneUntil = Time.time + seconds;
            cooldown = seconds + .5f;
            foreach (var p in Parts) p.Body.linearVelocity = velocity;
        }

        /// <summary>Whether it would get there without hitting its head on the way.</summary>
        bool Free(Vector3 velocity, float seconds)
        {
            const int steps = 8;
            var at = Position;
            for (int i = 1; i <= steps; i++)
            {
                float t = seconds * .94f * i / steps;
                var next = Position + velocity * t + Physics.gravity * (t * t * .5f);
                if (Physics.SphereCast(at, .28f, next - at, out _, (next - at).magnitude, Layers.Scenery, QueryTriggerInteraction.Ignore)) return false;
                at = next;
            }
            return true;
        }

        Vector3 Aim(IPrey prey, float dist, out float seconds)
        {
            float least = Mathf.Clamp(dist / 11f, .32f, .62f);
            return Maths.Jump(Position, prey.Position + prey.Velocity * (least * .1f) + Vector3.up * .35f, least, out seconds);
        }

        protected override void Think(float dt)
        {
            cooldown -= crouched ? dt : dt * Fury.Haste;
            Drive = Vector3.zero;
            var prey = Target;
            if (prey == null) { Facing = Quaternion.Euler(0, 40f * dt, 0) * Facing; return; }
            var to = (prey.Position - Position).Flat();
            float dist = to.magnitude;
            var dir = to / Mathf.Max(.01f, dist);
            // To get up to somebody it needs a run at it, from far enough out to come down on top.
            float up = prey.Position.y - Position.y, ring = up > 2f && up < Highest ? Mathf.Min(8.5f, 4.6f + up * .45f) : 4f;

            if (Time.time < leapEnds)
            {
                if (!bit && (prey.Position - Position).magnitude < 1.05f)
                {
                    bit = true;
                    prey.Hurt(8f, dir * 3.5f, Title);
                    Fling(-dir * (aloft ? 3f : 7f) + Vector3.up * 2f - Core.Body.linearVelocity * .6f);
                }
                return;
            }
            Facing = dir;
            if (!InControl) { crouched = false; Lift = 0; return; }

            if (crouched)
            {
                Lift = -.2f;
                if (cooldown > 0) return;
                crouched = false; Lift = 0; bit = false;
                var v = Aim(prey, dist, out float t);
                leapEnds = AirborneUntil = Time.time + t + .12f;
                foreach (var p in Parts) p.Body.linearVelocity = v;
                cooldown = Random.Range(1.4f, 2.8f);
                Sfx.Play(Sound.Shriek, Position, .5f, 1.9f);
                return;
            }
            if (dist < ring + 1.5f && up < Highest && cooldown <= 0)
            {
                if (Free(Aim(prey, dist, out float t), t)) { crouched = true; cooldown = .38f; return; }
                cooldown = .2f;      // not from here
            }
            float near = dist < ring + 2f ? 1f : .35f;
            Drive = (dir * (dist > ring ? 1f : dist < ring - 1.6f ? -.8f : .1f) + Vector3.Cross(Vector3.up, dir) * (circle * near)).normalized * WalkSpeed;
            if (Random.value < dt * .5f) circle = -circle;
        }
    }
}
