using System;
using System.Collections.Generic;
using UnityEngine;

namespace SwampMonsters
{
    /// <summary>Physics layers. Used by number, so nothing has to be added to the project's layer list.</summary>
    public static class Layers
    {
        public const int World = 0, Player = 8, Monster = 9, Scrap = 10, ViewModel = 11;
        public const int WorldMask = 1 << World, MonsterMask = 1 << Monster, ScrapMask = 1 << Scrap;
        public const int Hittable = MonsterMask | ScrapMask;
        public const int Solid = WorldMask | MonsterMask | ScrapMask;

        static readonly List<(int, int)> changed = new();

        public static void Configure()
        {
            changed.Clear();
            Ignore(Player, Scrap);   // walking over giblets should not trip you
            for (int i = 0; i < 32; i++) Ignore(ViewModel, i);
        }

        /// <summary>Puts the project's own layer settings back, for whatever scene comes next.</summary>
        public static void Restore()
        {
            foreach (var (a, b) in changed) Physics.IgnoreLayerCollision(a, b, false);
            changed.Clear();
        }

        static void Ignore(int a, int b)
        {
            if (Physics.GetIgnoreLayerCollision(a, b)) return;
            Physics.IgnoreLayerCollision(a, b, true);
            changed.Add((a, b));
        }
    }

    /// <summary>The shape of the land, for anything that needs a height without a raycast.</summary>
    public static class Terra
    {
        public static Func<float, float, float> Height;
        /// <summary>Bends a wanted ground velocity around trees and pools. Set by the world; does nothing in an empty one.</summary>
        public static Func<Vector3, Vector3, float, Vector3> Steer;
        public static float WaterLevel;

        public static float At(Vector3 p) => Height(p.x, p.z);
        public static bool IsWet(Vector3 p) => At(p) < WaterLevel - .05f;

        public static Vector3 Normal(Vector3 p)
        {
            const float e = .6f;
            return new Vector3(Height(p.x - e, p.z) - Height(p.x + e, p.z), 2 * e, Height(p.x, p.z - e) - Height(p.x, p.z + e)).normalized;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset() { Height = (_, _) => 0f; Steer = (_, v, _) => v; WaterLevel = -1000f; }

        static Terra() => Reset();
    }

    /// <summary>What monsters hunt. The player, or a stand-in when testing.</summary>
    public interface IPrey
    {
        Vector3 Position { get; }
        Vector3 Velocity { get; }
        bool Alive { get; }
        void Hurt(float damage, Vector3 push, string by);
    }

    public static class Prey
    {
        public static IPrey Current;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() => Current = null;
    }

    public enum Source : byte { None, Hammer, Sword, Wire, Kick, Impact, Blast, Sulphur, Stake }

    /// <summary>Something striking something. Push is an impulse in N·s.</summary>
    public struct Blow
    {
        public Vector3 Point, Direction;
        public float Damage, Push;
        public Source By;
    }

    public static class Maths
    {
        public static Vector3 Flat(this Vector3 v) => new(v.x, 0, v.z);
        public static float FlatDistance(Vector3 a, Vector3 b) => Mathf.Sqrt((a.x - b.x) * (a.x - b.x) + (a.z - b.z) * (a.z - b.z));
        public static bool Finite(this Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);

        /// <summary>Framerate-independent smoothing. Higher rate is snappier.</summary>
        public static float Damp(float rate, float dt) => 1f - Mathf.Exp(-rate * dt);

        /// <summary>Launch velocity that lands on the target after the given time.</summary>
        public static Vector3 Lob(Vector3 from, Vector3 to, float time) => (to - from) / time - Physics.gravity * (time * .5f);

        /// <summary>
        /// Where the middle joint of a two-part limb goes so the tip reaches the target. The bend points toward the pole.
        /// Targets out of reach give a straight limb pointing at them.
        /// </summary>
        public static Vector3 Knee(Vector3 hip, Vector3 foot, Vector3 pole, float upper, float lower)
        {
            var dir = foot - hip;
            float dist = Mathf.Clamp(dir.magnitude, Mathf.Abs(upper - lower) + 1e-3f, upper + lower - 1e-3f);
            dir = dir.sqrMagnitude > 1e-8f ? dir.normalized : Vector3.down;
            float along = (upper * upper + dist * dist - lower * lower) / (2 * dist);
            float out2 = Mathf.Max(0, upper * upper - along * along);
            var bend = Vector3.ProjectOnPlane(pole, dir);
            if (bend.sqrMagnitude < 1e-6f) bend = Vector3.ProjectOnPlane(Vector3.forward + Vector3.right * .1f, dir);
            return hip + dir * along + bend.normalized * Mathf.Sqrt(out2);
        }

        /// <summary>The axis both halves of that limb turn about. Holding on to it keeps them from spinning round themselves as they swing past upright.</summary>
        public static Vector3 Hinge(Vector3 hip, Vector3 foot, Vector3 pole)
        {
            var dir = foot - hip;
            if (dir.sqrMagnitude < 1e-8f) dir = Vector3.down;
            var axis = Vector3.Cross(pole, dir);
            return axis.sqrMagnitude > 1e-6f * dir.sqrMagnitude ? axis : Vector3.Cross(Vector3.forward + Vector3.right * .1f, dir);
        }

        /// <summary>Orientation for half a limb modelled along its local -Y, with its hinge along local +X.</summary>
        public static Quaternion AlongLimb(Vector3 along, Vector3 hinge) => Quaternion.LookRotation(Vector3.Cross(along, hinge), -along);
    }
}
