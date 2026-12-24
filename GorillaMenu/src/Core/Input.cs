// Keyboard and mouse. Uses Unity's Input System, which the game ships with.
using UnityEngine;
using UnityEngine.InputSystem;

namespace GorillaMenu
{
    public static class Desk
    {
        public static readonly CodeEntry Code = new CodeEntry();
        public static bool Typing => Code.Active;

        static bool Ok => Keyboard.current != null && !Typing;
        public static bool Down(Key k) => Ok && Keyboard.current[k].wasPressedThisFrame;
        public static bool Held(Key k) => Ok && Keyboard.current[k].isPressed;
        static int Axis(Key plus, Key minus) => (Held(plus) ? 1 : 0) - (Held(minus) ? 1 : 0);

        /// WASD relative to where you look, Space up, Left Ctrl down.
        public static Vector3 Move(Transform view)
        {
            var forward = Vector3.ProjectOnPlane(view.forward, Vector3.up).normalized;
            var v = forward * Axis(Key.W, Key.S) + view.right * Axis(Key.D, Key.A) + Vector3.up * Axis(Key.Space, Key.LeftCtrl);
            return v.sqrMagnitude > 1 ? v.normalized : v;
        }

        /// Call once per frame. Returns a finished room code, or null.
        public static string TickTyping()
        {
            var k = Keyboard.current;
            if (k == null || !Code.Active) return null;
            if (k[Key.Escape].wasPressedThisFrame) { Code.Cancel(); return null; }
            if (k[Key.Backspace].wasPressedThisFrame) Code.Backspace();
            for (int i = 0; i < 26; i++) if (k[Key.A + i].wasPressedThisFrame) Code.Type((char)('A' + i));
            // Digit1..Digit9 then Digit0 are consecutive.
            for (int i = 0; i < 10; i++) if (k[Key.Digit1 + i].wasPressedThisFrame) Code.Type("1234567890"[i]);
            return k[Key.Enter].wasPressedThisFrame ? Code.Submit() : null;
        }
    }
}
