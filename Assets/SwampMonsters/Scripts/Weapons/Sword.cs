using System.Collections.Generic;
using UnityEngine;

namespace SwampMonsters
{
    /// <summary>
    /// Cuts along the exact plane it is swung in. What matters is how much there is to cut through: thin legs part, thick
    /// bodies only get notched, and armour stops the blade dead. Hold to slow time and line up the cut.
    /// </summary>
    public class Sword : Weapon
    {
        protected const float HoldTime = .17f;
        const float TapPower = .055f, FocusPower = .17f, TapReach = 3.5f, FocusReach = 4.6f, TapArc = 50f, FocusArc = 64f;
        const float Damage = 16f, FocusDamage = 34f, FocusSeconds = 2.6f, RefillSeconds = 7f, SlowTo = .3f;

        public override Tool Kind => Tool.Sword;
        public override bool Charging => Aiming;
        public override string Title => "SWORD";
        /// <summary>For other blades: how long a stroke takes, how much it cuts through, and how much it hurts what it does not cut, all next to this one.</summary>
        protected virtual float Quick => 1f;
        protected virtual float Edge => 1f;
        protected virtual float Bite => 1f;
        public override Pose Rest => Motion.Grip(new Vector3(.34f, -.33f, .6f), new Vector3(-.3f, .88f, .36f), new Vector3(-.35f, -.3f, .9f));
        protected override Transform Build(Transform rig) => Models.Sword(rig);

        /// <summary>How much slow time is left, 0 to 1.</summary>
        public float Meter { get; set; } = 1f;
        public bool Aiming { get; private set; }
        /// <summary>Direction of the planned cut, in degrees across the screen.</summary>
        public float Angle { get; private set; }

        /// <summary>What a quick slash would do to whatever is under the crosshair.</summary>
        public enum Look : byte { Nothing, Cuts, NeedsMore, Stops }
        public Look Sight { get; private set; }
        float nextLook, handy;

        void Judge()
        {
            nextLook = Real.Time + .08f;
            Sight = Look.Nothing;
            handy = Handy();
            var s = Plan(handy, false);
            Find(s, seen);
            if (!Physics.SphereCast(s.Eye, .1f, Me.Aim, out var hit, s.Reach, Layers.Solid, QueryTriggerInteraction.Ignore) || !hit.collider.TryGetComponent<Chunk>(out var c)) return;
            if (float.IsPositiveInfinity(c.Made.CutResistance)) { Sight = Look.Stops; return; }
            Sight = Look.NeedsMore;
            foreach (var t in seen)
            {
                if (t.Stops) return;                     // armour in the way
                if (t.Chunk == c && c.CutCost(t.Area) <= t.Power) { Sight = Look.Cuts; return; }
            }
        }

        /// <summary>One stroke of the blade: from where, which way, how far and how hard.</summary>
        struct Swing { public Vector3 Eye, Aim, Along; public float Reach, Arc, Power; }

        Swing Plan(float degrees, bool strong)
        {
            var s = new Swing
            {
                Eye = Me.Eye.transform.position, Along = Across(degrees), Arc = strong ? FocusArc : TapArc,
                Reach = (strong ? FocusReach : TapReach) * Perks.Now.BladeReach, Power = (strong ? FocusPower : TapPower) * Edge * Perks.Now.BladePower,
            };
            s.Aim = Guide(s.Eye, Me.Aim, s.Along, s.Reach);
            return s;
        }

        /// <summary>Something in the way of the blade.</summary>
        struct Target
        {
            public Chunk Chunk;
            public float Sweep, Area;
            /// <summary>What the blade has behind it for this one.</summary>
            public float Power;
            public bool Stops;
            /// <summary>Part of a monster that had not died yet.</summary>
            public bool Alive;
            /// <summary>The cut, in the part's own space, so that it stays where it was outlined while the part moves on.</summary>
            public Vector3 Point, Normal;
        }
        /// <summary>What a quick slash would meet, what the stroke being aimed or struck does, and what the player was told would be cut.</summary>
        readonly List<Target> seen = new(), targets = new(), marked = new();
        static readonly List<Vector3> outline = new();

        protected float held;
        float queued = -9;
        /// <summary>The angle the blade settles at by itself, and how far the player has turned it from there.</summary>
        float lean, nudge;
        protected bool down;
        bool backhand = true;
        Vector2 swipe;

        /// <summary>Keeps up with the view and with the button.</summary>
        protected void Watch(Controls c)
        {
            swipe = Vector2.Lerp(swipe, c.Look / Mathf.Max(1e-4f, Real.Delta), Maths.Damp(16f, Real.Delta));
            if (Real.Time >= nextLook) Judge();
            if (c.Fire) queued = Real.Time;
        }

