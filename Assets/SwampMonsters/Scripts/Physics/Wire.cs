using System;
using System.Collections.Generic;
using UnityEngine;

namespace SwampMonsters
{
    /// <summary>
    /// A length of steel wire in the world. The hook end sticks in whatever it hits; the other end is in the player's hand
    /// until it is thrown too, which ties the two things together and winches them toward each other.
    /// </summary>
    [DefaultExecutionOrder(10)]
    public sealed class Wire : MonoBehaviour
    {
        public enum Hold { Hand, Flying, Stuck }

        public struct End
        {
            public Hold Hold;
            public Chunk On;            // null while stuck means stuck in scenery
            public Vector3 Local;       // on the chunk, or in the world
            public Vector3 Velocity;    // while flying
            public float Flown;
            public Vector3 World => On ? On.transform.TransformPoint(Local) : Local;
        }

        public static readonly List<Wire> All = new();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() => All.Clear();

        public const float MaxLength = 34f, ThrowSpeed = 90f, HookWeight = .35f;
        /// <summary>Leaves closer than this let the hook through. Brushing past a treetop, you mean what is behind it.</summary>
        public const float Brush = 3f;
        const float HandForce = 2300f, WinchForce = 3800f, ReelSpeed = 8.5f, WinchSpeed = 7f;
        // Hauling the player: how fast, how fast with gas, how quickly it gets there, and what the wire can hold in a swing.
        const float HaulSpeed = 16f, GasSpeed = 23f, HaulPickUp = 46f, HaulForce = 7000f;
        // Being yanked in: nothing gentle about it. It slows down just enough at the end not to go splat.
        const float ZipPickUp = 170f, ZipForce = 18000f, ZipEase = 7f;
        public const float ZipSpeed = 36f;
        /// <summary>Anything heavier than this is something you are pulled to, unless your feet are on the ground.</summary>
        const float HeavyMass = 240f;
        /// <summary>A swing is kept this far off the ground.</summary>
        const float Clearance = 1.9f;
        /// <summary>Hauling stops this close to the hook, and a swing may hang this loose before the drum takes it in.</summary>
        const float Arrived = 1.5f, Loose = .3f, Shoulder = .45f;
        const float SnapStretch = 3.4f, Clutch = .6f, TakeUp = 12f, TiedLife = 26f, SawRate = .34f, WinchTime = 5f;
        static float HandPull => HandForce * Perks.Now.WireForce;
        static float WinchPull => WinchForce * Perks.Now.WireForce;
        /// <summary>
        /// Share of a pull on a limb that goes to the limb itself. The rest goes to the body, as the joints would pass it on.
        /// A light limb takes less, or a pull meant for the whole monster would tear at a leg weighing a few hundred grams.
        /// </summary>
        const float LimbShare = .45f, LimbAccel = 250f;

        public End Hook, Tail;
        public bool Reeling;
        /// <summary>While it hauls the player: 1 winds in at full speed, 0 only holds on, which makes it a swing.</summary>
        public float Winding = 1f;
        /// <summary>Yanking the player all the way in, whatever they weigh against what is on the hook.</summary>
        public bool Zipping;
        /// <summary>Whether the gas is helping.</summary>
        public bool Boosted;
        public float Tension { get; private set; }
        /// <summary>Tension from 0 to 1, for show.</summary>
        public float Strain => Mathf.Clamp01(Tension / (!Held ? WinchPull : Hauling ? HaulForce * .45f : HandPull));
        public float PaidOut => solver.RestLength;
        public bool Held => Tail.Hold != Hold.Stuck;
        /// <summary>False once it has been let go and is just falling.</summary>
        public bool Live => !ending;
        public bool Latched => Hook.Hold == Hold.Stuck;
        /// <summary>Fixed to scenery, or to something as good as fixed.</summary>
        public bool Grapple => Latched && (!Hook.On || Hook.On.Body.isKinematic || Huge(Hook.On));
        static bool Huge(Chunk c) => c.Owner && c.Owner.Giant;
        /// <summary>True while it is the player who is being pulled along, and not the catch.</summary>
        public bool Hauling => Reeling && Latched && Tail.Hold == Hold.Hand && (Grapple || (Heavy && (Zipping || (Player.Current && !Player.Current.Grounded))));
        /// <summary>Whether what it is in would hold somebody being yanked to it.</summary>
        public bool Holds => Grapple || Heavy;
        bool Heavy => Hook.On && (Hook.On.Owner ? Hook.On.Owner.TotalMass : Hook.On.Body.mass) > HeavyMass;
        // On its way out, with the other end in the hand.
        bool Shot => Hook.Hold == Hold.Flying && Tail.Hold == Hold.Hand;
        /// <summary>Where the wire goes from the hand: to the hook, to the first thing it goes round, or some way along it if it hangs.</summary>
        public Vector3 Bend { get; private set; }
        /// <summary>The monster it is hooked to or wrapped around, if any.</summary>
        public Creature Caught { get; private set; }

