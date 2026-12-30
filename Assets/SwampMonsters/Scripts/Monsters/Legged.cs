using System.Collections.Generic;
using UnityEngine;

namespace SwampMonsters
{
    /// <summary>
    /// Anything that walks. There are no animations: each planted foot lets its leg push up on the body at the hip, and that
    /// is all that holds the monster off the ground. Cut a leg and that corner sags; cut enough and it falls over.
    /// </summary>
    public abstract class Legged : Creature
    {
        public sealed class Leg
        {
            public Limb Limb;
            /// <summary>Where the foot likes to be, relative to the body (height ignored).</summary>
            public Vector3 Rest;
            public int Gang;
            public Vector3 Foot, FootVelocity, From, To;
            public float Phase;
            public bool Stepping, Bearing;
            /// <summary>In the air on purpose: the brain says where the foot is, not the stride.</summary>
            public bool Held;
            /// <summary>What it stands on, for those with something on the end of the leg.</summary>
            public Chunk Shoe;
            /// <summary>Good enough to stand on.</summary>
            public bool Able => Limb.Whole && (Shoe is null || (Shoe && Shoe.Owner && Shoe.Owner == Limb.Upper.Owner));
        }

        protected readonly List<Leg> Legs = new();
        protected float StandHeight = 1f, WalkSpeed = 3f, TurnRate = 140f, StepTime = .28f, StepHeight = .35f, Stride = .7f;
        protected float LegHertz = 6f, Accel = 14f, Balance = 1f, KneeLift = 1.2f;
        /// <summary>How far off the ground the end of a leg stays, to leave room for a foot.</summary>
        protected float Ankle;
        /// <summary>Which way it leans of its own accord. Flat, and about 1 for as far as it goes.</summary>
        protected Vector3 Tilt;
        /// <summary>The hardest a leg can pull its foot along, in m/s². Hold it back with more than this and it stumbles.</summary>
        protected float LegPower = 220f;
        /// <summary>Fewer working legs than this and it cannot stand.</summary>
        protected int LegsNeeded = 3;
        /// <summary>Small things skitter over water and run about on platforms; big ones wade.</summary>
        protected bool Skitters;
        /// <summary>How wide a berth it gives trees.</summary>
        protected float Girth = 1f;
        /// <summary>How far ahead of itself it puts a foot at most, however fast it is going.</summary>
        protected float Lead = 1000f;
        /// <summary>How hard it digs its heels in when it is going much faster than it can walk, in m/s².</summary>
        protected float Brake;
        /// <summary>Set while galloping: the body carries its own weight, and the legs only have to look busy.</summary>
        protected bool Gallop;
        /// <summary>Legs a tight wire has to hold together before it goes down.</summary>
        public int BindCount { get; protected set; } = 2;

        /// <summary>What the brain wants: velocity over the ground, and which way to look.</summary>
        protected Vector3 Drive, Facing = Vector3.forward;
        /// <summary>Extra crouch (negative) or stretch, in metres.</summary>
        protected float Lift;
        /// <summary>Set while leaping: legs stop pushing until it lands.</summary>
        protected float AirborneUntil;

        public int WorkingLegs { get; private set; }
        public bool Standing { get; private set; }
        public bool CanStand => WorkingLegs >= LegsNeeded;
        public override bool InControl => base.InControl && Standing;
        protected override float MaxStrength => CanStand ? 1f : .4f;

        protected override void Hurry(float times) { WalkSpeed *= times; Accel *= times; StepTime /= times; }

        bool wasLimp;
        /// <summary>Standing on a platform rather than on the land.</summary>
        protected bool aloft;
        float onBack;

        protected Leg AddLeg(Chunk body, Vector3 socket, Vector3 rest, Mold upper, Mold lower, float l1, float l2, Substance made, float health, int gang, float usable = .7f)
        {
            var t = body.transform;
            var hip = t.TransformPoint(socket);
            var foot = t.TransformPoint(new Vector3(rest.x, 0, rest.z));
            foot.y = Floor(foot) + Ankle;
            Limb.Pose(hip, foot, Pole(t, rest), l1, l2, out var knee, out var ru, out var rl);
            var leg = new Leg
            {
                Limb = new Limb(body, socket, Add(upper, hip, ru, made, Role.Limb, health), Add(lower, knee, rl, made, Role.Limb, health), l1, l2, usable),
                Rest = rest, Gang = gang, Foot = foot,
            };
            Legs.Add(leg);
            return leg;
        }