        /// <summary>Whether a stroke has been begun and not yet let go. Between strokes the meter fills.</summary>
        protected bool Pressed()
        {
            if (!down && !Busy && Real.Time - queued < .25f) { down = true; held = 0; nudge = 0; queued = -9; }
            if (!down) Meter = Mathf.Min(1, Meter + Real.Delta / RefillSeconds);
            return down;
        }

        public override void Tick(Controls c, float dt)
        {
            float real = Real.Delta;
            Watch(c);
            if (!Pressed()) return;

            held += real;
            if (!Aiming && c.FireHeld && held > HoldTime && Meter > .08f) { Aiming = true; Angle = lean = Thinnest(out float best, out _) ? best : 0; Sfx.Play(Sound.Whoosh, Me.Position, .4f, .4f); }
            if (Aiming && c.FireHeld)                    // letting go cuts what was last outlined, so nothing may change after that
            {
                Meter -= real / (FocusSeconds * Perks.Now.FocusTime);
                nudge += c.Cycle * 15f;
                c.Cycle = 0;                             // the wheel turns the blade while aiming
                if (Thinnest(out float thin, out _)) lean = thin;
                else if (swipe.magnitude > 60f) lean = Mathf.Atan2(swipe.y, swipe.x) * Mathf.Rad2Deg;
                // A line has no direction, so turn whichever way is shorter.
                float turn = Mathf.Repeat(lean + nudge - Angle + 90f, 180f) - 90f;
                Angle += turn * Maths.Damp(14f, real);
                Feel.Focus = SlowTo;
                Preview();
            }
            if (c.FireHeld && (!Aiming || Meter > 0)) return;
            bool strong = Aiming;
            down = false;
            StopAiming();
            Slash(strong);
        }

        void StopAiming() { Aiming = false; Feel.Focus = 1f; Arms.Guide.Clear(); }
        public override void Cancel() { down = false; queued = -9; StopAiming(); }

        public override Pose Hold() => !down ? Rest : Aiming
            ? Motion.Grip(new Vector3(.3f, -.1f, .5f) + new Vector3(Mathf.Sin(Real.Time * 31f), Mathf.Cos(Real.Time * 27f), 0) * .002f, new Vector3(.5f, .75f, -.15f), new Vector3(-.4f, .2f, .9f))
            : Motion.Mix(Rest, Motion.Grip(new Vector3(.42f, -.2f, .5f), new Vector3(.35f, .9f, .1f), new Vector3(-.4f, 0, .9f)), .6f);

        // ---- choosing the plane ----

        Vector3 Across(float degrees)
        {
            var t = Me.Eye.transform;
            return t.right * Mathf.Cos(degrees * Mathf.Deg2Rad) + t.up * Mathf.Sin(degrees * Mathf.Deg2Rad);
        }

        /// <summary>The angle that goes through the least of whatever is under the crosshair.</summary>
        bool Thinnest(out float angle, out Chunk on)
        {
            angle = 0; on = null;
            Vector3 eye = Me.Eye.transform.position, aim = Me.Aim;
            if (!Physics.SphereCast(eye, .1f, aim, out var hit, FocusReach * Perks.Now.BladeReach, Layers.Solid, QueryTriggerInteraction.Ignore)) return false;
            on = hit.collider.GetComponent<Chunk>();
            if (!on) return false;
            float least = float.PositiveInfinity;
            for (int i = 0; i < 18; i++)
            {
                float a = i * 10f - 80f;
                // Slightly prefer level cuts when there is little in it.
                float area = on.Section(hit.point, Vector3.Cross(aim, Across(a)).normalized);
                if (area <= 0) continue;
                area *= 1f + Mathf.Abs(a) * .0008f;
                if (area < least) { least = area; angle = a; }
            }
            return !float.IsPositiveInfinity(least);
        }

        /// <summary>
        /// Which way the blade really goes. The reticle finds things a little beside the crosshair, so the cut has to find them
        /// too. Otherwise it could slip past the end of a leg it had just been promised.
        /// </summary>
        static Vector3 Guide(Vector3 eye, Vector3 aim, Vector3 along, float reach)
        {
            if (!Physics.SphereCast(eye, .1f, aim, out var hit, reach, Layers.Solid, QueryTriggerInteraction.Ignore) || !hit.collider.TryGetComponent<Chunk>(out var c)) return aim;
            if (c.Section(eye, Vector3.Cross(aim, along).normalized) > 0) return aim;
            return (Vector3.MoveTowards(hit.point, c.Centre, .06f) - eye).normalized;
        }

