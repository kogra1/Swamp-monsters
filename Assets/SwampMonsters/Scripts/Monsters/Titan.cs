using System.Collections.Generic;
using UnityEngine;

namespace SwampMonsters
{
    /// <summary>
    /// A giant in the shape of a person. Hands, arms, feet and legs all come off, and that only slows it down: with one leg
    /// gone it falls, and comes after you on its arms. What kills it is the bright patch on the back of its neck.
    /// This half is the body, what it can still do and what it dies of. The other half, TitanMind, is what it does with it.
    /// </summary>
    public abstract partial class Titan : Legged
    {
        public sealed class Arm
        {
            /// <summary>-1 for its left, 1 for its right.</summary>
            public int Side;
            public Limb Limb;
            public Chunk Palm;
            public Bond Wrist, Thumb;
            public readonly List<Bond> Fingers = new();

            /// <summary>Where the wrist should go, how briskly, and how hard it may pull. Not busy: it swings by its side.</summary>
            public bool Busy;
            public Vector3 Goal, GoalVelocity;
            public float Hertz = 2f, Power = 160f;
            /// <summary>0 is an open hand and 1 a fist.</summary>
            public float Grip;
            /// <summary>Which way the inside of the hand should face. Zero leaves it to the arm.</summary>
            public Vector3 Facing;

            // For crawling.
            public Vector3 From, Plant;
            public float Phase = 1f;

            /// <summary>Good enough to swing at something, even if it is only a stump.</summary>
            public bool Reaches => Limb.Whole;
            /// <summary>Good enough to hold somebody.</summary>
            public bool Holds
            {
                get
                {
                    if (!Limb.Whole || !Palm || Palm.Owner != Limb.Upper.Owner) return false;
                    int left = 0;
                    foreach (var f in Fingers) if (f.Joint && f.Child && f.Child.Owner == Palm.Owner) left++;
                    return left >= 2;
                }
            }
        }

        protected abstract Beast Kind { get; }
        /// <summary>Sets how this sort moves. The proportions are already known.</summary>
        protected abstract void Temper();

        public Physique Frame { get; private set; }
        public float Height => Frame.Height;
        /// <summary>How fast it gets along, on its feet or hand over hand.</summary>
        public float Pace => (!Prone ? WalkSpeed : WorkingArms == 2 ? CrawlSpeed : CrawlSpeed * .55f) * Vigour;

        /// <summary>What losing a hand, a whole arm and a leg takes out of it, and what is always left.</summary>
        const float HandCost = .08f, ArmCost = .17f, LegCost = .2f, LeastVigour = .35f;
        /// <summary>1 for one that is all there. It walks, turns, strikes and hurts less with everything it loses.</summary>
        public float Vigour { get; private set; } = 1f;
        /// <summary>Degrees a second it can turn at while it lies on its belly, as a share of what it does on its feet.</summary>
        const float CrawlTurn = .4f, LeastCrawlTurn = 12f;
        /// <summary>Degrees a second it turns its head at, on its belly.</summary>
        const float ProneLook = 75f;
        float nimble;
        Vector3 heading, looking;

        void Weaken()
        {
            float left = 1f;
            foreach (var a in arms) left -= !a.Reaches ? ArmCost : !a.Holds ? HandCost : 0;
            foreach (var l in Legs) if (!l.Able) left -= LegCost;
            Vigour = Mathf.Max(LeastVigour, left);
            TurnRate = nimble * Vigour;
        }
        public Chunk Chest { get; private set; }
        public Chunk Neck { get; private set; }
        public Chunk Head { get; private set; }
        public Chunk Jaw { get; private set; }
        /// <summary>The bright patch on the back of its neck.</summary>
        public Chunk Nape { get; private set; }
        /// <summary>Bone that has to be cracked before the nape can be got at, if there is any left.</summary>
        public Chunk Collar { get; private set; }

        Bond waist, skull, hinge;
        readonly Arm[] arms = new Arm[2];
        public Arm ArmOn(int side) => arms[side < 0 ? 0 : 1];
        public Leg LegOn(int side) => Legs[side < 0 ? 0 : 1];
        public int WorkingArms => (arms[0].Reaches ? 1 : 0) + (arms[1].Reaches ? 1 : 0);

