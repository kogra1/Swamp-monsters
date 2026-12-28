using UnityEngine;

namespace SwampMonsters
{
    /// <summary>A place where the wire touches a body. Pull is the sum of unit vectors toward the neighbouring bits of wire.</summary>
    public struct PulleyPoint
    {
        public int Body;
        public Vector3 Point, Pull;
    }

    public struct PulleyBody
    {
        public Vector3 Com, Velocity, AngularVelocity;
        public float InvMass;
        /// <summary>Inverse principal moments, in the frame given by Rotation.</summary>
        public Vector3 InvInertia;
        public Quaternion Rotation;
        /// <summary>Filled in by Solve: the impulse to give this body.</summary>
        public Vector3 Impulse, AngularImpulse;
    }

    /// <summary>
    /// Treats the whole wire as one constraint: "the path may not get longer than the wire". One impulse, shared out along
    /// the path, satisfies it for every body the wire touches at once. That keeps a tight wire stiff without the
    /// springiness or blow-ups that come from simulating tension segment by segment.
    /// </summary>
    public static class Pulley
    {
        /// <summary>Share of any overstretch taken back per step.</summary>
        const float Correction = .18f;

        /// <param name="stretch">Path length minus wire length. Negative means slack, and nothing happens.</param>
        /// <param name="reelSpeed">How fast the wire is being wound in, m/s.</param>
        /// <returns>The tension in newtons.</returns>
        public static float Solve(PulleyBody[] bodies, int bodyCount, PulleyPoint[] points, int pointCount, float stretch, float reelSpeed, float dt, float maxTension)
        {
            for (int i = 0; i < bodyCount; i++) bodies[i].Impulse = bodies[i].AngularImpulse = Vector3.zero;
            if (stretch < 0) return 0f;

            for (int i = 0; i < pointCount; i++)
            {
                ref var b = ref bodies[points[i].Body];
                b.Impulse += points[i].Pull;
                b.AngularImpulse += Vector3.Cross(points[i].Point - b.Com, points[i].Pull);
            }

            float lengthening = 0, yield = 0;
            for (int i = 0; i < bodyCount; i++)
            {
                ref var b = ref bodies[i];
                lengthening -= Vector3.Dot(b.Impulse, b.Velocity) + Vector3.Dot(b.AngularImpulse, b.AngularVelocity);
                yield += b.Impulse.sqrMagnitude * b.InvMass + Vector3.Dot(b.AngularImpulse, Spin(b, b.AngularImpulse));
            }
            if (yield < 1e-9f) return 0f;

            float impulse = Mathf.Clamp((lengthening + reelSpeed + stretch * Correction / dt) / yield, 0f, maxTension * dt);
            for (int i = 0; i < bodyCount; i++)
            {
                bodies[i].Impulse *= impulse;
                bodies[i].AngularImpulse *= impulse;
            }
            return impulse / dt;
        }

        public static void Apply(PulleyBody[] bodies, int bodyCount)
        {
            for (int i = 0; i < bodyCount; i++)
            {
                bodies[i].Velocity += bodies[i].Impulse * bodies[i].InvMass;
                bodies[i].AngularVelocity += Spin(bodies[i], bodies[i].AngularImpulse);
            }
        }

        static Vector3 Spin(in PulleyBody b, Vector3 torque) => b.Rotation * Vector3.Scale(b.InvInertia, Quaternion.Inverse(b.Rotation) * torque);
    }
}
