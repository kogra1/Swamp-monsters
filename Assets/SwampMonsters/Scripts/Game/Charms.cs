using System;
using System.Collections.Generic;
using UnityEngine;

namespace SwampMonsters
{
    public enum Branch : byte { Hammer, Sword, Wire, Body }

    /// <summary>One upgrade on offer between waves.</summary>
    public sealed class Charm
    {
        public string Name, Line;
        public Branch Branch;
        public int Most = 2;
        public Action<Player> Take;
        /// <summary>The one place it is on offer in. Null is everywhere.</summary>
        public Level? Only;

        public static readonly Color32[] Colors = { Paint.Hex(0xFF7A2E), Paint.Hex(0x5CE0C8), Paint.Hex(0xFFD23A), Paint.Hex(0xFF6FA8) };

        public static readonly Charm[] All =
        {
            new() { Name = "HOME RUN", Only = Level.Swamp, Line = "SWEEPS LAUNCH 35% HARDER", Branch = Branch.Hammer, Most = 3, Take = _ => Perks.Now.SweepForce *= 1.35f },
            new() { Name = "WIDE LOAD", Line = "SLAMS REACH 30% FURTHER", Branch = Branch.Hammer, Take = _ => Perks.Now.SlamRadius *= 1.3f },
            new() { Name = "AFTERSHOCK", Line = "EVERY SLAM HITS THE GROUND TWICE", Branch = Branch.Hammer, Most = 1, Take = _ => Perks.Now.Aftershock = true },
            new() { Name = "SPLITTER", Line = "CUT THROUGH 50% MORE", Branch = Branch.Sword, Most = 3, Take = _ => Perks.Now.BladePower *= 1.5f },
            new() { Name = "LONG TOOTH", Line = "THE BLADE REACHES 25% FURTHER", Branch = Branch.Sword, Take = _ => Perks.Now.BladeReach *= 1.25f },
            new() { Name = "STEADY HAND", Line = "SLOW TIME LASTS TWICE AS LONG", Branch = Branch.Sword, Most = 1, Take = _ => Perks.Now.FocusTime *= 2f },
            new() { Name = "HOT WIRE", Only = Level.Swamp, Line = "WHATEVER THE WIRE HOLDS, IT BURNS", Branch = Branch.Wire, Take = _ => Perks.Now.WireHeat += 7f },
            new() { Name = "STRONG ARM", Only = Level.Swamp, Line = "THE WIRE PULLS 45% HARDER", Branch = Branch.Wire, Take = _ => Perks.Now.WireForce *= 1.45f },
            new() { Name = "CHEESE CUTTER", Only = Level.Swamp, Line = "A TIGHT WIRE SAWS TWICE AS FAST", Branch = Branch.Wire, Take = _ => Perks.Now.SawRate *= 2f },
            new() { Name = "SPARE SPOOLS", Only = Level.Swamp, Line = "TWO MORE WIRES TIED AT ONCE", Branch = Branch.Wire, Most = 1, Take = _ => Perks.Now.Ties += 2 },
            new() { Name = "SWAMP HEART", Line = "30 MORE HEALTH, AND ALL OF IT BACK", Branch = Branch.Body, Take = p => { p.MaxHealth += 30; p.Heal(999); } },
            new() { Name = "QUICK MUD", Line = "RUN FASTER, DASH TWICE AS OFTEN", Branch = Branch.Body, Most = 1, Take = _ => { Perks.Now.Speed *= 1.14f; Perks.Now.DashRest *= .5f; } },
            new() { Name = "BIG TANK", Line = "GAS LASTS 50% LONGER", Branch = Branch.Body, Take = _ => Perks.Now.GasTank *= 1.5f },
            new() { Name = "THICK HIDE", Line = "TAKE A QUARTER LESS DAMAGE", Branch = Branch.Body, Take = _ => Perks.Now.DamageTaken *= .75f },
            new() { Name = "LEECH", Line = "EVERY CUT HEALS YOU A LITTLE", Branch = Branch.Body, Take = _ => Perks.Now.Leech += 2.5f },
            new() { Name = "VOLATILE", Only = Level.Swamp, Line = "MONSTERS KILLED BY A FALL EXPLODE", Branch = Branch.Hammer, Most = 1, Take = _ => Perks.Now.Volatile = true },
            // Giants are not for throwing or tying up. These are for getting at them, and away from them.
            new() { Name = "KNOCKOUT", Only = Level.Titans, Line = "GIANTS GO DOWN AFTER FEWER BLOWS", Branch = Branch.Hammer, Take = _ => Perks.Now.Stun *= 1.5f },
            new() { Name = "RUN-UP", Only = Level.Titans, Line = "SPEED CUTS AND HITS 50% DEEPER", Branch = Branch.Sword, Take = _ => Perks.Now.Momentum *= 1.5f },
            new() { Name = "FAST WINCH", Only = Level.Titans, Line = "THE WIRE HAULS YOU 25% FASTER", Branch = Branch.Wire, Take = _ => Perks.Now.Reel *= 1.25f },
            new() { Name = "BIG JETS", Only = Level.Titans, Line = "GAS PUSHES 30% HARDER", Branch = Branch.Wire, Take = _ => Perks.Now.Thrust *= 1.3f },
            new() { Name = "GREASED", Only = Level.Titans, Line = "WRIGGLE OUT OF A FIST TWICE AS FAST", Branch = Branch.Body, Most = 1, Take = _ => Perks.Now.Slip *= 2f },
            new() { Name = "SECOND WIND", Only = Level.Titans, Line = "A CUT NECK HEALS YOU AND FILLS THE TANK", Branch = Branch.Body, Take = _ => Perks.Now.SecondWind += 12f },
        };

