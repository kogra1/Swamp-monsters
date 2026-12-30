using UnityEngine;

namespace SwampMonsters
{
    // What a giant does with its body. Everything it does to you starts with something you can see coming.
    public abstract partial class Titan
    {
        public enum Act : byte { Walk, Wind, Reach, Miss, Carry, Cock, Swat, Lift, Stomp, Crouch, Leap, Scoop, Heave, Hiss }
        public Act Doing { get; private set; }

        /// <summary>Damage for each thing it does.</summary>
        protected float Bite = 42f, Slap = 18f, Stamp = 32f;
        /// <summary>Seconds it waits after trying something, more or less.</summary>
        protected float Patience = 1.6f;
        /// <summary>How open its mouth hangs when there is nothing in it.</summary>
        protected float Slack;
        /// <summary>What not all of them do: jump at people, throw stones at people, and blow people off with steam.</summary>
        protected bool Leaps, Throws = true, Steams;
        protected float Dive = 28f, Stone = 17f, Scald = 9f;

        /// <summary>The arm that is out to get somebody.</summary>
        Arm grabbing;
        Leg stamper;
        IHandful held;
        Vector3 mark, sweep;
        float began, ends, cooldown = 1.2f, hold, close, clinging, perched, nextLeap;
        /// <summary>Which way round it goes when it has to.</summary>
        float round = 1f;
        bool struck;
        /// <summary>One stone at a time is plenty, however many of them there are.</summary>
        static float nextThrow;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Forget() => nextThrow = 0;
        const float PerchTime = 3.2f, ClingTime = 2.6f;

        /// <summary>The stone it has in its hand, if there is one.</summary>
        public Chunk Rock { get; private set; }
        /// <summary>Whoever it has in its hand.</summary>
        public IHandful Holding => held;
        /// <summary>Big things take longer over everything.</summary>
        float Bulk => Mathf.Sqrt(Height / 11f);
        /// <summary>And so do those that are no longer all there.</summary>
        float Slow => Bulk / Mathf.Lerp(.4f, 1f, Vigour);
        /// <summary>From 0 to 1, how far along it is with what it is doing.</summary>
        float Along => Mathf.Clamp01((Time.time - began) / Mathf.Max(.01f, ends - began));
        /// <summary>Up to doing something, on its feet or on its belly.</summary>
        bool Able => Alive && Strength > .8f * MaxStrength && flinch <= 0 && (Prone || Standing);

        /// <summary>The middle of a hand, where somebody would be held.</summary>
        public Vector3 Hollow(Arm a)
        {
            // A big fist would swallow a person whole, so they are held by the legs and look out over the top.
            float fist = .035f * Frame.U * Frame.Hands;
            return a.Palm.transform.TransformPoint(Frame.HollowAt) + Vector3.up * Mathf.Max(0, fist - .4f);
        }
        /// <summary>Where somebody it is holding should be by the end of this step.</summary>
        public Vector3 Hollow(IHandful who) => grabbing != null && Mine(grabbing.Palm) ? Hollow(grabbing) + grabbing.Palm.Body.linearVelocity * Time.fixedDeltaTime : who.Position;
        public Vector3 Lips => Head.transform.TransformPoint(Frame.LipsAt);

        void Begin(Act what, float seconds) { Doing = what; began = Time.time; ends = Time.time + seconds; struck = false; }

        void Settle(float rest)
        {
            if (grabbing != null) { grabbing.Busy = false; grabbing.Grip = 0; grabbing.Facing = Vector3.zero; grabbing.Phase = 1f; }
            if (stamper is { Held: true })
            {
                // Put off half way it takes the foot down again, or it would go on standing on it up there.
                stamper.Held = false; stamper.Stepping = stamper.Foot.y > Terra.At(stamper.Foot) + Ankle + .02f * Height;
                stamper.Phase = 0; stamper.From = stamper.Foot;
            }
            if (Doing is Act.Crouch or Act.Leap) foreach (var a in arms) a.Busy = false;
            LoseRock();
            grabbing = null; stamper = null;
            cooldown = rest / Vigour;
            Begin(Act.Walk, 0);
        }

