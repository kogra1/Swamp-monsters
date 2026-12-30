using UnityEngine;

namespace SwampMonsters
{
    /// <summary>
    /// The old one, with somebody's house on its back. Its ankles are thin under the greaves: crack one with the hammer, cut
    /// what is underneath, or run a wire round enough legs. Its heart is only in reach once it is down.
    /// </summary>
    public sealed class Grandfather : Legged
    {
        public override string Title => "GRANDFATHER";
        public override int Worth => 1000;
        protected override float LimbCost => .045f;

        enum Act { Stalk, Lift, Stomp, Rear, Peck, Brood }

        static readonly Color32 Hide = Paint.Hex(0x3A3566), HideTop = Paint.Hex(0x53608A), Moss = Paint.Hex(0x8FA23C), Bone = Paint.Hex(0xE9DDB8), Joint = Paint.Hex(0xE4572E), Beak = Paint.Hex(0xF7B733), Heart = Paint.Hex(0xFF5A3C, .8f),
            Greave = Paint.Hex(0xC98A2E), GreaveDark = Paint.Hex(0x8A4F2A), Plank = Paint.Hex(0xB07A55), PlankDark = Paint.Hex(0x7A4B4A), Roof = Paint.Hex(0xC4413A), Lit = Paint.Hex(0xFFD36B, 1f);
        static readonly Substance Meat = Substance.Flesh(Paint.Hex(0xFF5A6E), Paint.Hex(0x241F4A), Paint.Hex(0xFFE9B8), 62f, 1.5f), Sinew = Substance.Flesh(Paint.Hex(0xFF5A6E), Paint.Hex(0x241F4A), Paint.Hex(0xFFE9B8), 95f, 1.25f),
            Iron = Substance.Shell(Paint.Hex(0xE0A23C), 150f), Timber = new() { Name = "wood", Density = 34f, CutResistance = 9f, Hard = true, Goo = Paint.Hex(0xC98F5E), Inside = Substance.Wood.Inside };

        const float L1 = 3.5f, L2 = 5.1f, Quake = 5.6f;
        Limb neck;
        Chunk head;
        Act act;
        float actEnds, cooldown = 3f, brood = 9f;
        Leg stomper;
        Vector3 mark;
        bool landed, stood;
        float shaken, floored, steady;
        const float Footing = 2.4f, LongestDown = 4.5f, SteadyTime = 5f;

        /// <summary>Off its feet, with its heart near the ground.</summary>
        public bool Down => Core && Core.transform.position.y - Terra.At(Core.transform.position) < 3f;