        readonly WireSolver solver = new();
        readonly Span span = new();
        bool spanning;
        float rest;
        readonly Vector3[] shown = new Vector3[180];
        int shownCount;
        WireObstacle[] obstacles = new WireObstacle[96];
        PulleyBody[] bodies = new PulleyBody[48];
        PulleyPoint[] points = new PulleyPoint[256];
        readonly List<Rigidbody> rigid = new();
        readonly List<Chunk> chunks = new();
        static readonly Collider[] near = new Collider[128];

        Func<Vector3> hand, tip;
        Rigidbody holder;
        float overstretched, hauled, leashed, tiedAt, twang, strained;
        readonly Knot knot = new();
        Legged tying;
        Mesh mesh;
        Vector3[] verts; Vector3[] normals; Color32[] colors;
        GameObject hookView, tailView;
        bool ending;
        float endsAt;

        /// <summary>Raised when a flying end hits something.</summary>
        public event Action<Wire, bool> Stuck;

        /// <param name="hand">Where it is held, which is what it pulls on.</param>
        /// <param name="tip">Where it is seen to come from: the end of the rod.</param>
        public static Wire Throw(Vector3 from, Vector3 direction, Rigidbody holder, Func<Vector3> hand, Func<Vector3> tip = null)
        {
            var w = new GameObject("Wire").AddComponent<Wire>();
            w.hand = hand; w.tip = tip ?? hand; w.holder = holder;
            w.Hook = new End { Hold = Hold.Flying, Local = from, Velocity = direction * ThrowSpeed };
            w.Bend = from;
            w.Tail = new End { Hold = Hold.Hand, Local = hand() };
            w.solver.Reset(from, hand(), .4f);
            w.hookView = Models.Hook(w.transform);
            All.Add(w);
            return w;
        }

        void Awake()
        {
            mesh = new Mesh { name = "Wire" };
            mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            gameObject.AddComponent<MeshRenderer>().sharedMaterial = Look.Toon;
            Chunk.WasSplit += OnSplit;
        }

        void OnDestroy()
        {
            Chunk.WasSplit -= OnSplit;
            All.Remove(this);
            Destroy(mesh);
        }

        /// <summary>Throws the end that is in the hand, to tie the hooked thing to something else.</summary>
        public void ThrowTail(Vector3 from, Vector3 direction)
        {
            if (Tail.Hold != Hold.Hand || !Latched) return;
            Tail = new End { Hold = Hold.Flying, Local = from, Velocity = direction * ThrowSpeed };
            tailView = Models.Hook(transform);
        }

        /// <summary>The first jerk of the reel, sharp enough to put something off its stride.</summary>
        public void Yank()
        {
            Sfx.Play(Sound.Twang, solver.Points[solver.Count / 2], .6f, .9f);
            if (Grapple && holder && Player.Current) Player.Current.Hop(5.5f);
            if (Caught && !Caught.Giant && solver.PathLength > solver.RestLength * .9f) Caught.Stagger(Mathf.Clamp(60f / Caught.TotalMass, .12f, .6f));
        }

        public void Release()
        {
            if (ending) return;
            ending = true;
            endsAt = Time.time + .45f;
            Tension = 0;
            All.Remove(this);
            Sfx.Play(Sound.Twang, solver.Points[solver.Count / 2], .5f, 1.3f);
        }