        /// <summary>Whether a part is still on it.</summary>
        protected bool Mine(Chunk c) => c && c.Owner == this;

        // How it holds itself. The mind sets these and the body follows. Angles are in degrees.
        protected float Bend, Twist, Gape, Crouch;
        protected Vector3 Gaze;
        /// <summary>How far it hunches when it has nothing better to do.</summary>
        protected float Hunch = 7f, CrawlSpeed = 2.4f;

        /// <summary>How many times the nape has to go. It grows back, for as long as there are any left.</summary>
        public int Lives { get; protected set; } = 1;
        /// <summary>How many seconds' worth of knocks it takes standing up.</summary>
        protected float Footing = 1.4f;

        /// <summary>What finished it.</summary>
        public enum End : byte { Other, Nape, Head, Chest, Limbs }
        public End Ended { get; private set; }

        float sunk, stride, spent, nextRustle;
        Source lastBy;
        readonly bool[] armGone = new bool[2], handGone = new bool[2], legGone = new bool[2];

        /// <summary>On the ground and not about to get up from it.</summary>
        public bool Prone => !CanStand;
        /// <summary>The way it faces, over the ground.</summary>
        protected Vector3 Ahead
        {
            get
            {
                var t = Core.transform;
                var f = t.forward.Flat();
                return f.sqrMagnitude > .05f ? f.normalized : (t.up * -Mathf.Sign(t.forward.y)).Flat().normalized;
            }
        }

        // ---- what it sounds like ----

        /// <summary>Something that size can be heard all over town.</summary>
        float Carries => Mathf.Clamp(55f + Height * 5f, 90f, 200f);
        /// <summary>Its voice: the bigger the deeper.</summary>
        void Say(Sound s, float volume = 1f, float high = 1f) => Sfx.Play(s, Head ? Head.Centre : Core.Centre, volume, high * Mathf.Clamp(1.24f - Height * .024f, .5f, 1.1f), Carries);
        /// <summary>For when it turns up.</summary>
        public void Roar() => Say(Sound.Roar);
        protected override void Cry() => Say(Sound.Groan);
        protected override void Tread(Leg l) => Sfx.Play(Sound.Stomp, l.Foot, Mathf.Clamp(.35f + Height * .03f, .4f, 1f), Mathf.Clamp(1.5f - Height * .032f, .6f, 1.3f), Carries);

        // ---- putting it together ----

        protected override void Assemble(Vector3 at, Quaternion turn)
        {
            var f = Frame = Physique.Of(Kind);
            float h = f.Height, big = h / 11f;
            StandHeight = f.Stand; Ankle = f.Ankle; LegsNeeded = 2; KneeLift = .2f;
            StepHeight = .075f * h; Stride = .1f * h; Girth = .13f * h; Lead = .36f * h; Brake = 16f; LegPower = 170f; LegHertz = 4.5f; Accel = 6f; Balance = 2f; GetUpTime = 2f;
            Vitality = MaxVitality = 340f * big;
            Temper();
            nimble = TurnRate;
            livesAtFirst = Lives;
            round = Random.value < .5f ? -1f : 1f;
            Facing = turn * Vector3.forward;

            at.y = Floor(at) + StandHeight;
            Core = Add(f.Hips, at, turn, f.Flesh, Role.Core, 400f * big);
            Chest = Join(f.Ribs, Core, f.WaistAt, turn, f.Flesh, Role.Trunk, 420f * big, 75f, out waist);
            Neck = Join(f.Neck, Chest, f.NeckAt, turn, f.Sinew, Role.Trunk, 150f * big, 0, out _);
            Head = Join(f.Head, Neck, f.HeadAt, turn, f.Flesh, Role.Head, 240f * big, 100f, out skull);
            Jaw = Join(f.Jaw, Head, f.JawAt, turn, f.Flesh, Role.Head, 90f * big, 60f, out hinge);
            Nape = Join(f.Nape, Neck, f.NapeAt, turn, Physique.Weak, Role.Trunk, 34f * big, 0, out _);
            if (f.Plated) Collar = Join(f.Collar, Neck, f.NapeAt, turn, Physique.Bone, Role.Plate, 60f, 0, out _);
            f.Face(Head, Jaw);
            f.Rags(Core);
            f.Growth(Chest);

            foreach (int s in new[] { -1, 1 }) arms[s < 0 ? 0 : 1] = MakeArm(f, s, big);
            foreach (int s in new[] { -1, 1 }) MakeLeg(f, s, big);
            Gaze = Head.Centre + Facing * 10f;
        }

