using System.Collections.Generic;
using UnityEngine;

namespace SwampMonsters
{
    public enum Role : byte { Core, Limb, Head, Plate, Prop, Scrap, Trunk }

    /// <summary>A solid with its meshes ready to use, so a whole swarm can share one set.</summary>
    public sealed class Mold
    {
        public readonly ConvexPoly Poly;
        public readonly Mesh Look, Shell;

        public Mold(ConvexPoly poly, CutStyle inside)
        {
            Poly = poly;
            Look = poly.ToRenderMesh(inside);
            Shell = poly.ToColliderMesh();
        }

        public void Dispose() { Object.Destroy(Look); Object.Destroy(Shell); }
    }

    public struct CutReport
    {
        public float Area, Need;
        public Vector3 Centre;
        public Chunk Kept, Severed;
    }

    /// <summary>
    /// One physical polygon: a limb, a body, an armour plate, a crate. It can be cut clean through, smashed to bits, thrown,
    /// and hurt by hitting things. Pieces keep their joints and eyes on whichever side of the cut they were.
    /// </summary>
    public sealed class Chunk : MonoBehaviour
    {
        /// <summary>Pieces smaller than this (in cubic metres) turn to spray instead of becoming objects.</summary>
        const float Crumb = .0006f;
        const float SafeImpactSpeed = 7f, ImpactDamage = 4.2f;

        public ConvexPoly Poly => mold.Poly;
        public Rigidbody Body { get; private set; }
        public MeshCollider Shell { get; private set; }
        public Substance Made { get; private set; }
        public Role Role;
        public Creature Owner;
        public float Health, MaxHealth;
        /// <summary>0 to 1: how far through the sword or wire has already sawn.</summary>
        public float Wear;
        /// <summary>When the player last batted or kicked this. Until it settles, whatever it hits is their doing.</summary>
        public float Thrown = -99f;
        /// <summary>For things growing out of the ground: a local point that stays put when the rest is cut away.</summary>
        public Vector3? Rooted;
        /// <summary>Raised when health runs out, before the pieces fly. If anyone is listening, they decide what happens instead.</summary>
        public event System.Action<Blow> Broken;
        /// <summary>Raised after any cut: kept half, severed half (null if it was only crumbs), and the plane in their shared local space.</summary>
        public static event System.Action<Chunk, Chunk, Vector3, float, bool> WasSplit;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() => WasSplit = null;
        public readonly List<Bond> Bonds = new();
        /// <summary>Things stuck on the surface, such as eyes. They go with whichever half they sit on.</summary>
        public readonly List<Transform> Trimmings = new();
        /// <summary>The capsule the wire feels, in local space.</summary>
        public Vector3 AxisA { get; private set; }
        public Vector3 AxisB { get; private set; }
        public float AxisRadius { get; private set; }

        static PhysicsMaterial slime;
        /// <summary>Everything here is wet. Bodies slide, which is half the fun of throwing them.</summary>
        static PhysicsMaterial Slime => slime ? slime : slime = new PhysicsMaterial("Slime") { dynamicFriction = .3f, staticFriction = .34f, bounciness = .12f, frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Maximum };

        Mold mold;
        bool ownsMold;
        MeshFilter filter;
        MeshRenderer view;
        float flash;
        static MaterialPropertyBlock block;
        static readonly int FlashId = Shader.PropertyToID("_Flash");
        static readonly List<Vector3> outline = new();

        public Vector3 Centre => Body.worldCenterOfMass;

        public static Chunk Spawn(Mold mold, Vector3 at, Quaternion turn, Substance made, Role role, Creature owner = null, float health = 30f, bool ownsMold = false)
        {
            var go = new GameObject(role.ToString()) { layer = owner ? Layers.Monster : Layers.Scrap };
            go.transform.SetPositionAndRotation(at, turn);
            var c = go.AddComponent<Chunk>();
            c.Made = made; c.Role = role; c.Owner = owner; c.Health = c.MaxHealth = health;
            c.Body = go.AddComponent<Rigidbody>();
            c.Body.interpolation = RigidbodyInterpolation.Interpolate;
            c.Body.maxAngularVelocity = 30f;
            c.Body.maxDepenetrationVelocity = 6f;
            c.Body.angularDamping = .4f;
            if (owner) { c.Body.solverIterations = 14; c.Body.solverVelocityIterations = 4; }
            c.filter = go.AddComponent<MeshFilter>();
            c.view = go.AddComponent<MeshRenderer>();
            c.view.sharedMaterial = Look.Toon;
            c.Shell = go.AddComponent<MeshCollider>();
            c.Shell.convex = true;
            c.Shell.sharedMaterial = Slime;
            c.Adopt(mold, ownsMold);
            return c;
        }