        /// <summary>Breaks every wire that is on this monster.</summary>
        public static void Snap(Creature c)
        {
            for (int i = All.Count - 1; i >= 0; i--)
            {
                var w = All[i];
                if (w.Caught != c && !(w.Hook.On && w.Hook.On.Owner == c) && !(w.Tail.On && w.Tail.On.Owner == c)) continue;
                Fx.Sparks(w.Hook.World, Vector3.up, 16);
                w.Release();
            }
        }

        /// <summary>Lets go wherever a hook was in something that is coming down.</summary>
        public static void LetGo(Frail it)
        {
            for (int i = All.Count - 1; i >= 0; i--) if (In(All[i].Hook) || In(All[i].Tail)) All[i].Release();
            bool In(in End e) => e.Hold == Hold.Stuck && ReferenceEquals(e.On, null) && it.Holds(e.Local);
        }

        // One half of a cut chunk keeps the component. If our hook was in the other half, move with it.
        void OnSplit(Chunk kept, Chunk severed, Vector3 n, float d, bool keptAbove)
        {
            Follow(ref Hook); Follow(ref Tail);
            void Follow(ref End e)
            {
                if (e.On != kept || e.Hold != Hold.Stuck) return;
                if (Vector3.Dot(n, e.Local) - d > 0 != keptAbove) e.On = severed;
                if (!e.On) Release();
            }
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            if (ending)
            {
                if (Time.time > endsAt) { Destroy(gameObject); return; }
                Simulate(dt, solver.Points[0] + Vector3.down * (6f * dt), solver.Points[solver.Count - 1] + Vector3.down * (6f * dt), 0);
                return;
            }
            if (Lost(Hook) || Lost(Tail) || (Hook.Hold != Hold.Stuck && Tail.Hold == Hold.Hand && !holder)) { Release(); return; }

            bool shot = Shot;                 // and it is until the end of the step in which it bites
            if (Hook.Hold == Hold.Flying && !Fly(ref Hook, dt, true)) { Release(); return; }
            if (Tail.Hold == Hold.Flying && (solver.RestLength > MaxLength || !Fly(ref Tail, dt, false))) { Release(); return; }
            if (Tail.Hold == Hold.Hand) Tail.Local = hand();

            if (Hauling) { Haul(dt); return; }
            spanning = false;
            if (shot)
            {
                // Wire left hanging in the air by itself would trail off behind somebody in full flight. It runs straight out.
                Tension = 0;
                span.Clear();
                solver.Lay(Hook.World, span.Corners, Tail.Local);
                Bend = Hook.World;
                return;
            }

            Vector3 a = Hook.World, b = Tail.World;
            bool tied = !Held;
            float path = solver.PathLength, reel = 0, pull = HandPull;
            // In flight the drum feeds out exactly what the thrown end pulls off it.
            if (Tail.Hold == Hold.Flying) { Spin(1.01f, .05f); pull = 0; }
            else if (tied)
            {
                pull = WinchPull;
                if (Time.time - tiedAt < WinchTime && path > 1.2f) Wind(reel = WinchSpeed, 1f);
                if (Time.time - tiedAt > TiedLife) { Release(); return; }
            }
            else if (Reeling) Wind(reel = ReelSpeed, 1.1f);
            else
            {
                Spin(1.03f, .3f);
                if (solver.RestLength < MaxLength) pull = 0;    // until it has run right out
            }

            Simulate(dt, a, b, pull, reel);
            Bend = solver.Points[Mathf.Max(0, solver.Count - 6)];

            // With nothing alive on it, a wire at full length is only a leash. It pulls in jerks, so go by the average.
            hauled += (Tension - hauled) * Mathf.Min(1, dt / .2f);
            leashed = !tied && !Reeling && !Caught && Latched && solver.RestLength > MaxLength - 1f && hauled > 100f ? leashed + dt : 0;
            if (leashed > .5f) { Release(); return; }

            overstretched = solver.PathLength - solver.RestLength > SnapStretch ? overstretched + dt : 0;
            if (overstretched > .3f && Hook.Hold == Hold.Stuck && Tail.Hold != Hold.Flying) { Fx.Sparks(a, Vector3.up, 12); Release(); }

            // The drum turns freely and is lightly sprung. It gives wire when pulled and winds in what hangs loose, so there is
            // never much to take up when the reeling starts. Round an obstacle it stops at whatever length is just taut.
            void Spin(float loose, float more)
            {
                float straight = (a - b).magnitude;
                // The shape of the wire lags a little behind its length, so a small excess does not mean it is taut yet.
                if (path > solver.RestLength * 1.012f + .06f) solver.RestLength = path;
                else solver.RestLength = Mathf.Max(Mathf.Min(solver.RestLength, straight * loose + more), solver.RestLength - TakeUp * dt);
                solver.RestLength = Mathf.Min(Mathf.Max(solver.RestLength, straight), Tail.Hold == Hold.Flying ? float.MaxValue : MaxLength);
            }

            // The drum has a clutch. If the load comes slower than it winds, it slips, and goes on pulling as hard as it can.
            void Wind(float speed, float least) =>
                solver.RestLength = Mathf.Clamp(Mathf.Max(Mathf.Min(solver.RestLength, path) - speed * dt, path - Clutch), least, MaxLength);
        }