        Chunk Join(Mold mold, Chunk to, Vector3 at, Quaternion turn, Substance made, Role role, float health, float swing, out Bond bond)
        {
            var c = Add(mold, to.transform.TransformPoint(at), turn, made, role, health);
            bond = c.BondTo(to, c.transform.position, swing);
            return c;
        }

        Arm MakeArm(Physique f, int side, float big)
        {
            var a = new Arm { Side = side };
            var t = Chest.transform;
            var socket = f.ShoulderAt(side);
            Limb.Pose(t.TransformPoint(socket), RestingWrist(a), Elbow(a), f.UpperArm, f.Forearm, out var elbow, out var ru, out var rl);
            a.Limb = new Limb(Chest, socket, Add(f.Arm, t.TransformPoint(socket), ru, f.Flesh, Role.Limb, 110f * big), Add(f.Fore, elbow, rl, f.Flesh, Role.Limb, 80f * big), f.UpperArm, f.Forearm, .5f);
            a.Palm = Join(f.Palm, a.Limb.Lower, new Vector3(0, -f.Forearm, 0), rl, f.Flesh, Role.Limb, 60f * big, 100f, out a.Wrist);
            for (int i = 0; i < 3; i++)
            {
                Join(f.Finger, a.Palm, f.KnuckleAt(i), rl, f.Flesh, Role.Limb, 24f * big, 100f, out var b);
                a.Fingers.Add(b);
            }
            Join(f.Thumb, a.Palm, f.ThumbAt(side), rl * Quaternion.Euler(0, 0, -side * 35f), f.Flesh, Role.Limb, 24f * big, 100f, out a.Thumb);
            return a;
        }

        void MakeLeg(Physique f, int side, float big)
        {
            var leg = AddLeg(Core, f.HipAt(side), new Vector3(side * .062f * f.U, 0, 0), f.Ham, f.Calf, f.Thigh, f.Shin, f.Flesh, 130f * big, side < 0 ? 0 : 1, .97f);
            leg.Shoe = Join(f.Foot, leg.Limb.Lower, new Vector3(0, -f.Shin, 0), Core.transform.rotation, f.Flesh, Role.Limb, 90f * big, 85f, out _);
            f.Toes(leg.Shoe, side);
            if (!f.Plated) return;
            var low = leg.Limb.Lower;
            Join(f.Greave, low, Vector3.zero, low.transform.rotation, Physique.Bone, Role.Plate, 70f, 0, out _);
        }

        // ---- moving ----

        // Knees go forwards.
        protected override Vector3 Pole(Transform body, Vector3 rest) => body.forward + body.right * (Mathf.Sign(rest.x) * .12f) + Vector3.up * KneeLift;

        // Nobody that size goes round a house because an elbow would touch it. What it would step over on its feet does not stop it
        // on its belly either: that is not on the map it finds its way by.
        protected override Pass Passing(bool striding) =>
            Crawling && Time.time - WiredAt > .5f && Terra.Clear(Position, Position + Drive.normalized * 2f, Girth) ? Pass.Everything : Pass.Limbs;
        // Long enough to get its whole width past the end of a wall.
        protected override float SqueezeTime => Mathf.Max(base.SqueezeTime, 2.6f * Girth / Pace);

        protected override Vector3 Flail(Transform t, Leg l, bool airborne)
        {
            // What is left of its legs trails behind, clear of the ground, and kicks.
            float k = Mathf.Sin(Time.time * 3.2f + l.Gang * Mathf.PI);
            return t.TransformPoint(l.Limb.Socket + new Vector3(l.Rest.x * .5f, -l.Limb.Reach * .95f, -l.Limb.Reach * (.1f + .12f * k)));
        }