        /// <summary>Somebody is at its legs. It does not wait for its next chance to do something about that.</summary>
        void Sting(Chunk part)
        {
            if (Doing != Act.Walk) return;
            foreach (var l in Legs) if (part == l.Limb.Upper || part == l.Limb.Lower || part == l.Shoe) cooldown = Mathf.Min(cooldown, .25f);
        }

        /// <summary>Whatever it was about to do, it has been put off. A hand that has hold of somebody gives a little.</summary>
        void Interrupt()
        {
            if (held != null) { hold -= .5f; if (hold <= 0) Drop(); return; }
            if (Doing is Act.Wind or Act.Reach or Act.Cock or Act.Swat or Act.Lift or Act.Crouch or Act.Scoop or Act.Heave) Settle(.7f);
        }

        void LoseRock()
        {
            if (Rock) Rock.Body.isKinematic = false;
            Rock = null;
        }

        /// <summary>Lets go of whoever it has.</summary>
        public void Drop()
        {
            var who = held;
            held = null;
            if (who is { } h && h.Holder == this) { if (Alive) Tricks.Call("NOT ON THE MENU", 20); h.Release((Ahead * 3f + Vector3.up * 3f) + (Mine(grabbing?.Palm) ? grabbing.Palm.Body.linearVelocity * .3f : Vector3.zero)); }
            Settle(Patience);
        }

        protected override void OnDeath(Source by)
        {
            if (held != null) Drop();
            LoseRock();
            base.OnDeath(by);
        }

        protected override void Think(float dt)
        {
            Drive = Vector3.zero;
            cooldown -= dt * Fury.Haste;
            Gape = Mathf.MoveTowards(Gape, held != null ? 1f : Doing is Act.Wind or Act.Reach ? .8f : Slack, dt * 3f);
            if (held != null && held.Holder != this) { held = null; Settle(Patience); }
            if (held != null && (grabbing == null || !grabbing.Holds)) Drop();

            if (Target is not { } prey)
            {
                if (Doing != Act.Walk) Settle(1f);
                Stoop(0, dt);
                Gaze = Head.Centre + Ahead * 10f;
                return;
            }
            var to = (prey.Position - Position).Flat();
            float dist = to.magnitude, up = prey.Position.y - Terra.At(prey.Position);
            var dir = to / Mathf.Max(.01f, dist);
            Facing = dir;
            Gaze = prey.Position + Vector3.up * .5f;
            if (!Able && Doing is not (Act.Walk or Act.Carry or Act.Leap)) Settle(.8f);
            bool free = prey is not IHandful { Holder: not null };
            clinging = free && !Prone && (prey.Position - Chest.Centre).magnitude < .25f * Height && up > .3f * Height ? clinging + dt : Mathf.Max(0, clinging - dt * .5f);
            perched = free && up > 1.12f * Height && prey.Velocity.sqrMagnitude < 49f ? perched + dt : Mathf.Max(0, perched - dt * 2f);

            switch (Doing)
            {
                case Act.Crouch: Duck(prey, dir, dist, dt); break;
                case Act.Leap: Fly(prey, dir); break;
                case Act.Scoop: Scoop(dt); break;
                case Act.Heave: Heave(prey, dir, dist, dt); break;
                case Act.Hiss: Seethe(prey, dt); break;
                case Act.Walk: Hunt(prey, dir, dist, up, dt); break;
                case Act.Wind: Wind(prey, up, dt); break;
                case Act.Reach: Grab(prey, up, dt); break;
                case Act.Miss:
                    // The arm stays where it is a moment longer than is good for it.
                    grabbing.Goal = mark; grabbing.GoalVelocity = Vector3.zero; grabbing.Grip = Mathf.MoveTowards(grabbing.Grip, .9f, dt * 5f);
                    if (Time.time > ends || !grabbing.Reaches) Settle(Random.Range(.6f, 1.2f) * Patience);
                    break;
                case Act.Carry: Carry(dt); break;
                case Act.Cock: Cock(prey, dt); break;
                case Act.Swat: Swing(prey); break;
                case Act.Lift: Hover(prey, up); break;
                case Act.Stomp: Trample(prey, dir); break;
            }
        }