        /// <summary>Three different ones, from different branches where possible, leaving out any already taken as often as allowed and any that are no use here.</summary>
        public static List<Charm> Draw(System.Random rng, IReadOnlyDictionary<Charm, int> taken, int count = 3, Level level = Level.Swamp)
        {
            var pool = new List<Charm>();
            foreach (var c in All) if ((c.Only ?? level) == level && (!taken.TryGetValue(c, out int n) || n < c.Most)) pool.Add(c);
            var hand = new List<Charm>();
            while (hand.Count < count && pool.Count > 0)
            {
                var fresh = pool.FindAll(c => !hand.Exists(h => h.Branch == c.Branch));
                var from = fresh.Count > 0 ? fresh : pool;
                var pick = from[rng.Next(from.Count)];
                pool.Remove(pick);
                hand.Add(pick);
            }
            return hand;
        }
    }

    /// <summary>A little totem that holds a charm. Break it to take what is inside.</summary>
    public sealed class Idol : MonoBehaviour
    {
        static readonly Substance Clay = new() { Name = "clay", Density = 200f, CutResistance = .05f, Goo = Paint.Hex(0xE9A25C), Inside = new CutStyle { Rind = Paint.Hex(0x9C5A45), Flesh = Paint.Hex(0xFFE9B0, .8f), RindWidth = .15f } };

        public Charm Charm { get; private set; }
        public Chunk Body { get; private set; }
        public Vector3 Top => transform.position + Vector3.up * 1.15f;
        public event Action<Idol> Chosen;
        float born, sinks = -1;
        Vector3 home;
        Light glow;

        public static Idol Raise(Charm charm, Vector3 at, float yaw)
        {
            int b = (int)charm.Branch;
            var glowing = Charm.Colors[b];
            var mold = Molds.Get("idol" + b, Clay, () => (n, p) => p.y > .62f && p.y < .86f ? new Color32(glowing.r, glowing.g, glowing.b, 40) : Paint.Vary(p.y < .3f ? Paint.Hex(0x8F5548) : Paint.Hex(0xC9825A), p, .12f), () => Shapes.Loft(5 + b,
                new Ring(-.5f, .34f), new Ring(.3f, .26f), new Ring(.62f, .36f), new Ring(.86f, .34f), new Ring(1.12f, .16f)));
            var c = Chunk.Spawn(mold, at + Vector3.down * 1.8f, Quaternion.Euler(0, yaw, 0), Clay, Role.Prop, null, 4f);
            c.Body.isKinematic = true;
            var i = c.gameObject.AddComponent<Idol>();
            i.Charm = charm; i.Body = c; i.home = at; i.born = Time.time;
            c.Broken += i.Break;
            Chunk.WasSplit += i.Split;
            i.glow = SwampWorld.Lamp(at + Vector3.up * 1.4f, glowing, 5f, 1.1f, null);
            Fx.Dust(at, .6f);
            return i;
        }