        protected override void FixedUpdate()
        {
            if (Alive && Core)
            {
                Weaken();
                // Getting up takes something this size a while.
                var t = Core.transform;
                float dt = Time.fixedDeltaTime;
                if (Standing) sunk = Mathf.MoveTowards(sunk, 0, dt * Height * .22f);
                else sunk = Mathf.Clamp(t.position.y - Terra.At(t.position) - StandHeight, -StandHeight * .9f, 0);
                stride = 0;
                foreach (var l in Legs) if (l.Stepping) stride = Mathf.Sin(Mathf.Clamp01(l.Phase) * Mathf.PI);
                Lift = sunk - Crouch + (stride - .5f) * Height * .012f;
            }
            base.FixedUpdate();
            if (!Alive || !Core) return;
            if (!Mine(Head)) { Behead(lastBy); return; }
            if (!Mine(Nape) && reeling <= 0) LoseNape(lastBy);
            if (!Alive) return;
            Tell();
            Recover(Time.fixedDeltaTime);
            if (Prone) Crawl(Time.fixedDeltaTime); else heading = Vector3.zero;
            Pose();
            Wade();
            Rustle();
            Fume(Time.fixedDeltaTime);
            Give(Time.fixedDeltaTime);
        }

        /// <summary>With nothing left to get at anybody with, it does not hang about.</summary>
        void Give(float dt)
        {
            if (!Prone || WorkingArms > 0) { spent = 0; return; }
            spent += dt;
            if (spent < 2.5f) return;
            if (Random.value < dt * 20f) Fx.Puff(Core.Centre + Random.insideUnitSphere * (.12f * Height), Vector3.up * Random.Range(1.5f, 4f), Height * .03f, 1f);
            Ended = End.Limbs;
            Drain(MaxVitality * dt / 5f, lastBy);
        }

        /// <summary>The parts it dies of losing. They are safe behind the rest of it and under bone, or there would be no point in getting round behind it.</summary>
        public bool Vital(Chunk part) => part == Nape || part == Neck;
        /// <summary>Whether some other part of it is between somebody and a spot on this one. Bone leaves no gaps.</summary>
        public bool Covers(Chunk part, Vector3 from, Vector3 spot) =>
            (part == Nape && Mine(Collar)) || Physics.Linecast(from, spot, out var hit, Layers.MonsterMask, QueryTriggerInteraction.Ignore) && hit.collider != part.Shell && hit.collider.TryGetComponent<Chunk>(out var c) && c.Owner == this;

        void Behead(Source by) { Ended = Mine(Chest) ? End.Head : End.Chest; Die(by); }

        /// <summary>With its chest smashed there is nothing to hold the rest together. It must not get as far as wondering about that.</summary>
        public override void LostPart(Chunk part)
        {
            base.LostPart(part);
            if (Alive && !Mine(Head)) Behead(lastBy);
        }

        /// <summary>Something has come off. Somebody deserves to hear about it.</summary>
        void Tell()
        {
            if (lastBy == Source.None) return;
            for (int i = 0; i < 2; i++)
            {
                if (!armGone[i] && !arms[i].Reaches)
                {
                    armGone[i] = handGone[i] = true;
                    bool both = armGone[1 - i];
                    Tricks.Call(both ? "HARMLESS" : "DISARMED", both ? 30 : 15);
                }
                else if (!handGone[i] && !arms[i].Holds) { handGone[i] = true; Tricks.Call("HANDS OFF", 10); }
                if (legGone[i] || Legs[i].Able) continue;
                legGone[i] = true;
                Tricks.Call(legGone[1 - i] ? "LEGLESS" : "TIMBER", 20);
            }
        }

        // The tallest of them have their heads in the treetops.
        void Rustle()
        {
            if (Height < 20f || Time.time < nextRustle || !Mine(Head)) return;
            nextRustle = Time.time + .22f;
            var v = Head.Body.linearVelocity;
            if (v.sqrMagnitude < 4f || !Physics.CheckSphere(Head.Centre, Height * .06f, Layers.LeavesMask, QueryTriggerInteraction.Ignore)) return;
            for (int i = 0; i < 3; i++) Fx.Leaves(Head.Centre + Random.insideUnitSphere * (Height * .06f), v);
            Sfx.Play(Sound.Rustle, Head.Centre, 1f, .6f);
        }