        /// <summary>Which way its knees point.</summary>
        protected virtual Vector3 Pole(Transform body, Vector3 rest) => body.TransformDirection(new Vector3(rest.x, 0, rest.z).normalized) + Vector3.up * KneeLift;

        protected float Floor(Vector3 p)
        {
            return Skitters ? Mathf.Max(Terra.Floor(p), Terra.WaterLevel - .08f) : Terra.At(p);
        }

        protected override void FixedUpdate()
        {
            base.FixedUpdate();
            if (Alive && Core) Walk(Time.fixedDeltaTime);
        }

        void Walk(float dt)
        {
            var body = Core.Body;
            var t = Core.transform;
            bool airborne = Time.time < AirborneUntil;

            WorkingLegs = 0;
            foreach (var l in Legs) if (l.Able) WorkingLegs++;

            bool limp = Strength < .06f;
            bool trying = !limp && CanStand && !airborne;
            if (trying && wasLimp) Regroup();
            wasLimp = !trying;

            // From its back, something with short legs finds nothing to push on. It kicks the air for a while, then rolls.
            onBack = trying && t.up.y < .2f ? onBack + dt : 0;
            if (onBack > GetUpTime * 2f) { RollOver(t); trying = false; }

            // What runs on the water has nothing to push on at the bottom of it, but it floats.
            float under = Terra.WaterLevel - StandHeight - t.position.y;
            if (Skitters && !limp && under > 0) body.AddForce(Vector3.up * (TotalMass * Mathf.Clamp((3f - body.linearVelocity.y) * 12f, 0, 16f) - TotalMass * Physics.gravity.y));

            var velocity = body.linearVelocity.Flat();
            aloft = Skitters && Terra.Floor(t.position) > Terra.At(t.position) + 1f;
            if (trying && aloft)
            {
                // Up on a platform there is nothing to go round, but there is an edge.
                if (Terra.Floor(t.position + Drive.normalized * .8f) < Terra.Floor(t.position) - 1f && !(Target is { } low && low.Position.y < t.position.y - 1f)) Drive = Vector3.zero;
            }
            else if ((trying || Crawling) && !Gallop)
            {
                var straight = Drive;
                Drive = Terra.Steer(t.position, Drive, Girth);
                // On a long way round it looks where it is going.
                if (Target is { } prey && Maths.FlatDistance(prey.Position, t.position) > 7f && Vector3.Angle(straight, Drive) > 40f) Facing = Drive.normalized;
            }
            // On its feet, only its body minds the trees: the legs would catch on every stump. Thrown or dragged, all of it does.
            Squeeze(Passing(trying && !Gallop && Time.time - WiredAt > .5f), Drive);
            Step(dt, velocity, trying);

            // How many legs are really holding weight: foot near where it was planted, and near the ground.
            int bearing = 0;
            float floor = 0;
            var lean = Vector3.zero;
            foreach (var l in Legs)
            {
                l.Bearing = false;
                if (!l.Able) { lean += t.TransformDirection(l.Rest.normalized); continue; }
                if (!trying) continue;
                if (Gallop && t.position.y - Floor(t.position) < StandHeight * 1.35f) { l.Bearing = true; bearing++; floor += Floor(t.position); continue; }
                if (l.Stepping) continue;
                var tip = l.Limb.Tip;
                float slack = l.Limb.Reach * .2f;
                bool reaches = (l.Limb.SocketWorld - l.Foot).sqrMagnitude < l.Limb.Reach * l.Limb.Reach * 1.05f;
                if (!reaches || (tip - l.Foot).sqrMagnitude > slack * slack * 1.6f) continue;
                l.Bearing = true;
                bearing++;
                floor += l.Foot.y - Ankle;
            }
            floor = bearing > 0 ? floor / bearing : Floor(t.position);
            Standing = trying && bearing >= Mathf.Max(1, LegsNeeded / 2) && t.up.y > .3f;

            float share = Mathf.Min(1f, bearing / Mathf.Max(1f, Legs.Count * .5f));
            if (bearing > 0)
            {
                float error = Mathf.Clamp(floor + StandHeight + Lift - t.position.y, -.6f * StandHeight, .5f * StandHeight);
                float lift = Mathf.Max(0, -Physics.gravity.y + error * 95f - body.linearVelocity.y * 17f) * TotalMass * Strength * share;
                foreach (var l in Legs) if (l.Bearing) body.AddForceAtPosition(Vector3.up * (lift / bearing), l.Limb.SocketWorld);

                // On a tight wire the feet skid. Bracing with all its strength, a big one could hardly be shifted at all.
                float brace = Time.time - WiredAt < .12f ? 2.6f : 7f;
                float most = velocity.sqrMagnitude > 2.25f * WalkSpeed * WalkSpeed ? Mathf.Max(Accel, Brake) : Accel;
                var push = Vector3.ClampMagnitude((Drive - velocity) * brace, most) * (share * Strength);
                body.AddForce(push * TotalMass);
                Balancing(body, t, lean, push, share);
            }

            foreach (var l in Legs)
            {
                if (!l.Limb.HasUpper) continue;
                if (limp) { l.Limb.Relax(); continue; }
                var foot = l.Foot;
                if (!trying) foot = Flail(t, l, airborne);
                l.Limb.Stretch(foot, Pole(t, l.Rest), LegHertz * Mathf.Lerp(.35f, 1f, Strength));
                if (trying && l.Able) l.Limb.Haul(foot, l.FootVelocity, 4.8f, LegPower * Strength);
            }
        }