        /// <summary>A quick slash goes along with a flick of the mouse, or else the thinnest way through what is under the crosshair.</summary>
        float Handy()
        {
            if (swipe.magnitude > 70f) return Mathf.Atan2(swipe.y, swipe.x) * Mathf.Rad2Deg;
            float degrees = Thinnest(out float thin, out var on) && !on.Made.Hard ? thin : backhand ? 12f : -8f;
            return backhand ? degrees + 180f : degrees;
        }

        /// <summary>The long stroke goes from right to left, away from the shoulder.</summary>
        static float Stroke(float degrees) => Mathf.Cos(degrees * Mathf.Deg2Rad) > 0 ? degrees + 180f : degrees;

        // Everything the blade would pass through, in the order it would get there.
        void Find(in Swing s, List<Target> into)
        {
            into.Clear();
            Vector3 eye = s.Eye, normal = Vector3.Cross(s.Aim, s.Along).normalized;
            int n = Physics.OverlapSphereNonAlloc(eye + s.Aim * (s.Reach * .55f), s.Reach * .75f, Near, Layers.Solid, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (!Near[i].TryGetComponent<Chunk>(out var c) || c.Health <= 0) continue;
                // Once the bone over a neck has been cracked, its splinters do not go on protecting it.
                if (!c.Owner && c.Made.Boils && float.IsPositiveInfinity(c.Made.CutResistance)) continue;
                float area = c.Section(eye, normal, outline);
                if (area <= 0) continue;
                float best = float.PositiveInfinity, sweep = 0;
                var spot = Vector3.zero;
                var giant = c.Owner as Titan;
                bool vital = giant && giant.Vital(c);
                foreach (var p in outline)
                {
                    var to = p - eye;
                    float d = to.magnitude;
                    if (d > s.Reach || d >= best) continue;
                    float a = Mathf.Atan2(Vector3.Dot(to, s.Along), Vector3.Dot(to, s.Aim)) * Mathf.Rad2Deg;
                    if (Mathf.Abs(a) > s.Arc || (vital && giant.Covers(c, eye, p))) continue;
                    best = d; sweep = a; spot = p;
                }
                if (float.IsPositiveInfinity(best)) continue;
                if (Physics.Linecast(eye, spot, out var wall, Layers.WorldMask, QueryTriggerInteraction.Ignore) && wall.collider != Near[i] && (wall.point - spot).sqrMagnitude > .04f) continue;
                into.Add(new Target
                {
                    Chunk = c, Sweep = sweep, Area = area, Power = s.Power * Rush(c), Stops = float.IsPositiveInfinity(c.Made.CutResistance), Alive = c.Owner,
                    Point = c.transform.InverseTransformPoint(eye), Normal = c.transform.InverseTransformDirection(normal),
                });
            }
            into.Sort((a, b) => a.Sweep.CompareTo(b.Sweep));
        }

        void Preview()
        {
            var g = Arms.Guide;
            g.Clear();
            var s = Plan(Stroke(Angle), true);
            Find(s, targets);
            bool stopped = false;
            foreach (var t in targets)
            {
                stopped |= t.Stops;                      // and whatever is behind the armour is safe as well
                bool cuts = !stopped && t.Chunk.CutCost(t.Area) <= t.Power;
                Color32 col = cuts ? new Color32(150, 255, 160, 255) : stopped ? new Color32(255, 70, 70, 200) : new Color32(255, 190, 70, 200);
                t.Chunk.Section(t.Chunk.transform.TransformPoint(t.Point), t.Chunk.transform.TransformDirection(t.Normal), outline);
                for (int k = 0; k < outline.Count; k++) g.Line(outline[k], outline[(k + 1) % outline.Count], cuts ? .02f : .011f, col);
            }
            Vector3 c = s.Eye + Me.Aim * .8f;
            for (int k = -1; k <= 1; k += 2)
            {
                g.Line(c + s.Along * (k * .05f), c + s.Along * (k * .3f), .0045f, .003f, new Color32(255, 250, 220, 235));
                g.Line(c + s.Along * (k * .3f), c + s.Along * (k * .95f), .003f, 0f, new Color32(255, 250, 220, 150));
            }
            g.Commit();
        }

        // ---- the cut ----

        /// <summary>A stroke with everything behind it, there and then, at whatever happens to be in the way.</summary>
        protected void Sweep(float degrees) { marked.Clear(); Strike(degrees, true); }