        /// <summary>What people build is no obstacle to somebody who can look down on it.</summary>
        void Wade()
        {
            if (!SwampWorld.Current) return;
            foreach (var f in SwampWorld.Current.Frails)
            {
                if (f.Fallen || f.Tough > Height || Maths.FlatDistance(f.Foot, Position) > Height * .7f + Mathf.Max(f.Size.x, f.Size.z) || !Treads(f)) continue;
                var going = Core.Body.linearVelocity.Flat();
                f.Fall(going.sqrMagnitude > 1f ? going : f.Foot - Position);
            }
        }

        bool Treads(Frail f)
        {
            float thick = Height * .035f;
            if (f.Meets(Core.Centre, Chest.Centre, Height * .09f)) return true;
            foreach (var l in Legs) if (In(l.Limb)) return true;
            foreach (var a in arms) if (a.Busy && In(a.Limb)) return true;
            return false;

            bool In(Limb l) => l.HasUpper && (f.Meets(l.SocketWorld, l.Lower ? l.Lower.transform.position : l.SocketWorld, thick) || (l.Whole && f.Meets(l.Lower.transform.position, l.Tip, thick)));
        }

        /// <summary>Whatever does not carry it: back, head, jaw, hands and feet.</summary>
        void Pose()
        {
            var t = Core.transform;
            bool limp = Strength < .06f;
            float firm = Mathf.Lerp(.35f, 1f, Strength / MaxStrength);
            var upright = Prone || Doing == Act.Leap ? t.rotation : Quaternion.LookRotation(Ahead);

            // Arms and head hang off the chest, so its joint has to be far stiffer, and far better damped, than it would need to be by itself.
            waist.Muscle(limp ? .5f : 6f * firm, 3f);
            var chest = upright * (Prone ? Quaternion.Euler(-26f, 0, 0) : Quaternion.Euler(Hunch + Bend, Twist, 0));
            waist.Aim(chest, t.rotation);

            if (Mine(Head))
            {
                var forward = Chest.transform.forward;
                var to = Gaze - Head.Centre;
                var look = Vector3.RotateTowards(forward, to.sqrMagnitude > .01f ? to.normalized : forward, (Prone ? 95f : 70f) * Mathf.Deg2Rad, 0);
                // On its belly its head is slow to come round, and that is your chance to get behind it.
                looking = Prone && looking != Vector3.zero ? Vector3.RotateTowards(looking, look, ProneLook * Vigour * Mathf.Deg2Rad * Time.fixedDeltaTime, 0) : look;
                look = Vector3.RotateTowards(forward, looking, 95f * Mathf.Deg2Rad, 0);
                skull.Muscle(limp ? .4f : 5f * firm, 2f);
                skull.Aim(Quaternion.LookRotation(look, Chest.transform.up), Neck.transform.rotation);
                if (Mine(Jaw))
                {
                    hinge.Muscle(limp ? .4f : 7f, 1.4f);
                    hinge.Aim(Head.transform.rotation * Quaternion.Euler(Gape * 40f, 0, 0), Head.transform.rotation);
                }
            }

            foreach (var a in arms) Move(a, limp, firm);

            foreach (var l in Legs)
            {
                if (!l.Able) continue;
                Bond ankle = null;
                foreach (var b in l.Shoe.Bonds) if (b.Child == l.Shoe) ankle = b;
                if (ankle == null) continue;
                // Flat on the ground, but on its way through the air the toes hang and then come up.
                float roll = l.Stepping ? Mathf.Lerp(34f, -14f, l.Phase) : 0;
                ankle.Muscle(limp ? .4f : 5f * firm, 1.4f);
                ankle.Aim(CanStand ? Quaternion.LookRotation(Ahead) * Quaternion.Euler(roll, l.Gang == 0 ? -7f : 7f, 0) : l.Limb.Lower.transform.rotation * Quaternion.Euler(50f, 0, 0), l.Limb.Lower.transform.rotation);
            }
        }