        void Adopt(Mold next, bool owns)
        {
            if (ownsMold) mold.Dispose();
            mold = next;
            ownsMold = owns;
            filter.sharedMesh = mold.Look;
            Shell.sharedMesh = mold.Shell;
            Body.mass = Mathf.Max(.05f, mold.Poly.Volume * Made.Density);
            FitAxis();
        }

        void FitAxis()
        {
            Vector3 e = Poly.Bounds.extents, c = Poly.Bounds.center;
            var dir = e.y >= e.x && e.y >= e.z ? Vector3.up : e.x >= e.z ? Vector3.right : Vector3.forward;
            float half = Vector3.Dot(e, dir);
            AxisRadius = (e.x + e.y + e.z - half) * .5f * .88f;
            half = Mathf.Max(0, half - AxisRadius * .6f);
            AxisA = c - dir * half;
            AxisB = c + dir * half;
        }

        void OnDestroy() { if (ownsMold) mold.Dispose(); }

        public Bond BondTo(Chunk parent, Vector3 at, float swing) => new(this, parent, at, swing);

        // ---- cutting ----

        /// <summary>How much of this piece a blade in the given plane would have to get through. 0 if the plane misses.</summary>
        public float Section(Vector3 point, Vector3 normal, List<Vector3> worldOutline = null)
        {
            LocalPlane(point, normal, out var n, out float d);
            float area = Poly.CrossSection(n, d, worldOutline);
            if (worldOutline != null) for (int i = 0; i < worldOutline.Count; i++) worldOutline[i] = transform.TransformPoint(worldOutline[i]);
            return area;
        }

        public float CutCost(float area) => area * Made.CutResistance * (1f - Wear);

        void LocalPlane(Vector3 point, Vector3 normal, out Vector3 n, out float d)
        {
            n = transform.InverseTransformDirection(normal);
            d = Vector3.Dot(n, transform.InverseTransformPoint(point));
        }

        /// <summary>Tries to cut along a world plane. A blade without enough power leaves a notch that makes the next try easier.</summary>
        public bool Cut(Vector3 point, Vector3 normal, float power, Source by, out CutReport report)
        {
            report = default;
            LocalPlane(point, normal, out var n, out float d);
            report.Area = Poly.CrossSection(n, d, outline);
            if (report.Area <= 0) return false;
            foreach (var p in outline) report.Centre += p;
            report.Centre = transform.TransformPoint(report.Centre / outline.Count);
            report.Need = CutCost(report.Area);
            if (float.IsInfinity(report.Need)) return false;
            if (report.Need > power)
            {
                Wear = Mathf.Min(.85f, Wear + .4f * power / report.Need);
                return false;
            }
            if (!Poly.Split(n, d, out var above, out var below)) return false;

            bool keepAbove = KeepsUpperHalf(n, d, above, below);
            var mine = keepAbove ? above : below;
            var theirs = keepAbove ? below : above;
            report.Kept = this;
            float share = theirs.Volume / Poly.Volume;

            Chunk half = null;
            Vector3 v = Body.linearVelocity, w = Body.angularVelocity, com = Body.worldCenterOfMass;
            if (theirs.Volume > Crumb)
            {
                half = Spawn(new Mold(theirs, Made.Inside), transform.position, transform.rotation, Made, Role == Role.Core ? Role.Scrap : Role, null, MaxHealth * share, true);
                half.Owner = Owner;
                half.gameObject.layer = gameObject.layer;
            }
            foreach (var b in Bonds.ToArray())
                if (Vector3.Dot(n, b.AnchorOn(this)) - d > 0 != keepAbove)
                {
                    if (half) b.MoveEnd(this, half); else b.Break();
                }
            for (int i = Trimmings.Count - 1; i >= 0; i--)
            {
                if (!Trimmings[i]) { Trimmings.RemoveAt(i); continue; }
                if (Vector3.Dot(n, Trimmings[i].localPosition) - d > 0 == keepAbove) continue;
                if (half) { Trimmings[i].SetParent(half.transform, false); half.Trimmings.Add(Trimmings[i]); }
                else Destroy(Trimmings[i].gameObject);
                Trimmings.RemoveAt(i);
            }
            Adopt(new Mold(mine, Made.Inside), true);
            Wear = 0;
            Health *= 1f - share;
            if (!Body.isKinematic) { Body.linearVelocity = v; Body.angularVelocity = w; }
            if (half)
            {
                if (Rooted != null) half.gameObject.layer = Layers.Scrap;
                half.Body.linearVelocity = v + Vector3.Cross(w, half.Centre - com);
                half.Body.angularVelocity = w;
                report.Severed = half;
            }
            WasSplit?.Invoke(this, half, n, d, keepAbove);
            Fx.Goo(report.Centre, normal * (keepAbove ? -1 : 1), Made, Mathf.Sqrt(report.Area) * 26f);
            if (Owner) Owner.WasCut(this, half, share, by);
            else if (half) { Scraps.Add(half); Spare(half); }
            return true;
        }

