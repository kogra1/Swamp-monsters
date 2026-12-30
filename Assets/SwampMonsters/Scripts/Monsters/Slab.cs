using UnityEngine;

namespace SwampMonsters
{
    /// <summary>
    /// Half a tonne of bad temper under seven plates. The sword skates off, but the plates crack under the hammer, the belly
    /// is soft once it is on its back, and it cannot tell a tree from a person when it charges.
    /// </summary>
    public sealed class Slab : Legged
    {
        public override string Title => "SLAB";
        public override int Worth => 80;

        enum Act { Roam, Paw, Charge }

        static readonly Color32 Hide = Paint.Hex(0x8E3A6B), Under = Paint.Hex(0xFFA07A), Plate = Paint.Hex(0x7E9BB5), PlateTop = Paint.Hex(0xB8CBD2), Moss = Paint.Hex(0xA9B045), Horn = Paint.Hex(0xF6E3B0), Dark = Paint.Hex(0x3E2450);
        static readonly Substance Meat = Substance.Flesh(Paint.Hex(0xFF6FA0), Paint.Hex(0x5C2350), Paint.Hex(0xFFE1C4), 118f);
        static readonly Substance Armour = Substance.Shell(Paint.Hex(0x9DB4C4), 235f);

        const float ChargeSpeed = 12.5f;
        Act act;
        float actEnds, cooldown = 2f;
        Vector3 way;
        bool gored;