        void Move(Arm a, bool limp, float firm)
        {
            if (!a.Limb.HasUpper) return;
            if (limp) { a.Limb.Relax(.4f); return; }
            var goal = a.Busy ? a.Goal : RestingWrist(a);
            a.Limb.Stretch(goal, Elbow(a), (a.Busy ? 4.5f : 3f) * firm);
            if (a.Busy && a.Reaches) a.Limb.Haul(goal, a.GoalVelocity, a.Hertz, a.Power * Strength / MaxStrength);

            if (!Mine(a.Palm)) return;
            var fore = a.Limb.Lower.transform.rotation;
            var palm = fore * Quaternion.Euler(a.Busy ? 0 : 12f, a.Busy ? 0 : -62f * a.Side, 0);
            // The hand keeps to the line of the arm, more or less, and turns its inside to what it is after.
            if (a.Facing != Vector3.zero && Vector3.ProjectOnPlane(a.Facing, fore * Vector3.up) is { sqrMagnitude: > .02f } side) palm = Quaternion.LookRotation(-side, Vector3.Slerp(fore * Vector3.up, -a.Facing, .3f));
            a.Wrist.Muscle(6f * firm, 1.4f);
            a.Wrist.Aim(palm, fore);
            var hand = a.Palm.transform.rotation;
            float curl = Mathf.Lerp(a.Busy ? -8f : 24f, 84f, a.Grip);
            for (int i = 0; i < a.Fingers.Count; i++)
            {
                var b = a.Fingers[i];
                if (!b.Joint || !Mine(b.Child)) continue;
                b.Muscle(8f, 1.2f);
                b.Aim(hand * Quaternion.Euler(curl + i * 4f, 0, (i - 1) * Mathf.Lerp(a.Busy ? 13f : 5f, 0, a.Grip)), hand);
            }
            if (!a.Thumb.Joint || !Mine(a.Thumb.Child)) return;
            a.Thumb.Muscle(8f, 1.2f);
            a.Thumb.Aim(hand * Quaternion.Euler(Mathf.Lerp(18f, 66f, a.Grip), 0, -a.Side * Mathf.Lerp(a.Busy ? 52f : 26f, -14f, a.Grip)), hand);
        }

        /// <summary>Where a hand hangs. It swings against the leg on its own side, as a walker's does.</summary>
        Vector3 RestingWrist(Arm a)
        {
            var f = Frame;
            var t = Chest.transform;
            float swing = 0;
            if (Legs.Count == 2) swing = -Vector3.Dot(LegOn(a.Side).Foot - Core.transform.position, Ahead) * .8f;
            float reach = f.UpperArm + f.Forearm;
            return t.TransformPoint(f.ShoulderAt(a.Side)) + t.right * (a.Side * reach * .16f) + Vector3.down * (reach * .93f) + (Legs.Count == 2 ? Ahead : t.forward) * (reach * .08f + Mathf.Clamp(swing, -reach * .45f, reach * .45f));
        }

        // Elbows go back and out.
        Vector3 Elbow(Arm a)
        {
            var t = Chest.transform;
            if (Doing == Act.Carry && a == grabbing) return t.right * a.Side - t.up * .35f;      // out to the side, so that the hand lies across
            return Prone && a.Limb != null ? t.right * a.Side + Vector3.up * .7f : t.right * (a.Side * .55f) - t.forward - t.up * .2f;
        }

        // ---- without legs ----

        protected override bool Crawling => Alive && Prone && WorkingArms > 0 && Strength > .5f * MaxStrength;