        // A limb stays with the body it hangs from. Anything loose, and the body itself, stays with its bigger half.
        bool KeepsUpperHalf(Vector3 n, float d, ConvexPoly above, ConvexPoly below)
        {
            if (Rooted is { } root) return Vector3.Dot(n, root) - d > 0;
            if (Role != Role.Core)
                foreach (var b in Bonds)
                    if (b.Child == this) return Vector3.Dot(n, b.ChildAnchor) - d > 0;
            return above.Volume >= below.Volume;
        }

        // ---- being hit ----

        public void Hit(in Blow blow)
        {
            if (Health <= 0) return;
            float damage = blow.Damage * (blow.By is Source.Hammer or Source.Impact or Source.Blast or Source.Kick ? Made.Brittleness : !Made.Hard ? 1f : blow.By is Source.Shot or Source.Spell ? .5f : .1f);
            Health -= damage;
            if (Owner || blow.By != Source.Impact) Flash();      // stones do not flinch when they land
            if (blow.Push != 0 && !Body.isKinematic) Body.AddForceAtPosition(blow.Direction * blow.Push, blow.Point, ForceMode.Impulse);
            var owner = Owner;
            if (owner) owner.WasHurt(this, blow, damage);
            if (Health > 0 || !this || (owner && owner.Core == this)) return;
            if (Broken != null) Broken(blow); else Shatter(blow);
        }

        // Every fragment needs a mesh and a collision hull of its own. A chain of explosions can ask for hundreds in one step,
        // and nobody can count them in the middle of that, so past this many it is all goo.
        const int FragmentsPerStep = 12;
        static float fragmentStep;
        static int fragments;

        /// <summary>Breaks this piece into a handful of smaller ones.</summary>
        public void Shatter(in Blow blow)
        {
            if (fragmentStep != Time.fixedTime) { fragmentStep = Time.fixedTime; fragments = 0; }
            var bits = new List<ConvexPoly> { Poly };
            int want = Poly.Volume < .012f ? 2 : Mathf.Clamp(Mathf.RoundToInt(3 + Poly.Volume * 30f), 3, 7);
            if (fragments + want > FragmentsPerStep) { want = 0; bits.Clear(); }
            fragments += want;
            for (int tries = 0; bits.Count < want && tries < 14; tries++)
            {
                bits.Sort((a, b) => b.Volume.CompareTo(a.Volume));
                var n = Random.onUnitSphere;
                if (!bits[0].Split(n, Vector3.Dot(n, bits[0].Centroid), out var a, out var b)) continue;
                bits[0] = a;
                bits.Add(b);
            }
            Vector3 centre = Centre, away = blow.Direction * Mathf.Min(6f, blow.Push / Mathf.Max(4f, Body.mass));
            foreach (var bit in bits)
            {
                if (bit.Volume < Crumb) continue;
                var c = Spawn(new Mold(bit, Made.Inside), transform.position, transform.rotation, Made, Role.Scrap, null, 12f, true);
                c.Body.linearVelocity = Body.linearVelocity + away + (c.Centre - centre).normalized * Random.Range(2f, 5f) + Vector3.up * 2f;
                c.Body.angularVelocity = Random.insideUnitSphere * 12f;
                Scraps.Add(c);
                Spare(c);
            }
            Fx.Goo(centre, Vector3.up, Made, 14f + Poly.Volume * 60f);
            Sfx.Play(Made.Hard ? Sound.Crack : Sound.Splat, centre);
            Remove();
        }

