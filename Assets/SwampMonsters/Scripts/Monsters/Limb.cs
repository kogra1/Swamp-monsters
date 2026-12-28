using UnityEngine;

namespace SwampMonsters
{
    /// <summary>
    /// Two chunks and two joints that reach for a point: a leg, a neck or an arm. The chunks are modelled hanging along
    /// local -Y, with the joint at their origin.
    /// </summary>
    public sealed class Limb
    {
        public readonly Chunk Upper, Lower;
        public readonly Bond Root, Mid;
        /// <summary>Where it joins the body, in the body's space.</summary>
        public readonly Vector3 Socket;
        public readonly float UpperLength;
        public float LowerLength { get; private set; }

        readonly Chunk body;
        readonly float fullLower, usable;
        float lastVolume;

        public Limb(Chunk body, Vector3 socket, Chunk upper, Chunk lower, float upperLength, float lowerLength, float usable = .7f)
        {
            this.body = body; Socket = socket; Upper = upper; Lower = lower; this.usable = usable;
            UpperLength = upperLength; LowerLength = fullLower = lowerLength;
            Root = upper.BondTo(body, body.transform.TransformPoint(socket), 175f);
            Mid = lower.BondTo(upper, lower.transform.position, 175f);
            lastVolume = lower.Poly.Volume;
        }

        /// <summary>Pose for the two halves, given where the tip should go. Used before the chunks exist.</summary>
        public static void Pose(Vector3 socket, Vector3 tip, Vector3 pole, float l1, float l2, out Vector3 knee, out Quaternion upper, out Quaternion lower)
        {
            knee = Maths.Knee(socket, tip, pole, l1, l2);
            var hinge = Maths.Hinge(socket, tip, pole);
            upper = Maths.AlongLimb(knee - socket, hinge);
            lower = Maths.AlongLimb(tip - knee, hinge);
        }

        public bool HasUpper => Upper && Upper.Owner && Root.Joint;

        /// <summary>Both halves attached, and at most the end trimmed off.</summary>
        public bool Whole
        {
            get
            {
                if (!HasUpper || !Lower || !Lower.Owner || !Mid.Joint) return false;
                if (!Mathf.Approximately(Lower.Poly.Volume, lastVolume))
                {
                    lastVolume = Lower.Poly.Volume;
                    LowerLength = Mathf.Max(.01f, -Lower.Poly.Bounds.min.y);
                }
                return LowerLength >= fullLower * usable;
            }
        }

        public Vector3 SocketWorld => body.transform.TransformPoint(Socket);
        public Vector3 Tip => Lower.transform.TransformPoint(0, -LowerLength, 0);
        public float Reach => UpperLength + LowerLength;

        /// <summary>Tells the muscles to bring the tip to a world point.</summary>
        public void Stretch(Vector3 tip, Vector3 pole, float hertz)
        {
            var socket = SocketWorld;
            Pose(socket, tip, pole, UpperLength, LowerLength, out _, out var upper, out var lower);
            Root.Muscle(hertz);
            Root.Aim(upper, body.transform.rotation);
            if (!Mid.Joint) return;
            Mid.Muscle(hertz);
            Mid.Aim(lower, upper);
        }

        /// <summary>
        /// Pulls the tip straight at its goal with an outside force. Joints alone cannot swing a two-part limb briskly, or
        /// hold up a head on the end of it: each one only allows for the weight of the piece next to it, and the recoil spins
        /// the body. The force is capped, so something stronger, such as a tight wire, can still hold the limb back.
        /// </summary>
        /// <returns>False if the cap was hit.</returns>
        public bool Haul(Vector3 goal, Vector3 goalVelocity, float hertz, float maxAccel)
        {
            var tip = Tip;
            float w = hertz * 2f * Mathf.PI;
            var a = (goal - tip) * (w * w) + (goalVelocity - Lower.Body.GetPointVelocity(tip)) * (2f * w);
            bool free = a.sqrMagnitude < maxAccel * maxAccel;
            if (!free) a = a.normalized * maxAccel;
            Lower.Body.AddForceAtPosition(a * (Lower.Body.mass * .45f + Upper.Body.mass * .15f + Hanging(Lower)), tip);
            return free;
        }

        /// <summary>What everything beyond a part weighs, such as a head and its beak.</summary>
        static float Hanging(Chunk from)
        {
            float sum = 0;
            foreach (var b in from.Bonds) if (b.Parent == from) sum += b.Child.Body.mass + Hanging(b.Child);
            return sum;
        }

        public void Relax(float hertz = .3f)
        {
            if (Root.Joint) Root.Muscle(hertz);
            if (Mid.Joint) Mid.Muscle(hertz);
        }
    }
}
