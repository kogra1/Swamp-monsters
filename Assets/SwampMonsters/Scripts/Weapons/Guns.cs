using System.Collections.Generic;
using UnityEngine;

namespace SwampMonsters
{
    /// <summary>Loads itself, in the hand or out of it, so that nobody ever runs dry for long.</summary>
    public abstract class Gun : Weapon
    {
        protected abstract int Size { get; }
        protected abstract float LoadTime { get; }
        /// <summary>Not a shot fired for so long, and it is filled up anyway.</summary>
        const float Lull = 1.6f;

        int left = -1;
        float full = float.PositiveInfinity;

        protected int Left
        {
            get
            {
                if (left < 0 || Time.time >= full) { left = Size; full = float.PositiveInfinity; }
                return left;
            }
        }
        /// <summary>One round less, and the clock starts for the rest of them.</summary>
        protected void Spend()
        {
            left = Left - 1;
            full = Time.time + (left == 0 ? 0 : Lull) + LoadTime / Perks.Now.Reload;
            if (left == 0) Sfx.Play(Sound.Reel, Me.Position, .5f, 1.4f);
        }

        public bool Empty => Left == 0;
        public override (int have, int of) Load => (Left, Size);
        public override Pose Rest => Motion.Grip(new Vector3(.27f, -.27f, .56f), new Vector3(-.03f, .98f, -.12f), new Vector3(-.04f, .12f, 1));
        static readonly Pose Loading = Motion.Grip(new Vector3(.3f, -.42f, .5f), new Vector3(-.5f, .8f, -.3f), new Vector3(-.3f, .6f, .7f));
        public override Pose Hold() => Empty ? Loading : Rest;

        /// <summary>Where the shot comes out, going by what is seen of it.</summary>
        protected Vector3 Muzzle => Model.TransformPoint(new Vector3(0, .07f, .42f));

        protected static Vector3 Scatter(Vector3 aim, float degrees)
        {
            var off = Random.insideUnitCircle * Mathf.Tan(degrees * Mathf.Deg2Rad);
            var turn = Quaternion.LookRotation(aim);
            return (aim + turn * new Vector3(off.x, off.y, 0)).normalized;
        }

        protected void Kick(float degrees, float back)
        {
            Motion.Start();
            Motion.Now = new Pose(Rest.position + new Vector3(0, back * .3f, -back), Rest.rotation * Quaternion.Euler(-degrees, 0, 0));
            Motion.To(Rest, .14f, Ease.Out);
        }

        /// <summary>One bullet. It goes into the first thing in its way and no further.</summary>
        /// <param name="plain">It does all of its damage up to here, and hardly any at three times that.</param>
        protected void Bullet(Vector3 dir, float damage, float push, float plain, HashSet<Creature> flung)
        {
            const float range = 110f;
            var eye = Me.Eye.transform.position;
            var end = eye + dir * range;
            // Straight first, and a hand's breadth beside it if that meets nothing alive.
            bool met = Physics.Raycast(eye, dir, out var hit, range, Layers.Solid, QueryTriggerInteraction.Ignore);
            if (!(met && hit.collider.gameObject.layer == Layers.Monster) && Physics.SphereCast(eye, .09f, dir, out var beside, met ? hit.distance : range, Layers.MonsterMask, QueryTriggerInteraction.Ignore) && beside.distance > 0) { met = true; hit = beside; }
            if (met)
            {
                end = hit.point;
                if (hit.collider.TryGetComponent<Chunk>(out var c) && c.Health > 0)
                {
                    float far = Mathf.Lerp(1f, .2f, Mathf.InverseLerp(plain, plain * 3f, hit.distance));
                    var owner = c.Owner;
                    if (owner && flung != null && flung.Add(owner)) { owner.Stagger(.4f); owner.Fling((dir + Vector3.up * .25f) * (Mathf.Min(10f, push / owner.TotalMass) * far), Source.Shot); }
                    Wound(Me, c, hit.point, dir, damage * Perks.Now.GunPower * far, flung == null ? push : 10f, Source.Shot);
                }
                else { Fx.Dust(hit.point, .1f); Fx.Sparks(hit.point, hit.normal, 3); }
            }
            Trace.Add(Muzzle, end, .018f, .09f, new Color32(255, 236, 160, 210));
        }

        protected void Bark(float size, float pitch)
        {
            Fx.Star(Muzzle, size);
            Sfx.Play(Sound.Boom, Me.Position, .75f, pitch);
            Sfx.Play(Sound.Crack, Me.Position, .8f, pitch * .6f);
        }
    }