        /// <summary>On its belly, hauling itself along hand over hand.</summary>
        void Crawl(float dt)
        {
            if (Strength < .06f) return;
            var body = Core.Body;
            var t = Core.transform;
            float s = Strength / MaxStrength, u = Frame.U;
            // It drags itself round a little at a time. Nothing that size spins about on its belly.
            if (heading == Vector3.zero) heading = Ahead;
            heading = Vector3.RotateTowards(heading, (Drive.sqrMagnitude > .1f ? Drive : Facing).Flat().normalized, Mathf.Max(LeastCrawlTurn, nimble * CrawlTurn) * Vigour * Mathf.Deg2Rad * dt, 0);
            var ahead = heading = heading.Flat().normalized;
            // And it only gets along the way it is lying. Until that is more or less the right way it hardly moves, or it would go round you in circles.
            var along = ahead * (Drive.magnitude * Mathf.Lerp(.1f, 1f, Mathf.InverseLerp(.5f, .95f, Vector3.Dot(Drive.normalized, ahead))));

            // Belly down, looking the way it wants to go. It goes over on the ground, so it takes its time.
            var want = Quaternion.LookRotation(Vector3.down + ahead * .12f, ahead);
            (want * Quaternion.Inverse(t.rotation)).ToAngleAxis(out float angle, out var axis);
            if (angle > 180f) angle -= 360f;
            var turn = axis.Finite() ? axis * Mathf.Clamp(angle * Mathf.Deg2Rad, -1f, 1f) : Vector3.zero;
            body.AddTorque((turn * 60f - body.angularVelocity * 16f) * (Balance * s), ForceMode.Acceleration);

            bool down = t.position.y - Terra.At(t.position) < .26f * Height;
            int pulling = 0, swinging = 0;
            foreach (var a in arms) if (a.Reaches && a.Phase < 1f) swinging++;
            float reach = Frame.UpperArm + Frame.Forearm;
            foreach (var a in arms)
            {
                if (!a.Reaches) { a.Busy = false; continue; }
                if (grabbing == a) { a.Phase = 1f; a.Plant = a.Limb.Tip; continue; }
                a.Busy = true; a.Hertz = 2.6f; a.Power = 200f; a.Facing = Vector3.down;
                var shoulder = a.Limb.SocketWorld;
                var side = Vector3.Cross(Vector3.up, ahead) * a.Side;
                if (a.Phase < 1f)
                {
                    a.Phase = Mathf.Min(1f, a.Phase + dt / .62f);
                    a.Plant = shoulder + ahead * (reach * .72f) + side * (reach * .22f);
                    a.Plant.y = Terra.At(a.Plant) + .02f * u;
                    a.Goal = Vector3.Lerp(a.From, a.Plant, Mathf.SmoothStep(0, 1, a.Phase)) + Vector3.up * (Mathf.Sin(a.Phase * Mathf.PI) * .09f * u);
                    a.Grip = .15f;
                    if (a.Phase >= 1f && down) { Fx.Dust(a.Plant, .5f); Sfx.Play(Sound.Stomp, a.Plant, .5f, 1.3f, Carries); }
                }
                else
                {
                    a.Goal = a.Plant; a.Grip = .5f;
                    pulling++;
                    float left = Vector3.Dot(a.Plant - shoulder, ahead);
                    if (swinging == 0 && (left < reach * .12f || (a.Plant - shoulder).magnitude > reach * 1.15f)) { a.Phase = 0; a.From = a.Limb.Tip; swinging++; }
                }
            }
            if (!down || pulling == 0) return;
            // It pulls itself up a bank, and not into it.
            var bank = Quaternion.FromToRotation(Vector3.up, Terra.Normal(t.position) + Terra.Normal(t.position + ahead * (.25f * Height)));
            body.AddForce(bank * Vector3.ClampMagnitude((along - body.linearVelocity.Flat()) * 11f, 24f) * (TotalMass * s));
        }

        // ---- being hurt ----

        public override bool Giant => true;
        // Nothing it does to itself hurts it. Being knocked over by somebody does.
        public override bool Jumps => true;
        // Something that size is shoved, at the most. It does not fly.
        public override void Fling(Vector3 change) => base.Fling(new Vector3(change.x * .6f, Mathf.Clamp(change.y * .1f, -1f, 1f), change.z * .6f));

        int livesAtFirst = 1;
        /// <summary>How many it started with.</summary>
        public int LivesAtFirst => livesAtFirst;
        /// <summary>While it has lost its nape and not grown another.</summary>
        public bool Reels => reeling > 0;
        float shaken, floored, steady, reeling;
        const float LongestDown = 3.6f, SteadyTime = 4f, Reeling = 4.4f;
        /// <summary>A jerk of the head and shoulders that passes.</summary>
        float flinch;

