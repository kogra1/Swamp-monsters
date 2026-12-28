using UnityEngine;

namespace SwampMonsters
{
    /// <summary>A joint between two chunks that can be handed over to a new half when one of them is cut.</summary>
    public sealed class Bond
    {
        public Chunk Child { get; private set; }
        public Chunk Parent { get; private set; }
        /// <summary>Where the joint sits, in each chunk's own space.</summary>
        public readonly Vector3 ChildAnchor, ParentAnchor;
        public ConfigurableJoint Joint { get; private set; }
        public bool Rigid { get; private set; }

        readonly float swing;
        Quaternion startLocal;
        float spring = -1, damper;

        /// <param name="swing">Degrees of movement each way. 0 welds the two together.</param>
        public Bond(Chunk child, Chunk parent, Vector3 at, float swing)
        {
            Child = child; Parent = parent; this.swing = swing; Rigid = swing <= 0;
            ChildAnchor = child.transform.InverseTransformPoint(at);
            ParentAnchor = parent.transform.InverseTransformPoint(at);
            child.Bonds.Add(this);
            parent.Bonds.Add(this);
            Make();
        }

        void Make()
        {
            var j = Child.gameObject.AddComponent<ConfigurableJoint>();
            j.autoConfigureConnectedAnchor = false;
            j.connectedBody = Parent.Body;
            j.anchor = ChildAnchor;
            j.connectedAnchor = ParentAnchor;
            j.axis = Vector3.right; j.secondaryAxis = Vector3.up;
            j.xMotion = j.yMotion = j.zMotion = ConfigurableJointMotion.Locked;
            j.rotationDriveMode = RotationDriveMode.Slerp;
            j.projectionMode = JointProjectionMode.PositionAndRotation;
            j.projectionDistance = .08f; j.projectionAngle = 20f;
            j.enablePreprocessing = false;
            Joint = j;
            startLocal = Quaternion.Inverse(Parent.transform.rotation) * Child.transform.rotation;
            Limit(swing);
        }

        public void Limit(float degrees)
        {
            if (!Joint) return;
            var m = degrees <= 0 ? ConfigurableJointMotion.Locked : degrees >= 170 ? ConfigurableJointMotion.Free : ConfigurableJointMotion.Limited;
            Joint.lowAngularXLimit = new SoftJointLimit { limit = -degrees };
            Joint.highAngularXLimit = new SoftJointLimit { limit = degrees };
            Joint.angularYLimit = Joint.angularZLimit = new SoftJointLimit { limit = degrees };
            Joint.angularXMotion = Joint.angularYMotion = Joint.angularZMotion = m;
        }

        /// <summary>Sets how firmly muscles hold the pose. Frequency in Hz; 0 lets it go limp.</summary>
        public void Muscle(float hertz, float damping = 1f)
        {
            float w = hertz * 2f * Mathf.PI, k = w * w, d = 2f * damping * w;
            if (!Joint || (Mathf.Approximately(k, spring) && Mathf.Approximately(d, damper))) return;
            spring = k; damper = d;
            // An acceleration drive behaves the same whatever the limb weighs, even after half of it has been cut off.
            Joint.slerpDrive = new JointDrive { positionSpring = k, positionDamper = d, maximumForce = float.MaxValue, useAcceleration = true };
        }

        /// <summary>Asks the muscle to turn the child to this world rotation, judged from where the parent should be.</summary>
        public void Aim(Quaternion child, Quaternion parent)
        {
            if (Joint) Joint.targetRotation = Quaternion.Inverse(Quaternion.Inverse(parent) * child) * startLocal;
        }

        public Chunk Other(Chunk c) => c == Child ? Parent : Child;
        public Vector3 AnchorOn(Chunk c) => c == Child ? ChildAnchor : ParentAnchor;

        /// <summary>After a cut: the end that was on <paramref name="from"/> now belongs to its other half, which has the same transform.</summary>
        public void MoveEnd(Chunk from, Chunk to)
        {
            from.Bonds.Remove(this);
            to.Bonds.Add(this);
            if (from == Parent) { Parent = to; if (Joint) Joint.connectedBody = to.Body; return; }
            Child = to;
            if (Joint) Object.Destroy(Joint);
            spring = -1;
            Make();
        }

        public void Break()
        {
            Child.Bonds.Remove(this);
            Parent.Bonds.Remove(this);
            if (Joint) Object.Destroy(Joint);
            Joint = null;
        }
    }
}
