using System.Collections.Generic;
using UnityEngine;

namespace SwampMonsters
{
    /// <summary>A lighter, quicker sword. Hold it and let go to dash through whatever is in front, cutting all the way.</summary>
    public sealed class Katana : Sword
    {
        const float DashSpeed = 30f, DashSeconds = .24f, DashCost = .34f, Ready = .3f, Wide = 2f, PassDamage = 26f, PassPower = .14f;
        public override Tool Kind => Tool.Katana;
        public override string Title => "KATANA";
        protected override Transform Build(Transform rig) => Models.Katana(rig);
        protected override float Quick => .58f;
        protected override float Edge => .8f;
        protected override float Bite => .72f;

        public override float Power => down && held > HoldTime && Meter >= DashCost ? Mathf.Clamp01((held - HoldTime) / Ready) : 0;
        public override bool Charging => Power > 0;

        public override void Tick(Controls c, float dt)
        {
            Watch(c);
            if (!Pressed()) return;
            held += Real.Delta;
            if (c.FireHeld) return;
            down = false;
            if (held > HoldTime + Ready * .5f && Meter >= DashCost) Dash(); else Slash(false);
        }

        void Dash()
        {
            Meter -= DashCost;
            Me.Lunge(Me.Aim.Flat().normalized, DashSpeed, DashSeconds);
            Sfx.Play(Sound.Whoosh, Me.Position, 1f, 1.3f);
            Feel.Punch(6f);
            var back = Motion.Grip(new Vector3(.42f, -.2f, .4f), new Vector3(.95f, .1f, .1f), Vector3.forward);
            var through = Motion.Grip(new Vector3(-.3f, -.2f, .6f), new Vector3(-.9f, .1f, .4f), new Vector3(-.4f, 0, -.9f));
            Motion.Start().To(back, .03f, Ease.Out).To(through, .1f, Ease.In).To(back, .1f).To(through, .06f).To(Rest, .26f);
            var passed = new HashSet<Creature>();
            for (int i = 0; i < 9; i++) Arms.Later(i * .03f, () => { if (Me && Me.Alive) Pass(passed); });
            // And whatever is being looked at gets a proper stroke, on the way in and on the way out.
            Arms.Later(.06f, () => { if (Me && Me.Alive) Sweep(188f); });
            Arms.Later(DashSeconds, () => { if (Me && Me.Alive) Sweep(6f); });
        }

        /// <summary>Everybody it goes past is cut once, however tall or short they are.</summary>
        void Pass(HashSet<Creature> passed)
        {
            foreach (var it in Creature.All.ToArray())
            {
                if (!it || !it.Alive || it.Giant || passed.Contains(it) || !it.Core || (it.Core.Shell.ClosestPoint(Me.Position) - Me.Position).magnitude > Wide * Perks.Now.BladeReach) continue;
                if (Physics.Linecast(Me.Position, it.Position, Layers.WorldMask, QueryTriggerInteraction.Ignore)) continue;
                passed.Add(it);
                var way = Me.Aim.Flat().normalized;
                var c = it.Core;
                Fx.Star(c.Centre, .7f);
                Sfx.Play(Sound.Slice, c.Centre);
                if (!c.Cut(c.Centre, (Vector3.up + Random.insideUnitSphere * .4f).normalized, PassPower * Perks.Now.BladePower, Source.Sword, out _)) Wound(Me, c, c.Centre, way, PassDamage * Mathf.Sqrt(Perks.Now.BladePower), 40f, Source.Sword);
                if (Perks.Now.Leech > 0) Me.Heal(Perks.Now.Leech);
            }
        }
    }

    /// <summary>Three of them. Tap to stab, quickly and up close. Hold and let go to throw one, and it comes back by itself.</summary>
    public sealed class Knives : Weapon
    {
        public const int Most = 3;
        const float HoldTime = .18f, StabDamage = 15f, ThrowDamage = 36f;
        public override Tool Kind => Tool.Knives;
        public override string Title => "KNIVES";
        public override Pose Rest => Motion.Grip(new Vector3(.3f, -.3f, .52f), new Vector3(-.2f, .6f, .75f), new Vector3(-.2f, -.7f, .5f));
        protected override Transform Build(Transform rig) => Models.Knife(rig);
        static readonly Pose Out = Motion.Grip(new Vector3(.08f, -.16f, .95f), new Vector3(-.05f, .15f, 1f), new Vector3(0, -1, .1f));
        static readonly Pose Cocked = Motion.Grip(new Vector3(.4f, -.02f, .34f), new Vector3(.1f, .95f, -.3f), Vector3.forward);
        static readonly Pose Empty = new(new Vector3(.4f, -.95f, .4f), Quaternion.identity);

