using UnityEngine;

namespace SwampMonsters
{
    /// <summary>A tall thing on four thin legs. Out of reach until you take the legs away.</summary>
    public class Stilt : Legged
    {
        public override string Title => "STILT";
        public override int Worth => 40;

        enum Act { Stalk, Wind, Strike, Recover }

        static readonly Color32 Bone = Paint.Hex(0xE9DDB8), Hide = Paint.Hex(0x3C8C84), Dark = Paint.Hex(0x36406E), Sock = Paint.Hex(0xF0742E), Beak = Paint.Hex(0xF7B733);
        static readonly Substance Meat = Substance.Flesh(Paint.Hex(0xFF4F6D), Paint.Hex(0x23284A), Paint.Hex(0xFFE9B8), 190f);

        protected Limb Neck;
        protected Chunk Head;
        Act act;
        float actEnds, cooldown = 1.5f, side = 1f;
        Vector3 strikeAt;
        bool landed;

        protected override void Assemble(Vector3 at, Quaternion turn)
        {
            StandHeight = 2.75f; WalkSpeed = 3.6f; Stride = 1.15f; StepTime = .34f; StepHeight = .8f; LegHertz = 6.5f; LegsNeeded = 3;
            Vitality = MaxVitality = 70f;
            Facing = turn * Vector3.forward;
            const float l1 = 1.75f, l2 = 2.55f;

            var body = Molds.Get("stilt.body", Meat, () => Paint.Beast(Hide, Hide, Bone), () => Shapes.Loft(7,
                new Ring(new Vector3(0, -.42f, .05f), .3f, .42f), new Ring(new Vector3(0, -.1f, 0), .56f, .8f, .2f), new Ring(new Vector3(0, .3f, -.12f), .4f, .55f), new Ring(new Vector3(0, .5f, -.3f), .1f, .16f)));
            var thigh = Molds.Get("stilt.thigh", Meat, () => Paint.Sock(Dark, Sock, -l1 * .72f), () => Molds.Segment(l1, .115f, .075f, 5, .72f));
            var shin = Molds.Get("stilt.shin", Meat, () => Paint.Sock(Dark, Bone, -l2 * .55f), () => Molds.Segment(l2, .09f, .035f, 5, .55f));

            at.y = Floor(at) + StandHeight;
            Core = Add(body, at, turn, Meat, Role.Core, 60f);
            for (int i = 0; i < 4; i++)
            {
                float x = i % 2 == 0 ? -1 : 1, z = i < 2 ? 1 : -1;
                AddLeg(Core, new Vector3(x * .42f, -.1f, z * .5f), new Vector3(x * 1.45f, 0, z * 1.55f), thigh, shin, l1, l2, Meat, 26f, i is 0 or 3 ? 0 : 1);
            }

            const float n1 = .95f, n2 = 1.05f;
            var nape = Molds.Get("stilt.nape", Meat, () => Paint.Plain(Hide), () => Molds.Segment(n1, .15f, .11f));
            var throat = Molds.Get("stilt.throat", Meat, () => Paint.Sock(Hide, Bone, -.6f), () => Molds.Segment(n2, .12f, .1f));
            var skull = Molds.Get("stilt.head", Meat, () => (n, p) => Paint.Vary(p.z > .3f ? Beak : p.y > .02f ? Hide : Bone, p, .05f), () => Shapes.Loft(6,
                new Ring(new Vector3(0, -.2f, .05f), .1f, .18f), new Ring(new Vector3(0, 0, .02f), .24f, .3f), new Ring(new Vector3(0, .18f, -.05f), .14f, .16f)));
            var beak = Molds.Get("stilt.beak", Meat, () => Paint.Plain(Beak), () => Shapes.Loft(4, new Ring(0, .13f, .11f), new Ring(-.35f, .08f, .07f), new Ring(-.78f, 0f)).Turned(-82, 0, 0));

            var socket = new Vector3(0, .15f, .62f);
            var tip = at + turn * new Vector3(0, .1f, 2f);
            Limb.Pose(Core.transform.TransformPoint(socket), tip, Vector3.up, n1, n2, out var knee, out var ru, out var rl);
            Neck = new Limb(Core, socket, Add(nape, Core.transform.TransformPoint(socket), ru, Meat, Role.Limb, 24f), Add(throat, knee, rl, Meat, Role.Limb, 24f), n1, n2);
            Head = Add(skull, Neck.Tip, turn, Meat, Role.Head, 22f);
            Head.BondTo(Neck.Lower, Neck.Tip, 175f);
            var bill = Add(beak, Head.transform.TransformPoint(0, -.02f, .22f), turn, Meat, Role.Head, 16f);
            bill.BondTo(Head, bill.transform.position, 0);
            Eye.Add(Head, new Vector3(-.19f, .08f, .12f), new Vector3(-1, .2f, .9f), .24f);
            Eye.Add(Head, new Vector3(.19f, .08f, .12f), new Vector3(1, .2f, .9f), .24f);
            side = Random.value < .5f ? -1 : 1;
        }

