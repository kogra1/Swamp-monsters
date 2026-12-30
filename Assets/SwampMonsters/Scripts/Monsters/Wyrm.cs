using System.Collections.Generic;
using UnityEngine;

namespace SwampMonsters
{
    /// <summary>
    /// A chain of fat links. Cut it and both ends keep coming, as long as they have three links to rub together, so think
    /// about where you cut. Stubs of one or two links are dead meat.
    /// </summary>
    public sealed class Wyrm : Creature
    {
        public override string Title => "WYRM";
        public override int Worth => 15 + Chain.Count * 5;

        const int Links = 9, Enough = 3;
        const float Gap = .56f, VitalityPerLink = 10f;

        enum Act { Slither, Rear, Lunge }

        static readonly Color32 Lime = Paint.Hex(0xA8D23C), Violet = Paint.Hex(0x5B3A9E), Belly = Paint.Hex(0xF6E58A), Maw = Paint.Hex(0xFF4F7B);
        static readonly Substance Meat = Substance.Flesh(Paint.Hex(0xFF7BD0), Paint.Hex(0x3F2A78), Paint.Hex(0xFFE3F4), 105f, .42f);

        /// <summary>Front to back.</summary>
        readonly List<Chunk> chain = new();
        List<Chunk> Chain { get { chain.RemoveAll(c => !c || c.Owner != this); return chain; } }

        Act act;
        float actEnds, cooldown, phase, side = 1;
        bool bit;
        Vector3 heading = Vector3.forward;
        float pace = 1f;
        protected override void Hurry(float times) => pace = times;

        static float Girth(int i, int n) => i == 0 ? .34f : Mathf.Lerp(.33f, .13f, Mathf.Pow(i / (n - 1f), 1.6f));

        protected override void Assemble(Vector3 at, Quaternion turn)
        {
            Vitality = MaxVitality = VitalityPerLink * Links;
            GetUpTime = .5f;
            heading = turn * Vector3.forward;
            var lie = Quaternion.Euler(90, 0, 0);
            Chunk last = null;
            for (int i = 0; i < Links; i++)
            {
                float r = Girth(i, Links), back = Girth(Mathf.Min(i + 1, Links - 1), Links);
                bool stripe = i % 2 == 1;
                Mold m = i == 0
                    ? Molds.Get("wyrm.head", Meat, () => (n, p) => n.z > .75f ? Maw : Paint.Vary(p.y < -.08f ? Belly : p.z < -.05f ? Violet : Lime, p, .07f), () => Shapes.Loft(7,
                        new Ring(new Vector3(0, -.32f, 0), .27f, .27f), new Ring(new Vector3(0, -.02f, -.03f), .37f, .36f), new Ring(new Vector3(0, .3f, .02f), .27f, .22f), new Ring(new Vector3(0, .4f, .04f), .15f, .12f)).Turned(lie))
                    : Molds.Get("wyrm.link" + i, Meat, () => (n, p) => Paint.Vary(p.y < -r * .55f ? Belly : stripe ? Violet : Lime, p, .07f), () => Shapes.Loft(7,
                        new Ring(new Vector3(0, -.3f, 0), back * .72f, back * .72f), new Ring(0f, r), new Ring(new Vector3(0, .3f, 0), r * .74f, r * .74f)).Turned(lie));
                var p = at - heading * (i * Gap);
                p.y = Floor(p) + r;
                var c = Add(m, p, turn, Meat, i == 0 ? Role.Core : Role.Limb, 40f);
                c.Body.angularDamping = 1.2f;
                chain.Add(c);
                if (last) c.BondTo(last, (last.transform.position + p) * .5f, 48f);
                last = c;
            }
            Core = chain[0];
            Face(Core, true);
            phase = Random.value * 9f;
            cooldown = Random.Range(1f, 2.5f);
        }

        static float Floor(Vector3 p) => Mathf.Max(Terra.Floor(p), Terra.WaterLevel - .25f);