        // The hook holds and it is the player who moves: wound in, swinging, or a bit of both.
        void Haul(float dt)
        {
            leashed = overstretched = 0;
            var me = holder.worldCenterOfMass + Vector3.up * Shoulder;
            if (!spanning) { spanning = true; span.Clear(); rest = MaxLength; }
            span.Follow(Hook.World, me);
            Bend = span.Bend;
            var way = Bend - me;
            float path = span.Length, free = Mathf.Max(.01f, way.magnitude);
            way /= free;

            // How far they look away from the hook decides how fast the drum winds. It picks up speed from however fast they
            // are coming already, or every catch would be a jerk.
            float want = (Boosted ? GasSpeed : HaulSpeed) * Winding * Perks.Now.Reel;
            // A swing that would go through the ground is taken in until it does not.
            want = Mathf.Max(want, Mathf.Min(12f, (Terra.At(me) + Clearance - (Bend.y - free)) * 4f));
            if (Zipping) want = Mathf.Min(ZipSpeed * Perks.Now.Reel, 11f + path * ZipEase);
            if (path < Arrived) want = 0;
            var on = Hook.On && !Hook.On.Body.isKinematic ? Hook.On.Body.GetPointVelocity(Hook.World) : Vector3.zero;
            float reel = Mathf.Clamp(want, 0, Mathf.Max(0, Vector3.Dot(holder.linearVelocity - on, way)) + (Zipping ? ZipPickUp : HaulPickUp) * dt);
            float hold = Zipping ? ZipForce : HaulForce;

            // It takes in what hangs loose, holds that length, and slips when it is asked to hold too much.
            rest = Mathf.Max(Mathf.Min(rest, path + (reel > 0 ? 0 : Loose)), Mathf.Max(path - Clutch, Arrived));

            strained = Tension;
            Caught = null;
            rigid.Clear();
            int np = 0;
            AddPoint(holder, holder.worldCenterOfMass, way, ref np, true);
            var pull = ((span.Corners.Count > 0 ? span.Corners[0] : me) - Hook.World).normalized;
            if (Hook.On && Huge(Hook.On)) Lean(Hook.On, pull, ref np); else if (Hook.On) Load(Hook.On, Hook.World, pull, hold, ref np);
            Tension = Pulley.Solve(bodies, rigid.Count, points, np, path - rest, reel, dt, hold);
            Apply();
            if (Tension > 1f && Player.Current && holder == Player.Current.Body) { Player.Current.WireLoad = Tension; Carry(way, dt); }
            solver.Lay(Hook.World, span.Corners, hand());
        }

        // A real rope takes away all the speed you had away from it. This one turns most of that into swing, the more so the
        // less you were falling straight away from it, so that a catch never kills a flight.
        void Carry(Vector3 way, float dt)
        {
            var v = holder.linearVelocity;
            float leaving = -Vector3.Dot(v, way), speed = v.magnitude;
            if (leaving <= 0 || speed < 1f) return;
            var swing = v + way * leaving;
            float across = swing.magnitude, left = Mathf.Max(0, leaving - Tension * dt / holder.mass);
            float lost = speed - Mathf.Sqrt(across * across + left * left);
            holder.AddForce(swing * (lost / speed), ForceMode.VelocityChange);
        }

