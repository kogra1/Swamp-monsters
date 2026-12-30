using System;
using System.Collections.Generic;
using UnityEngine;

namespace SwampMonsters
{
    public enum Branch : byte { Hammer, Sword, Wire, Body, Shot, Weapon }

    /// <summary>One upgrade on offer with a new level.</summary>
    public sealed class Charm
    {
        public string Name, Line;
        public Branch Branch;
        public int Most = 2;
        public Action<Player> Take;
        /// <summary>The one place it is on offer in. Null is everywhere.</summary>
        public Level? Only;
        /// <summary>What it does something for. It is only on offer to somebody who carries one of these. Null is for everybody.</summary>
        public Tool[] For;
        /// <summary>For a card that is a weapon, or one of the two to put down for it: which.</summary>
        public Tool? Shows;
        static readonly Tool[] Swung = { Tool.Hammer, Tool.Mace }, Slams = { Tool.Hammer }, Sharp = { Tool.Sword, Tool.Katana, Tool.Knives }, Slow = { Tool.Sword }, Loaded = { Tool.Revolver, Tool.Shotgun }, Magic = { Tool.Scepter }, Fills = { Tool.Revolver, Tool.Shotgun, Tool.Scepter };

        public static readonly Color32[] Colors = { Paint.Hex(0xFF7A2E), Paint.Hex(0x5CE0C8), Paint.Hex(0xFFD23A), Paint.Hex(0xFF6FA8), Paint.Hex(0x9FC8FF), Paint.Hex(0xFFF6D8) };

        public static readonly Charm[] All =
        {
            new() { Name = "HOME RUN", For = Swung, Only = Level.Swamp, Line = "SWEEPS LAUNCH 35% HARDER", Branch = Branch.Hammer, Most = 3, Take = _ => Perks.Now.SweepForce *= 1.35f },
            new() { Name = "WIDE LOAD", For = Swung, Line = "SLAMS AND SPINS REACH FURTHER", Branch = Branch.Hammer, Take = _ => Perks.Now.SlamRadius *= 1.3f },
            new() { Name = "AFTERSHOCK", For = Slams, Line = "EVERY SLAM HITS THE GROUND TWICE", Branch = Branch.Hammer, Most = 1, Take = _ => Perks.Now.Aftershock = true },
            new() { Name = "SPLITTER", For = Sharp, Line = "CUT THROUGH 50% MORE", Branch = Branch.Sword, Most = 3, Take = _ => Perks.Now.BladePower *= 1.5f },
            new() { Name = "LONG TOOTH", For = Sharp, Line = "THE BLADE REACHES 25% FURTHER", Branch = Branch.Sword, Take = _ => Perks.Now.BladeReach *= 1.25f },
            new() { Name = "STEADY HAND", For = Slow, Line = "SLOW TIME LASTS TWICE AS LONG", Branch = Branch.Sword, Most = 1, Take = _ => Perks.Now.FocusTime *= 2f },
            new() { Name = "HOT WIRE", Only = Level.Swamp, Line = "WHATEVER THE WIRE HOLDS, IT BURNS", Branch = Branch.Wire, Take = _ => Perks.Now.WireHeat += 7f },
            new() { Name = "STRONG ARM", Only = Level.Swamp, Line = "THE WIRE PULLS 45% HARDER", Branch = Branch.Wire, Take = _ => Perks.Now.WireForce *= 1.45f },
            new() { Name = "CHEESE CUTTER", Only = Level.Swamp, Line = "A TIGHT WIRE SAWS TWICE AS FAST", Branch = Branch.Wire, Take = _ => Perks.Now.SawRate *= 2f },
            new() { Name = "SPARE SPOOLS", Only = Level.Swamp, Line = "TWO MORE WIRES TIED AT ONCE", Branch = Branch.Wire, Most = 1, Take = _ => Perks.Now.Ties += 2 },
            new() { Name = "SWAMP HEART", Line = "30 MORE HEALTH, AND ALL OF IT BACK", Branch = Branch.Body, Take = p => { p.MaxHealth += 30; p.Heal(999); } },
            new() { Name = "QUICK MUD", Line = "RUN FASTER, DASH TWICE AS OFTEN", Branch = Branch.Body, Most = 1, Take = _ => { Perks.Now.Speed *= 1.14f; Perks.Now.DashRest *= .5f; } },
            new() { Name = "BIG TANK", Line = "GAS LASTS 50% LONGER", Branch = Branch.Body, Take = _ => Perks.Now.GasTank *= 1.5f },
            new() { Name = "THICK HIDE", Line = "TAKE A QUARTER LESS DAMAGE", Branch = Branch.Body, Take = _ => Perks.Now.DamageTaken *= .75f },
            new() { Name = "SWEET TOOTH", Line = "TEETH COME TO YOU FROM TWICE AS FAR", Branch = Branch.Body, Take = _ => Perks.Now.Magnet *= 2f },
            new() { Name = "LEECH", Line = "EVERY CUT HEALS YOU A LITTLE", Branch = Branch.Body, Take = _ => Perks.Now.Leech += 2.5f },
            new() { Name = "VOLATILE", Only = Level.Swamp, Line = "MONSTERS KILLED BY A FALL EXPLODE", Branch = Branch.Hammer, Most = 1, Take = _ => Perks.Now.Volatile = true },
            new() { Name = "HOT LEAD", For = Loaded, Line = "BULLETS HURT 35% MORE", Branch = Branch.Shot, Most = 3, Take = _ => Perks.Now.GunPower *= 1.35f },
            new() { Name = "QUICK HANDS", For = Fills, Line = "LOADS AND RECHARGES 40% FASTER", Branch = Branch.Shot, Take = _ => Perks.Now.Reload *= 1.4f },
            new() { Name = "OLD WORDS", For = Magic, Line = "SPELLS HURT 35% MORE", Branch = Branch.Shot, Most = 3, Take = _ => Perks.Now.SpellPower *= 1.35f },
            new() { Name = "FORKED", For = Magic, Line = "LIGHTNING JUMPS TO TWO MORE", Branch = Branch.Shot, Take = _ => Perks.Now.Forks += 2 },
            // Giants are not for throwing or tying up. These are for getting at them, and away from them.
            new() { Name = "KNOCKOUT", For = Swung, Only = Level.Titans, Line = "GIANTS GO DOWN AFTER FEWER BLOWS", Branch = Branch.Hammer, Take = _ => Perks.Now.Stun *= 1.5f },
            new() { Name = "RUN-UP", Only = Level.Titans, Line = "SPEED CUTS AND HITS 50% DEEPER", Branch = Branch.Sword, Take = _ => Perks.Now.Momentum *= 1.5f },
            new() { Name = "FAST WINCH", Only = Level.Titans, Line = "THE LINE HAULS AND YANKS YOU 25% FASTER", Branch = Branch.Wire, Take = _ => Perks.Now.Reel *= 1.25f },
            new() { Name = "BIG JETS", Only = Level.Titans, Line = "GAS PUSHES 30% HARDER", Branch = Branch.Wire, Take = _ => Perks.Now.Thrust *= 1.3f },
            new() { Name = "GREASED", Only = Level.Titans, Line = "WRIGGLE OUT OF A FIST TWICE AS FAST", Branch = Branch.Body, Most = 1, Take = _ => Perks.Now.Slip *= 2f },
            new() { Name = "SECOND WIND", Only = Level.Titans, Line = "A CUT NECK HEALS YOU AND FILLS THE TANK", Branch = Branch.Body, Take = _ => Perks.Now.SecondWind += 12f },
        };