        void Split(Chunk kept, Chunk severed, Vector3 n, float d, bool above) { if (kept == Body) Take(); }
        void Break(Blow blow) { Take(); if (Body) Body.Shatter(blow); }

        void Take()
        {
            if (Chosen == null || sinks >= 0) return;
            var tell = Chosen;
            Chosen = null;
            Fx.Glow(Top, Charm.Colors[(int)Charm.Branch], 24);
            Fx.Star(Top, 1.6f);
            tell(this);
        }

        /// <summary>Goes back into the ground, not having been picked.</summary>
        public void Sink() { Chosen = null; sinks = Time.time; Destroy(gameObject, 1.2f); if (Body) Body.Shell.enabled = false; }

        void FixedUpdate()
        {
            float up = sinks >= 0 ? -2.2f * (Time.time - sinks) : -1.8f * Mathf.Pow(1f - Mathf.Clamp01((Time.time - born) / .7f), 3f);
            Body.Body.MovePosition(home + Vector3.up * (up + .5f));
        }

        void OnDestroy() { Chunk.WasSplit -= Split; if (glow) Destroy(glow.gameObject); }
    }

    /// <summary>A glowing lump some monsters leave behind. Walk near it and it comes to you.</summary>
    public sealed class Gland : MonoBehaviour
    {
        const float Worth = 9f, Life = 22f, Pull = 4.2f;
        Rigidbody body;
        float dies;
        static Mesh mesh;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() => mesh = null;

        public static void Drop(Vector3 at, int count)
        {
            if (!mesh)
            {
                var m = new MeshPaint();
                m.Solid(Hull.FromPoints(Shapes.Rock(Vector3.one * .15f, 12, 3), (n, p) => n.y > 0 ? Paint.Hex(0x9BFF6A, .9f) : Paint.Hex(0x3FD67A, .7f)), Vector3.zero, Quaternion.identity);
                mesh = m.Build("Gland");
            }
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("Gland") { layer = Layers.Scrap };
                go.transform.position = at + UnityEngine.Random.insideUnitSphere * .3f;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = Look.Toon;
                go.AddComponent<SphereCollider>().radius = .13f;
                var g = go.AddComponent<Gland>();
                g.body = go.AddComponent<Rigidbody>();
                g.body.mass = 2f;
                g.body.linearVelocity = UnityEngine.Random.insideUnitSphere * 3f + Vector3.up * 5f;
                g.dies = Time.time + Life;
            }
        }

        void FixedUpdate()
        {
            if (Time.time > dies || transform.position.y < -8f) { Destroy(gameObject); return; }
            float floor = Mathf.Max(Terra.At(transform.position), Terra.WaterLevel);
            if (transform.position.y < floor) body.AddForce(Vector3.up * 40f, ForceMode.Acceleration);
            var p = Player.Current;
            if (!p || !p.Alive || p.Health >= p.MaxHealth) return;
            var to = p.Position - transform.position;
            float d = to.magnitude;
            if (d < 1f)
            {
                p.Heal(Worth);
                Fx.Glow(p.Position + p.Aim, Paint.Hex(0x9BFF6A, 1f), 8);
                Sfx.Play(Sound.Heal, p.Position, .5f, 1.2f);
                Destroy(gameObject);
            }
            else if (d < Pull) body.linearVelocity = Vector3.Lerp(body.linearVelocity, to / d * 11f, .22f);
        }

        void Update() => transform.localScale = Vector3.one * (1f + .12f * Mathf.Sin(Time.time * 6f)) * Mathf.Clamp01((dies - Time.time) * .8f);
    }
}