        bool Lost(in End e) => e.Hold == Hold.Stuck && !ReferenceEquals(e.On, null) && !e.On;

        bool Fly(ref End e, float dt, bool isHook)
        {
            e.Velocity += Physics.gravity * (HookWeight * dt);
            var step = e.Velocity * dt;
            float dist = step.magnitude;
            int catches = e.Flown + .01f < Brush ? Layers.Solid : Layers.Solid | Layers.LeavesMask;
            // Forgiving about monsters, whose legs are thin and moving; exact about everything else.
            if ((Physics.SphereCast(e.Local, .09f, step / dist, out var hit, dist + .05f, catches, QueryTriggerInteraction.Ignore) && hit.distance > 0)
                || (e.Flown > .6f && Physics.SphereCast(e.Local, .3f, step / dist, out hit, dist, Layers.MonsterMask, QueryTriggerInteraction.Ignore) && hit.distance > 0))
            {
                var c = hit.collider.GetComponent<Chunk>();
                if (c && c == (isHook ? Tail.On : Hook.On)) { e.Local += step; return true; }
                e.Hold = Hold.Stuck;
                e.On = c;
                e.Local = c ? c.transform.InverseTransformPoint(hit.point) : hit.point;
                if (c)
                {
                    c.Hit(new Blow { Point = hit.point, Direction = step / dist, Damage = c.Made.Hard ? 0 : 3f, Push = Mathf.Min(20f, c.Body.mass * 1.5f), By = Source.Wire });
                    Fx.Goo(hit.point, hit.normal, c.Made, 5f);
                }
                else Fx.Sparks(hit.point, hit.normal, 6);
                Sfx.Play(Sound.Latch, hit.point);
                solver.Settle();
                if (!isHook)
                {
                    Tail.Hold = Hold.Stuck;
                    tiedAt = Time.time;
                    int ties = 0;
                    for (int i = All.Count - 1; i >= 0; i--) if (!All[i].Held && ++ties > Perks.Now.Ties) All[i].Release();
                }
                Stuck?.Invoke(this, isHook);
                return true;
            }
            e.Local += step;
            e.Flown += dist;
            return e.Flown < MaxLength && e.Local.y > Terra.At(e.Local) - 1f;
        }

        void Simulate(float dt, Vector3 a, Vector3 b, float maxPull, float reel = 0)
        {
            int obs = Gather(dt, a, b);
            solver.Step(dt, a, b, obstacles, obs, Terra.Height, Tail.Hold == Hold.Flying);
            Pull(dt, maxPull, reel);
            Bind(dt, maxPull > 0 ? Tension / maxPull : 0);
        }

        // Everything the wire might touch: tree trunks, and the capsule inside every nearby chunk.
        int Gather(float dt, Vector3 a, Vector3 b)
        {
            int n = 0;
            chunks.Clear();
            var box = new Bounds(a, Vector3.zero);
            box.Encapsulate(b);
            for (int i = 0; i < solver.Count; i++) box.Encapsulate(solver.Points[i]);
            box.Expand(1.2f);

            if (SwampWorld.Current)
            {
                var posts = SwampWorld.Current.Posts;
                for (int i = 0; i < posts.Count; i++)
                {
                    var p = posts[i];
                    if (!box.Intersects(new Bounds((p.A + p.B) * .5f, new Vector3(Mathf.Abs(p.A.x - p.B.x), Mathf.Abs(p.A.y - p.B.y), Mathf.Abs(p.A.z - p.B.z)) + Vector3.one * (p.Radius * 2)))) continue;
                    Push(ref n, new WireObstacle { A0 = p.A, B0 = p.B, A1 = p.A, B1 = p.B, Radius = p.Radius, Body = -1, Key = -1 - i });
                }
            }
            int found = Physics.OverlapBoxNonAlloc(box.center, box.extents, near, Quaternion.identity, Layers.Hittable | Layers.WorldMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < found; i++)
            {
                if (!near[i].TryGetComponent<Chunk>(out var c) || c.Health <= 0) continue;
                var t = c.transform;
                Vector3 p = t.TransformPoint(c.AxisA), q = t.TransformPoint(c.AxisB);
                // A hook sits on the skin, which would put the wire's first links inside the capsule. Shrink it a little there.
                float r = c == Hook.On || c == Tail.On ? c.AxisRadius * .55f : c.AxisRadius;
                Push(ref n, new WireObstacle
                {
                    A1 = p, B1 = q, A0 = p - c.Body.GetPointVelocity(p) * dt, B0 = q - c.Body.GetPointVelocity(q) * dt,
                    Radius = r, Body = c.Body.isKinematic ? -1 : chunks.Count, Key = c.GetHashCode(),
                });
                chunks.Add(c);
            }
            return n;
        }

