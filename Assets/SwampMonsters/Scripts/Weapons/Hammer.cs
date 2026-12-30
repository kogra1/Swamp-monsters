using System.Collections.Generic;
using UnityEngine;

namespace SwampMonsters
{
    /// <summary>
    /// Tap for a sideways sweep that sends things flying. Hold to raise it and bring it down: the ground carries the blow to
    /// everything standing on it. From the air it hits harder.
    /// </summary>
    public sealed class Hammer : Weapon
    {
        const float HoldTime = .2f, FullCharge = .7f;
        const float SweepImpulse = 950f, TopSpeed = 19f, SweepDamage = 26f;
        const float SlamDamage = 85f, QuakeDamage = 16f;
        /// <summary>How long a swing is good for sending a stone back, and how near it has to be.</summary>
        const float BatTime = .25f, BatReach = 3.8f;

        public override Tool Kind => Tool.Hammer;
        public override bool Charging => Raising;
        public override string Title => "HAMMER";
        public override Pose Rest => Motion.Grip(new Vector3(.4f, -.42f, .66f), new Vector3(-.17f, .93f, .36f), new Vector3(-.12f, -.3f, 1));
        protected override Transform Build(Transform rig) => Models.Hammer(rig);

        static readonly Pose Wind = Motion.Grip(new Vector3(.55f, -.22f, .5f), new Vector3(.85f, .5f, .12f), new Vector3(-.3f, .1f, 1));
        static readonly Pose Across = Motion.Grip(new Vector3(.12f, -.2f, .74f), new Vector3(.2f, .12f, .95f), new Vector3(-1, 0, .2f));
        static readonly Pose Through = Motion.Grip(new Vector3(-.42f, -.26f, .56f), new Vector3(-.88f, .16f, .42f), new Vector3(-.45f, 0, -.9f));
        static readonly Pose Raised = Motion.Grip(new Vector3(.24f, .02f, .5f), new Vector3(-.06f, .9f, -.3f), new Vector3(0, .3f, .95f));
        static readonly Pose Down = Motion.Grip(new Vector3(.12f, -.36f, .74f), new Vector3(-.05f, -.12f, .98f), new Vector3(0, -.98f, -.12f));

        float held, queued = -9, fallingSince, top, batting;
        bool down, plunging;

        /// <summary>0 to 1.</summary>
        public float Charge => down ? Mathf.Clamp01((held - HoldTime) / FullCharge) : 0;
        public bool Raising => down && held > HoldTime;

        public override void Tick(Controls c, float dt)
        {
            if (c.Fire) queued = Time.time;
            if (Time.time < batting && Time.time > batting - BatTime + .03f) Bat();
            if (plunging) { Plunge(); return; }
            if (!down && !Busy && Time.time - queued < .25f) { down = true; held = 0; queued = -9; }
            if (!down) return;
            float before = Charge;
            held += dt;
            if (before < 1 && Charge >= 1) Sfx.Play(Sound.Tick, Me.Position, .5f, .7f);
            if (c.FireHeld) return;
            down = false;
            if (held <= HoldTime) Sweep(); else Slam();
        }

        public override void Cancel() { down = plunging = false; queued = -9; batting = 0; }

        /// <summary>Where the hammer is while the button is down.</summary>
        public override Pose Hold()
        {
            if (plunging) return Raised;
            if (!down) return Rest;
            if (held <= HoldTime) return Motion.Mix(Rest, Wind, .6f);
            var p = Raised;
            float k = Charge;
            p.position += new Vector3(Mathf.Sin(Time.time * 47f), Mathf.Cos(Time.time * 41f), 0) * (.006f * k) + Vector3.up * (.05f * k);
            return p;
        }

        // ---- sweep ----

        void Sweep()
        {
            Sfx.Play(Sound.Whoosh, Me.Position, .9f, .75f);
            batting = Time.time + BatTime;
            Motion.Start().To(Wind, .06f, Ease.Out).To(Across, .07f, Ease.In, SweepHit).To(Through, .09f, Ease.Out).To(Rest, .27f);
        }

        /// <summary>Things that are thrown at you can be sent back.</summary>
        void Bat()
        {
            Vector3 eye = Me.Eye.transform.position, aim = Me.Aim;
            if (!Boulder.Return(eye, aim, BatReach)) return;
            batting = 0;
            Fx.Star(eye + aim * 1.6f, 1.5f);
            Feel.Stop(.09f); Feel.Shake(.6f); Feel.Punch(-7f);
            Sfx.Play(Sound.Clang, eye + aim, 1f, .5f); Sfx.Play(Sound.Thud, eye + aim, 1f, .8f);
        }