        protected override void Think(float dt)
        {
            cooldown -= dt * Fury.Haste;
            var prey = Target;
            var here = Position;
            Drive = Vector3.zero;
            var rest = Core.transform.TransformPoint(new Vector3(Mathf.Sin(Time.time * 1.3f) * .35f, .4f + Mathf.Sin(Time.time * 2.1f) * .15f, 1.5f));
            Vector3 aim = rest;
            float hertz = 2.2f;

            if (prey != null)
            {
                var to = (prey.Position - here).Flat();
                float dist = to.magnitude;
                var dir = to / Mathf.Max(.01f, dist);
                Facing = dir;
                // Somebody just overhead is worth stretching for. It comes in close and stands on tiptoe.
                float over = prey.Position.y - here.y;
                bool stretch = over > 1.2f;
                switch (act)
                {
                    case Act.Stalk:
                        float keep = stretch && over < 3.8f ? 1.5f : 2.5f;
                        Drive = dist > keep + .6f ? dir * WalkSpeed : dist < keep - .6f ? -dir * (WalkSpeed * .7f) : Vector3.zero;
                        Drive += Vector3.Cross(Vector3.up, dir) * (side * WalkSpeed * (dist < 9f ? .35f : .1f));
                        aim = rest + Vector3.ClampMagnitude((prey.Position + Vector3.up * 1.2f - rest) * .25f, .5f);
                        if (dist < 4.2f && over < 3.8f && cooldown <= 0 && InControl) { act = Act.Wind; actEnds = Time.time + .55f; Sfx.Play(Sound.Growl, here, .8f, 1.3f); }
                        break;
                    case Act.Wind:
                        aim = Core.transform.TransformPoint(new Vector3(0, 1.6f, .85f));
                        hertz = 4f; Lift = stretch ? .3f : -.25f;
                        if (dist > (stretch ? 1.4f : 2.4f)) Drive = dir * WalkSpeed;    // steps in as it rears back, or it would fall short
                        if (Time.time < actEnds - .05f) strikeAt = prey.Position + prey.Velocity * .12f + Vector3.up * .3f;    // then it is committed
                        if (Time.time > actEnds) { act = Act.Strike; actEnds = Time.time + .38f; landed = false; }
                        break;
                    case Act.Strike:
                        aim = strikeAt; hertz = 9f; Lift = stretch ? .75f : -.7f;
                        if (!landed && Head && Head.Owner == this && (Head.Centre + Head.transform.forward * .5f - prey.Position).magnitude < 1f)
                        {
                            landed = true;
                            prey.Hurt(16f, dir * 6f + Vector3.up * 2.5f, Title);
                        }
                        if (Time.time > actEnds) { act = Act.Recover; actEnds = Time.time + .7f; }
                        break;
                    case Act.Recover:
                        Lift = 0;
                        if (Time.time > actEnds) { act = Act.Stalk; cooldown = Random.Range(1f, 2.2f); side = -side; }
                        break;
                }
                if (!InControl) { act = Act.Stalk; Lift = 0; cooldown = Mathf.Max(cooldown, .8f); }
            }

            if (!Neck.HasUpper) return;
            if (Strength < .06f) { Neck.Relax(); return; }
            Neck.Stretch(aim, Core.transform.up, hertz * Mathf.Lerp(.4f, 1f, Strength));
            if (CanStand && Neck.Whole) Neck.Haul(aim, act == Act.Strike ? Vector3.zero : Core.Body.GetPointVelocity(aim), hertz * .5f, 160f * Strength);
            if (Head && Head.Owner == this && Head.Bonds.Count > 0)
            {
                // Beak first when it strikes. Otherwise it keeps an eye on you.
                var look = act == Act.Strike ? strikeAt - Neck.SocketWorld : prey != null ? prey.Position + Vector3.up * .4f - Head.Centre : Core.transform.forward;
                foreach (var b in Head.Bonds)
                    if (b.Child == Head) { b.Muscle(9f * Strength); b.Aim(Quaternion.LookRotation(look), b.Parent.transform.rotation); }
            }
        }
    }
}
