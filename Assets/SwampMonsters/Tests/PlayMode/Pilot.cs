using UnityEngine;

namespace SwampMonsters.Tests
{
    /// <summary>
    /// Gets about on the wire the way a person does: look for something high up ahead, turn to it, hook it, hang on until the
    /// swing is spent, and look for the next. It turns no faster than a wrist does and presses the same buttons.
    /// </summary>
    public sealed class Pilot
    {
        const float Turn = 400f, Think = .12f;
        readonly Player me;
        /// <summary>Which way it is looking.</summary>
        public float Yaw, Pitch;
        float nextThought, held;
        Vector3 goal;
        bool chosen;

        public Pilot(Player me, float yaw) { this.me = me; Yaw = yaw; }

        /// <summary>Call before every frame, with where to go.</summary>
        public void Step(Vector3 to, float dt)
        {
            var c = me.Controls;
            Vector3 eye = me.Eye.transform.position, way = (to - me.Position).Flat().normalized, v = me.Velocity;
            var line = me.Arsenal.Line;
            c.Move = Vector2.up;
            // Gas for getting going, and for not coming down.
            c.Sprint = me.Grounded || (me.Gas.Left > .05f && (v.magnitude < 15f || (v.y < -7f && me.Position.y - Terra.At(me.Position) < 7f)));
            if (line && line.Hauling)
            {
                held += dt;
                var d = line.Bend - me.Position;
                bool past = Vector3.Dot(d.Flat(), way) < 2f || d.magnitude < 5f, spent = held > .5f && v.y > 6f && Vector3.Angle(d, v) > 55f;
                c.CastHeld = !(past || spent);
                chosen = false;
                Look(way + Vector3.up * .3f, dt);
                return;
            }
            held = 0;
            if (line) { Look(goal - eye, dt); return; }                      // the hook is on its way
            if (Time.time > nextThought || !chosen) { nextThought = Time.time + Think; chosen = Choose(eye, way, out goal); }
            c.CastHeld = false;
            if (!chosen) { Look(way + Vector3.up * .4f, dt); if (me.Grounded) c.Jump = true; return; }
            Look(goal - eye, dt);
            var drum = me.Arsenal.Drum;
            if (drum.Ready && !drum.Quarry && (drum.Goal - goal).magnitude < 3f) c.Cast = c.CastHeld = true;
        }

        void Look(Vector3 d, float dt)
        {
            Yaw = Mathf.MoveTowardsAngle(Yaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, Turn * dt);
            Pitch = Mathf.MoveTowards(Pitch, Mathf.Clamp(-Mathf.Atan2(d.y, d.Flat().magnitude) * Mathf.Rad2Deg, -80, 80), Turn * dt);
            me.Face(Yaw, Pitch);
        }

        // High enough to swing from, on the way, neither at arm's length nor at the end of the wire, and with nothing in between.
        static bool Choose(Vector3 eye, Vector3 way, out Vector3 at)
        {
            at = default;
            float best = 0, ahead = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
            for (int y = -5; y <= 5; y++)
                for (int up = 1; up <= 6; up++)
                {
                    var dir = Quaternion.Euler(-up * 10f, ahead + y * 11f, 0) * Vector3.forward;
                    if (!Physics.Raycast(eye + dir * Wire.Brush, dir, out var hit, Wire.MaxLength - 3f - Wire.Brush, Layers.WorldMask | Layers.LeavesMask, QueryTriggerInteraction.Ignore)) continue;
                    var d = hit.point - eye;
                    if (d.magnitude < 9f || d.y < 3.5f || Physics.SphereCast(eye, .5f, dir, out _, d.magnitude * .7f, Layers.WorldMask, QueryTriggerInteraction.Ignore)) continue;
                    float score = Vector3.Dot(d.Flat().normalized, way) * 2f + Mathf.Min(d.y, 12f) * .08f - Mathf.Abs(d.magnitude - 19f) * .04f;
                    if (score > best) { best = score; at = hit.point; }
                }
            return best > 0;
        }
    }
}
