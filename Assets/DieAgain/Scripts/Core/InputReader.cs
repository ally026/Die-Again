using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace DieAgain
{
    /// <summary>
    /// Reads keyboard or controller input. Works with either the new Input System package
    /// or the old Input Manager, whichever the project has active.
    /// Keyboard: A/D or arrows move, Space/W/Up jump, E interact, R restart chamber, Enter confirm.
    /// Gamepad: left stick / d-pad move, South jump, West interact, Start restart.
    /// </summary>
    public static class InputReader
    {
        public static float Horizontal
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                float x = 0f;
                var kb = Keyboard.current;
                if (kb != null)
                {
                    if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) x -= 1f;
                    if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x += 1f;
                }
                var gp = Gamepad.current;
                if (gp != null)
                {
                    float stick = gp.leftStick.x.ReadValue();
                    if (Mathf.Abs(stick) > 0.3f) x += Mathf.Sign(stick);
                    if (gp.dpad.left.isPressed) x -= 1f;
                    if (gp.dpad.right.isPressed) x += 1f;
                }
                return Mathf.Clamp(x, -1f, 1f);
#else
                return Mathf.Clamp(Input.GetAxisRaw("Horizontal"), -1f, 1f);
#endif
            }
        }

        public static bool JumpPressed
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                var kb = Keyboard.current;
                var gp = Gamepad.current;
                return (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame))
                    || (gp != null && gp.buttonSouth.wasPressedThisFrame);
#else
                return Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow)
                    || Input.GetKeyDown(KeyCode.JoystickButton0);
#endif
            }
        }

        public static bool JumpHeld
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                var kb = Keyboard.current;
                var gp = Gamepad.current;
                return (kb != null && (kb.spaceKey.isPressed || kb.wKey.isPressed || kb.upArrowKey.isPressed))
                    || (gp != null && gp.buttonSouth.isPressed);
#else
                return Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)
                    || Input.GetKey(KeyCode.JoystickButton0);
#endif
            }
        }

        public static bool InteractPressed
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                var kb = Keyboard.current;
                var gp = Gamepad.current;
                return (kb != null && kb.eKey.wasPressedThisFrame) || (gp != null && gp.buttonWest.wasPressedThisFrame);
#else
                return Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.JoystickButton2);
#endif
            }
        }

        public static bool RestartPressed
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                var kb = Keyboard.current;
                var gp = Gamepad.current;
                return (kb != null && kb.rKey.wasPressedThisFrame) || (gp != null && gp.startButton.wasPressedThisFrame);
#else
                return Input.GetKeyDown(KeyCode.R) || Input.GetKeyDown(KeyCode.JoystickButton7);
#endif
            }
        }

        public static bool ConfirmPressed
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                var kb = Keyboard.current;
                var gp = Gamepad.current;
                return (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                    || (gp != null && gp.buttonSouth.wasPressedThisFrame);
#else
                return Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space)
                    || Input.GetKeyDown(KeyCode.JoystickButton0);
#endif
            }
        }

        public static bool PausePressed
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                var kb = Keyboard.current;
                return kb != null && kb.pKey.wasPressedThisFrame;
#else
                return Input.GetKeyDown(KeyCode.P);
#endif
            }
        }

        /// <summary>Demo safety key: skips the current chamber.</summary>
        public static bool SkipPressed
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                var kb = Keyboard.current;
                return kb != null && kb.f2Key.wasPressedThisFrame;
#else
                return Input.GetKeyDown(KeyCode.F2);
#endif
            }
        }

        public static bool BackPressed
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                var kb = Keyboard.current;
                var gp = Gamepad.current;
                return (kb != null && kb.escapeKey.wasPressedThisFrame) || (gp != null && gp.selectButton.wasPressedThisFrame);
#else
                return Input.GetKeyDown(KeyCode.Escape);
#endif
            }
        }
    }
}
