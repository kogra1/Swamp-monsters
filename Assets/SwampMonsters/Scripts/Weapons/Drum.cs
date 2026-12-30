using UnityEngine;

namespace SwampMonsters
{
    /// <summary>
    /// The wire drum on the left hand. It works the same whatever is in the right one: press to shoot the hook at what you are
    /// looking at, keep it down to reel. In scenery the hook holds for as long as the button is down and hauls you along.
    /// A monster stays on it until the other end is thrown, or until you need the wire to fly with.
    /// </summary>
    public sealed class Drum
    {
        /// <summary>How long a press waits for the wire to be free, and how soon the hook can be shot again.</summary>
        const float Patience = .25f, Recover = .1f;
        /// <summary>Looking this many degrees away from the hook, the drum winds at full speed, and no longer winds at all.</summary>
        const float WindWithin = 45f, SwingBeyond = 85f;

        static readonly RaycastHit[] hits = new RaycastHit[96];

        readonly Arsenal arms;
        Wire line;
        float asked = -9, shot = -9, clicked;
        bool was, eager, wild;
        /// <summary>How soon somebody can be yanked in again, how long it may take, how long a press waits for the hook to bite, and how near the hook it is over.</summary>
        const float ZipRest = .45f, ZipMost = 1.9f, ZipWait = .7f, ZipEnds = 2.3f;
        float zipAsked = -9, zipSince, nextZip, hangUntil;
        /// <summary>Being yanked in to the hook.</summary>
        public bool Zipping { get; private set; }
        /// <summary>Holds on for a moment, for somebody whose finger the game has just taken off the button.</summary>
        public void Hang(float seconds) => hangUntil = Time.time + seconds;
        Collider target;

        public Drum(Arsenal arms) => this.arms = arms;
        Player Me => arms.Me;

        /// <summary>The wire, if one is out and this end of it still in the hand.</summary>
        public Wire Line => line && line.Held && line.Live ? line : null;
        /// <summary>Whether there is something to catch hold of at the crosshair or right beside it, and where.</summary>
        public bool InReach { get; private set; }
        public Vector3 Goal { get; private set; }
        /// <summary>True when that is a little way off the crosshair.</summary>
        public bool Beside { get; private set; }
        /// <summary>The thing that is there.</summary>
        public Collider Target => InReach ? target : null;
        /// <summary>Whether a press would shoot the hook there now. With a catch on the line it reels instead.</summary>
        public bool Ready => InReach && (!Line || !line.Latched || Elsewhere(line));
        /// <summary>True when that is something that would come to you, and not the other way round.</summary>
        public bool Quarry => Loose(target);

        static bool Loose(Collider it)
        {
            if (!it) return false;
            var alive = it.GetComponentInParent<Creature>();
            return alive ? !alive.Giant : it.TryGetComponent<Chunk>(out var c) && !c.Body.isKinematic;
        }