        float held, queued = -9;
        bool down;

        /// <summary>How many are in the hand, and not on their way there or back.</summary>
        public int Left { get; private set; } = Most;
        public override (int have, int of) Load => (Left, Most);
        public void Catch() { Left = Mathf.Min(Most, Left + 1); if (Me) Sfx.Play(Sound.Latch, Me.Position, .4f, 1.7f); }

        public override Pose Hold() => Left == 0 ? Empty : down && held > HoldTime ? Cocked : Rest;
        public override float Power => down && held > HoldTime ? 1f : 0;
        public override bool Charging => Power > 0;
        public override void Cancel() { down = false; queued = -9; }

        public override void Tick(Controls c, float dt)
        {
            if (c.Fire) queued = Time.time;
            if (!down && !Busy && Left > 0 && Time.time - queued < .25f) { down = true; held = 0; queued = -9; }
            if (!down) return;
            held += dt;
            if (c.FireHeld) return;
            down = false;
            if (held > HoldTime) Throw(); else Stab();
        }

        /// <summary>A sharper blade is a sharper knife.</summary>
        static float Sharp => Mathf.Sqrt(Perks.Now.BladePower);

        void Stab()
        {
            Sfx.Play(Sound.Whoosh, Me.Position, .5f, 1.9f);
            Motion.Start().To(Out, .06f, Ease.In, Hit).To(Rest, .1f);
        }

        void Hit()
        {
            float reach = Perks.Now.BladeReach;
            foreach (var s in InFront(1.5f * reach, 1.15f * reach, 32f))
            {
                Wound(Me, s.Chunk, s.Point, Me.Aim, StabDamage * Sharp, 25f, Source.Sword);
                Sfx.Play(s.Chunk && s.Chunk.Made.Hard ? Sound.Clang : Sound.Slice, s.Point, .6f, 1.6f);
                Feel.Stop(.02f); Feel.Shake(.08f);
                if (Perks.Now.Leech > 0) Me.Heal(Perks.Now.Leech * .5f);
                return;                                  // the one nearest to the crosshair, and no other
            }
        }

        void Throw()
        {
            Left--;
            Sfx.Play(Sound.Whoosh, Me.Position, .9f, 1.5f);
            Motion.Start().To(Out, .06f, Ease.In).To(Left > 0 ? Rest : Empty, .16f);
            Shot.Knife(Me, this, Me.Aim, ThrowDamage * Sharp);
        }
    }

    /// <summary>Short and heavy. Tap to break bone and armour. Hold and let go to spin, hitting everybody round you.</summary>
    public sealed class Mace : Weapon
    {
        const float HoldTime = .2f, FullCharge = .45f, Damage = 38f, OnArmour = 1.7f, Impulse = 520f;
        const float SpinDamage = 24f, SpinReach = 3.3f, SpinSeconds = .9f;
        const int Turns = 4;
        public override Tool Kind => Tool.Mace;
        public override string Title => "MACE";
        public override Pose Rest => Motion.Grip(new Vector3(.36f, -.36f, .58f), new Vector3(-.15f, .9f, .4f), new Vector3(-.1f, -.3f, 1));
        protected override Transform Build(Transform rig) => Models.Mace(rig);
        static readonly Pose Up = Motion.Grip(new Vector3(.32f, -.02f, .46f), new Vector3(.15f, .95f, -.2f), Vector3.forward);
        static readonly Pose Down = Motion.Grip(new Vector3(.06f, -.28f, .8f), new Vector3(-.1f, .1f, 1f), new Vector3(0, -1, .1f));
        static readonly Pose Wide = Motion.Grip(new Vector3(.45f, -.24f, .5f), new Vector3(.9f, .2f, .3f), Vector3.forward);
        static readonly Pose Past = Motion.Grip(new Vector3(-.4f, -.24f, .55f), new Vector3(-.9f, .2f, .3f), Vector3.back);

        float held, queued = -9;
        bool down;