        void Push(ref int n, in WireObstacle o)
        {
            if (n == obstacles.Length) Array.Resize(ref obstacles, n * 2);
            obstacles[n++] = o;
        }

        void Pull(float dt, float max, float reel)
        {
            strained = Tension;
            Tension = 0;
            Caught = null;
            float slack = .02f + solver.RestLength * .012f;    // the solver never settles perfectly; ignore that much
            float stretch = solver.PathLength - solver.RestLength - slack;

            rigid.Clear();
            int np = 0;
            var pts = solver.Points;
            int last = solver.Count - 1;
            if (Hook.Hold == Hold.Stuck) Load(Hook.On, pts[0], (pts[Mathf.Min(2, last)] - pts[0]).normalized, max, ref np);
            if (Tail.Hold == Hold.Stuck) Load(Tail.On, pts[last], (pts[Mathf.Max(0, last - 2)] - pts[last]).normalized, max, ref np);
            else if (Tail.Hold == Hold.Hand && holder) AddPoint(holder, holder.worldCenterOfMass, (pts[Mathf.Max(0, last - 2)] - pts[last]).normalized, ref np, true);
            foreach (var c in solver.Contacts) if (c.Body >= 0 && c.Body < chunks.Count) Load(chunks[c.Body], c.Point, c.Pull, max, ref np);
            if (np == 0 || stretch < 0 || max <= 0) return;

            Tension = Pulley.Solve(bodies, rigid.Count, points, np, stretch, reel, dt, max);
            if (Tension < 1f) return;
            Apply();
            if (holder && Held && Player.Current && holder == Player.Current.Body) Player.Current.WireLoad = Tension;
            Saw(dt, max);
        }

        void Apply()
        {
            if (Tension < 1f) return;
            for (int i = 0; i < rigid.Count; i++)
            {
                if (bodies[i].InvMass <= Rooted) continue;
                rigid[i].AddForce(bodies[i].Impulse, ForceMode.Impulse);
                if (rigid[i] != holder) rigid[i].AddTorque(bodies[i].AngularImpulse, ForceMode.Impulse);
            }
            if (Perks.Now.WireHeat <= 0 || !Caught || Tension < 150f) return;
            Caught.Drain(Perks.Now.WireHeat * Time.fixedDeltaTime, Source.Wire);
            if (Caught && Caught.Core && UnityEngine.Random.value < Time.fixedDeltaTime * 8f) Fx.Sizzle(Caught.Core.Centre);
        }

        void Load(Chunk c, Vector3 at, Vector3 pull, float max, ref int np)
        {
            if (!c || c.Body.isKinematic) return;
            var owner = c.Owner;
            if (owner) { Caught = owner; if (strained > 200f) owner.WiredAt = Time.time; }
            if (owner && owner.Core && owner.Core != c)
            {
                float share = Mathf.Min(LimbShare, c.Body.mass * LimbAccel / max);
                AddPoint(c.Body, at, pull * share, ref np);
                AddPoint(owner.Core.Body, Vector3.Lerp(owner.Core.Centre, at, .12f), pull * (1f - share), ref np);
            }
            else AddPoint(c.Body, at, pull, ref np);
        }

        const float Rooted = 1e-6f;

        // Hanging on a giant is like hanging on a tree that walks about. It moves you, and you do not move it.
        void Lean(Chunk c, Vector3 pull, ref int np)
        {
            Caught = c.Owner;
            AddPoint(c.Body, c.Centre, pull, ref np, true);
            int i = rigid.IndexOf(c.Body);
            bodies[i].InvMass = Rooted;
            bodies[i].Velocity = c.Body.GetPointVelocity(Hook.World);
        }