        /// <summary>Bends down to a height above the ground, measured in shares of its own.</summary>
        void Stoop(float low, float dt)
        {
            if (Prone) { Bend = Crouch = 0; return; }
            Bend = Mathf.MoveTowards(Bend, 58f * low, dt * 95f / Slow);
            Crouch = Mathf.MoveTowards(Crouch, .16f * Height * low, dt * .32f * Height / Slow);
            Tilt = Ahead * (low * .28f);
        }
        /// <summary>0 for somebody at the height of its shoulders, 1 for somebody on the ground.</summary>
        float Low(float up) => Mathf.InverseLerp(.62f, .1f, up / Height);

        // ---- looking for a chance ----

        void Hunt(IPrey prey, Vector3 dir, float dist, float up, float dt)
        {
            Stoop(dist < .6f * Height && up < .5f * Height ? Low(up) * .35f : 0, dt);
            float near = (Prone ? .5f : .27f) * Height;
            if (dist > near) Drive = dir * Pace;
            if (perched > .8f && !Prone && dist < 1.5f * Height) StandBack(prey, dir, dist);

            var there = prey.Position - Chest.Centre;
            bool taken = prey is IHandful { Holder: not null };
            // Somebody is climbing about on it.
            close = !taken && !Prone && there.magnitude < .22f * Height && up > .3f * Height ? close + dt : 0;
            if (taken || !Able) return;
            if (Steams && clinging > ClingTime) { Begin(Act.Hiss, 1.15f); Sfx.Play(Sound.Hiss, Neck.Centre, 1f, .5f); return; }
            if (close > .9f && Free(out var hand, prey.Position)) { close = 0; Aim(hand, Act.Cock, .42f * Slow); return; }
            if (cooldown > 0) return;

            float angle = Vector3.Angle(Ahead, dir);
            // Between its feet, or at its heels, where its hands do not reach.
            if (!Prone && up < 1.8f && dist < (angle > 80f ? .28f : .17f) * Height && CanStand) { Raise(prey); return; }
            if (Leaps && !Prone && Time.time > nextLeap && angle < 40f && dist > .75f * Height && dist < 2.4f * Height && up < 1.6f * Height && Sees(Head.Centre, prey)) { Growl(); Begin(Act.Crouch, .5f); return; }
            if (Throws && !Prone && perched > PerchTime && Time.time > nextThrow && angle < 50f && dist > .3f * Height && dist < 3.4f * Height && Sees(Head.Centre, prey) && Free(out hand, prey.Position) && hand.Holds)
            {
                nextThrow = Time.time + 2.6f;
                Aim(hand, Act.Scoop, .95f * Slow);
                return;
            }
            if (up > 1.15f * Height || angle > 80f || !Free(out hand, prey.Position)) return;
            float reach = Prone ? .62f : Mathf.Lerp(.52f, .4f, Low(up));
            if (dist > reach * Height) return;
            bool fast = (prey.Velocity - Core.Body.linearVelocity).magnitude > 13f;
            if (fast || !hand.Holds) Aim(hand, Act.Cock, .36f * Slow); else Aim(hand, Act.Wind, .55f * Slow);
        }

        /// <summary>From right underneath all it could see of somebody are the soles of their feet. It takes a few steps back, or to the side.</summary>
        void StandBack(IPrey prey, Vector3 dir, float dist)
        {
            float best = (Leaps ? 1.25f : 1.05f) * Height;
            if (!Sees(Head.Centre, prey)) Drive = (Vector3.Cross(Vector3.up, dir) * round - dir * .7f).normalized * (.8f * WalkSpeed);
            else if (dist < best * .85f) Drive = dir * (-.7f * WalkSpeed);
            else if (dist < best * 1.1f) Drive = Vector3.zero;
        }

        /// <summary>The arm to use on somebody over there: the one on that side, if it still can.</summary>
        bool Free(out Arm hand, Vector3 at)
        {
            int side = Vector3.Dot(at - Position, Chest.transform.right) < 0 ? -1 : 1;
            hand = ArmOn(side);
            if (hand.Holds) return true;
            var other = ArmOn(-side);
            if (other.Holds || !hand.Reaches) hand = other;
            return hand.Reaches;
        }