        public override float Power => down ? Mathf.Clamp01((held - HoldTime) / FullCharge) : 0;
        public override bool Charging => down && held > HoldTime;
        public override Pose Hold() => !down ? Rest : held > HoldTime ? Wide : Motion.Mix(Rest, Up, .6f);
        public override void Cancel() { down = false; queued = -9; }

        public override void Tick(Controls c, float dt)
        {
            if (c.Fire) queued = Time.time;
            if (!down && !Busy && Time.time - queued < .25f) { down = true; held = 0; queued = -9; }
            if (!down) return;
            held += dt;
            if (c.FireHeld) return;
            down = false;
            if (held <= HoldTime) Smash(); else Spin(Mathf.Lerp(.6f, 1f, (held - HoldTime) / FullCharge));
        }

        void Smash()
        {
            Sfx.Play(Sound.Whoosh, Me.Position, .8f, 1f);
            Motion.Start().To(Up, .06f, Ease.Out).To(Down, .06f, Ease.In, () => Strike(InFront(1.6f, 1.2f, 45f), Me.Aim, Damage, 2)).To(Down, .05f).To(Rest, .2f);
        }

        void Spin(float k)
        {
            Motion.Start();
            for (int i = 0; i < Turns; i++)
            {
                Motion.To(Wide, .03f).To(Past, SpinSeconds / Turns - .03f, Ease.Linear);
                Arms.Later(SpinSeconds * (i + .5f) / Turns, () =>
                {
                    if (!Me || !Me.Alive) return;
                    Sfx.Play(Sound.Whoosh, Me.Position, .8f, .9f);
                    Strike(Round(SpinReach * Mathf.Sqrt(Perks.Now.SlamRadius)), Vector3.zero, SpinDamage * k, 99);
                });
            }
            Motion.To(Rest, .25f);
        }

        /// <summary>Everybody this near that is not behind a wall, whichever way you are facing.</summary>
        List<Struck> Round(float reach)
        {
            var found = new List<Struck>();
            var eye = Me.Eye.transform.position;
            int n = Physics.OverlapSphereNonAlloc(Me.Position, reach, Near, Layers.MonsterMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (!Near[i].TryGetComponent<Chunk>(out var c) || c.Health <= 0) continue;
                var p = Near[i].ClosestPoint(Me.Position);
                if (Physics.Linecast(eye, p, Layers.WorldMask, QueryTriggerInteraction.Ignore)) continue;
                if (c.Owner is Titan t && t.Vital(c) && t.Covers(c, eye, p)) continue;
                // Bodies before legs: a leg is worth a lot less.
                found.Add(new Struck { Chunk = c, Point = p, Off = (p - Me.Position).magnitude + (c.Role == Role.Limb ? 2f : 0) });
            }
            found.Sort((a, b) => a.Off.CompareTo(b.Off));
            return found;
        }

        void Strike(List<Struck> there, Vector3 way, float damage, int most)
        {
            var done = new HashSet<Creature>();
            int hits = 0;
            foreach (var s in there.ToArray())
            {
                if (hits >= most) break;
                var c = s.Chunk;
                if (!c || c.Health <= 0) continue;
                var owner = c.Owner;
                if (owner && !done.Add(owner)) continue;
                var push = (way == Vector3.zero ? (c.Centre - Me.Position).Flat().normalized : way.Flat().normalized) + Vector3.up * .35f;
                if (owner)
                {
                    float speed = Mathf.Min(11f, Impulse * Perks.Now.SweepForce / owner.TotalMass);
                    owner.Stagger((.4f + speed * .05f) * (owner.Giant ? Rush(c) * Perks.Now.Stun : 1f));
                    owner.Fling((owner.Floats ? Hammer.Volley(way == Vector3.zero ? push : way, owner) : push) * speed, Source.Hammer);
                }
                else if (!c.Body.isKinematic) { c.Body.AddForce(push * Mathf.Min(14f, 220f / c.Body.mass), ForceMode.VelocityChange); c.Thrown = Time.time; }
                c.Hit(new Blow { Point = s.Point, Direction = push.normalized, Damage = damage * Rush(c) * (c.Made.Hard ? OnArmour : 1f), Push = Mathf.Min(90f, c.Body.mass * 4f), By = Source.Hammer });
                if (hits++ == 0) Fx.Star(s.Point, .8f);
            }
            if (hits == 0) return;
            Feel.Stop(.04f); Feel.Shake(.26f);
            Sfx.Play(Sound.Thud, Me.Position + Me.Aim, 1f, .9f);
        }
    }
}
