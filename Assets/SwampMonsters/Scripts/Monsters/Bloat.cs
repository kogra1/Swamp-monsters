using UnityEngine;

namespace SwampMonsters
{
    /// <summary>
    /// A bag of swamp gas with one eye and bad intentions. It bursts when it reaches you, when it is hurt, or when it hits
    /// something hard, so the only question is who is standing next to it.
    /// </summary>
    public sealed class Bloat : Creature
    {
        public override string Title => "BLOAT";
        public override int Worth => 25;

        static readonly Color32 Skin = Paint.Hex(0xE59BC8), Top = Paint.Hex(0xF7C6DA), Vein = Paint.Hex(0x9B4FA5), Glow = Paint.Hex(0xFFE65A, .55f), Tip = Paint.Hex(0x4FD6C0);
        static readonly Substance Gas = Substance.Flesh(Paint.Hex(0xFFE65A), Paint.Hex(0xB860A8), Paint.Hex(0xFFFFFF), 9f, .1f), Rope = Substance.Flesh(Paint.Hex(0x4FD6C0), Paint.Hex(0x9B4FA5), Paint.Hex(0xE0FFF5), 95f, .3f);

        const float Hover = 2.5f, Drift = 3.1f, Fuse = 1.15f, BlastRadius = 5.2f, BlastDamage = 40f;
        float seed, swelling = -1;
        bool burst;

        public override bool Floats => true;
        protected override float LimbCost => .02f;
        protected override float Share(Chunk part) => part.Role == Role.Core ? 1f : 0f;

        protected override void Assemble(Vector3 at, Quaternion turn)
        {
            Vitality = MaxVitality = 9f;
            seed = Random.value * 20f;
            var sac = Molds.Get("bloat.sac", Gas, () => (n, p) => n.y < -.55f ? Glow : Paint.Vary(Mathf.Repeat(Mathf.Atan2(p.x, p.z) * 1.59f, 1f) < .22f ? Vein : n.y > .4f ? Top : Skin, p, .06f), () => Shapes.Rock(new Vector3(.74f, .66f, .74f), 34, 9, .06f));
            var frill = Molds.Get("bloat.frill", Gas, () => Paint.Plain(Vein), () => Shapes.Loft(8, new Ring(-.12f, .3f), new Ring(.1f, .46f)));
            var rope = Molds.Get("bloat.rope", Rope, () => Paint.Plain(Vein), () => Molds.Segment(.5f, .055f, .045f, 5));
            var tip = Molds.Get("bloat.tip", Rope, () => Paint.Sock(Vein, Tip, -.2f), () => Shapes.Loft(5, new Ring(0, .045f), new Ring(-.28f, .035f), new Ring(-.42f, .075f), new Ring(-.58f, 0f)));

            at.y = Terra.At(at) + Hover;
            Core = Add(sac, at, turn, Gas, Role.Core, 20f);
            Core.Body.linearDamping = .5f; Core.Body.angularDamping = 1.5f;
            var skirt = Add(frill, at + Vector3.down * .56f, turn, Gas, Role.Prop, 10f);
            skirt.BondTo(Core, skirt.transform.position, 0);
            for (int i = 0; i < 5; i++)
            {
                var p = at + turn * Quaternion.Euler(0, i * 72, 0) * new Vector3(0, -.62f, .26f);
                var last = Core;
                for (int k = 0; k < 3; k++)
                {
                    var c = Add(k < 2 ? rope : tip, p, turn, Rope, Role.Limb, 8f);
                    c.BondTo(last, p, 60f).Muscle(.5f);
                    c.Body.linearDamping = .6f;
                    last = c;
                    p += Vector3.down * .5f;
                }
            }
            Eye.Add(Core, new Vector3(0, .08f, .62f), new Vector3(0, 0, 1), .52f);
        }

        float pace = 1f;
        protected override void Hurry(float times) => pace = times;