        void Aim(Arm hand, Act what, float seconds)
        {
            grabbing = hand;
            hand.Busy = true; hand.Grip = 0; hand.Hertz = 2f; hand.Power = 160f; hand.GoalVelocity = Vector3.zero;
            Begin(what, seconds);
            Growl();
        }

        void Growl() => Say(Sound.Growl);

        static bool Sees(Vector3 from, IPrey prey) => !Physics.Linecast(from, prey.Position + Vector3.up * .3f, Layers.WorldMask, QueryTriggerInteraction.Ignore);

        // ---- picking somebody up ----

        /// <summary>Where the wrist has to be for the hollow of the hand to be here.</summary>
        Vector3 WristFor(Arm a, Vector3 hollow) => Mine(a.Palm) ? hollow - (Hollow(a) - a.Limb.Tip) : hollow;

        void Wind(IPrey prey, float up, float dt)
        {
            // The hand goes back, open. That is your cue.
            var a = grabbing;
            if (!a.Reaches) { Settle(1f); return; }
            Stoop(Low(up), dt);
            var u = Frame.U;
            a.Goal = a.Limb.SocketWorld + Chest.transform.TransformDirection(new Vector3(a.Side * .16f, .1f, -.02f)) * u;
            a.Facing = (prey.Position - a.Limb.Tip).normalized;
            a.Grip = 0;
            if (Time.time < ends) return;
            mark = prey.Position + Vector3.ClampMagnitude(prey.Velocity * (.26f * Slow), .3f * Height);
            Begin(Act.Reach, .34f * Slow);
            Sfx.Play(Sound.Whoosh, a.Limb.Tip, 1f, .5f);
        }

        void Grab(IPrey prey, float up, float dt)
        {
            var a = grabbing;
            if (!a.Holds) { Settle(1f); return; }
            Stoop(Low(up), dt);
            // It is committed: it follows you a little, and no more.
            mark = Vector3.MoveTowards(mark, prey.Position, dt * 5f * Bulk * Vigour);
            var goal = WristFor(a, mark);
            var arm = a.Limb.SocketWorld;
            a.Goal = arm + Vector3.ClampMagnitude(goal - arm, Frame.UpperArm + Frame.Forearm);
            a.Hertz = 3f / Slow; a.Power = 380f; a.Facing = (prey.Position - a.Limb.Tip).normalized;
            a.Grip = Mathf.Lerp(0, .35f, Along);
            if ((Hollow(a) - prey.Position).magnitude < .06f * Frame.U * Frame.Hands + .55f && (prey.Velocity - a.Palm.Body.linearVelocity).magnitude < 34f && prey is IHandful h && h.Seize(this))
            {
                held = h; hold = 1f; mark = prey.Position;
                Begin(Act.Carry, 2.1f * Mathf.Max(1f, Slow));      // time enough to do something about it
                Sfx.Play(Sound.Splat, prey.Position, 1f, .7f);
                Feel.Shake(.5f);
                return;
            }
            if (Time.time < ends) return;
            mark = a.Limb.Tip;
            Begin(Act.Miss, .55f * Slow);
        }