        protected override void Assemble(Vector3 at, Quaternion turn)
        {
            StandHeight = 5.7f; WalkSpeed = 3.1f; Stride = 1.9f; StepTime = .62f; StepHeight = 1.5f; LegHertz = 4.2f; LegsNeeded = 4; TurnRate = 48f; Accel = 6f; Girth = 3.4f; GetUpTime = 2.6f; BindCount = 3; LegPower = 170f;
            Vitality = MaxVitality = 900f;
            Facing = turn * Vector3.forward;

            var body = Molds.Get("grand.body", Meat, () => (n, p) => n.y < -.5f ? Heart : Paint.Vary(n.y > .5f ? Moss : p.y > .2f ? HideTop : Hide, p, .09f), () => Shapes.Loft(8,
                new Ring(new Vector3(0, -.95f, .1f), .6f, .95f), new Ring(new Vector3(0, -.35f, 0), 1.45f, 2.05f, .2f), new Ring(new Vector3(0, .5f, -.1f), 1.3f, 1.8f), new Ring(new Vector3(0, .85f, -.2f), .9f, 1.35f)));
            var thigh = Molds.Get("grand.thigh", Sinew, () => Paint.Sock(Hide, Joint, -L1 * .78f, .09f), () => Molds.Segment(L1, .3f, .2f, 6, .78f));
            var shin = Molds.Get("grand.shin", Sinew, () => Paint.Sock(Hide, Bone, -L2 * .8f, .09f), () => Molds.Segment(L2, .23f, .1f, 6, .55f));
            var greave = Molds.Get("grand.greave", Iron, () => (n, p) => Paint.Vary(Mathf.Repeat(p.y * 1.7f, 1f) < .3f ? GreaveDark : Greave, p, .08f), () => Shapes.Loft(6, new Ring(-1.05f, .2f), new Ring(-.75f, .3f), new Ring(.6f, .36f), new Ring(.95f, .24f)));

            at.y = Floor(at) + StandHeight;
            Core = Add(body, at, turn, Meat, Role.Core, 900f);
            var t = Core.transform;
            for (int i = 0; i < 6; i++)
            {
                float x = i % 2 == 0 ? -1 : 1, z = 1 - i / 2;
                var leg = AddLeg(Core, new Vector3(x * 1.05f, -.2f, z * 1.35f), new Vector3(x * (z == 0 ? 3.7f : 3.1f), 0, z * 3.1f), thigh, shin, L1, L2, Sinew, 260f, (i / 2 + i % 2) % 2);
                var low = leg.Limb.Lower;
                var g = Add(greave, low.transform.TransformPoint(0, -L2 * .72f, 0), low.transform.rotation, Iron, Role.Plate, 70f);
                g.BondTo(low, g.transform.position, 0);
            }

            const float n1 = 2f, n2 = 2.3f;
            var nape = Molds.Get("grand.nape", Sinew, () => Paint.Plain(Hide, .09f), () => Molds.Segment(n1, .4f, .3f, 6));
            var throat = Molds.Get("grand.throat", Sinew, () => Paint.Sock(Hide, Bone, -1.4f, .09f), () => Molds.Segment(n2, .32f, .26f, 6));
            var skull = Molds.Get("grand.head", Meat, () => (n, p) => Paint.Vary(n.y > .5f ? Moss : p.y > .1f ? HideTop : Bone, p, .08f), () => Shapes.Loft(7,
                new Ring(new Vector3(0, -.5f, .15f), .28f, .45f), new Ring(new Vector3(0, 0, .05f), .62f, .78f), new Ring(new Vector3(0, .48f, -.12f), .36f, .42f)));
            var beak = Molds.Get("grand.beak", Meat, () => Paint.Plain(Beak), () => Shapes.Loft(5, new Ring(0, .33f, .28f), new Ring(-.9f, .2f, .17f), new Ring(-1.9f, 0f)).Turned(-80, 0, 0));
            var socket = new Vector3(0, .2f, 1.7f);
            var tip = at + turn * new Vector3(0, .8f, 4.4f);
            Limb.Pose(t.TransformPoint(socket), tip, Vector3.up, n1, n2, out var knee, out var ru, out var rl);
            neck = new Limb(Core, socket, Add(nape, t.TransformPoint(socket), ru, Sinew, Role.Limb, 300f), Add(throat, knee, rl, Sinew, Role.Limb, 300f), n1, n2);
            head = Add(skull, neck.Tip, turn, Meat, Role.Head, 300f);
            head.BondTo(neck.Lower, neck.Tip, 175f);
            var bill = Add(beak, head.transform.TransformPoint(0, -.05f, .6f), turn, Meat, Role.Head, 200f);
            bill.BondTo(head, bill.transform.position, 0);
            for (int s = -1; s <= 1; s += 2)
            {
                Eye.Add(head, new Vector3(s * .5f, .2f, .34f), new Vector3(s, .15f, .9f), .56f);
                Eye.Add(head, new Vector3(s * .34f, .4f, .3f), new Vector3(s * .7f, .8f, .8f), .26f);
            }
            House(t, turn);
        }