        void Balancing(Rigidbody body, Transform t, Vector3 lean, Vector3 push, float share)
        {
            // It lifts its front to a bank before it gets there, or it would only push its nose into it.
            var next = t.position + Vector3.ClampMagnitude(Drive, 1f) * (Girth * .8f);
            var slope = aloft ? Vector3.zero : Terra.Normal(t.position) + Terra.Normal(next) - Vector3.up * 2f;
            var want = (Vector3.up + lean * .3f + push * .012f + slope * .4f + Tilt).normalized;
            var tilt = Vector3.Cross(t.up, want);
            float angle = Mathf.Asin(Mathf.Clamp(tilt.magnitude, 0, 1));
            if (Vector3.Dot(t.up, want) < 0) angle = Mathf.PI - angle;
            var turn = tilt.sqrMagnitude > 1e-8f ? tilt.normalized * angle : t.forward * .3f;

            float yaw = Vector3.SignedAngle(t.forward.Flat(), Facing.Flat(), Vector3.up) * Mathf.Deg2Rad;
            float spin = Mathf.Clamp(yaw * 5f, -TurnRate * Mathf.Deg2Rad, TurnRate * Mathf.Deg2Rad);
            var w = body.angularVelocity;
            var torque = turn * 150f - new Vector3(w.x, 0, w.z) * 22f + Vector3.up * ((spin - w.y) * 24f);
            body.AddTorque(torque * (Balance * Strength * share), ForceMode.Acceleration);
        }

        void Step(float dt, Vector3 velocity, bool trying)
        {
            if (!trying) { foreach (var l in Legs) l.Stepping = false; return; }
            int moving = -1;
            foreach (var l in Legs) if (l.Stepping) moving = l.Gang;

            // One gang of legs swings at a time, so there is always something to stand on.
            int next = -1;
            float worst = Stride * (Drive.sqrMagnitude > .1f || velocity.sqrMagnitude > .3f ? 1f : .45f);
            foreach (var l in Legs)
            {
                if (l.Stepping || !l.Able) continue;
                float off = Maths.FlatDistance(l.Foot, Home(l, velocity));
                bool torn = (l.Limb.SocketWorld - l.Foot).magnitude > l.Limb.Reach * .98f;
                if (torn) { Begin(l, velocity); continue; }
                if (off > worst) { worst = off; next = l.Gang; }
            }
            if (moving < 0 && next >= 0)
                foreach (var l in Legs)
                    if (l.Gang == next && !l.Stepping && l.Able && Maths.FlatDistance(l.Foot, Home(l, velocity)) > Stride * .2f) Begin(l, velocity);

            foreach (var l in Legs)
            {
                l.FootVelocity = Vector3.zero;
                if (!l.Stepping) continue;
                if (l.Held) { l.FootVelocity = (l.Foot - l.From) / dt; l.From = l.Foot; continue; }
                var before = l.Foot;
                l.Phase += dt / StepTime;
                if (l.Phase < .6f) l.To = Home(l, velocity);
                float s = Mathf.SmoothStep(0, 1, l.Phase);
                l.Foot = Vector3.Lerp(l.From, l.To, s) + Vector3.up * (Mathf.Sin(Mathf.Clamp01(l.Phase) * Mathf.PI) * StepHeight);
                l.FootVelocity = (l.Foot - before) / dt;
                if (l.Phase < 1f) continue;
                l.Stepping = false;
                l.Foot = l.To;
                Footfall(l);
            }
        }