        void AddPoint(Rigidbody rb, Vector3 at, Vector3 pull, ref int np, bool noSpin = false)
        {
            int i = rigid.IndexOf(rb);
            if (i < 0)
            {
                i = rigid.Count;
                rigid.Add(rb);
                if (i == bodies.Length) Array.Resize(ref bodies, i * 2);
                var t = rb.inertiaTensor;
                bodies[i] = new PulleyBody
                {
                    Com = rb.worldCenterOfMass, Velocity = rb.linearVelocity, AngularVelocity = rb.angularVelocity, InvMass = 1f / rb.mass,
                    InvInertia = noSpin ? Vector3.zero : new Vector3(1f / Mathf.Max(1e-4f, t.x), 1f / Mathf.Max(1e-4f, t.y), 1f / Mathf.Max(1e-4f, t.z)), Rotation = rb.rotation * rb.inertiaTensorRotation,
                };
            }
            if (np == points.Length) Array.Resize(ref points, np * 2);
            points[np++] = new PulleyPoint { Body = i, Point = at, Pull = pull };
        }

        // Legs drawn together by a tight wire cannot be stood on.
        void Bind(float dt, float pull)
        {
            if (Caught is Legged beast && beast != tying) { knot.Clear(); tying = beast; }
            if (!tying) return;
            Touch(Hook.On); Touch(Tail.On);
            foreach (var c in solver.Contacts) if (c.Body >= 0 && c.Body < chunks.Count) Touch(chunks[c.Body]);
            float turns = tying.Core ? Mathf.Abs(solver.Turns(tying.Core.Centre)) : 0;
            if (!knot.Step(dt, pull, tying.BindCount, turns)) return;
            if (Time.time - tying.BoundAt > 5f) Tricks.Call("HOGTIED", 15);
            tying.BoundAt = Time.time;
            tying.Stagger(.35f);
            void Touch(Chunk c) { if (c && c.Owner == tying && c.Role == Role.Limb) knot.Touch(c); }
        }

        // A hard-pulled wire works its way through thin limbs like a cheese cutter.
        void Saw(float dt, float max)
        {
            if (Tension < max * .45f) return;
            Chunk victim = null;
            Vector3 at = default;
            float press = .35f;
            foreach (var c in solver.Contacts)
            {
                if (c.Body < 0 || c.Body >= chunks.Count) continue;
                var k = chunks[c.Body];
                if (!k || k == Hook.On || k == Tail.On || k.Role != Role.Limb || k.Made.Hard || k.AxisRadius > .17f || c.Pull.magnitude < press) continue;
                press = c.Pull.magnitude; victim = k; at = c.Point;
            }
            if (!victim) return;
            victim.Wear += SawRate * Perks.Now.SawRate * dt * Mathf.Min(1.5f, press) * Tension / max * (.1f / Mathf.Max(.075f, victim.AxisRadius));
            if (UnityEngine.Random.value < dt * 14f) Fx.Goo(at, Vector3.up, victim.Made, 3f);
            if (victim.Wear < 1f) return;
            victim.Wear = 0;
            victim.Cut(at, victim.transform.TransformDirection((victim.AxisB - victim.AxisA).normalized), 9f, Source.Wire, out _);
        }

        // ---- drawing ----

