using System.Collections.Generic;
using UnityEngine;

namespace SwampMonsters
{
    /// <summary>
    /// Decides when legs with a wire round them are tied. A wire under load chatters: tight one step and slack the next,
    /// touching now this leg and now that. So this goes by the last few moments, never by a single step.
    /// </summary>
    public sealed class Knot
    {
        // The pull is a low average because legs are light: each tug snatches them inward and leaves the wire slack for a moment.
        const float Memory = .15f, LeastPull = .08f, Needed = .25f;
        // Run most of the way round something first, and the first real pull does it.
        const float FullTurn = .8f, CinchPull = .015f, CinchTime = .05f, Forget = .6f;

        readonly List<(object Leg, float Age)> held = new();
        float strain, tied, turned;

        /// <summary>How many legs the wire has touched just now.</summary>
        public int Legs => held.Count;

        public void Touch(object leg)
        {
            for (int i = 0; i < held.Count; i++) if (ReferenceEquals(held[i].Leg, leg)) { held[i] = (leg, 0); return; }
            held.Add((leg, 0));
        }

        /// <summary>Call once a step, after the touches. Pull goes from 0 to 1. True while the legs are tied.</summary>
        /// <param name="turns">How far round the legs the wire goes.</param>
        public bool Step(float dt, float pull, int needed, float turns = 0)
        {
            strain += (pull - strain) * Mathf.Min(1, dt / Memory);
            turned = Mathf.Max(turns, turned - dt * Forget);
            bool cinched = turned >= FullTurn, holds = strain > (cinched ? CinchPull : LeastPull) && held.Count >= needed;
            tied = holds ? Mathf.Min(tied + dt, Needed) : Mathf.Max(0, tied - dt);
            for (int i = held.Count - 1; i >= 0; i--)
            {
                float age = held[i].Age + dt;
                if (age > Memory) held.RemoveAt(i); else held[i] = (held[i].Leg, age);
            }
            return holds && tied >= (cinched ? CinchTime : Needed);
        }

        public void Clear() { held.Clear(); strain = tied = turned = 0; }
    }
}