        static void Begin(Leg l, Vector3 velocity) { l.Stepping = true; l.Held = false; l.Phase = 0; l.From = l.Foot; }

        protected Vector3 Home(Leg l, Vector3 velocity)
        {
            var t = Core.transform;
            var yaw = Quaternion.LookRotation(t.forward.Flat().sqrMagnitude > .01f ? t.forward.Flat() : Facing);
            var p = t.position + yaw * new Vector3(l.Rest.x, 0, l.Rest.z) + Vector3.ClampMagnitude(velocity * (StepTime * .9f), Lead);
            p.y = Floor(p) + Ankle;
            return p;
        }

        /// <summary>How much of it the scenery lets through.</summary>
        protected virtual Pass Passing(bool striding) => striding ? Pass.Limbs : Pass.Nothing;

        protected virtual void Footfall(Leg l)
        {
            if (Terra.IsWet(l.Foot)) Fx.Ripple(l.Foot, .3f + TotalMass * .002f);
            Tread(l);
        }

        /// <summary>What a foot sounds like when it comes down.</summary>
        protected virtual void Tread(Leg l) => Sfx.Play(Sound.Step, l.Foot, Mathf.Clamp(TotalMass / 260f, .08f, 1f), Mathf.Clamp(1.9f - TotalMass / 260f, .5f, 1.8f));

        // Kicks off and goes round in the air about its long side, which needs the least room, to land on its feet.
        void RollOver(Transform t)
        {
            onBack = 0;
            float air = .5f * Mathf.Sqrt(StandHeight), rise = Floor(t.position) + StandHeight - t.position.y;
            var along = t.forward.Flat().normalized;
            var spin = along * (Vector3.SignedAngle(t.up, Vector3.up, along) * Mathf.Deg2Rad / air);
            var hop = Vector3.up * (rise / air - Physics.gravity.y * air * .5f);
            foreach (var p in Parts)
            {
                if (!p) continue;
                p.Body.linearVelocity = hop + Vector3.Cross(spin, p.Body.worldCenterOfMass - t.position);
                p.Body.angularVelocity = spin;
            }
            AirborneUntil = Time.time + air;
            Sfx.Play(Sound.Growl, t.position, .7f, 1.2f);
            Fx.Dust(t.position, .8f);
        }

        // Getting up: put every foot back under the body.
        void Regroup()
        {
            foreach (var l in Legs) { l.Stepping = false; l.Foot = Home(l, Vector3.zero); }
        }

        /// <summary>What a leg does while there is nothing to stand on.</summary>
        protected virtual Vector3 Flail(Transform t, Leg l, bool airborne)
        {
            var splay = l.Rest.normalized * (l.Limb.Reach * .75f) + Vector3.up * (l.Limb.Reach * (airborne ? -.15f : .1f));
            if (!airborne)
            {
                float k = Time.time * 7f + l.Gang * 2f + l.Rest.x * 3f;
                splay += new Vector3(Mathf.Sin(k), Mathf.Cos(k * 1.3f), Mathf.Sin(k * .7f)) * (l.Limb.Reach * .35f);
            }
            return t.TransformPoint(l.Limb.Socket + splay);
        }
    }
}