        /// <summary>
        /// Which way to send something that floats: at the monster closest to the aim, if there is one about 20 degrees either
        /// side. These things hang above eye level, and what you want to hit with them does not.
        /// </summary>
        public static Vector3 Volley(Vector3 aim, Creature it)
        {
            var way = new Vector3(aim.x, aim.y * .5f - .07f, aim.z).normalized;
            float best = .94f;
            foreach (var c in Creature.All)
            {
                var to = c.Position - it.Position;
                if (c == it || to.sqrMagnitude > 24f * 24f) continue;
                float along = Vector3.Dot(to.Flat().normalized, aim.Flat().normalized);
                if (along > best) { best = along; way = to.normalized; }
            }
            return way;
        }

        void SweepHit()
        {
            var aim = Me.Aim;
            var way = (aim.Flat().normalized * .9f - Me.Eye.transform.right * .22f + Vector3.up * Mathf.Clamp(.42f + aim.y * .8f, .12f, 1.1f)).normalized;
            float force = SweepImpulse * Perks.Now.SweepForce;
            var done = new HashSet<Creature>();
            bool heavy = false;
            int hits = 0;
            var there = InFront(1.65f, 1.35f, 62f).ToArray();
            // Giants are hard to judge the distance of.
            if (there.Length == 0) there = InFront(2.4f, 1.9f, 50f).FindAll(s => s.Chunk.Owner && s.Chunk.Owner.Giant).ToArray();
            foreach (var s in there)
            {
                if (!s.Chunk || s.Chunk.Health <= 0 || s.Chunk.TryGetComponent<Boulder>(out _)) continue;
                var owner = s.Chunk.Owner;
                if (owner)
                {
                    if (!done.Add(owner)) continue;
                    float speed = Mathf.Min(TopSpeed * Mathf.Sqrt(Perks.Now.SweepForce), force / owner.TotalMass);
                    heavy |= owner.TotalMass > 150f;
                    // A knock on the head is worth more, and so is one with a run-up.
                    owner.Stagger((.45f + speed * .075f) * (owner.Giant ? Rush(s.Chunk) * Perks.Now.Stun * (s.Chunk.Role == Role.Head ? 1.7f : 1f) : 1f));
                    if (owner.Core && speed > 6f) owner.Core.Body.AddForce(-owner.Core.Body.linearVelocity * .7f, ForceMode.VelocityChange);
                    owner.Fling((owner.Floats ? Volley(aim, owner) : way) * speed, Source.Hammer);
                    s.Chunk.Hit(new Blow { Point = s.Point, Direction = way, Damage = SweepDamage * Rush(s.Chunk), Push = Mathf.Min(120f, s.Chunk.Body.mass * 5f), By = Source.Hammer });
                }
                else
                {
                    if (!s.Chunk.Body.isKinematic) s.Chunk.Body.AddForce(way * Mathf.Min(24f, 320f / s.Chunk.Body.mass) - s.Chunk.Body.linearVelocity * .5f, ForceMode.VelocityChange);
                    s.Chunk.Thrown = Time.time;
                    s.Chunk.Hit(new Blow { Point = s.Point, Direction = way, Damage = SweepDamage * .6f, By = Source.Hammer });
                }
                if (hits++ == 0) Fx.Star(s.Point, .9f);
            }
            if (hits > 0)
            {
                Feel.Stop(heavy ? .075f : .055f); Feel.Shake(.38f); Feel.Punch(-4f);
                Sfx.Play(Sound.Thud, Me.Position + aim, 1f, heavy ? .7f : 1f);
            }
            else if (Physics.Raycast(Me.Eye.transform.position, aim, out var wall, 2.3f, Layers.WorldMask, QueryTriggerInteraction.Ignore))
            {
                Fx.Dust(wall.point, .35f); Fx.Sparks(wall.point, wall.normal, 5);
                Feel.Shake(.25f); Feel.Stop(.03f);
                Sfx.Play(Sound.Clang, wall.point, .6f, .6f);
            }
        }

        // ---- slam ----

        float power;

        void Slam()
        {
            power = Mathf.Clamp01((held - HoldTime) / FullCharge);
            if (!Me.Grounded && !Me.Holder)
            {
                plunging = true;
                fallingSince = Time.time;
                top = Me.Position.y;
                if (Arms.Line is { } line && (line.Grapple || line.Hauling)) Arms.Drum.LetGo();      // it would only hold you back
                Me.Body.AddForce(Vector3.down * (14f + Mathf.Max(0, Me.Velocity.y)) + Me.Aim.Flat() * 3f, ForceMode.VelocityChange);
                return;
            }
            Sfx.Play(Sound.Whoosh, Me.Position, 1f, .55f);
            Motion.Start().To(Down, .1f, Ease.In, () => Quake(power, 1f)).To(Down, .13f).To(Rest, .32f);
        }

        void Plunge()
        {
            if (Arms.Line is { Hauling: true }) { plunging = false; return; }                         // off again before it landed
            top = Mathf.Max(top, Me.Position.y);
            bool caught = Time.time - fallingSince > .5f && Me.Velocity.y > -1f;                      // on a branch, say
            if (!Me.Grounded && !caught && Time.time - fallingSince < 8f) return;
            plunging = false;
            float fallen = top - Me.Position.y, bonus = Mathf.Lerp(1.4f, 2.7f, Mathf.InverseLerp(2f, 28f, fallen));
            Motion.Start().To(Down, .05f, Ease.In, () => Quake(Mathf.Max(.5f, power), bonus)).To(Down, .16f).To(Rest, .34f);
        }

