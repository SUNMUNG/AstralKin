using UnityEngine;
using UnityEngine.InputSystem;

namespace AstralKin.Player
{
    /// <summary>
    /// 키보드·마우스 입력을 읽는다. 어느 키가 어느 조작인지는 KeyBindings(옵션에서 바꾼 키)가 정한다.
    /// 패드 지원(나중)을 넣을 때 Input Action으로 바꿀 수 있다.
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
        /// <summary>핑 찍기 (기본: 마우스 휠 클릭).</summary>
        public bool PingPressed { get; protected set; }

        public virtual void Read(Camera cam)
        {
            // 12/9: 키는 KeyBindings에서 읽는다 (옵션 '조작 키'에서 바꾼 키). 조준만 마우스 위치로 고정.
            Vector2 move = Vector2.zero;
            if (KeyBindings.Held(KeyBindings.GameAction.MoveUp)) move.y += 1f;
            if (KeyBindings.Held(KeyBindings.GameAction.MoveDown)) move.y -= 1f;
            if (KeyBindings.Held(KeyBindings.GameAction.MoveRight)) move.x += 1f;
            if (KeyBindings.Held(KeyBindings.GameAction.MoveLeft)) move.x -= 1f;
            Move = move.sqrMagnitude > 1f ? move.normalized : move;

            DashPressed = KeyBindings.Pressed(KeyBindings.GameAction.Dash);
            SkillQPressed = KeyBindings.Pressed(KeyBindings.GameAction.SkillQ);
            SkillEPressed = KeyBindings.Pressed(KeyBindings.GameAction.SkillE);
            UltPressed = KeyBindings.Pressed(KeyBindings.GameAction.Ult);
            ReviveHeld = KeyBindings.Held(KeyBindings.GameAction.Interact);
            PingPressed = KeyBindings.Pressed(KeyBindings.GameAction.Ping);
            ConsumableSlotPressed = KeyBindings.Pressed(KeyBindings.GameAction.Consumable1) ? 0
                : KeyBindings.Pressed(KeyBindings.GameAction.Consumable2) ? 1
                : KeyBindings.Pressed(KeyBindings.GameAction.Consumable3) ? 2
                : KeyBindings.Pressed(KeyBindings.GameAction.Consumable4) ? 3 : -1;

            AttackHeld = KeyBindings.Held(KeyBindings.GameAction.Attack);
            HeavyPressed = KeyBindings.Pressed(KeyBindings.GameAction.Heavy);
            HeavyHeld = KeyBindings.Held(KeyBindings.GameAction.Heavy);
            HeavyReleased = KeyBindings.Released(KeyBindings.GameAction.Heavy);

            var mouse = Mouse.current;
            if (mouse != null && cam != null)
            {
                Vector3 sp = mouse.position.ReadValue();
                sp.z = -cam.transform.position.z;
                AimWorld = cam.ScreenToWorldPoint(sp);
            }
        }
    }
}