        void Carry(float dt)
        {
            var a = grabbing;
            Stoop(0, dt);
            Facing = Ahead;
            float k = Along;
            a.Grip = 1f; a.Hertz = 1.6f / Slow; a.Power = 200f;
            var face = Head.transform;
            // Up in front of it, clear of its own belly. Held there for a good look, and then in it goes.
            var look = Lips + face.forward * (.17f * Frame.U) + face.up * (.03f * Frame.U);
            if (!Prone)
            {
                var front = Position + Ahead * (.4f * Height);
                front.y = Terra.At(Position) + .8f * Height;
                // Out from under it first and only then up. It is still bent over, and the short way goes right through its chest.
                float clear = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, .14f, k)), rise = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.08f, .32f, k));
                front = new Vector3(Mathf.Lerp(mark.x, front.x, clear), Mathf.Lerp(mark.y, front.y, rise), Mathf.Lerp(mark.z, front.z, clear));
                look = Vector3.Lerp(front, look, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.35f, .6f, k)));
            }
            var goal = Vector3.Lerp(look, Lips + face.forward * .45f, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.62f, .95f, k)));
            a.Goal = WristFor(a, goal);
            a.Facing = (Head.Centre - a.Palm.Centre).normalized;
            Gaze = held.Position;
            Gape = Mathf.Max(Gape, Mathf.InverseLerp(.45f, .7f, k));
            if (k < 1f) return;

            Gape = 0;
            var who = held;
            Sfx.Play(Sound.Chomp, Lips, 1f, Mathf.Clamp(1.2f - Height * .02f, .6f, 1f));
            Fx.Star(Lips, 1.6f);
            who.Hurt(Bite * Vigour, Vector3.zero, Title);
            held = null;
            // Not to its taste.
            if (who.Holder == this) who.Release(face.forward * 9f + Vector3.up * 6f + face.right * Random.Range(-4f, 4f));
            Settle(Patience * 1.6f);
        }

        // ---- hitting out ----

        void Cock(IPrey prey, float dt)
        {
            var a = grabbing;
            if (!a.Reaches) { Settle(1f); return; }
            var arm = a.Limb.SocketWorld;
            float reach = Frame.UpperArm + Frame.Forearm;
            a.Goal = arm + Chest.transform.TransformDirection(new Vector3(a.Side * .8f, .3f, .1f)) * reach;
            a.Facing = -Chest.transform.right * a.Side;
            if (Time.time < ends) return;
            mark = prey.Position + Vector3.ClampMagnitude(prey.Velocity * (.17f * Slow), .3f * Height);
            sweep = (mark - a.Limb.Tip).normalized;
            Begin(Act.Swat, .36f * Slow);
            Sfx.Play(Sound.Whoosh, a.Limb.Tip, 1f, .45f);
        }

        void Swing(IPrey prey)
        {
            var a = grabbing;
            if (!a.Reaches) { Settle(1f); return; }
            // Through where you are going to be, and on past it.
            var arm = a.Limb.SocketWorld;
            float reach = Frame.UpperArm + Frame.Forearm;
            a.Goal = arm + Vector3.ClampMagnitude(mark + sweep * (Height * .16f) - arm, reach);
            a.Hertz = 2.6f / Slow; a.Power = 360f; a.Facing = sweep;
            var hand = Mine(a.Palm) ? a.Palm.Centre : a.Limb.Tip;
            if (!struck && (hand - prey.Position).magnitude < .065f * Frame.U * Frame.Hands + .5f)
            {
                struck = true;
                prey.Hurt(Slap * Vigour, sweep * 13f + Vector3.up * 5f, Title);
                Fx.Star(prey.Position, 1.2f);
            }
            if (Time.time > ends) Settle(Random.Range(.5f, 1.1f) * Patience);
        }

        // ---- jumping at somebody ----

        void Duck(IPrey prey, Vector3 dir, float dist, float dt)
        {
            Bend = Mathf.MoveTowards(Bend, 34f, dt * 120f);
            Crouch = Mathf.MoveTowards(Crouch, .17f * Height, dt * .6f * Height);
            Stretch(new Vector3(.3f, -.45f, -.8f), 3f);
            if (Time.time < ends) return;

            // To where you will be, if you do not think of something. Its chest gets there, not its feet, and it goes over on its front on the way.
            float least = Mathf.Clamp(dist / 19f, .42f, .95f);
            mark = prey.Position + Vector3.ClampMagnitude(prey.Velocity * (least * .55f), .5f * Height);
            var v = Maths.Jump(Core.Centre, mark - dir * (.16f * Height) + Vector3.up * (.05f * Height), least, out float time);
            var spin = Vector3.Cross(Vector3.up, dir) * (68f * Mathf.Deg2Rad / time);
            foreach (var p in Parts)
            {
                if (!p) continue;
                p.Body.linearVelocity = v + Vector3.Cross(spin, p.Centre - Core.Centre);
                p.Body.angularVelocity = spin;
            }
            AirborneUntil = Time.time + time + .1f;
            Begin(Act.Leap, time + .1f);
            Say(Sound.Shriek);
            Fx.Dust(Position.Flat() + Vector3.up * Terra.At(Position), 1.2f);
        }

        void Fly(IPrey prey, Vector3 dir)
        {
            Bend = Crouch = 0;
            Stretch(new Vector3(.12f, .95f, .25f), 4f);      // arms out past its head
            if (!struck && (Gap(prey.Position, Core.Centre, Head.Centre) < .11f * Height + .6f || Touches(arms[0]) || Touches(arms[1])))
            {
                struck = true;
                prey.Hurt(Dive * Vigour, Core.Body.linearVelocity.Flat().normalized * 10f + Vector3.up * 5f, Title);
                Fx.Star(prey.Position, 1.4f);
            }
            bool down = Along > .4f && Core.Body.linearVelocity.y < 1f && Core.Centre.y - Terra.At(Position) < .16f * Height;
            if (Time.time < ends && !down) return;
            nextLeap = Time.time + Random.Range(4.5f, 8f);
            Settle(Patience * 1.4f);
            AirborneUntil = 0;
            var at = Position; at.y = Terra.At(at);
            Fx.Dust(at, 2f); Fx.Shockwave(at, .5f * Height, .3f);
            Sfx.Play(Sound.Slam, at, .9f, .9f);
            Feel.ShakeAt(at, .5f, Height * 4f);
            base.Stagger(1.25f);      // flat on its face, with its neck in the open

            bool Touches(Arm a) => a.Reaches && (a.Limb.Tip - prey.Position).sqrMagnitude < 1.1f;
        }

        static float Gap(Vector3 p, Vector3 a, Vector3 b)
        {
            float t = Mathf.Clamp01(Vector3.Dot(p - a, b - a) / Mathf.Max(1e-4f, (b - a).sqrMagnitude));
            return (Vector3.Lerp(a, b, t) - p).magnitude;
        }

        /// <summary>Both arms out this way from the shoulders, x being outwards, in the space of its chest.</summary>
        void Stretch(Vector3 way, float hertz)
        {
            foreach (var a in arms)
            {
                if (!a.Reaches) continue;
                a.Busy = true; a.Hertz = hertz; a.Power = 260f; a.Grip = 0; a.Facing = Vector3.zero;
                a.GoalVelocity = Core.Body.linearVelocity;
                a.Goal = a.Limb.SocketWorld + Chest.transform.TransformDirection(new Vector3(way.x * a.Side, way.y, way.z)) * ((Frame.UpperArm + Frame.Forearm) * .95f);
            }
        }

        // ---- throwing things ----

        void Scoop(float dt)
        {
            var a = grabbing;
            if (!a.Holds) { Settle(1f); return; }
            Stoop(1f, dt);
            Facing = Ahead;
            var at = Position + Ahead * (.22f * Height) + Chest.transform.right.Flat() * (a.Side * .1f * Height);
            at.y = Terra.At(at) + .035f * Height;
            Gaze = at;
            a.Goal = WristFor(a, at); a.Hertz = 2.2f / Slow; a.Power = 260f; a.Facing = Vector3.down;
            a.Grip = Mathf.InverseLerp(.65f, .95f, Along);
            if (Time.time < ends) return;
            Rock = Boulder.Dig(Height, Hollow(a));
            at.y = Terra.At(at);
            Fx.Dust(at, Mathf.Clamp(Height * .06f, .5f, 1.6f)); Sfx.Play(Sound.Crack, at, .7f, .6f);
            Begin(Act.Heave, .95f * Slow);
        }

        void Heave(IPrey prey, Vector3 dir, float dist, float dt)
        {
            var a = grabbing;
            if (!a.Holds || !Rock || Rock.Health <= 0) { Settle(1f); return; }
            Stoop(0, dt);
            float reach = Frame.UpperArm + Frame.Forearm;
            bool over = Along > .7f;
            a.Grip = .8f; a.Facing = Vector3.zero;
            a.Hertz = (over ? 3.6f : 2f) / Slow; a.Power = over ? 460f : 220f;
            a.Goal = a.Limb.SocketWorld + (over ? dir * .75f + Vector3.up * .6f : Chest.transform.TransformDirection(new Vector3(a.Side * .35f, .6f, -.7f))) * reach;
            Rock.Body.MovePosition(Hollow(a));
            if (Along < .88f) return;

            var from = Rock.Centre;
            float time = Mathf.Clamp((prey.Position - from).magnitude / 31f, .4f, 1.8f);
            var way = Lead(time);
            // Over the top of whatever is in the way, if a higher throw will do it.
            for (int i = 0; i < 3 && !Boulder.Open(Rock, way, time, prey.Position); i++) way = Lead(time *= 1.3f);
            var stone = Rock;
            Rock = null;
            Boulder.Throw(stone, way, Stone * Vigour, this);
            Sfx.Play(Sound.Whoosh, from, 1f, .5f);
            perched = 1f;
            Settle(Patience * 1.3f);

            Vector3 Lead(float t) => Maths.Lob(from, prey.Position + prey.Velocity * (t * .7f), t);
        }

        // ---- steam ----

        void Seethe(IPrey prey, float dt)
        {
            Stoop(0, dt);
            Facing = Ahead;
            for (int i = 0; i < 2; i++) { var way = Random.onUnitSphere; way.y = Mathf.Abs(way.y); Fx.Puff(Neck.Centre + way * (.09f * Height), way * (3f + 6f * Along) + Vector3.up * 2f, Height * Mathf.Lerp(.008f, .03f, Along), .7f); }
            if (Time.time < ends) return;
            clinging = 0;
            Boil(Neck.Centre, 60, Height * .09f);
            Sfx.Play(Sound.Boom, Neck.Centre, .8f, 1.3f);
            Feel.ShakeAt(Neck.Centre, .9f, Height * 1.6f);
            Wire.Snap(this);
            var off = prey.Position - Neck.Centre;
            if (off.magnitude < .38f * Height) prey.Hurt(Scald, off.normalized * 17f + Vector3.up * 7f, "STEAM");
            Settle(Patience);
        }

        // ---- stamping ----

        void Raise(IPrey prey)
        {
            stamper = LegOn(Vector3.Dot(prey.Position - Position, Core.transform.right) < 0 ? -1 : 1);
            if (!stamper.Able || LegOn(stamper.Gang == 0 ? 1 : -1) is { Stepping: true }) { stamper = null; return; }
            mark = prey.Position;
            Begin(Act.Lift, .62f * Slow);
            Growl();
        }

        // The stride must not have a say in this, or it pulls the foot on ahead, and the whole giant after it.
        void Hang(Vector3 at)
        {
            if (!stamper.Held) { stamper.Stepping = stamper.Held = true; stamper.Phase = .5f; stamper.From = stamper.Foot; }
            stamper.Foot = Vector3.MoveTowards(stamper.Foot, at, 1.4f * Height / Slow * Time.fixedDeltaTime);
        }

        void Hover(IPrey prey, float up)
        {
            if (!stamper.Able) { Settle(1f); return; }
            if (Time.time < ends - .24f * Slow)
            {
                var from = Position.Flat();
                mark = from + Vector3.ClampMagnitude((prey.Position + prey.Velocity * .15f).Flat() - from, .24f * Height);
            }
            mark.y = Terra.At(mark);
            Hang(mark + Vector3.up * (.17f * Height));
            if (Time.time > ends) Begin(Act.Stomp, .15f * Slow);
        }

        void Trample(IPrey prey, Vector3 dir)
        {
            if (!stamper.Able) { Settle(1f); return; }
            Hang(mark + Vector3.up * Mathf.Lerp(.17f * Height, Ankle, Along));
            if (Along < 1f) return;
            Blast.Tremor(mark, .34f * Height, Mathf.Clamp(Height / 14f, .7f, 1.6f));
            Feel.ShakeAt(mark, .7f, Height * 2f);
            if (Maths.FlatDistance(prey.Position, mark) < .055f * Height + .5f && prey.Position.y - Terra.At(prey.Position) < 2f) prey.Hurt(Stamp * Vigour, dir * 7f + Vector3.up * 5f, Title);
            Settle(Random.Range(.7f, 1.2f) * Patience);
        }

        protected override void Footfall(Leg l)
        {
            base.Footfall(l);
            var at = l.Foot - Vector3.up * Ankle;
            Fx.Dust(at, Mathf.Clamp(Height * .06f, .4f, 1.6f));
            Feel.ShakeAt(at, Mathf.Clamp(Height * .011f, .06f, .34f), Height * 1.8f);
        }
    }
}
