using UnityEngine;
using UnityEngine.InputSystem;

namespace SwampMonsters
{
    /// <summary>
    /// What the player is asking for. Presses are latched until <see cref="EndFrame"/>, and a script can fill this in
    /// instead of a person, which is how the automated playtest works.
    /// </summary>
    public sealed class Controls
    {
        public Vector2 Move, Look;
        public bool Sprint, Jump, Dash, Kick, Pause;
        public bool Fire, FireHeld, FireUp;
        /// <summary>The wire: its button going down, and being held. Tie throws the other end.</summary>
        public bool Cast, CastHeld, Tie;
        /// <summary>Be pulled to the hook at once and all the way, wherever you look.</summary>
        public bool Zip;
        /// <summary>Weapon asked for directly, or -1.</summary>
        public int Pick = -1;
        public int Cycle;
        public bool Scripted;

        readonly InputActionMap map = new("Swamp");
        readonly InputAction move, look, stick, sprint, jump, dash, kick, pause, fire, cast, tie, zip, one, two, wheel, next;

        public Controls()
        {
            move = map.AddAction("Move", InputActionType.Value);
            move.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s").With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            move.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow").With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            move.AddBinding("<Gamepad>/leftStick").WithProcessor("stickDeadzone(min=0.15)");
            look = map.AddAction("Look", InputActionType.PassThrough, "<Mouse>/delta");
            stick = map.AddAction("LookStick", InputActionType.Value, "<Gamepad>/rightStick", processors: "stickDeadzone(min=0.12)");
            sprint = Button("Sprint", "<Keyboard>/leftShift", "<Gamepad>/leftStickPress");
            sprint.AddBinding("<Gamepad>/leftShoulder");
            jump = Button("Jump", "<Keyboard>/space", "<Gamepad>/buttonSouth");
            dash = Button("Dash", "<Keyboard>/leftCtrl", "<Gamepad>/buttonEast");
            kick = Button("Kick", "<Keyboard>/f", "<Gamepad>/rightStickPress");
            pause = Button("Pause", "<Keyboard>/escape", "<Gamepad>/start");
            fire = Button("Fire", "<Mouse>/leftButton", "<Gamepad>/rightTrigger");
            cast = Button("Wire", "<Mouse>/rightButton", "<Gamepad>/leftTrigger");
            tie = Button("Tie", "<Keyboard>/e", "<Gamepad>/buttonWest");
            zip = Button("Zip", "<Keyboard>/r", "<Gamepad>/buttonNorth");
            zip.AddBinding("<Mouse>/middleButton");
            one = Button("One", "<Keyboard>/1", "<Gamepad>/dpad/left");
            two = Button("Two", "<Keyboard>/2", "<Gamepad>/dpad/up");
            next = Button("Next", "<Keyboard>/q", "<Gamepad>/rightShoulder");
            wheel = map.AddAction("Wheel", InputActionType.PassThrough, "<Mouse>/scroll/y");
        }

        InputAction Button(string name, string key, string pad)
        {
            var a = map.AddAction(name, InputActionType.Button, key);
            a.AddBinding(pad);
            return a;
        }

        public void Enable() => map.Enable();
        public void Disable() { map.Disable(); map.Dispose(); }

        /// <param name="sensitivity">Degrees per mouse count.</param>
        public void Read(float sensitivity)
        {
            if (Scripted) return;
            Move = Vector2.ClampMagnitude(move.ReadValue<Vector2>(), 1);
            Look = look.ReadValue<Vector2>() * sensitivity + stick.ReadValue<Vector2>() * (190f * Real.Delta);
            Sprint = sprint.IsPressed();
            FireHeld = fire.IsPressed();
            CastHeld = cast.IsPressed();
            Jump |= jump.WasPressedThisFrame();
            Dash |= dash.WasPressedThisFrame();
            Kick = kick.WasPressedThisFrame();
            Cast = cast.WasPressedThisFrame();
            Tie = tie.WasPressedThisFrame();
            Zip = zip.WasPressedThisFrame();
            Pause = pause.WasPressedThisFrame();
            Fire = fire.WasPressedThisFrame();
            FireUp = fire.WasReleasedThisFrame();
            Pick = one.WasPressedThisFrame() ? 0 : two.WasPressedThisFrame() ? 1 : -1;
            float w = wheel.ReadValue<float>();
            Cycle = next.WasPressedThisFrame() || w < -.1f ? 1 : w > .1f ? -1 : 0;
        }

        /// <summary>Presses last one frame, whoever made them.</summary>
        public void EndFrame()
        {
            Fire = FireUp = Kick = Cast = Tie = Zip = Pause = false;
            Pick = -1; Cycle = 0;
        }

        /// <summary>Drops everything, for when the game takes control away.</summary>
        public void Clear()
        {
            Move = Look = default;
            Sprint = Jump = Dash = Kick = Pause = Fire = FireHeld = FireUp = Cast = CastHeld = Tie = Zip = false;
            Pick = -1; Cycle = 0;
        }
    }
}