        void House(Transform t, Quaternion turn)
        {
            var walls = Molds.Get("grand.house", Timber, () => (n, p) => Mathf.Abs(n.y) > .7f ? PlankDark : Paint.Vary(Mathf.Repeat(p.y * 2.6f, 1f) < .16f ? PlankDark : Plank, p, .12f), () => Shapes.Box(new Vector3(1.7f, 1.6f, 1.9f), 1.12f, .1f, 4));
            var roof = Molds.Get("grand.roof", Timber, () => (n, p) => n.y < -.5f ? PlankDark : Paint.Vary(Roof, p, .14f), () =>
                new System.Collections.Generic.List<Vector3> { new(-1.35f, 0, -1.35f), new(1.35f, .1f, -1.35f), new(-1.35f, 0, 1.35f), new(1.35f, .1f, 1.35f), new(-.15f, 1.25f, -1.5f), new(.1f, 1.45f, 1.45f), new(-1.3f, .14f, -1.35f), new(1.3f, .24f, 1.35f) });
            var chimney = Molds.Get("grand.chimney", Timber, () => Paint.Plain(Paint.Hex(0x7C7488), .12f), () => Shapes.Box(new Vector3(.34f, 1.1f, .34f), .85f, .1f, 2));
            var house = Add(walls, t.TransformPoint(0, 1.55f, -.35f), turn * Quaternion.Euler(-4, 6, 5), Timber, Role.Prop, 220f);
            house.BondTo(Core, t.TransformPoint(0, .8f, -.35f), 0);
            var top = Add(roof, house.transform.TransformPoint(0, .78f, 0), house.transform.rotation * Quaternion.Euler(2, 0, -4), Timber, Role.Prop, 120f);
            top.BondTo(house, top.transform.position, 0);
            var pot = Add(chimney, top.transform.TransformPoint(.7f, .8f, -.5f), top.transform.rotation, Timber, Role.Prop, 60f);
            pot.BondTo(top, pot.transform.position, 0);

            // Somebody is still home.
            var m = new MeshPaint();
            for (int s = -1; s <= 1; s += 2)
            {
                Window(new Vector3(s * .42f, .12f, 1.02f), Vector3.right, .2f);
                Window(new Vector3(s * .92f, .1f, .2f), Vector3.forward * -s, .24f);
            }
            void Window(Vector3 c, Vector3 r, float w)
            {
                Vector3 u = Vector3.up * w * 1.2f, a = r * w;
                m.Quad(c - a - u, c - a + u, c + a + u, c + a - u, Lit, 0); m.Quad(c + a - u, c + a + u, c - a + u, c - a - u, Lit, 0);
            }
            var go = new GameObject("Windows");
            go.transform.SetParent(house.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = m.Build("Windows");
            go.AddComponent<MeshRenderer>().sharedMaterial = Look.Toon;
            house.Trimmings.Add(go.transform);
            var lamp = SwampWorld.Lamp(house.transform.TransformPoint(0, .2f, 2f), Paint.Hex(0xFFB84D), 12f, 1.3f, house.transform);
            house.Trimmings.Add(lamp.transform);
        }

        /// <summary>One good hit does not fell him. He has to be hit again before he has recovered from the last one.</summary>
        public override void Stagger(float seconds)
        {
            if (Stunned > 0) { if (floored < LongestDown) base.Stagger(Mathf.Min(seconds, .8f)); return; }
            if (Time.time < steady) return;
            shaken += seconds;
            if (shaken < Footing) return;
            shaken = 0;
            base.Stagger(1.8f);
        }

        protected override float Share(Chunk part) => part == Core ? (Down ? 1.5f : .35f) : part.Role == Role.Head ? .5f : part.Role == Role.Limb ? .12f : 0f;

        protected override void Think(float dt)
        {
            cooldown -= dt * Fury.Haste; brood -= dt;
            shaken = Mathf.MoveTowards(shaken, 0, dt * .22f);
            if (Stunned > 0) floored += dt;
            else if (floored > 0)
            {
                // Up he gets, for good or ill. Any wire he was tangled in goes.
                floored = 0;
                steady = Time.time + SteadyTime;
                Sfx.Play(Sound.Growl, Position, 1f, .6f);
                if (Time.time - BoundAt < 1.5f) Wire.Snap(this);
            }
            Drive = Vector3.zero;
            // Only a fall from standing counts. While it struggles to get up it goes past the mark many times.
            if (Core.transform.position.y - Terra.At(Core.transform.position) > StandHeight - 1.2f) stood = true;
            if (Down && stood) { stood = false; Tricks.Call("TIMBER", 100); Blast.Tremor(Core.Centre, 9f, 1f); Sfx.Play(Sound.Slam, Position, 1f, .55f); Feel.ShakeAt(Position, .9f, 40f); }

            var t = Core.transform;
            var rest = t.TransformPoint(new Vector3(Mathf.Sin(Time.time * .8f) * 1.1f, -2.4f + Mathf.Sin(Time.time * 1.3f) * .5f, 3.4f));
            var aim = rest;
            float hertz = 1.3f;
            var prey = Target;
            if (prey != null)
            {
                var to = (prey.Position - Position).Flat();
                float dist = to.magnitude;
                var dir = to / Mathf.Max(.01f, dist);
                Facing = dir;
                // He can peck at anybody up to the eaves of a house. Whoever is higher than that gets company instead.
                float up = prey.Position.y - Terra.At(prey.Position);
                bool grounded = up < 3.6f, beyond = up > StandHeight + 4.4f;
                if (beyond) brood -= dt * 1.5f;
                if (!InControl && act != Act.Stalk) Settle(1.5f);
                switch (act)
                {
                    case Act.Stalk:
                        Drive = dist > 6.5f ? dir * WalkSpeed : dist < 4f ? -dir * (WalkSpeed * .6f) : Vector3.Cross(Vector3.up, dir) * (WalkSpeed * .4f);
                        aim = rest + Vector3.ClampMagnitude((prey.Position + Vector3.up * 2f - rest) * .15f, 1.8f);     // any further, and his neck would drag him along
                        if (cooldown > 0 || !InControl) break;
                        if (brood <= 0 && Creature.All.Count < 7 && (!beyond || dist < 16f)) { act = Act.Brood; actEnds = Time.time + 1.2f; Sfx.Play(Sound.Growl, Position, 1f, .4f); }
                        else if (dist < 9.5f && !beyond && (!grounded || Random.value < .5f)) { act = Act.Rear; actEnds = Time.time + .8f; Sfx.Play(Sound.Growl, Position, 1f, .5f); }
                        else if (dist < 12f && grounded && Pick(prey.Position)) { act = Act.Lift; actEnds = Time.time + .75f; Sfx.Play(Sound.Growl, Position, 1f, .45f); }
                        break;
                    case Act.Lift:
                        // One foot goes up over your head. That is your cue.
                        if (Time.time < actEnds - .28f) mark = prey.Position + prey.Velocity * .2f;
                        Hang(mark + Vector3.up * 3.6f);
                        if (Time.time > actEnds) { act = Act.Stomp; actEnds = Time.time + .16f; }
                        break;
                    case Act.Stomp:
                        Hang(new Vector3(mark.x, Mathf.Lerp(Floor(mark), Floor(mark) + 3.6f, Mathf.Clamp01((actEnds - Time.time) / .16f)), mark.z));
                        if (Time.time < actEnds) break;
                        mark.y = Floor(mark);
                        Blast.Tremor(mark, Quake, 1f);
                        Feel.ShakeAt(mark, .75f, 26f);
                        if (grounded && Maths.FlatDistance(prey.Position, mark) < 1.5f) prey.Hurt(34f, dir * 7f + Vector3.up * 5f, Title);
                        if (stomper != null) { stomper.Stepping = false; stomper.Foot = mark; }
                        Settle(Random.Range(1.2f, 2.4f));
                        break;
                    case Act.Rear:
                        aim = t.TransformPoint(new Vector3(0, 3.3f, 2.4f)); hertz = 2.4f;
                        if (Time.time < actEnds - .08f) mark = prey.Position + prey.Velocity * .16f + Vector3.up * .2f;    // then he is committed
                        if (Time.time > actEnds) { act = Act.Peck; actEnds = Time.time + .6f; landed = false; }
                        break;
                    case Act.Peck:
                        aim = mark; hertz = 6f; Lift = Mathf.Clamp(mark.y - Terra.At(mark) - StandHeight + 2f, -2.1f, .5f);
                        if (!landed && head && head.Owner == this && (head.transform.TransformPoint(0, -.1f, 1.6f) - prey.Position).magnitude < 1.5f) { landed = true; prey.Hurt(24f, dir * 9f + Vector3.up * 4f, Title); }
                        if (Time.time > actEnds) { Lift = 0; Settle(Random.Range(1f, 2f)); }
                        break;
                    case Act.Brood:
                        Lift = -.5f;
                        if (Time.time < actEnds) break;
                        for (int i = 0; i < 3; i++)
                        {
                            // Off the back, or from his shoulders and the ridge of the roof if they are to go up.
                            var from = t.TransformPoint(!beyond ? new Vector3((i - 1) * 1.2f, 1.6f, -2.4f) : i == 1 ? new Vector3(0, 4.7f, -.3f) : new Vector3((i - 1) * 2.1f, 1.7f, 1f));
                            var k = Spawn<Tick>(from, Random.value * 360f);
                            foreach (var p in k.Parts) p.transform.position += Vector3.up * (from.y - k.Core.transform.position.y);
                            if (!beyond) { k.Leap(-t.forward * 4f + t.right * ((i - 1) * 4f) + Vector3.up * 6f); continue; }
                            // Up you go, one after the other.
                            k.Leap(Maths.Jump(k.Position, prey.Position + new Vector3(Mathf.Cos(i * 2.1f), .4f, Mathf.Sin(i * 2.1f)) * 1.3f, .6f, out float flight), flight + .1f);
                        }
                        Sfx.Play(Sound.Pop, Position, 1f, .7f);
                        brood = 16f;
                        Settle(1.5f);
                        break;
                }
            }

            if (!neck.HasUpper) return;
            if (Strength < .06f) { neck.Relax(); return; }
            neck.Stretch(aim, Core.transform.up, hertz * Mathf.Lerp(.4f, 1f, Strength));
            if (CanStand && neck.Whole) neck.Haul(aim, act == Act.Peck ? Vector3.zero : Core.Body.GetPointVelocity(aim), act == Act.Peck ? 3.2f : hertz * .6f, 260f * Strength);
            if (head && head.Owner == this)
            {
                var look = act == Act.Peck ? mark - neck.SocketWorld : prey != null ? prey.Position + Vector3.up * .4f - head.Centre : t.forward;
                foreach (var b in head.Bonds)
                    if (b.Child == head) { b.Muscle(9f * Strength); b.Aim(Quaternion.LookRotation(look), b.Parent.transform.rotation); }
            }
        }

        void Settle(float rest) { act = Act.Stalk; cooldown = rest; Lift = 0; stomper = null; }

        /// <summary>Chooses the front foot nearest the target, if any can reach.</summary>
        bool Pick(Vector3 at)
        {
            stomper = null;
            float best = L1 + L2 - 1f;
            foreach (var l in Legs)
            {
                if (!l.Limb.Whole || l.Stepping || l.Rest.z < -1f) continue;
                float d = (l.Limb.SocketWorld - at).magnitude;
                if (d < best) { best = d; stomper = l; }
            }
            mark = at;
            return stomper != null;
        }

        void Hang(Vector3 at)
        {
            if (stomper == null || !stomper.Limb.Whole) { Settle(1f); return; }
            stomper.Stepping = true; stomper.Phase = 0; stomper.From = stomper.To = stomper.Foot = at;
        }

        protected override void Footfall(Leg l)
        {
            base.Footfall(l);
            Fx.Dust(l.Foot, .7f);
            Feel.ShakeAt(l.Foot, .2f, 22f);
        }

        protected override void OnDeath(Source by)
        {
            base.OnDeath(by);
            if (!Core) return;
            Feel.Slow(.2f, 2.2f); Feel.Shake(1f);
            for (int i = 0; i < 4; i++) Fx.Goo(Core.Centre + Random.insideUnitSphere * 1.4f, Random.onUnitSphere + Vector3.up, Meat, 60f);
        }
    }
}