        static void Face(Chunk on, bool born)
        {
            float r = Mathf.Max(.13f, on.Poly.Bounds.extents.x);
            float front = on.Poly.Bounds.max.z;
            for (int s = -1; s <= 1; s += 2)
                Eye.Add(on, new Vector3(s * r * .62f, r * .62f, front - (born ? .3f : .1f)), new Vector3(s * .5f, .55f, 1f), Mathf.Clamp(r * .72f, .14f, .26f));
        }

        protected override float Share(Chunk part) => part.Role == Role.Core ? 1f : .8f;
        protected override float LimbCost => 0f;       // losing length is its own punishment

        protected override void Think(float dt)
        {
            var links = Chain;
            if (links.Count == 0) return;
            cooldown -= dt * Fury.Haste;
            phase += dt * (act == Act.Slither ? 5.5f : 2f);
            float quick = Mathf.Lerp(1.35f, 1f, Mathf.Clamp01((links.Count - 3) / 5f)), speed = 4.4f * pace * quick * Strength;   // short ones are livelier
            var prey = Target;
            var want = heading;
            float dist = 99f, rear = 0;

            if (prey != null)
            {
                var to = (prey.Position - Core.Centre).Flat();
                dist = to.magnitude;
                var dir = to / Mathf.Max(.01f, dist);
                want = dir;
                switch (act)
                {
                    case Act.Slither:
                        // Circles in rather than coming straight.
                        want = (dir + Vector3.Cross(Vector3.up, dir) * (side * (dist > 7f ? .55f : 1.3f))).normalized;
                        if (dist < 6.5f && prey.Position.y - Core.Centre.y < 3.4f && cooldown <= 0 && InControl) { act = Act.Rear; actEnds = Time.time + .6f; Sfx.Play(Sound.Hiss, Position, .9f, 1f); }
                        break;
                    case Act.Rear:
                        speed *= .15f; rear = 1f;
                        if (Time.time > actEnds)
                        {
                            act = Act.Lunge; actEnds = Time.time + .5f; bit = false; rear = 0;
                            var v = Maths.Lob(Core.Centre, prey.Position + prey.Velocity * .06f + Vector3.up * .2f, Mathf.Clamp(dist / 14f, .26f, .5f));
                            // All of it leaps. If only the front did, the rest would drag it down halfway.
                            for (int i = 0; i < links.Count; i++) links[i].Body.linearVelocity = v * (1f - .3f * i / links.Count);
                        }
                        break;
                    case Act.Lunge:
                        speed = 0;
                        if (!bit && (Core.Centre - prey.Position).magnitude < 1.15f) { bit = true; prey.Hurt(13f, dir * 5f + Vector3.up * 2f, Title); }
                        if (Time.time > actEnds) { act = Act.Slither; cooldown = Random.Range(1.6f, 3f); side = -side; }
                        break;
                }
            }
            if (!InControl) { act = Act.Slither; cooldown = Mathf.Max(cooldown, .7f); if (Strength < .1f) { foreach (var c in links) Loosen(c); return; } }

            want = Terra.Steer(Core.Centre, want * speed, .6f);
            Squeeze(Pass.Nothing, want);
            if (want.sqrMagnitude > .01f) heading = Vector3.RotateTowards(heading, want.normalized, 3.2f * dt, 0);

            for (int i = 0; i < links.Count; i++)
            {
                var c = links[i];
                var body = c.Body;
                var f = c.transform.forward;
                float r = Mathf.Max(.1f, c.AxisRadius), high = c.Centre.y - Floor(c.Centre);
                foreach (var b in c.Bonds)
                    if (b.Child == c && b.Parent.Owner == this)
                    {
                        // Each link bends a little later than the one before, and that wave is what it swims on.
                        float bend = Mathf.Sin(phase - i * .95f) * 17f * Strength;
                        b.Muscle(3.2f * Strength);
                        b.Aim(b.Parent.transform.rotation * Quaternion.Euler(0, bend, 0), b.Parent.transform.rotation);
                    }
                if (high < 0) body.AddForce(Vector3.up * (-high * 90f - body.linearVelocity.y * 4f), ForceMode.Acceleration);   // buoyant
                bool lifted = rear > 0 && i < 3;
                if (high > r * 2.2f && !lifted) continue;
                var v = body.linearVelocity;
                if (i == 0 && act != Act.Lunge)
                {
                    var target = heading * speed + Vector3.Cross(Vector3.up, heading) * (Mathf.Cos(phase) * speed * .35f);
                    float climb = Mathf.Clamp((Floor(c.Centre + heading * .8f) - Floor(c.Centre)) / .8f, 0, 1.3f);
                    body.AddForce((Vector3.ClampMagnitude((target - v.Flat()) * 9f, 42f) - Physics.gravity * (climb * 1.4f)) * Strength, ForceMode.Acceleration);
                    var look = Quaternion.LookRotation(rear > 0 && prey != null ? prey.Position - c.Centre : heading + Vector3.up * (.12f + climb)) * Quaternion.Inverse(c.transform.rotation);
                    look.ToAngleAxis(out float a, out var axis);
                    if (a > 180) a -= 360;
                    if (axis.Finite()) body.AddTorque(axis * (a * Mathf.Deg2Rad * 90f) - body.angularVelocity * 14f, ForceMode.Acceleration);
                }
                else if (act != Act.Lunge)
                {
                    // Slides easily along its length and hardly at all sideways, and uphill is no harder than on the flat.
                    var across = Vector3.Cross(Vector3.up, f);
                    float pull = Mathf.Clamp((speed - Vector3.Dot(v, f)) * 4f, -12f, 14f) - Physics.gravity.y * Mathf.Max(0, f.y) * Strength;
                    body.AddForce(f * pull - across * (Vector3.Dot(v, across) * 5f), ForceMode.Acceleration);
                }
                if (lifted)
                {
                    float up = Mathf.Lerp(1.75f, .75f, i / 2f);
                    body.AddForce(Vector3.up * (-Physics.gravity.y * 1.6f + (up - high) * 60f - v.y * 12f) - v.Flat() * 5f, ForceMode.Acceleration);
                }
            }
        }

