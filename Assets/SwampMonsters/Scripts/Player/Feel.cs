using UnityEngine;

namespace SwampMonsters
{
    /// <summary>Owns time and the camera's nerves: hit-stop, slow motion, shake and field-of-view kicks.</summary>
    public sealed class Feel : MonoBehaviour
    {
        static Feel it;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() => it = null;

        public static bool Paused;
        /// <summary>Speed of time while aiming a cut, 1 when not.</summary>
        public static float Focus = 1f;
        /// <summary>The player's own setting. 0 holds the camera still, .7 is as intended.</summary>
        public static float Shakiness = .7f;

        float stop, trauma, punch, slowUntil, slowTo = 1f, scale = 1f;

        public static Feel Ensure() => it ? it : it = new GameObject("Feel").AddComponent<Feel>();
        void Awake() { it = this; Paused = false; Focus = 1; }
        void OnDestroy() { if (it == this) it = null; Time.timeScale = 1; Paused = false; Focus = 1; }

        /// <summary>Freezes the world for a moment so a hit lands.</summary>
        public static void Stop(float seconds) { if (it) it.stop = Mathf.Max(it.stop, seconds); }
        public static void Slow(float to, float seconds) { if (it) { it.slowTo = to; it.slowUntil = Real.Time + seconds; } }
        public static void Shake(float amount) { if (it) it.trauma = Mathf.Clamp01(it.trauma + amount); }
        public static void Punch(float degrees) { if (it) it.punch += degrees; }

        /// <summary>Drops every effect at once.</summary>
        public static void Calm() { if (it) { it.stop = it.trauma = it.punch = 0; it.slowUntil = 0; it.scale = 1; Time.timeScale = 1; } }

        /// <summary>Shake that fades with distance from the camera.</summary>
        public static void ShakeAt(Vector3 at, float amount, float range)
        {
            var cam = Player.Current ? Player.Current.Eye.transform.position : Vector3.zero;
            Shake(amount * Mathf.Clamp01(1f - (at - cam).magnitude / range));
        }

        void Update()
        {
            float dt = Real.Delta;
            stop -= dt;
            trauma = Mathf.MoveTowards(trauma, 0, dt * 1.7f);
            punch = Mathf.Lerp(punch, 0, Maths.Damp(11f, dt));
            float want = Mathf.Min(Focus, Real.Time < slowUntil ? slowTo : 1f);
            scale = Mathf.MoveTowards(scale, want, dt * (want < scale ? 9f : 5f));
            Time.timeScale = Paused ? 0 : stop > 0 ? .02f : scale;
        }

        public static float FieldOfView => it ? it.punch : 0;

        public static void Offset(out Vector3 move, out Quaternion turn)
        {
            float k = it ? it.trauma * it.trauma * Shakiness / .7f : 0, t = Time.unscaledTime * 27f;
            float N(float s) => Mathf.PerlinNoise(s, t) * 2f - 1f;
            move = new Vector3(N(1), N(2), 0) * (.11f * k);
            turn = Quaternion.Euler(N(3) * 4.5f * k, N(4) * 3.5f * k, N(5) * 5f * k);
        }
    }
}
