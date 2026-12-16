using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Toypocalypse.Player
{
    /// <summary>Reads the "Player" action map of the controls asset for the local player.</summary>
    public sealed class PlayerInputReader
    {
        private const float StickDeadZone = 0.3f;

        private readonly InputAction move;
        private readonly InputAction aimPointer;
        private readonly InputAction aimStick;
        private readonly InputAction toggleAutoAim;
        private readonly InputAction toggleAutoWalk;
        private readonly InputAction ability1;
        private readonly InputAction ultimate;

        public PlayerInputReader(InputActionAsset controls)
        {
            if (controls == null)
            {
                throw new ArgumentNullException(nameof(controls));
            }

            InputActionMap map = controls.FindActionMap("Player", true);
            move = map.FindAction("Move", true);
            aimPointer = map.FindAction("AimPointer", true);
            aimStick = map.FindAction("AimStick", true);
            toggleAutoAim = map.FindAction("ToggleAutoAim", true);
            toggleAutoWalk = map.FindAction("ToggleAutoWalk", true);
            ability1 = map.FindAction("Ability1", true);
            ultimate = map.FindAction("Ultimate", true);
        }

        public Vector2 Move => Vector2.ClampMagnitude(move.ReadValue<Vector2>(), 1f);

        public bool AutoAimToggled => toggleAutoAim.WasPressedThisFrame();

        public bool AutoWalkToggled => toggleAutoWalk.WasPressedThisFrame();

        public bool Ability1Pressed => ability1.WasPressedThisFrame();

        public bool UltimatePressed => ultimate.WasPressedThisFrame();

        /// <summary>Stick aim if the stick is pushed, otherwise the pointer position on screen.</summary>
        public bool TryGetStickAim(out Vector2 direction)
        {
            direction = aimStick.ReadValue<Vector2>();
            return direction.sqrMagnitude >= StickDeadZone * StickDeadZone;
        }

        public bool TryGetPointer(out Vector2 screenPosition)
        {
            screenPosition = aimPointer.ReadValue<Vector2>();
            return aimPointer.activeControl != null || Mouse.current != null;
        }
    }
}