    /// <summary>Six rounds that go where you point them. Keep the button down to let the rest go as fast as they will.</summary>
    public sealed class Revolver : Gun
    {
        const float Damage = 30f, Pause = .22f, FanAfter = .3f, FanPause = .085f, FanSpread = 2.6f;
        public override Tool Kind => Tool.Revolver;
        public override string Title => "REVOLVER";
        protected override int Size => 6;
        protected override float LoadTime => 1.15f;
        protected override Transform Build(Transform rig) => Models.Revolver(rig);

        float next, held, queued = -9;

        public override void Cancel() { held = 0; queued = -9; }

        public override void Tick(Controls c, float dt)
        {
            if (c.Fire) { queued = Time.time; held = 0; }
            held = c.FireHeld ? held + dt : 0;
            if (Time.time < next || Empty) return;
            if (Time.time - queued < .2f) { queued = -9; Fire(0, Pause); }
            else if (held > FanAfter) Fire(FanSpread, FanPause);
        }

        void Fire(float spread, float pause)
        {
            next = Time.time + pause;
            Spend();
            Bullet(Scatter(Me.Aim, spread), Damage, 70f, 26f, null);
            Bark(.35f, spread > 0 ? 2f : 1.75f);
            Kick(spread > 0 ? 14f : 20f, .06f);
            Feel.Shake(.13f); Feel.Punch(-1.5f);
        }
    }

    /// <summary>Two barrels. At arm's length it takes a stilt off its legs, and across a clearing it tickles. Hold and let go for both at once, which sends you flying as well.</summary>
    public sealed class Shotgun : Gun
    {
        const int Pellets = 9;
        const float HoldTime = .22f, Damage = 8.5f, Spread = 6.5f, Impulse = 520f, KickBack = 10f, Pause = .3f;
        public override Tool Kind => Tool.Shotgun;
        public override string Title => "SHOTGUN";
        protected override int Size => 2;
        protected override float LoadTime => .95f;
        protected override Transform Build(Transform rig) => Models.Shotgun(rig);

        float next, held, queued = -9;
        bool down;

        public override float Power => down && held > HoldTime && Left == 2 ? 1f : 0;
        public override bool Charging => Power > 0;
        public override void Cancel() { down = false; queued = -9; }

        public override void Tick(Controls c, float dt)
        {
            if (c.Fire) queued = Time.time;
            if (!down && Time.time >= next && !Empty && Time.time - queued < .25f) { down = true; held = 0; queued = -9; }
            if (!down) return;
            held += dt;
            if (c.FireHeld) return;
            down = false;
            Fire(held > HoldTime && Left == 2);
        }

        void Fire(bool both)
        {
            next = Time.time + Pause;
            var flung = new HashSet<Creature>();
            for (int b = 0; b < (both ? 2 : 1); b++)
            {
                Spend();
                for (int i = 0; i < Pellets; i++) Bullet(Scatter(Me.Aim, both ? Spread * 1.3f : Spread), Damage, both ? Impulse * 1.6f : Impulse, 8f, flung);
            }
            Bark(both ? 1f : .7f, both ? 1.1f : 1.4f);
            Kick(both ? 42f : 28f, both ? .16f : .1f);
            Feel.Shake(both ? .6f : .32f); Feel.Punch(both ? -7f : -4f);
            if (!both || Me.Holder) return;
            Me.Body.AddForce(-Me.Aim * KickBack, ForceMode.VelocityChange);
        }
    }

    /// <summary>Balls of fire for a tap. Hold and let go for lightning, which jumps from one to the next. It fills up again by itself.</summary>
    public sealed class Scepter : Weapon
    {
        const float FireCost = .11f, BoltCost = .42f, FillSeconds = 5f, Pause = .24f, Ready = .4f, HoldTime = .2f;
        const float FireDamage = 27f, BoltDamage = 44f, BoltReach = 30f, BoltCone = 14f, JumpReach = 8f, Fades = .85f;
        const int Jumps = 4;
        public override Tool Kind => Tool.Scepter;
        public override string Title => "SCEPTER";
        public override Pose Rest => Motion.Grip(new Vector3(.34f, -.4f, .6f), new Vector3(-.12f, .95f, .25f), Vector3.forward);
        protected override Transform Build(Transform rig) => Models.Scepter(rig);
        static readonly Pose Point = Motion.Grip(new Vector3(.2f, -.26f, .72f), new Vector3(-.1f, .55f, .8f), new Vector3(0, -.8f, .6f));
        static readonly Pose High = Motion.Grip(new Vector3(.3f, -.12f, .55f), new Vector3(-.05f, 1f, -.05f), Vector3.forward);