        public void Tick(Controls c, float dt)
        {
            Seek();
            if (c.Cast || (c.CastHeld && !was)) asked = Time.time;
            was = c.CastHeld;
            if (c.Tie) ThrowOtherEnd();
            var l = Line;
            if (c.Zip && Time.time > nextZip)
            {
                // Another press lets go again. Otherwise it is the hook that is out, or a new one.
                if (Zipping) { LetGo(); nextZip = Time.time + ZipRest; return; }
                zipAsked = Time.time;
                if (l && l.Latched && (!l.Holds || (l.Grapple && !c.CastHeld))) { l.Release(); l = null; }
                if (!l) asked = Time.time;
            }
            bool zip = Time.time - zipAsked < ZipWait;
            if (l && l.Latched && zip && l.Holds && !Zipping) StartZip(l);
            if (l && l.Latched && zip && !l.Holds) zipAsked = -9;      // too light to pull anybody anywhere
            if (Zipping && !(l && l.Latched)) Zipping = false;
            if (Zipping && ((l.Hook.World - Me.Position).magnitude < ZipEnds || Time.time - zipSince > ZipMost)) { EndZip(l, c); l = Line; }
            bool holding = c.CastHeld || Zipping || Time.time < hangUntil;

            if (l && l.Latched)
            {
                eager = false;
                if (l.Grapple && !holding) { l.Release(); l = null; }
                else if (Time.time - asked < Patience)
                {
                    if (Elsewhere(l)) { l.Release(); l = null; }
                    else asked = -9;                      // it is for reeling in the catch
                }
            }
            if (!l || !l.Latched)
            {
                bool again = eager && c.CastHeld && InReach && (!l || wild);     // missed, but the button is still down and here comes something
                if ((Time.time - asked < Patience || again) && Time.time - shot > Recover)
                {
                    if (l) l.Release();
                    Shoot();
                    l = line;
                }
            }
            if (!c.CastHeld) eager = false;

            if (!l) return;
            bool pull = l.Latched && holding;
            l.Zipping = Zipping;
            if (pull && !l.Reeling) l.Yank();
            l.Reeling = pull;
            l.Boosted = Me.Gas.Burning;
            if (!pull) return;
            float off = Mathf.Min(Vector3.Angle(Me.Aim, l.Hook.World - Me.Eye.transform.position), Vector3.Angle(Me.Aim, l.Bend - Me.Eye.transform.position));
            l.Winding = Zipping ? 1f : 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(WindWithin, SwingBeyond, off));
            clicked -= dt * (l.Hauling ? .25f + l.Winding : 1f);
            if (clicked < 0) { clicked = .07f; Sfx.Play(Sound.Reel, Me.Position, .35f, .9f + .5f * l.Strain); }
        }

        /// <summary>Lets go of whatever is on the hook, and leaves it at that until the button is pressed again.</summary>
        public void LetGo()
        {
            if (Line) line.Release();
            line = null;
            eager = Zipping = false;
            asked = zipAsked = -9;
        }

        void StartZip(Wire l)
        {
            Zipping = true;
            zipSince = Time.time;
            zipAsked = -9;
            l.Zipping = true;
            Me.Hop(5.5f);
            Feel.Punch(7f); Feel.Shake(.25f);
            Sfx.Play(Sound.Twang, Me.Position, .8f, .7f);
            Sfx.Play(Sound.Whoosh, Me.Position, .8f, .8f);
        }

        // On a giant you come up over whatever the hook is in, so that you land on it and do not slide off it.
        void EndZip(Wire l, Controls c)
        {
            Zipping = l.Zipping = false;
            nextZip = Time.time + ZipRest;
            if (l.Hook.On)
            {
                var v = Me.Velocity;
                Me.Body.linearVelocity = v * .45f + Vector3.up * Mathf.Max(0, 7f - Mathf.Max(0, v.y) * .45f);
            }
            if (!c.CastHeld || l.Hook.On) LetGo();
        }

        /// <summary>For when the game takes over: nothing is pulled on any more.</summary>
        public void Idle() { if (Line) line.Reeling = line.Zipping = false; asked = zipAsked = -9; eager = Zipping = false; }

        // In the air the wire is for flying. On the ground it stays with what it has caught.
        bool Elsewhere(Wire l)
        {
            if (l.Grapple) return true;
            if (Me.Grounded || !InReach || !target || Loose(target)) return false;
            var eye = Me.Eye.transform.position;
            return Vector3.Angle(Goal - eye, l.Hook.World - eye) > (l.Hook.On && l.Hook.On.Owner ? 35f : 20f);
        }

        void ThrowOtherEnd()
        {
            if (Line && line.Latched)
            {
                Aim(out var from, out var way);
                line.ThrowTail(from, way);
                arms.Recoil();
                Sfx.Play(Sound.Whoosh, Me.Position, .7f, 1.25f);
            }
            else if (Line) line.Release();
            else for (int i = Wire.All.Count - 1; i >= 0; i--) Wire.All[i].Release();
            line = null;      // whatever it hits or misses, it is out of our hands
            asked = -9;
        }

