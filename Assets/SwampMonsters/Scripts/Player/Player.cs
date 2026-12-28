using System;
using UnityEngine;

namespace SwampMonsters
{
    /// <summary>First-person body: a real rigidbody, so wires, blasts and charging monsters can move it.</summary>
    [DefaultExecutionOrder(-20)]
    public sealed class Player : MonoBehaviour, IPrey
    {
        public static Player Current { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() => Current = null;

        const float Height = 1.8f, Girth = .38f, EyeUp = .7f;
        const float Walk = 6.4f, Run = 9.4f, JumpSpeed = 7f, DashSpeed = 17f, DashTime = .17f, DashRest = .85f;

        public Rigidbody Body { get; private set; }
        public Camera Eye { get; private set; }
        public InkCamera Ink { get; private set; }
        public Arsenal Arsenal { get; private set; }
        public readonly Controls Controls = new();
        public float Sensitivity = .075f;

        public float Health { get; private set; } = 100f;
        public float MaxHealth = 100f;
        public bool Alive => Health > 0;
        public bool Grounded { get; private set; }
        /// <summary>Newtons the wire is pulling with this step. A loaded player has less grip.</summary>
        [NonSerialized] public float WireLoad;
        /// <summary>True when that wire runs to something fixed, so the player is what moves.</summary>
        [NonSerialized] public bool Hauled;
        /// <summary>False on menus: the body stands still and ignores input.</summary>
        public bool Active;

        public Vector3 Position => Body.position;
        public Vector3 Velocity => Body.linearVelocity;
        public Vector3 Aim => Eye.transform.forward;
        public float FlatSpeed => Body.linearVelocity.Flat().magnitude;
        public bool Dashing => Time.time < dashUntil;
        public float DashReady => Mathf.Clamp01(1f - (nextDash - Time.time) / (DashRest * Perks.Now.DashRest));

        /// <summary>Which way the last blow came from, and when (real time).</summary>
        public Vector3 HurtFrom { get; private set; }
        public float HurtAt { get; private set; } = -99f;

        public event Action<float, string> WasHurt;
        public event Action<string> Died;

        float yaw, pitch, lastGround = -9, jumpAsked = -9, dashUntil, nextDash, safeUntil, stride, bob, dip, roll, hurtShow;
        Vector3 dashWay, groundNormal = Vector3.up;
        bool wasGrounded;
        PhysicsMaterial smooth;

        public static Player Create(Vector3 at, float yaw)
        {
            var go = new GameObject("Player") { layer = Layers.Player };
            go.transform.position = at + Vector3.up * (Height * .5f + .05f);
            var p = go.AddComponent<Player>();
            p.yaw = yaw;
            return p;
        }

        void Awake()
        {
            Current = this;
            Prey.Current = this;
            Body = gameObject.AddComponent<Rigidbody>();
            Body.mass = 80f;
            Body.freezeRotation = true;
            Body.interpolation = RigidbodyInterpolation.Interpolate;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var c = gameObject.AddComponent<CapsuleCollider>();
            c.height = Height; c.radius = Girth;
            c.sharedMaterial = smooth = new PhysicsMaterial("Player") { dynamicFriction = 0, staticFriction = 0, frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Minimum };

            Eye = new GameObject("Eye") { tag = "MainCamera" }.AddComponent<Camera>();
            Eye.fieldOfView = 68f; Eye.nearClipPlane = .06f; Eye.farClipPlane = 320f;
            Eye.gameObject.AddComponent<AudioListener>();
            Ink = Eye.gameObject.AddComponent<InkCamera>();
            Arsenal = Eye.gameObject.AddComponent<Arsenal>();
            Controls.Enable();
        }

        void Start() => Arsenal.Bind(this);

        void OnDestroy()
        {
            Controls.Disable();
            Destroy(smooth);
            if (Eye) Destroy(Eye.gameObject);
            if (Current == this) { Current = null; if (ReferenceEquals(Prey.Current, this)) Prey.Current = null; }
        }

        public void Face(float newYaw, float newPitch) { yaw = newYaw; pitch = newPitch; }

        // ---- looking ----

        void Update()
        {
            Controls.Read(Sensitivity);
            if (!Active || !Alive) { if (!Controls.Scripted) { bool p = Controls.Pause; Controls.Clear(); Controls.Pause = p; } return; }
            float slow = Mathf.Lerp(.55f, 1f, Feel.Focus);
            yaw += Controls.Look.x * slow;
            pitch = Mathf.Clamp(pitch - Controls.Look.y * slow, -86f, 86f);
            if (Controls.Jump) { jumpAsked = Time.time; Controls.Jump = false; }
            if (Controls.Dash) { Controls.Dash = false; StartDash(); }
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            float speed = Body.linearVelocity.Flat().magnitude;
            bob += speed * dt * 1.35f;
            float amount = Grounded ? Mathf.Clamp01(speed / Run) : 0;
            dip = Mathf.Lerp(dip, 0, Maths.Damp(9f, dt));
            roll = Mathf.Lerp(roll, Alive ? -Controls.Move.x * 1.4f : 32f, Maths.Damp(Alive ? 8f : 2.5f, dt));
            Feel.Offset(out var shakeMove, out var shakeTurn);
            var t = Eye.transform;
            float eye = Alive ? EyeUp : Mathf.Lerp(t.position.y - transform.position.y, -.45f, Maths.Damp(4f, dt));
            t.rotation = Quaternion.Euler(pitch + dip * 14f, yaw, roll) * shakeTurn;
            t.position = transform.position + new Vector3(0, eye - dip * .5f + Mathf.Abs(Mathf.Sin(bob)) * .055f * amount, 0) + t.right * (Mathf.Cos(bob) * .03f * amount) + t.rotation * shakeMove;
            float fov = 68f + Feel.FieldOfView + (Dashing ? 9f : 0) + Mathf.Clamp(speed - Run, 0, 12f) * .7f;
            Eye.fieldOfView = Mathf.Lerp(Eye.fieldOfView, fov, Maths.Damp(14f, Real.Delta));

            hurtShow = Mathf.MoveTowards(hurtShow, 0, Real.Delta * 1.6f);
            float low = Alive ? Mathf.Clamp01((30f - Health / MaxHealth * 100f) / 30f) * (.42f + .1f * Mathf.Sin(Real.Time * 5f)) : .9f;
            Ink.Hurt = Active || !Alive ? Mathf.Max(hurtShow, low) : 0;
            Ink.Focus = Mathf.Lerp(Ink.Focus, Feel.Focus < .9f ? 1 : 0, Maths.Damp(12f, Real.Delta));
        }

        // ---- moving ----

        void StartDash()
        {
            if (Time.time < nextDash) return;
            var look = Quaternion.Euler(0, yaw, 0);
            var want = look * new Vector3(Controls.Move.x, 0, Controls.Move.y);
            dashWay = want.sqrMagnitude > .05f ? want.normalized : look * Vector3.forward;
            dashUntil = Time.time + DashTime;
            nextDash = Time.time + DashRest * Perks.Now.DashRest;
            safeUntil = Mathf.Max(safeUntil, Time.time + DashTime + .1f);
            Sfx.Play(Sound.Whoosh, Position, .6f, 1.5f);
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime, load = WireLoad;
            WireLoad = 0;
            CheckGround();
            var v = Body.linearVelocity;
            var flat = v.Flat();
            if (!Alive || !Active) { Body.AddForce(-flat * (Grounded ? 6f : 0), ForceMode.Acceleration); return; }

            var wish = Quaternion.Euler(0, yaw, 0) * new Vector3(Controls.Move.x, 0, Controls.Move.y);
            bool wet = Position.y - Height * .5f < Terra.WaterLevel - .12f;
            float speed = (Controls.Sprint ? Run : Walk) * Perks.Now.Speed * (wet ? .64f : 1f);

            if (Dashing) Body.AddForce(Vector3.ClampMagnitude(dashWay * DashSpeed - flat, 500f * dt), ForceMode.VelocityChange);
            else
            {
                float grip = Grounded ? 78f : 24f;
                // Digging your heels in against a monster works. Against a tree it would only stop you being pulled along.
                if (load > 60f) grip = Hauled ? (Grounded ? 5f : 9f) : Grounded ? 34f : 7f;
                if (!Grounded && wish.sqrMagnitude < .01f) grip = Mathf.Min(grip, 3f);
                var change = wish * speed - flat;
                // In the air, steering must not rob a swing or a launch of its speed.
                if (!Grounded && flat.magnitude > speed && wish.sqrMagnitude > .01f) change = Vector3.ProjectOnPlane(wish, flat.normalized) * speed;
                Body.AddForce(Vector3.ClampMagnitude(change, grip * dt), ForceMode.VelocityChange);
            }

            if (Grounded && Time.time - jumpAsked > .15f)
            {
                Body.AddForce(-Vector3.ProjectOnPlane(Physics.gravity, groundNormal), ForceMode.Acceleration);   // no sliding down gentle slopes
                if (load < 60f) Body.AddForce(-groundNormal * 12f, ForceMode.Acceleration);
            }
            if (Time.time - jumpAsked < .13f && Time.time - lastGround < .12f)
            {
                jumpAsked = lastGround = -9;
                Body.linearVelocity = new Vector3(v.x, Mathf.Max(0, v.y) + JumpSpeed, v.z);
                Sfx.Play(Sound.Step, Position, .5f, 1.3f);
            }
            if (Hauled && load > 60f) Body.AddForce(Physics.gravity * -.55f, ForceMode.Acceleration);    // swinging on the wire feels better light
            else if (!Grounded && v.y < 0) Body.AddForce(Physics.gravity * .35f, ForceMode.Acceleration);

            float edge = Position.Flat().magnitude - (SwampWorld.Radius + 3.5f);
            if (SwampWorld.Current && edge > 0) Body.AddForce(-Position.Flat().normalized * (edge * 26f), ForceMode.Acceleration);
            if (Position.y < -14f) { Body.position = new Vector3(0, Terra.Height(0, 4) + 3f, 4); Body.linearVelocity = Vector3.zero; }

            if (Grounded)
            {
                stride += flat.magnitude * dt;
                if (stride > 2.5f)
                {
                    stride = 0;
                    Sfx.Play(wet ? Sound.Splash : Sound.Step, Position, wet ? .3f : .22f, UnityEngine.Random.Range(.95f, 1.2f));
                    if (wet) Fx.Ripple(Position, .4f);
                }
            }
        }

        /// <summary>Gets the feet off the ground, if they are on it.</summary>
        public void Hop(float speed)
        {
            if (!Grounded) return;
            jumpAsked = lastGround = -9;
            Body.AddForce(Vector3.up * speed, ForceMode.VelocityChange);
        }

        void CheckGround()
        {
            wasGrounded = Grounded;
            Grounded = Physics.SphereCast(Body.position + Vector3.down * (Height * .5f - Girth - .1f), Girth * .92f, Vector3.down, out var hit, .22f, Layers.WorldMask | Layers.MonsterMask, QueryTriggerInteraction.Ignore) && hit.normal.y > .55f;
            groundNormal = Grounded ? hit.normal : Vector3.up;
            if (!Grounded) return;
            lastGround = Time.time;
            float fall = -Body.linearVelocity.y;
            if (!wasGrounded && fall > 3f)
            {
                dip = Mathf.Clamp01(fall / 16f) * .55f;
                Sfx.Play(Sound.Thud, Position, Mathf.Clamp01(fall / 20f), 1.4f);
                Landed?.Invoke(fall);
            }
        }

        /// <summary>Raised on touching down, with the speed of the fall.</summary>
        public event Action<float> Landed;

        // ---- being hurt ----

        public void Hurt(float damage, Vector3 push, string by)
        {
            if (!Alive || !Active) return;
            bool burn = damage < 2f;                      // continuous damage ignores the grace period
            if (!burn && Time.time < safeUntil) return;
            if (!burn) safeUntil = Time.time + .4f;
            damage *= Perks.Now.DamageTaken;
            Health = Mathf.Max(0, Health - damage);
            Body.AddForce(burn ? push * .1f : push, ForceMode.VelocityChange);
            hurtShow = Mathf.Max(hurtShow, burn ? .45f : Mathf.Clamp01(.45f + damage / 45f));
            if (!burn)
            {
                HurtFrom = -push.Flat().normalized; HurtAt = Real.Time;
                Feel.Shake(.25f + damage * .014f);
                Feel.Stop(.04f);
                if (Atmosphere.Current) Atmosphere.Current.Kick(.8f);
                Sfx.Play(Sound.Hurt, Position);
            }
            WasHurt?.Invoke(damage, by);
            if (Health > 0) return;
            Feel.Slow(.25f, 1.6f);
            Died?.Invoke(by);
        }

        public void Heal(float amount) { if (Alive) Health = Mathf.Min(MaxHealth, Health + amount); }
    }
}