        void LateUpdate()
        {
            const int sides = 4;
            int n = solver.Count;
            float t = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
            if (shownCount == 0) { Array.Copy(solver.Points, shown, n); shownCount = n; }
            bool shot = Shot && !ending;
            if ((spanning || shot) && !ending) Span.Spread(Hook.World, span.Corners, tip(), shown, n);       // tight as a bowstring, and never a frame behind
            else for (int i = 0; i < n; i++) shown[i] = i < shownCount ? Vector3.Lerp(shown[i], solver.Points[i], Mathf.Max(t, Maths.Damp(40f, Time.deltaTime))) : solver.Points[i];
            shownCount = n;
            // A hanging wire is worked out from the hand. What is seen of it bends over to the end of the rod.
            if (!ending && !spanning && !shot && Tail.Hold == Hold.Hand)
            {
                var off = tip() - hand();
                for (int i = n / 2; i < n; i++) shown[i] = solver.Points[i] + off * Mathf.SmoothStep(0, 1, (i - n / 2f) / (n - 1 - n / 2f));
            }
            if (Hook.Hold == Hold.Stuck && !ending) shown[0] = Hook.World;
            if (!ending) shown[n - 1] = Tail.Hold == Hold.Hand ? tip() : Tail.Hold == Hold.Stuck ? Tail.World : shown[n - 1];

            twang = Mathf.Lerp(twang, Strain, Maths.Damp(12f, Time.deltaTime));
            Color32 a = Color32.Lerp(Paint.Hex(0xE4DCC2), Paint.Hex(0xFFD23A, .5f), twang * 1.6f), b = Color32.Lerp(Paint.Hex(0x8E8798), Paint.Hex(0xFF5A2A, .7f), twang * 1.3f);

            if (verts == null || verts.Length != n * sides * 2)
            {
                verts = new Vector3[n * sides * 2]; normals = new Vector3[verts.Length]; colors = new Color32[verts.Length];
                var tris = new int[(n - 1) * sides * 6];
                for (int i = 0, k = 0; i + 1 < n; i++)
                    for (int s = 0; s < sides; s++)
                    {
                        int p = (i * sides + s) * 2, q = p + sides * 2;
                        tris[k++] = p; tris[k++] = q; tris[k++] = p + 1; tris[k++] = p + 1; tris[k++] = q; tris[k++] = q + 1;
                    }
                mesh.Clear();
                mesh.vertices = verts;
                mesh.triangles = tris;
            }
            var cam = Player.Current ? Player.Current.Eye.transform.position : Vector3.zero;
            for (int i = 0; i < n; i++)
            {
                float r = Mathf.Clamp((shown[i] - cam).magnitude * .0062f, .004f, .021f);     // never a thick bar across the view
                var dir = (shown[Mathf.Min(n - 1, i + 1)] - shown[Mathf.Max(0, i - 1)]).normalized;
                var u = Vector3.Cross(dir, Mathf.Abs(dir.y) < .95f ? Vector3.up : Vector3.right).normalized;
                var w = Vector3.Cross(u, dir);
                var jitter = twang > .5f && i > 0 && i < n - 1 ? u * (Mathf.Sin(Time.time * 190f + i * 2f) * .012f * twang) : Vector3.zero;
                // It comes off the drum in curls.
                if (shot) jitter = (u * Mathf.Sin(i * .8f - Time.time * 45f) + w * Mathf.Cos(i * .8f - Time.time * 45f)) * (.13f * Mathf.Sin(Mathf.PI * i / (n - 1f)));
                var col = i % 2 == 0 ? a : b;
                for (int s = 0; s < sides; s++)
                {
                    float x = s * Mathf.PI * .5f, y = (s + 1) * Mathf.PI * .5f, mid = (x + y) * .5f;
                    int k = (i * sides + s) * 2;
                    verts[k] = shown[i] + jitter + (u * Mathf.Cos(x) + w * Mathf.Sin(x)) * r;
                    verts[k + 1] = shown[i] + jitter + (u * Mathf.Cos(y) + w * Mathf.Sin(y)) * r;
                    normals[k] = normals[k + 1] = u * Mathf.Cos(mid) + w * Mathf.Sin(mid);
                    colors[k] = colors[k + 1] = col;
                }
            }
            mesh.vertices = verts; mesh.normals = normals; mesh.colors32 = colors;
            mesh.RecalculateBounds();

            if (hookView) hookView.transform.SetPositionAndRotation(shown[0], Quaternion.LookRotation(n > 2 && (shown[0] - shown[2]).sqrMagnitude > 1e-6f ? shown[0] - shown[2] : Vector3.down));
            if (tailView) tailView.transform.SetPositionAndRotation(shown[n - 1], Quaternion.LookRotation(n > 2 && (shown[n - 1] - shown[n - 3]).sqrMagnitude > 1e-6f ? shown[n - 1] - shown[n - 3] : Vector3.down));
        }
    }
}