        // What goes past monsters without touching them still does so in pieces.
        void Spare(Chunk piece) => piece.Body.excludeLayers = Body.excludeLayers & Layers.MonsterMask;

        /// <summary>Lets go of everything and disappears.</summary>
        public void Remove()
        {
            foreach (var b in Bonds.ToArray()) b.Break();
            var owner = Owner;
            Owner = null;
            Health = 0;
            gameObject.SetActive(false);
            if (owner) owner.LostPart(this);
            Destroy(gameObject);
        }

        void OnCollisionEnter(Collision hit)
        {
            if (Health <= 0) return;
            var other = hit.rigidbody ? hit.rigidbody.GetComponent<Chunk>() : null;
            if (other && Owner && other.Owner == Owner) return;
            var contact = hit.GetContact(0);
            float speed = Mathf.Abs(Vector3.Dot(hit.relativeVelocity, contact.normal));
            // Bits of a giant are the only things heavy enough to bring a house down.
            if (Made.Boils && hit.collider.gameObject.layer == Layers.Frail && hit.collider.GetComponentInParent<Frail>() is { } house) house.Struck(Body.mass * speed, -hit.relativeVelocity);
            if (speed > 3f) Fx.Thud(contact.point, contact.normal, Body.mass, speed, Made);
            if (Owner && speed > 3f) Owner.Bumped(this, hit, speed);
            if (Health <= 0) return;
            // What it does to you does not hurt it, unless it was thrown at you. You running into it does.
            if (Owner && !Owner.Flying(3f) && hit.rigidbody && hit.rigidbody.TryGetComponent<IPrey>(out var you)) speed = Vector3.Dot(you.Velocity, contact.normal);
            if (speed < SafeImpactSpeed) return;
            // They run into each other all the time. It takes somebody much bigger to hurt, or somebody who has been thrown.
            if (other && Owner && other.Owner && !Owner.Flying(3f) && !other.Owner.Flying(3f) && other.Owner.TotalMass < Owner.TotalMass * 2.5f) return;
            if (other && Owner && Owner != other.Owner && (other.Owner ? other.Owner.Flying(3f) && other.Owner.FlungBy != Source.Impact : Time.time - other.Thrown < 3f))
            {
                Owner.FlungBy = Source.Impact; Owner.FlungAt = Time.time;
                Owner.Stagger(.7f);
            }
            // A monster on its feet does not hurt itself by stamping, nor a jumper by jumping. One that has been thrown does.
            if (Owner && !hit.rigidbody && (Owner.InControl || (Owner.Jumps && !Owner.Flying(3f)))) return;
            float share = hit.rigidbody ? hit.rigidbody.mass / (hit.rigidbody.mass + Body.mass) : 1f;
            Hit(new Blow { Point = contact.point, Direction = contact.normal, Damage = (speed - SafeImpactSpeed) * ImpactDamage * share, By = Source.Impact });
        }

        // ---- looks ----

        public void Flash(float strength = 1f)
        {
            if (flash <= 0) enabled = true;
            flash = strength;
        }

        void Update()
        {
            if (flash <= 0) { enabled = false; return; }
            flash -= Time.unscaledDeltaTime * 7f;
            block ??= new MaterialPropertyBlock();
            if (flash > 0) { block.SetFloat(FlashId, Mathf.Clamp01(flash)); view.SetPropertyBlock(block); }
            else view.SetPropertyBlock(null);
        }
    }
}