        /// <summary>A card for every weapon there is. Taking one is up to the game, because something has to be put down for it.</summary>
        public static readonly Charm[] Weapons =
        {
            Weapon(Tool.Hammer, "HAMMER", "SENDS THEM FLYING. HOLD TO SLAM THE GROUND"),
            Weapon(Tool.Sword, "SWORD", "CUTS LIMBS OFF. HOLD TO SLOW TIME AND AIM"),
            Weapon(Tool.Katana, "KATANA", "VERY FAST CUTS. HOLD TO DASH THROUGH THEM"),
            Weapon(Tool.Mace, "MACE", "BREAKS ARMOUR. HOLD TO SPIN ALL ROUND"),
            Weapon(Tool.Knives, "KNIVES", "QUICK STABS. HOLD TO THROW, THEY COME BACK"),
            Weapon(Tool.Revolver, "REVOLVER", "SIX TRUE SHOTS. HOLD TO FIRE THEM ALL"),
            Weapon(Tool.Shotgun, "SHOTGUN", "ALL OF IT UP CLOSE. HOLD FOR BOTH BARRELS"),
            Weapon(Tool.Scepter, "SCEPTER", "BALLS OF FIRE. HOLD FOR LIGHTNING THAT JUMPS"),
        };
        static Charm Weapon(Tool it, string name, string line) => new() { Name = name, Line = line, Branch = Branch.Weapon, Shows = it, Most = 1 };

        /// <summary>One of the weapons that are not being carried.</summary>
        public static Charm Arm(System.Random rng, IReadOnlyList<Tool> carried)
        {
            var pool = new List<Charm>();
            foreach (var c in Weapons) if (!Has(carried, c.Shows.Value)) pool.Add(c);
            return pool[rng.Next(pool.Count)];
        }

        static bool Has(IReadOnlyList<Tool> carried, Tool it) { foreach (var t in carried) if (t == it) return true; return false; }
        /// <summary>Whether it is any use to somebody with these. Without a list, everything is.</summary>
        bool Suits(IReadOnlyList<Tool> carried) => carried == null || For == null || Array.Exists(For, t => Has(carried, t));

        /// <summary>Three different ones, from different branches where possible, leaving out any already taken as often as allowed and any that are no use here or with what is being carried.</summary>
        public static List<Charm> Draw(System.Random rng, IReadOnlyDictionary<Charm, int> taken, int count = 3, Level level = Level.Swamp, IReadOnlyList<Tool> carried = null)
        {
            var pool = new List<Charm>();
            foreach (var c in All) if ((c.Only ?? level) == level && c.Suits(carried) && (!taken.TryGetValue(c, out int n) || n < c.Most)) pool.Add(c);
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
