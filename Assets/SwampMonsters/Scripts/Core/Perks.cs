using UnityEngine;

namespace SwampMonsters
{
    /// <summary>Everything a charm can change. Each run starts with a fresh set.</summary>
    public sealed class Perks
    {
        public static Perks Now { get; private set; } = new();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] public static void Reset() => Now = new Perks();

        // Hammer
        public float SweepForce = 1f, SlamRadius = 1f;
        public bool Aftershock;
        // Sword
        public float BladePower = 1f, BladeReach = 1f, FocusTime = 1f;
        // Guns, and spells
        public float GunPower = 1f, SpellPower = 1f, Reload = 1f;
        /// <summary>How many more lightning jumps to.</summary>
        public int Forks;
        // Against giants
        public float Momentum = 1f, Stun = 1f, Slip = 1f;
        /// <summary>How much a cut neck heals. It fills the tank as well.</summary>
        public float SecondWind;
        // Flying
        public float Reel = 1f, Thrust = 1f;
        // Wire
        public float WireForce = 1f, SawRate = 1f, WireHeat = 0f;
        public int Ties = 3;
        // Body
        public float Speed = 1f, DashRest = 1f, DamageTaken = 1f, Leech = 0f, GasTank = 1f;
        /// <summary>From how much further off teeth come to you.</summary>
        public float Magnet = 1f;
        /// <summary>Monsters that die by being thrown go off like a puffcap.</summary>
        public bool Volatile;
    }
}