        protected override void Assemble(Vector3 at, Quaternion turn)
        {
            StandHeight = 1.02f; WalkSpeed = 2.7f; Stride = .55f; StepTime = .24f; StepHeight = .28f; LegHertz = 8f; TurnRate = 85f; Accel = 16f; Girth = 1.7f; GetUpTime = 1.3f; KneeLift = .5f;
            Vitality = MaxVitality = 170f;
            Facing = turn * Vector3.forward;
            const float l1 = .52f, l2 = .68f;

            var body = Molds.Get("slab.body", Meat, () => (n, p) => Paint.Vary(n.y < -.35f ? Under : p.y < -.15f && Mathf.Abs(n.z) < .7f ? Hide : n.y > .45f ? Paint.Hex(0xC24F7E) : Hide, p, .08f), () => Shapes.Loft(8,
                new Ring(new Vector3(0, -.44f, 0), .5f, .85f), new Ring(new Vector3(0, -.12f, 0), .84f, 1.28f), new Ring(new Vector3(0, .26f, -.06f), .78f, 1.18f), new Ring(new Vector3(0, .5f, -.12f), .42f, .74f)));
            var skull = Molds.Get("slab.head", Meat, () => (n, p) => Paint.Vary(n.y < -.3f ? Under : Hide, p, .08f), () => Shapes.Loft(6,
                new Ring(new Vector3(0, -.3f, .1f), .26f, .34f), new Ring(new Vector3(0, 0, .05f), .42f, .5f), new Ring(new Vector3(0, .26f, -.08f), .3f, .3f)));
            var tusk = Molds.Get("slab.tusk", Meat, () => Paint.Plain(Horn), () => Shapes.Loft(5, new Ring(0, .085f), new Ring(new Vector3(0, .26f, .05f), .06f, .06f), new Ring(new Vector3(0, .52f, .2f), 0f, 0f)));
            var plate = Molds.Get("slab.plate", Armour, () => (n, p) => Paint.Vary(n.y > .7f ? (Mathf.Repeat(p.x * 3.7f + p.z * 5.3f, 1f) < .28f ? Moss : PlateTop) : Plate, p, .1f), () => Shapes.Loft(6,
                new Ring(-.09f, .5f, .5f), new Ring(.04f, .47f, .46f), new Ring(new Vector3(0, .15f, -.08f), .24f, .26f)));
            var ram = Molds.Get("slab.ram", Armour, () => (n, p) => Paint.Vary(n.z > .5f ? PlateTop : Plate, p, .1f), () => Shapes.Loft(6,
                new Ring(-.1f, .46f, .36f), new Ring(.06f, .42f, .32f), new Ring(.17f, .2f, .17f)).Turned(78, 0, 0));
            var thigh = Molds.Get("slab.thigh", Meat, () => Paint.Plain(Hide), () => Molds.Segment(l1, .21f, .16f, 6));
            var shin = Molds.Get("slab.shin", Meat, () => Paint.Sock(Hide, Dark, -l2 * .6f), () => Shapes.Loft(6, new Ring(.1f, .1f), new Ring(-.05f, .155f), new Ring(-l2 * .6f, .13f), new Ring(-l2 * .72f, .18f), new Ring(-l2, .19f)));

            at.y = Floor(at) + StandHeight;
            Core = Add(body, at, turn, Meat, Role.Core, 200f);
            for (int i = 0; i < 4; i++)
            {
                float x = i % 2 == 0 ? -1 : 1, z = i < 2 ? 1 : -1;
                AddLeg(Core, new Vector3(x * .56f, -.14f, z * .72f), new Vector3(x * .82f, 0, z * .86f), thigh, shin, l1, l2, Meat, 90f, i is 0 or 3 ? 0 : 1);
            }
            var t = Core.transform;
            var head = Add(skull, t.TransformPoint(0, .02f, 1.36f), turn, Meat, Role.Head, 80f);
            head.BondTo(Core, t.TransformPoint(0, .02f, 1.05f), 0);
            for (int s = -1; s <= 1; s += 2)
            {
                var k = Add(tusk, head.transform.TransformPoint(s * .3f, -.12f, .36f), turn * Quaternion.Euler(18, 0, s * -28), Meat, Role.Head, 30f);
                k.BondTo(head, k.transform.position, 0);
                Eye.Add(head, new Vector3(s * .33f, .1f, .28f), new Vector3(s * .9f, .25f, .8f), .2f);
                // Three pairs of plates down the back, sloping like a roof.
                for (int i = 0; i < 3; i++)
                {
                    var p = new Vector3(s * .46f, .44f - i * .035f, .66f - i * .62f);
                    Weld(plate, p, Quaternion.Euler(8 - i * 7, s * 8, s * -30));
                }
            }
            var front = Add(ram, head.transform.TransformPoint(0, .1f, .42f), turn, Armour, Role.Plate, 60f);
            front.BondTo(head, front.transform.position, 0);

            void Weld(Mold m, Vector3 p, Quaternion r)
            {
                var c = Add(m, t.TransformPoint(p), turn * r, Armour, Role.Plate, 48f);
                c.BondTo(Core, c.transform.position, 0);
            }
        }

        /// <summary>On its back, the soft side is up.</summary>
        bool Flipped => Core.transform.up.y < .2f;
        protected override float Share(Chunk part) => base.Share(part) * (part == Core && Flipped ? 1.6f : 1f);