        protected void Slash(bool strong)
        {
            // What was outlined, or what the dot in the middle promised, is what is going to be cut.
            if (!strong && Sight != Look.Cuts) Judge();
            float degrees = strong ? Stroke(Angle) : handy;
            marked.Clear();
            marked.AddRange(strong ? targets : seen);
            if (!strong) backhand = !backhand;

            var d = new Vector3(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad), 0);
            var hub = new Vector3(.08f, -.13f, .5f);
            var before = Motion.Grip(hub - d * .34f, -d * .9f + Vector3.forward * .4f, d);
            var middle = Motion.Grip(hub + Vector3.forward * .2f, Vector3.forward + d * .1f, d);
            var after = Motion.Grip(hub + d * .4f, d * .95f + Vector3.forward * .25f, d - Vector3.forward);
            Sfx.Play(Sound.Whoosh, Me.Position, strong ? 1f : .65f, strong ? 1.1f : Random.Range(1.35f, 1.6f));
            Motion.Start().To(before, .055f * Quick, Ease.Out).To(middle, .05f * Quick, Ease.In, () => Strike(degrees, strong)).To(after, .07f * Quick, Ease.Out).To(Rest, (strong ? .28f : .16f) * Quick);
        }

        void Strike(float degrees, bool strong)
        {
            var s = Plan(degrees, strong);
            Vector3 eye = s.Eye, aim = s.Aim, along = s.Along;
            Find(s, targets);
            Fx.Slash(eye, aim, along, s.Reach, s.Arc, strong);
            // Monsters do not wait for the blade to arrive. First comes what it was aimed at, wherever that has got to, and then
            // anything that has walked into its path since.
            targets.RemoveAll(t => marked.Exists(m => m.Chunk == t.Chunk));
            targets.InsertRange(0, marked);

            // Chopping up the dead is allowed, but it earns nothing.
            int cuts = 0, live = 0, bites = 0;
            bool clang = false;
            foreach (var t in targets.ToArray())
            {
                var c = t.Chunk;
                if (!c || c.Health <= 0) continue;
                var owner = c.Owner;
                if (t.Stops)
                {
                    clang = true;
                    var spot = c.Shell.ClosestPoint(eye);
                    Fx.Sparks(spot, -aim, 14);
                    Sfx.Play(Sound.Clang, spot);
                    c.Flash(.6f);
                    break;                               // the blade goes no further
                }
                float damage = (strong ? FocusDamage : Damage) * Bite;
                // The blow that finishes a monster goes right through it.
                bool finisher = owner && c == owner.Core && owner.Vitality <= damage;
                var normal = c.transform.TransformDirection(t.Normal);
                if (c.Cut(c.transform.TransformPoint(t.Point), normal, finisher ? float.MaxValue : t.Power, Source.Sword, out var r))
                {
                    cuts++;
                    if (t.Alive) live++;
                    if (r.Severed)
                    {
                        float side = Mathf.Sign(Vector3.Dot(normal, r.Severed.Centre - r.Centre));
                        r.Severed.Body.AddForce(normal * (side * 1.6f) + along * 2.2f + Vector3.up * .8f, ForceMode.VelocityChange);
                        r.Severed.Body.AddTorque(aim * Random.Range(-5f, 5f), ForceMode.VelocityChange);
                    }
                    if (Perks.Now.Leech > 0 && owner) Me.Heal(Perks.Now.Leech);
                    continue;
                }
                bites++;
                var at = c.Shell.ClosestPoint(eye);
                c.Hit(new Blow { Point = at, Direction = along, Damage = damage, Push = Mathf.Min(70f, c.Body.mass * 2.5f), By = Source.Sword });
                Fx.Goo(at, -aim + along, c.Made, 9f);
                Sfx.Play(Sound.Splat, at, .6f, 1.4f);
            }

            if (cuts > 0)
            {
                Meter = Mathf.Min(1, Meter + .07f * live);
                Feel.Stop(.035f + .02f * Mathf.Min(3, cuts)); Feel.Shake(.12f + .06f * cuts); Feel.Punch(strong ? -5f : -2f);
                if (live > 1) Tricks.Call(live switch { 2 => "DOUBLE CUT", 3 => "TRIPLE CUT", _ => "SUSHI" }, 20 * (live - 1));
            }
            else if (clang) { Feel.Shake(.22f); Feel.Stop(.04f); Motion.Start().To(Motion.Mix(Motion.Now, Rest, .4f), .05f, Ease.Out).To(Rest, .3f); }
            else if (bites > 0) { Feel.Shake(.14f); Feel.Stop(.03f); }
            else if (Physics.Raycast(eye, aim, out var wall, s.Reach * .75f, Layers.WorldMask, QueryTriggerInteraction.Ignore)) { Fx.Sparks(wall.point, wall.normal, 6); Sfx.Play(Sound.Clang, wall.point, .35f, 1.7f); }
        }
    }
}
