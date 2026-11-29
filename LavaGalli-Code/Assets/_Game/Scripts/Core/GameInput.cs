using UnityEngine;
using UnityEngine.InputSystem;

namespace LavaGalli
{
    /// <summary>
    /// Thin wrapper over the new Input System so gameplay code never touches devices directly.
    /// Keyboard + mouse and gamepad are both supported.
    /// </summary>
    public static class GameInput
    {
        public static float MouseSensitivity = 0.12f;   // degrees per pixel
        public static float PadLookSpeed = 180f;        // degrees per second at full stick

        public static Vector2 Move
        {
            get
            {
                Vector2 v = Vector2.zero;
                var k = Keyboard.current;
                if (k != null)
                {
                    if (k.wKey.isPressed || k.upArrowKey.isPressed) v.y += 1f;
                    if (k.sKey.isPressed || k.downArrowKey.isPressed) v.y -= 1f;
                    if (k.dKey.isPressed || k.rightArrowKey.isPressed) v.x += 1f;
                    if (k.aKey.isPressed || k.leftArrowKey.isPressed) v.x -= 1f;
                }
                var g = Gamepad.current;
                if (g != null) v += g.leftStick.ReadValue();
                return Vector2.ClampMagnitude(v, 1f);
            }
        }

        public static Vector2 Look
        {
            get
            {
                Vector2 v = Vector2.zero;
                var m = Mouse.current;
                if (m != null) v += m.delta.ReadValue() * MouseSensitivity;
                var g = Gamepad.current;
                if (g != null) v += g.rightStick.ReadValue() * PadLookSpeed * Time.unscaledDeltaTime;
                return v;
            }
        }

        public static bool JumpPressed =>
            (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame);

        public static bool JumpHeld =>
            (Keyboard.current != null && Keyboard.current.spaceKey.isPressed) ||
            (Gamepad.current != null && Gamepad.current.buttonSouth.isPressed);

        public static bool PausePressed =>
            (Keyboard.current != null && (Keyboard.current.escapeKey.wasPressedThisFrame || Keyboard.current.pKey.wasPressedThisFrame)) ||
            (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);

        public static bool RestartPressed =>
            Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame;
    }
}
