using UnityEngine;
using UnityEngine.InputSystem;

namespace AstralKin.Player
{
    /// <summary>
    /// 키보드·마우스 입력을 읽는다. 기기를 직접 읽는 간단한 방식이고,
    /// 패드 지원(나중)이나 키 바꾸기를 넣을 때 Input Action으로 바꾼다.
    /// 다른 입력(패드, 테스트용 자동 조종)은 이 클래스를 상속해 Read를 바꾸고 PlayerMotor.OverrideInput으로 끼운다.
    /// </summary>
    public class PlayerInputReader
    {
        public Vector2 Move { get; protected set; }
        public Vector2 AimWorld { get; protected set; }
        public bool AttackHeld { get; protected set; }
        public bool HeavyPressed { get; protected set; }
        public bool HeavyHeld { get; protected set; }
        public bool HeavyReleased { get; protected set; }
        public bool DashPressed { get; protected set; }
        public bool SkillQPressed { get; protected set; }
        public bool SkillEPressed { get; protected set; }
        public bool UltPressed { get; protected set; }
        /// <summary>F: 쓰러진 동료 옆에서 누르고 있으면 일으킨다.</summary>
        public bool ReviveHeld { get; protected set; }
        /// <summary>숫자 키 1·2·3·4: 그 소모품 칸(0~3)을 쓴다. 누르지 않았으면 -1.</summary>
        public int ConsumableSlotPressed { get; protected set; } = -1;
        /// <summary>마우스 휠 클릭: 마우스가 가리키는 자리에 핑을 찍는다.</summary>
        public bool PingPressed { get; protected set; }

        public virtual void Read(Camera cam)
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
                ReviveHeld = kb.fKey.isPressed;
                ConsumableSlotPressed = kb.digit1Key.wasPressedThisFrame ? 0
                    : kb.digit2Key.wasPressedThisFrame ? 1
                    : kb.digit3Key.wasPressedThisFrame ? 2
                    : kb.digit4Key.wasPressedThisFrame ? 3 : -1;
            }
            Move = move.sqrMagnitude > 1f ? move.normalized : move;

            if (mouse != null)
            {
                AttackHeld = mouse.leftButton.isPressed;
                HeavyPressed = mouse.rightButton.wasPressedThisFrame;
                HeavyHeld = mouse.rightButton.isPressed;
                HeavyReleased = mouse.rightButton.wasReleasedThisFrame;
                PingPressed = mouse.middleButton.wasPressedThisFrame;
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
