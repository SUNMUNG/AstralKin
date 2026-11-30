using UnityEngine;
using UnityEngine.InputSystem;

namespace AstralKin.Player
{
    /// <summary>
    /// 키보드·마우스 입력을 읽는다. 기기를 직접 읽는 간단한 방식이고,
    /// 패드 지원(나중)이나 키 바꾸기를 넣을 때 Input Action으로 바꾼다.
    /// </summary>
    public class PlayerInputReader
    {
        public Vector2 Move { get; private set; }
        public Vector2 AimWorld { get; private set; }
        public bool AttackHeld { get; private set; }
        public bool HeavyPressed { get; private set; }
        public bool HeavyHeld { get; private set; }
        public bool HeavyReleased { get; private set; }
        public bool DashPressed { get; private set; }
        public bool SkillQPressed { get; private set; }
        public bool SkillEPressed { get; private set; }
        public bool UltPressed { get; private set; }

        public void Read(Camera cam)
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            Vector2 move = Vector2.zero;
            if (kb != null)
            {
                if (kb.wKey.isPressed) move.y += 1f;
                if (kb.sKey.isPressed) move.y -= 1f;
                if (kb.dKey.isPressed) move.x += 1f;
                if (kb.aKey.isPressed) move.x -= 1f;
                DashPressed = kb.spaceKey.wasPressedThisFrame;
                SkillQPressed = kb.qKey.wasPressedThisFrame;
                SkillEPressed = kb.eKey.wasPressedThisFrame;
                UltPressed = kb.rKey.wasPressedThisFrame;
            }
            Move = move.sqrMagnitude > 1f ? move.normalized : move;

            if (mouse != null)
            {
                AttackHeld = mouse.leftButton.isPressed;
                HeavyPressed = mouse.rightButton.wasPressedThisFrame;
                HeavyHeld = mouse.rightButton.isPressed;
                HeavyReleased = mouse.rightButton.wasReleasedThisFrame;
                if (cam != null)
                {
                    Vector3 sp = mouse.position.ReadValue();
                    sp.z = -cam.transform.position.z;
                    AimWorld = cam.ScreenToWorldPoint(sp);
                }
            }
        }
    }
}