        /// <summary>One knock spoils its aim. It takes several, close together, to have it over.</summary>
        public override void Stagger(float seconds)
        {
            if (Stunned > 0) { if (floored < LongestDown) base.Stagger(Mathf.Min(seconds, .8f)); return; }
            flinch = Mathf.Max(flinch, Mathf.Min(.7f, .2f + seconds * .4f));
            Interrupt();
            if (Time.time < steady) return;
            shaken += seconds;
            if (shaken < Footing) return;
            shaken = 0;
            base.Stagger(1.6f);
        }

        void Recover(float dt)
        {
            flinch = Mathf.Max(0, flinch - dt);
            shaken = Mathf.MoveTowards(shaken, 0, dt * .3f);
            if (Stunned > 0) floored += dt;
            else if (floored > 0) { floored = 0; steady = Time.time + SteadyTime; }
            if (reeling <= 0) return;
            reeling -= dt;
            if (reeling > 0) return;
            // It closes over, and there is less of it left underneath.
            Nape = Join(Frame.Nape, Neck, Frame.NapeAt, Neck.transform.rotation, Physique.Weak, Role.Trunk, 34f * Height / 11f, 0, out _);
            Settle(Nape);
            Roar();
            Boil(Nape.Centre, 14, Height * .05f);
        }

        void LoseNape(Source by)
        {
            Lives--;
            if (Lives <= 0) { Ended = End.Nape; Die(by); return; }
            Tricks.Call(Lives == 1 ? "ONE TO GO" : Lives + " TO GO", 100);
            Vitality = Mathf.Min(Vitality, MaxVitality * Lives / livesAtFirst);
            reeling = Reeling;
            Interrupt();
            base.Stagger(2.2f);
            Say(Sound.Shriek, 1f, .8f);
            Feel.ShakeAt(Position, .8f, Height * 2f);
            Boil(Neck.Centre, 22, Height * .06f);
        }

        protected override float LimbCost => .06f;
        protected override float Share(Chunk part) => part.Role switch { Role.Core => .3f, Role.Trunk => .3f, Role.Head => .3f, Role.Limb => .1f, _ => 0f };

        public override void WasHurt(Chunk part, in Blow blow, float damage)
        {
            lastBy = blow.By;
            base.WasHurt(part, blow, damage);
            Sting(part);
        }

        public override void WasCut(Chunk part, Chunk severed, float share, Source by)
        {
            lastBy = by;
            // Its own leg, rolling about, is not something else to be hit by.
            if (severed) foreach (var p in Parts) if (p) Physics.IgnoreCollision(p.Shell, severed.Shell);
            base.WasCut(part, severed, share, by);
            if (!Alive) return;
            if (!Mine(Head)) { Behead(by); return; }
            if (part == Nape || !Mine(Nape))
            {
                // Half a nape is no nape.
                if (Mine(Nape)) Nape.Remove();
                if (Alive && reeling <= 0) LoseNape(by);
                return;
            }
            // The cut is the last face the part has.
            stumps.Add((part, part.Poly.FaceCentre(part.Poly.Faces.Length - 1), Time.time));
            Sting(part);
        }

        // ---- steam ----

        readonly List<(Chunk on, Vector3 at, float since)> stumps = new();
        const float FumesFor = 9f;

        /// <summary>Whatever has been cut smokes for a while.</summary>
        void Fume(float dt)
        {
            for (int i = stumps.Count - 1; i >= 0; i--)
            {
                var (on, at, since) = stumps[i];
                float age = Time.time - since;
                if (age > FumesFor || !Mine(on)) { stumps.RemoveAt(i); continue; }
                if (Random.value < dt * Mathf.Lerp(16f, 3f, age / FumesFor)) Fx.Puff(on.transform.TransformPoint(at), Vector3.up * Random.Range(1f, 2.6f) + Random.insideUnitSphere, Height * Random.Range(.012f, .024f), .9f);
            }
        }

        protected static void Boil(Vector3 at, int puffs, float size)
        {
            for (int i = 0; i < puffs; i++) { var way = Random.onUnitSphere; Fx.Puff(at + way * size * .5f, way * Random.Range(2f, 6f) + Vector3.up * 2f, size * Random.Range(.5f, 1f), .9f); }
            Sfx.Play(Sound.Steam, at, Mathf.Clamp01(size * .5f), Mathf.Clamp(1.3f - size * .2f, .6f, 1.2f), 80f);
        }
    }
}
