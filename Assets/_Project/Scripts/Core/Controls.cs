using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace LastOrder
{
    public static class Controls
    {
        public const float StickLook = 1000f;

        static int trackedFrame = -1;
        static bool usingPad;

        static Keyboard Kb => Keyboard.current;
        static Mouse Ms => Mouse.current;
        static Gamepad Pad => Gamepad.current;

        public static bool HasInput => Kb != null || Pad != null;

        public static bool UsingGamepad
        {
            get
            {
                Track();
                return usingPad;
            }
        }

        static void Track()
        {
            if (trackedFrame == Time.frameCount) return;
            trackedFrame = Time.frameCount;
            var pad = Pad;
            if (pad != null && PadActive(pad)) usingPad = true;
            else if ((Kb != null && Kb.anyKey.wasPressedThisFrame) || (Ms != null && (Ms.delta.ReadValue().sqrMagnitude > 9f || Ms.leftButton.wasPressedThisFrame))) usingPad = false;
        }

        static bool PadActive(Gamepad pad)
        {
            if (pad.leftStick.ReadValue().sqrMagnitude > 0.2f || pad.rightStick.ReadValue().sqrMagnitude > 0.2f) return true;
            foreach (var control in pad.allControls)
                if (control is ButtonControl b && !b.synthetic && b.wasPressedThisFrame) return true;
            return false;
        }

        static bool Pressed(ButtonControl a, ButtonControl b = null, ButtonControl c = null) =>
            (a != null && a.wasPressedThisFrame) || (b != null && b.wasPressedThisFrame) || (c != null && c.wasPressedThisFrame);

        public static Vector2 Move
        {
            get
            {
                Vector2 input = Vector2.zero;
                var kb = Kb;
                if (kb != null)
                {
                    if (kb.wKey.isPressed) input.y += 1f;
                    if (kb.sKey.isPressed) input.y -= 1f;
                    if (kb.dKey.isPressed) input.x += 1f;
                    if (kb.aKey.isPressed) input.x -= 1f;
                }
                if (Pad != null) input += Pad.leftStick.ReadValue();
                return Vector2.ClampMagnitude(input, 1f);
            }
        }

        public static Vector2 Look
        {
            get
            {
                Vector2 delta = Ms != null ? Ms.delta.ReadValue() : Vector2.zero;
                if (Pad != null)
                {
                    Vector2 stick = Pad.rightStick.ReadValue();
                    stick *= stick.magnitude;
                    delta += new Vector2(stick.x, stick.y * 0.75f) * StickLook * Time.unscaledDeltaTime;
                }
                return delta;
            }
        }

        public static bool Run => (Kb != null && Kb.leftShiftKey.isPressed) || (Pad != null && (Pad.leftStickButton.isPressed || Pad.leftShoulder.isPressed));

        public static bool CrouchPressed => Pressed(Kb?.cKey, Pad?.rightStickButton);

        public static bool InteractPressed => Pressed(Kb?.eKey, Pad?.buttonSouth);

        public static bool ConfirmPressed =>
            Pressed(Kb?.eKey, Kb?.spaceKey, Kb?.enterKey) || Pressed(Ms?.leftButton, Pad?.buttonSouth);

        public static bool CaffeinePressed => Pressed(Kb?.qKey, Pad?.buttonNorth);

        public static bool FlashlightPressed => Pressed(Kb?.fKey, Pad?.buttonWest);

        public static bool TabletPressed => Pressed(Kb?.tabKey, Pad?.selectButton);

        public static bool JournalPressed => Pressed(Kb?.jKey, Pad?.dpad.up);

        public static bool PausePressed => Pressed(Kb?.escapeKey, Pad?.startButton);

        public static bool BackPressed => Pressed(Kb?.escapeKey, Pad?.buttonEast);

        public static bool PadBackPressed => Pad != null && Pad.buttonEast.wasPressedThisFrame;

        public static bool SkipPressed => Pressed(Kb?.escapeKey, Pad?.startButton, Pad?.buttonEast);

        public static bool LeftPressed => Pressed(Kb?.aKey, Kb?.leftArrowKey) || Pressed(Pad?.dpad.left, Pad?.leftShoulder);

        public static bool RightPressed => Pressed(Kb?.dKey, Kb?.rightArrowKey) || Pressed(Pad?.dpad.right, Pad?.rightShoulder);

        public static bool SubmitPressed => Pressed(Kb?.enterKey, Kb?.numpadEnterKey, Pad?.startButton);

        public static bool ErasePressed => Pressed(Kb?.backspaceKey, Pad?.buttonWest);

        public static int DigitPressed(int from, int to)
        {
            var kb = Kb;
            if (kb == null) return -1;
            for (int i = from; i <= to; i++)
                if (kb[DigitKey(i)].wasPressedThisFrame || kb[Key.Numpad0 + i].wasPressedThisFrame) return i;
            return -1;
        }

        public static Key DigitKey(int digit) => digit == 0 ? Key.Digit0 : Key.Digit1 + (digit - 1);

        public static string Hint(string key, string pad) => UsingGamepad ? pad : key;
    }
}