        static void Loosen(Chunk c) { foreach (var b in c.Bonds) if (b.Child == c) b.Muscle(.4f); }

        protected override void Severed(List<Chunk> lost)
        {
            var left = new HashSet<Chunk>(lost);
            foreach (var first in lost)
            {
                if (!left.Contains(first) || !IsFront(first, left)) continue;
                var piece = new List<Chunk>();
                for (var c = first; c && left.Remove(c); c = Next(c, left)) piece.Add(c);
                if (piece.Count >= Enough) Live(piece);
            }
            var mine = Chain;
            Stagger(.5f);
            Vitality = Mathf.Min(Vitality, VitalityPerLink * mine.Count);
            if (mine.Count is > 0 and < Enough) Drain(9999f, Source.Sword);
        }

        static bool IsFront(Chunk c, HashSet<Chunk> among)
        {
            foreach (var b in c.Bonds) if (b.Child == c && among.Contains(b.Parent)) return false;
            return true;
        }

        static Chunk Next(Chunk c, HashSet<Chunk> among)
        {
            foreach (var b in c.Bonds) if (b.Parent == c && among.Contains(b.Child)) return b.Child;
            return null;
        }

        static void Live(List<Chunk> piece)
        {
            var core = piece[0];
            core.Role = Role.Core;
            var w = Found<Wyrm>(piece, core, VitalityPerLink * piece.Count);
            w.chain.AddRange(piece);
            w.pace = Fury.Pace;
            w.heading = core.transform.forward.Flat().normalized;
            w.cooldown = Random.Range(1f, 2f); w.side = Random.value < .5f ? -1 : 1; w.phase = Random.value * 9f;
            w.GetUpTime = .5f;
            w.Stagger(.8f);
            Face(core, false);
            Sfx.Play(Sound.Pop, core.Centre, .8f, 1.2f);
            Tricks.Call("NOW THERE ARE TWO", 0);
        }
    }
}