        void Shoot()
        {
            Aim(out var from, out var way);
            line = Wire.Throw(from, way, Me.Body, arms.Hand, arms.Tip);
            shot = Time.time;
            asked = -9;
            eager = true;
            wild = !InReach;
            arms.Recoil();
            Sfx.Play(Sound.Cast, Me.Position, .8f, Random.Range(.95f, 1.08f));
            Feel.Punch(1.6f);
        }

        /// <summary>Where a hook sets off from and which way, to arrive where it is wanted by the time it gets there.</summary>
        void Aim(out Vector3 from, out Vector3 way)
        {
            var t = Me.Eye.transform;
            Vector3 eye = t.position;
            from = eye + t.forward * .6f - t.right * .16f - t.up * .1f;
            // Start short of anything the player is pressed up against.
            if (Physics.Linecast(eye, from, Layers.Solid, QueryTriggerInteraction.Ignore)) from = eye;
            float flight = (Goal - from).magnitude / Wire.ThrowSpeed;
            var goal = Goal + Vector3.up * (.5f * -Physics.gravity.y * Wire.HookWeight * flight * flight);
            if (target && target.attachedRigidbody && !target.attachedRigidbody.isKinematic) goal += target.attachedRigidbody.linearVelocity * flight;
            way = (goal - from).normalized;
        }

        /// <summary>
        /// Looks for something to hook. What the crosshair is on comes first. Failing that, the nearest thing to the crosshair
        /// that a hook would hold in: nobody can hit a branch exactly while flying past it.
        /// </summary>
        void Seek()
        {
            Vector3 eye = Me.Eye.transform.position, aim = Me.Aim;
            target = null;
            InReach = Beside = false;
            Goal = eye + aim * Wire.MaxLength;
            bool seen = Physics.Raycast(eye, aim, out var hit, Wire.MaxLength, Layers.Solid, QueryTriggerInteraction.Ignore);
            float clear = seen ? hit.distance : Wire.MaxLength;
            if (clear > Wire.Brush && Physics.Raycast(eye + aim * Wire.Brush, aim, out var leaves, clear - Wire.Brush, Layers.LeavesMask, QueryTriggerInteraction.Ignore)) { seen = true; hit = leaves; }
            if (seen)
            {
                Goal = hit.point;
                target = hit.collider;
                if (!IsLand(hit.point)) { InReach = true; return; }
            }
            float best = 90f;
            Sweep(eye, aim, 1f, .8f, 15f, ref best);
            Sweep(eye, aim, 9f, 1.8f, Wire.MaxLength, ref best);
        }

        void Sweep(Vector3 eye, Vector3 aim, float start, float radius, float end, ref float best)
        {
            int n = Physics.SphereCastNonAlloc(eye + aim * start, radius, aim, hits, end - start, Layers.WorldMask | Layers.LeavesMask | Layers.MonsterMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (hits[i].distance <= 0) continue;
                var it = hits[i].collider;
                if (it.gameObject.layer == Layers.Monster && Loose(it)) continue;      // nobody wants to catch a tick by mistake
                var p = hits[i].point;
                if (it is not MeshCollider { convex: false })
                    for (int k = 0; k < 2; k++) p = it.ClosestPoint(eye + aim * Mathf.Max(start, Vector3.Dot(p - eye, aim)));
                float off = Vector3.Angle(aim, p - eye);
                if (off >= best || (p - eye).sqrMagnitude > Wire.MaxLength * Wire.MaxLength || IsLand(p)) continue;
                if (it.gameObject.layer == Layers.Leaves && (p - eye).magnitude < Wire.Brush + .5f) continue;
                if (Physics.Linecast(eye, p, out var before, Layers.WorldMask, QueryTriggerInteraction.Ignore) && before.collider != it && (before.point - p).sqrMagnitude > .01f) continue;
                best = off;
                target = it;
                Goal = p;
                InReach = Beside = true;
            }
        }

        static bool IsLand(Vector3 p) => p.y < Terra.At(p) + .3f;
    }
}
