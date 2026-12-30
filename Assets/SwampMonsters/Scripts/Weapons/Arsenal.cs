using System;
using System.Collections.Generic;
using UnityEngine;

namespace SwampMonsters
{
    /// <summary>The player's hands: which weapon is out, the wire on the drum, the boot, and how it all moves on screen.</summary>
    public sealed class Arsenal : MonoBehaviour
    {
        const float SwapTime = .13f, KickReach = 2.3f, KickImpulse = 430f, KickSpeed = 9f, KickRest = .75f;

        public Player Me { get; private set; }
        public Hammer Hammer { get; private set; }
        public Sword Sword { get; private set; }
        public Drum Drum { get; private set; }
        public Weapon[] Rack { get; private set; }
        public int Index { get; private set; }
        /// <summary>Which weapon is out to begin with.</summary>
        [NonSerialized] public int First;
        public Weapon Held => Rack[Index];
        public LineArt Guide { get; private set; }

        /// <summary>The wire on the drum, if one is out.</summary>
        public Wire Line => Drum?.Line;

        Transform rig, spool, hook, boot, armRight, armLeft;
        readonly Motion left = new(), foot = new();
        Vector2 sway;
        float bob, swapping, nextKick;
        int next = -1;
        bool bound, wantHidden;
        readonly List<(float at, Action what)> later = new();

        static readonly Pose SpoolLow = Motion.Grip(new Vector3(-.4f, -.47f, .62f), new Vector3(.35f, .85f, .3f), new Vector3(.2f, -.35f, 1));
        static readonly Pose SpoolUp = Motion.Grip(new Vector3(-.33f, -.3f, .64f), new Vector3(.3f, .93f, .05f), new Vector3(.22f, .02f, 1));
        static readonly Pose Hidden = new(new Vector3(.1f, -1.2f, .3f), Quaternion.identity);
        static readonly Pose FootBack = new(new Vector3(.16f, -.75f, .35f), Quaternion.Euler(20, 0, 0));
        static readonly Pose FootOut = new(new Vector3(.1f, -.42f, .98f), Quaternion.Euler(-8, -5, 4));

        public void Bind(Player me)
        {
            Me = me;
            rig = new GameObject("Hands").transform;
            rig.SetParent(transform, false);
            Rack = new Weapon[] { Hammer = new Hammer(), Sword = new Sword() };
            Drum = new Drum(this);
            foreach (var w in Rack) w.Join(this, rig);
            Index = First;
            spool = Models.Spool(rig);
            hook = Models.Loaded(rig);
            boot = Models.Boot(rig);
            armRight = Models.Arm(rig, "Arm right");
            armLeft = Models.Arm(rig, "Arm left");
            left.Now = SpoolLow;
            foot.Now = Hidden;
            Guide = LineArt.Make("Cut guide", Look.Overlay);
            bound = true;
            rig.gameObject.SetActive(!wantHidden);
            Show();
        }

        /// <summary>Puts the hands out of sight, for the title screen.</summary>
        public void Hide(bool hidden) { wantHidden = hidden; if (rig) rig.gameObject.SetActive(!hidden); }

        void OnDestroy() { if (Guide) Destroy(Guide.gameObject); }

        /// <summary>The left hand jumps as the hook leaves it.</summary>
        public void Recoil()
        {
            left.Now.position += new Vector3(.02f, .03f, -.13f);
            left.Now.rotation *= Quaternion.Euler(-26f, 0, 0);
        }

        /// <summary>World position of the drum the wire runs from.</summary>
        public Vector3 Hand() => rig ? rig.TransformPoint(left.Now.position + left.Now.rotation * new Vector3(0, .1f, .18f)) : transform.position;

        public void Later(float seconds, Action what) => later.Add((Time.time + seconds, what));

        public void Pick(int i)
        {
            i = (i % Rack.Length + Rack.Length) % Rack.Length;
            if (i == (next >= 0 ? next : Index)) return;
            Held.Cancel();
            next = i;
            swapping = SwapTime;
            Sfx.Play(Sound.Whoosh, Me.Position, .3f, 1.8f);
        }

        void Update()
        {
            if (!bound) return;
            float dt = Time.deltaTime;
            for (int i = later.Count - 1; i >= 0; i--)
                if (Time.time >= later[i].at) { var what = later[i].what; later.RemoveAt(i); what(); }

            var c = Me.Controls;
            if (!Me.Active || !Me.Alive) { Held.Cancel(); Drum.Idle(); }
            else
            {
                if (c.Pick >= 0) Pick(c.Pick);
                if (next < 0) Held.Tick(c, dt);
                if (c.Cycle != 0) Pick((next >= 0 ? next : Index) + c.Cycle);
                if (c.Kick) Kick();
                if (Me.Holder) Drum.Idle(); else Drum.Tick(c, dt);
            }
            c.EndFrame();

            if (next >= 0)
            {
                swapping -= dt;
                if (swapping <= 0) { Index = next; next = -1; Held.Motion.Start(); Held.Motion.Now = new Pose(new Vector3(.4f, -.95f, .5f), Quaternion.Euler(40, 0, 0)); Show(); }
            }
            Animate(dt);
        }

        void Show()
        {
            for (int i = 0; i < Rack.Length; i++) Rack[i].Model.gameObject.SetActive(i == Index);
        }