        protected override void Think(float dt)
        {
            var body = Core.Body;
            var prey = Target;
            var v = body.linearVelocity;
            float height = Hover + Mathf.Sin(Time.time * 1.4f + seed) * .35f;
            var want = Vector3.zero;
            float level = Terra.At(Core.Centre) + height;
            if (prey != null)
            {
                var to = prey.Position - Core.Centre;
                float dist = to.magnitude;
                want = to.Flat().normalized * (Drift * pace) + Vector3.Cross(Vector3.up, to.Flat().normalized) * (Mathf.Sin(Time.time * .7f + seed) * 1.6f);
                if (dist < 5f) level -= height - 1.5f;
                level = Mathf.Max(level, prey.Position.y + (dist < 5f ? .2f : .8f));      // up a tree is no place to hide from it
                // With a platform over its head it has to go out from under it first.
                if (level > Core.Centre.y + .5f && Physics.SphereCast(Core.Centre, .5f, Vector3.up, out _, 1.3f, Layers.Scenery, QueryTriggerInteraction.Ignore)) want = -to.Flat().normalized * (Drift * pace);
                if (swelling < 0 && dist < 2.7f && InControl) { swelling = 0; Sfx.Play(Sound.Hiss, Position, 1f, 1.5f); }
                var look = Quaternion.LookRotation(to.Flat() + Vector3.up * (to.y * .5f)) * Quaternion.Inverse(Core.transform.rotation);
                look.ToAngleAxis(out float a, out var axis);
                if (a > 180) a -= 360;
                if (axis.Finite()) body.AddTorque((axis * (a * Mathf.Deg2Rad * 16f) - body.angularVelocity * 3f) * Strength, ForceMode.Acceleration);
            }
            // It floats even when stunned; it just stops steering.
            // Batted, it is a cannonball: weightless, and it holds its line until it meets something.
            float hold = Flying(1.3f) ? 0f : Mathf.Lerp(.25f, 1f, Strength);
            float lift = -Physics.gravity.y + (Mathf.Clamp(level - Core.Centre.y, -1.2f, 1.2f) * 7f - v.y * 3f) * hold;
            body.AddForce(Vector3.up * (Mathf.Clamp(lift, 0, 34f) * TotalMass));
            body.AddForce(Vector3.ClampMagnitude(want - v.Flat(), 5f) * (2.2f * Strength * TotalMass));

            if (swelling < 0) return;
            swelling += dt;
            float k = swelling / Fuse;
            Core.transform.localScale = Vector3.one * (1f + .38f * k + Mathf.Sin(swelling * 40f) * .03f);
            if (Random.value < dt * (6f + 14f * k)) Core.Flash(.8f);
            if (swelling > Fuse) Die(Source.Blast);
        }

        public override void WasHurt(Chunk part, in Blow blow, float damage)
        {
            // It is all give: a blunt knock only sends it on its way. Anything sharp, or a full slam, lets the gas out.
            if (blow.By is Source.Hammer or Source.Kick && blow.Damage < 40f) return;
            base.WasHurt(part, blow, damage);
        }

        public override void Bumped(Chunk part, Collision hit, float speed)
        {
            bool living = hit.rigidbody && hit.rigidbody.TryGetComponent<Chunk>(out var other) && other.Owner;
            if ((part == Core && speed > 6.5f) || (living && Flying(3f))) Die(Source.Impact);
        }

        protected override void OnDeath(Source by)
        {
            if (burst || !Core) return;
            burst = true;
            var at = Core.Centre;
            var core = Core;
            Fx.Goo(at, Vector3.up, Gas, 34f);
            Sfx.Play(Sound.Pop, at);
            core.Remove();
            Bang.After(.06f, at, BlastRadius, BlastDamage, 11.5f);
        }
    }

    /// <summary>An explosion a moment from now, so chains of them ripple instead of all going at once.</summary>
    public sealed class Bang : MonoBehaviour
    {
        float when, radius, damage, speed;

        public static void After(float seconds, Vector3 at, float radius, float damage, float speed)
        {
            var b = new GameObject("Bang").AddComponent<Bang>();
            b.transform.position = at;
            b.when = Time.time + seconds; b.radius = radius; b.damage = damage; b.speed = speed;
        }

        void FixedUpdate()
        {
            if (Time.time < when) return;
            Blast.At(transform.position, radius, damage, speed, Source.Blast);
            Destroy(gameObject);
        }
    }
}