        /// <summary>Where the blow lands: on whatever is in reach, or the ground in front.</summary>
        Vector3 Landing(out Chunk on)
        {
            Vector3 eye = Me.Eye.transform.position, aim = Me.Aim;
            on = null;
            if (Physics.SphereCast(eye - aim * .1f, .28f, aim, out var hit, 2.9f, Layers.Solid, QueryTriggerInteraction.Ignore))
            {
                on = hit.collider.GetComponent<Chunk>();
                if (on || hit.normal.y > .4f) return hit.point;
            }
            var p = Me.Position + aim.Flat().normalized * 1.7f;
            if (Physics.SphereCast(p + Vector3.up * 1.2f, .3f, Vector3.down, out hit, 4f, Layers.Solid, QueryTriggerInteraction.Ignore))
            {
                on = hit.collider.GetComponent<Chunk>();
                return hit.point;
            }
            p.y = Terra.At(p);
            return p;
        }

        void Quake(float k, float bonus)
        {
            var at = Landing(out var on);
            if (on && on.Health > 0)
            {
                var owner = on.Owner;
                if (owner) { owner.FlungBy = Source.Hammer; owner.FlungAt = Time.time; }
                on.Hit(new Blow { Point = at, Direction = Vector3.down, Damage = SlamDamage * Mathf.Lerp(.55f, 1f, k) * bonus, Push = Mathf.Min(on.Body.mass * 7f, 500f), By = Source.Hammer });
                Fx.Star(at, 1.3f);
            }
            float radius = Mathf.Lerp(3.2f, 5.4f, k) * Perks.Now.SlamRadius * Mathf.Sqrt(bonus);
            // Whatever was hit, the blow goes through it into what it stands on: the land, a platform, a roof.
            float floor = Physics.Raycast(at + Vector3.up * .5f, Vector3.down, out var under, 60f, Layers.WorldMask, QueryTriggerInteraction.Ignore) ? under.point.y : Terra.At(at);
            var ground = new Vector3(at.x, Mathf.Min(at.y, floor + .4f), at.z);
            if (Shock(ground, radius, k, bonus) > 0 && bonus > 1.8f) Tricks.Call("METEOR", 40);
            if (Perks.Now.Aftershock) Arms.Later(.32f, () => Shock(ground, radius * 1.35f, k * .6f, bonus * .7f));
            Feel.Stop(.05f + k * .05f); Feel.Shake(.45f + k * .4f); Feel.Punch(3f + k * 4f);
        }

        /// <returns>How many monsters felt it.</returns>
        static int Shock(Vector3 at, float radius, float k, float bonus)
        {
            Fx.Shockwave(at, radius, k);
            Sfx.Play(Sound.Slam, at, .8f + k * .2f, 1.15f - k * .35f);
            var done = new HashSet<Creature>();
            var chunks = new List<Chunk>();
            int n = Physics.OverlapSphereNonAlloc(at, radius, Near, Layers.Hittable, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (Near[i].TryGetComponent<Chunk>(out var c)) chunks.Add(c);
            foreach (var c in chunks)
            {
                if (!c || c.Health <= 0) continue;
                if (c.Shell.bounds.max.y < at.y - .7f && at.y > Terra.At(at) + 1.5f) continue;       // under the platform
                var away = (c.Centre - at).Flat();
                float near = 1f - Mathf.Clamp01(away.magnitude / radius);
                var owner = c.Owner;
                if (!owner)
                {
                    if (!c.Body.isKinematic) c.Body.AddForce(Vector3.up * (3f + 6f * near) + away.normalized * 2.5f, ForceMode.VelocityChange);
                    else if (c.Role == Role.Prop) c.Hit(new Blow { Point = c.Centre, Direction = Vector3.up, Damage = QuakeDamage * bonus, By = Source.Hammer });
                    continue;
                }
                // The ground can only shake what is standing on it.
                if (c.Shell.bounds.min.y - at.y > .8f || !done.Add(owner)) continue;
                float light = Mathf.Clamp(150f / owner.TotalMass, .16f, 1f), lift = Mathf.Lerp(.45f, 1f, k) * bonus;
                owner.Stagger(Mathf.Lerp(.7f, 1.7f, k) * (.6f + near * .5f) * Mathf.Lerp(.55f, 1f, light) * (owner.Giant ? Perks.Now.Stun : 1f));
                owner.Fling((Vector3.up * (4.5f + 5f * near) + away.normalized * 2.4f) * (light * lift), Source.Hammer);
                owner.Drain(QuakeDamage * lift * (.4f + near * .6f), Source.Hammer);
                if (owner && owner.Core) owner.Core.Flash(.7f);
            }
            return done.Count;
        }
    }
}
