using UnityEngine;

namespace SwampMonsters
{
    /// <summary>
    /// The bottles on the player's hips. They throw you about in the air until they are empty, and fill up again while your
    /// feet are on something.
    /// </summary>
    public sealed class Gas
    {
        /// <summary>Seconds a full tank burns, and seconds on the ground to fill it.</summary>
        const float BurnTime = 1.8f, FillTime = 1.1f;
        /// <summary>What lighting it costs, as a share of the tank. Each burst starts with a kick.</summary>
        const float Burst = .1f;

        /// <summary>0 is empty, 1 is full.</summary>
        public float Left { get; private set; } = 1f;
        public bool Burning { get; private set; }
        /// <summary>True while it is asked for gas and has none.</summary>
        public bool Dry { get; private set; }

        bool ready;

        /// <summary>Call once a physics step.</summary>
        /// <param name="held">Whether the button is down. It is also the button for sprinting.</param>
        /// <param name="flying">Whether the wire is hauling the player along.</param>
        /// <returns>True on the step a burst begins.</returns>
        public bool Step(bool held, bool grounded, bool flying, float dt)
        {
            // Someone who jumps out of a sprint has the button down already and is not asking for gas. Pressing it in the air
            // is asking, and so is keeping it down on the wire.
            if (!held || (flying && !grounded)) ready = true;
            else if (grounded) ready = false;

            bool was = Burning;
            bool asked = held && ready && !grounded;
            Burning = asked && Left > 0;
            Dry = asked && Left <= 0;
            if (Burning) Left = Mathf.Max(0, Left - dt / (BurnTime * Perks.Now.GasTank) - (was ? 0 : Burst));
            else if (grounded) Left = Mathf.Min(1f, Left + dt / FillTime);
            return Burning && !was;
        }

        public void Fill() => Left = 1f;
    }
}
