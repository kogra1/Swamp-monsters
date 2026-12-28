using System;
using UnityEngine;

namespace SwampMonsters
{
    /// <summary>Clever kills and cuts get called out by name. The game decides what they are worth.</summary>
    public static class Tricks
    {
        public static event Action<string, int> Called;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() => Called = null;
        public static void Call(string name, int points) => Called?.Invoke(name, points);
    }

    /// <summary>Time that slow motion does not touch. Follows the capture rate when a test or recording sets one.</summary>
    public static class Real
    {
        public static float Delta => UnityEngine.Time.captureDeltaTime > 0 ? UnityEngine.Time.captureDeltaTime : Mathf.Min(.1f, UnityEngine.Time.unscaledDeltaTime);
        static float now; static int frame = -1;
        /// <summary>Seconds, counting only real time.</summary>
        public static float Time
        {
            get
            {
                if (frame != UnityEngine.Time.frameCount) { frame = UnityEngine.Time.frameCount; now += Delta; }
                return now;
            }
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() { now = 0; frame = -1; }
    }
}