        protected override void Think(float dt)
        {
            cooldown -= dt * Fury.Haste;
            Drive = Vector3.zero;
            if (!InControl && act != Act.Roam) Calm(1.2f);
            var prey = Target;
            if (prey == null) { if (act != Act.Roam) Calm(1f); return; }
            var to = (prey.Position - Position).Flat();
            float dist = to.magnitude;
            var dir = to / Mathf.Max(.01f, dist);
            float facing = Vector3.Dot(Core.transform.forward.Flat().normalized, dir);
            bool level = Mathf.Abs(prey.Position.y - Position.y) < 2.2f;      // it can do nothing about somebody in a tree

            switch (act)
            {
                case Act.Roam:
                    Facing = dir;
                    // Up close it bites. Further off it circles until it can charge, unless something is in the way of that.
                    bool circles = dist is >= 5f and <= 9f && (!level || Terra.Clear(Position, prey.Position, 1f));
                    Drive = circles ? Vector3.Cross(Vector3.up, dir) * (WalkSpeed * .6f) : dir * (dist < 5f ? WalkSpeed * .8f : WalkSpeed);
                    if (level && Reaches(to, Core.transform.forward.Flat().normalized) && cooldown < .2f && InControl) { cooldown = 1.6f; prey.Hurt(14f, dir * 8f + Vector3.up * 3f, Title); Core.Body.AddForce(dir * 2.5f, ForceMode.VelocityChange); }
                    if (cooldown <= 0 && dist is > 4f and < 20f && facing > .8f && level && InControl && Terra.Clear(Position, prey.Position, 1f)) { act = Act.Paw; actEnds = Time.time + .95f; Sfx.Play(Sound.Growl, Position, 1f, .6f); }
                    break;
                case Act.Paw:
                    Facing = dir; Lift = -.16f;
                    if (Random.value < dt * 9f) Fx.Dust(Core.transform.TransformPoint(Random.Range(-.6f, .6f), -.9f, .8f), .3f);
                    if (Time.time < actEnds) break;
                    way = (prey.Position + prey.Velocity * (dist / ChargeSpeed * Random.Range(.6f, 1.05f)) - Position).Flat().normalized;
                    act = Act.Charge; actEnds = Time.time + Mathf.Clamp(dist / ChargeSpeed + .9f, 1.2f, 2.6f);
                    Gallop = true; gored = false; Accel = 34f; StepTime = .1f; TurnRate = 260f;
                    break;
                case Act.Charge:
                    // It leans toward you, but not by much. Side-stepping works.
                    way = Vector3.RotateTowards(way, dir, (dist > 3f ? .42f : 0f) * dt, 0);
                    Facing = way; Drive = way * ChargeSpeed; Lift = -.05f;
                    if (Random.value < dt * 16f) Fx.Dust(Core.transform.TransformPoint(Random.Range(-.6f, .6f), -.9f, -.9f), .45f);
                    if (!gored && level && Reaches(to, way))
                    {
                        gored = true;
                        prey.Hurt(26f, way * 11f + Vector3.up * 5.5f, Title);
                    }
                    if (Time.time > actEnds) Calm(Random.Range(1.6f, 3f));
                    break;
            }
        }

        /// <summary>Whether you are close in front of its snout, and no further to the side than its shoulders.</summary>
        static bool Reaches(Vector3 to, Vector3 ahead) => Vector3.Dot(to, ahead) is > 0 and < 2.7f && Vector3.Cross(to, ahead).magnitude < 1.4f;

        void Calm(float rest)
        {
            act = Act.Roam; cooldown = rest; Lift = 0;
            Gallop = false; Accel = 16f; StepTime = .24f; TurnRate = 85f;
        }

        public override void Bumped(Chunk part, Collision hit, float speed)
        {
            if (act != Act.Charge || speed < 6f || hit.rigidbody || Mathf.Abs(hit.GetContact(0).normal.y) > .55f) return;
            Calm(2.5f);
            Stagger(3.2f);
            Fling(hit.GetContact(0).normal * 3.5f + Vector3.up * 4.5f);
            Core.Body.AddTorque(Core.transform.right * -4f + Core.transform.forward * Random.Range(-3f, 3f), ForceMode.VelocityChange);
            Fx.Star(hit.GetContact(0).point, 2f); Fx.Dust(hit.GetContact(0).point, 1.2f);
            Sfx.Play(Sound.Slam, Position, 1f, .8f);
            Feel.ShakeAt(Position, .5f, 22f);
            Tricks.Call("OLÉ", 20);
            Drain(26f, Source.Impact);
            foreach (var p in Parts.ToArray())
                if (p && p.Role == Role.Plate) { p.Hit(new Blow { Point = p.Centre, Direction = -way, Damage = 30f, By = Source.Impact }); break; }
        }
    }
}