        void Animate(float dt)
        {
            var c = Me.Controls;
            armRight.gameObject.SetActive(true);
            var rest = next >= 0 ? new Pose(new Vector3(.4f, -.95f, .5f), Quaternion.Euler(40, 0, 0)) : Held == Hammer ? Hammer.Hold() : Held == Sword ? Sword.Hold() : Held.Rest;
            Held.Motion.Step(rest, dt * (next >= 0 ? 1.6f : 1f));
            Held.Model.SetLocalPositionAndRotation(Held.Motion.Now.position, Held.Motion.Now.rotation);

            var hand = Line ? SpoolUp : SpoolLow;
            if (Line)
            {
                float pull = Line.Strain;
                hand.position += new Vector3(0, 0, .09f * pull) + new Vector3(Mathf.Sin(Time.time * 61f), Mathf.Cos(Time.time * 53f), 0) * (.007f * pull);
                if (Line.Reeling) hand.rotation *= Quaternion.Euler(-10f, 0, Mathf.Sin(Time.time * 24f) * 5f);
                // It follows the wire round, as far as an arm goes.
                var to = Me.Eye.transform.InverseTransformDirection(Line.Bend - Me.Eye.transform.position).normalized;
                to.z = Mathf.Max(to.z, .35f);
                to.Normalize();
                hand.position += new Vector3(to.x * (to.x < 0 ? .1f : .22f), to.y * .1f, 0);
                hand.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.forward, to), .75f) * hand.rotation;
            }
            left.Step(hand, dt);
            spool.SetLocalPositionAndRotation(left.Now.position, left.Now.rotation);
            hook.SetLocalPositionAndRotation(left.Now.position, left.Now.rotation);
            hook.gameObject.SetActive(!Line);

            Reach(armRight, Held.Motion.Now, new Vector3(.5f, -.66f, -.12f));
            Reach(armLeft, left.Now, new Vector3(-.5f, -.66f, -.12f));

            foot.Step(Hidden, dt);
            boot.SetLocalPositionAndRotation(foot.Now.position, foot.Now.rotation);
            boot.gameObject.SetActive(!foot.Idle);

            // Everything trails a little behind where you look, and rocks as you walk.
            sway = Vector2.Lerp(sway, Vector2.ClampMagnitude(c.Look * .0045f, .05f), Maths.Damp(10f, dt));
            float walk = Me.Grounded ? Mathf.Clamp01(Me.FlatSpeed / 9f) : 0;
            bob += Me.FlatSpeed * dt * 1.35f;
            float fall = Mathf.Clamp(Me.Velocity.y * .006f, -.06f, .05f);
            rig.localPosition = new Vector3(-sway.x + Mathf.Cos(bob) * .014f * walk, -sway.y - Mathf.Abs(Mathf.Sin(bob)) * .018f * walk - fall, 0);
            rig.localRotation = Quaternion.Euler(sway.y * 60f, -sway.x * 60f, -sway.x * 70f);
        }

        static void Reach(Transform arm, in Pose hand, Vector3 shoulder)
        {
            var wrist = hand.position - hand.up * .03f;
            arm.SetLocalPositionAndRotation(wrist, Quaternion.LookRotation(shoulder - wrist));
        }

        // ---- boot ----

        void Kick()
        {
            if (Time.time < nextKick) return;
            nextKick = Time.time + KickRest;
            foot.Now = FootBack;
            foot.Start().To(FootBack, .03f).To(FootOut, .07f, Ease.In, Boot).To(FootOut, .06f).To(FootBack, .16f);
            Sfx.Play(Sound.Whoosh, Me.Position, .5f, 1.1f);
        }

        void Boot()
        {
            Vector3 eye = Me.Eye.transform.position, aim = Me.Aim;
            if (!Physics.SphereCast(eye - Vector3.up * .3f - aim * .3f, .42f, aim, out var hit, KickReach, Layers.Solid, QueryTriggerInteraction.Ignore)) return;
            var way = (aim.Flat().normalized + Vector3.up * Mathf.Clamp(.35f + aim.y, .1f, .9f)).normalized;
            var c = hit.collider.GetComponent<Chunk>();
            Feel.Stop(.04f); Feel.Shake(.22f);
            Sfx.Play(Sound.Thud, hit.point, .8f, 1.3f);
            if (!c) { Me.Body.AddForce(-aim * 5f, ForceMode.VelocityChange); Fx.Dust(hit.point, .3f); return; }
            Fx.Star(hit.point, .6f);
            var owner = c.Owner;
            if (owner)
            {
                float speed = Mathf.Min(KickSpeed, KickImpulse / owner.TotalMass);
                owner.Stagger(.35f + speed * .06f);
                owner.Fling((owner.Floats ? Hammer.Volley(aim, owner) : way) * speed, Source.Kick);
                if (owner.TotalMass > 150f) Me.Body.AddForce(-aim.Flat().normalized * 5.5f, ForceMode.VelocityChange);
            }
            else if (!c.Body.isKinematic) { c.Body.AddForce(way * Mathf.Min(16f, 260f / c.Body.mass), ForceMode.VelocityChange); c.Thrown = Time.time; }
            c.Hit(new Blow { Point = hit.point, Direction = way, Damage = 7f, Push = Mathf.Min(60f, c.Body.mass * 3f), By = Source.Kick });
        }
    }
}
