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
        // Wire
        public float WireForce = 1f, SawRate = 1f, WireHeat = 0f;
        public int Ties = 3;
        // Body
        public float Speed = 1f, DashRest = 1f, DamageTaken = 1f, Leech = 0f, GasTank = 1f;
        /// <summary>Monsters that die by being thrown go off like a puffcap.</summary>
        public bool Volatile;
    }
}
