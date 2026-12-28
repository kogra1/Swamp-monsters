using UnityEngine;

namespace SwampMonsters
{
    /// <summary>
    /// The wire. First throw hooks something, second throw ties it to something else. The line stays on the drum when you
    /// change weapons, so you can walk round a monster's legs, reel it off its feet and still have the sword in hand.
    /// </summary>
    public sealed class Caster : Weapon
    {
        public override string Title => "WIRE";
        public override Pose Rest => Motion.Grip(new Vector3(.36f, -.34f, .62f), new Vector3(-.12f, .95f, .2f), new Vector3(-.1f, -.2f, 1));
        protected override Transform Build(Transform rig) { bare = Models.EmptyHand(rig); return Models.HeldHook(rig); }

        static readonly Pose Back = Motion.Grip(new Vector3(.46f, -.08f, .36f), new Vector3(.25f, .8f, -.5f), new Vector3(0, .5f, .85f));
        static readonly Pose Cast = Motion.Grip(new Vector3(.12f, -.12f, .82f), new Vector3(-.1f, .25f, .96f), new Vector3(0, -.95f, .25f));

        Transform bare;
        float queued = -9;

        /// <summary>False while the hook this hand would hold is out in the world.</summary>
        bool HookInHand => !Arms.Line || Arms.Line.Tail.Hold == Wire.Hold.Hand;

        public override void Tick(Controls c, float dt)
        {
            if (c.Fire) queued = Time.time;
            if (Busy || Time.time - queued > .25f) return;
            var line = Arms.Line;
            if (line && (!line.Latched || line.Tail.Hold != Wire.Hold.Hand)) return;     // still in the air
            queued = -9;
            Sfx.Play(Sound.Whoosh, Me.Position, .7f, 1.25f);
            Motion.Start().To(Back, .07f, Ease.Out).To(Cast, .06f, Ease.In, Loose).To(Cast, .1f).To(Rest, .22f);
        }

        void Loose()
        {
            Vector3 eye = Me.Eye.transform.position, aim = Me.Aim;
            var from = eye + aim * .55f + Me.Eye.transform.right * .1f - Me.Eye.transform.up * .05f;
            // Start short of anything the player is pressed up against.
            if (Physics.Linecast(eye, from, Layers.Solid, QueryTriggerInteraction.Ignore)) from = eye;
            var goal = Physics.Raycast(eye, aim, out var hit, Wire.MaxLength, Layers.Solid, QueryTriggerInteraction.Ignore) ? hit.point : eye + aim * Wire.MaxLength;
            // Aim a touch high so it lands where the crosshair is.
            float flight = (goal - from).magnitude / Wire.ThrowSpeed;
            var way = (goal - from + Vector3.up * (.5f * -Physics.gravity.y * Wire.HookWeight * flight * flight)).normalized;
            if (Arms.Line) Arms.Line.ThrowTail(from, way);
            else Arms.Line = Wire.Throw(from, way, Me.Body, Arms.Hand);
            Feel.Punch(2f);
        }

        public override void Cancel() => queued = -9;

        /// <summary>Shows the hook only while there is one in hand.</summary>
        public void Dress(bool shown)
        {
            bool hook = HookInHand && !(Busy && Arms.Line == null && Motion.Now.position.z > .75f);
            Model.gameObject.SetActive(shown && hook);
            bare.gameObject.SetActive(shown && !hook);
            bare.SetLocalPositionAndRotation(Model.localPosition, Model.localRotation);
        }
    }
}