        float next, held, queued = -9, was = 1f, at = -1f;
        bool down;

        /// <summary>0 to 1. It is worked out from when it was last used, because it fills up while it is put away as well.</summary>
        public override float Reserve => at < 0 ? 1f : Mathf.Min(1f, was + (Time.time - at) * Perks.Now.Reload / FillSeconds);
        void Spend(float cost) { was = Mathf.Max(0, Reserve - cost); at = Time.time; }

        public override float Power => down && Reserve >= BoltCost ? Mathf.Clamp01((held - HoldTime) / (Ready - HoldTime)) : 0;
        public override bool Charging => Power > 0;
        public override Pose Hold() => Charging ? High : Rest;
        public override void Cancel() { down = false; queued = -9; }

        Vector3 Crystal => Model.TransformPoint(new Vector3(0, .62f, 0));

        public override void Tick(Controls c, float dt)
        {
            if (c.Fire) queued = Time.time;
            if (!down && Time.time >= next && Time.time - queued < .25f) { down = true; held = 0; queued = -9; }
            if (!down) return;
            held += dt;
            if (Charging && Random.value < dt * 30f) Fx.Glow(Crystal, Paint.Hex(0x9FE8FF, 1f), 1);
            if (c.FireHeld) return;
            down = false;
            next = Time.time + Pause;
            if (held >= Ready && Reserve >= BoltCost) Strike();
            else if (Reserve >= FireCost) Fire();
            else Sfx.Play(Sound.Tick, Me.Position, .5f, .6f);
        }

        void Fire()
        {
            Spend(FireCost);
            Motion.Start().To(Point, .05f, Ease.In).To(Rest, .16f);
            Shot.Fire(Me, Me.Aim, FireDamage * Perks.Now.SpellPower);
            Sfx.Play(Sound.Gas, Me.Position, .8f, 1.5f);
        }

        void Strike()
        {
            Spend(BoltCost);
            Motion.Start().To(Point, .05f, Ease.In).To(Point, .1f).To(Rest, .2f);
            Feel.Shake(.3f); Feel.Punch(-3f);
            Sfx.Play(Sound.Crack, Me.Position, 1f, 1.7f); Sfx.Play(Sound.Twang, Me.Position, .8f, 1.9f);
            var from = Crystal;
            var c = First(out var spot);
            if (!c) { Trace.Lightning(from, spot, .022f, .2f, Blue); Fx.Sparks(spot, Vector3.up, 6); return; }
            var done = new HashSet<Creature>();
            float damage = BoltDamage * Perks.Now.SpellPower;
            for (int i = 0; i <= Jumps + Perks.Now.Forks && c; i++)
            {
                var owner = c.Owner;
                done.Add(owner);
                Trace.Lightning(from, spot, .024f, .24f, Blue);
                Fx.Star(spot, .7f);
                var way = (spot - from).normalized;
                owner.Stagger(.9f);
                Wound(Me, c, spot, way, damage, 60f, Source.Spell);
                damage *= Fades;
                from = spot;
                c = null;
                float best = JumpReach;
                foreach (var it in Creature.All)
                {
                    if (!it.Core || done.Contains(it)) continue;
                    float far = (it.Position - from).magnitude;
                    if (far >= best || Physics.Linecast(from, it.Position, Layers.WorldMask, QueryTriggerInteraction.Ignore)) continue;
                    best = far; c = it.Core; spot = it.Position;
                }
            }
            if (done.Count > 2) Tricks.Call("CHAIN GANG", 15 * (done.Count - 1));
        }

        static readonly Color32 Blue = new(170, 235, 255, 240);

        /// <summary>What is under the crosshair, or whoever is nearest to it.</summary>
        Chunk First(out Vector3 spot)
        {
            Vector3 eye = Me.Eye.transform.position, aim = Me.Aim;
            bool met = Physics.Raycast(eye, aim, out var hit, BoltReach, Layers.Solid, QueryTriggerInteraction.Ignore);
            spot = met ? hit.point : eye + aim * BoltReach;
            if (met && hit.collider.TryGetComponent<Chunk>(out var c) && c.Owner && c.Health > 0) return c;
            Chunk best = null;
            float least = BoltCone;
            foreach (var it in Creature.All)
            {
                if (!it.Core) continue;
                var to = it.Position - eye;
                float off = Vector3.Angle(aim, to);
                if (off >= least || to.magnitude > BoltReach || Physics.Linecast(eye, it.Position, Layers.WorldMask, QueryTriggerInteraction.Ignore)) continue;
                least = off; best = it.Core; spot = it.Position;
            }
            return best;
        }
    }
}
