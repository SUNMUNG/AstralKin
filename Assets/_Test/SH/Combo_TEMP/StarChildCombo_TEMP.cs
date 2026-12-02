using AstralKin.Player;
using UnityEngine;

namespace AstralKin.TestSH
{
    /// <summary>
    /// TEMP: 별의 아이 기본 공격 1~3타 그림을 인게임에서 보기 위한 SH 테스트 씬 전용 연결.
    /// 공격할 때마다 그림 묶음을 1타(형태 기본) → 2타 → 3타 순서로 바꿔 끼운다.
    /// 마지막 공격 뒤 resetAfter초가 지나면 다시 1타부터다.
    /// 판정, 데미지, 공격 간격, 입력은 NK의 PlayerCombat 그대로이고 그림만 바꾼다.
    /// NK가 콤보(Attack2, Attack3 동작)를 코드로 넣으면 지운다.
    /// 한계: 다른 사람 화면(원격 플레이어)에는 1타 그림만 보인다.
    /// </summary>
    public class StarChildCombo_TEMP : MonoBehaviour
    {
        [Tooltip("TEMP: 콤보가 1타로 돌아가는 시간(초). 기획 미정이라 임시값.")]
        public float resetAfter = 0.8f;

        PlayerMotor motor;
        DirectionalSpriteAnimator animator;
        CharacterAnimSet baseSet, hit2Set, hit3Set;
        int step;
        float lastAttack = -99f;

        public void Init(PlayerMotor m, DirectionalSpriteAnimator a, CharacterAnimSet hit1, CharacterAnimSet hit2, CharacterAnimSet hit3)
        {
            if (motor != null) motor.ActionPlayed -= OnActionPlayed;
            motor = m;
            animator = a;
            baseSet = hit1;
            hit2Set = hit2;
            hit3Set = hit3;
            if (motor != null) motor.ActionPlayed += OnActionPlayed;
        }

        void OnDestroy()
        {
            if (motor != null) motor.ActionPlayed -= OnActionPlayed;
        }

        bool IsComboSet(CharacterAnimSet s) => s != null && (s == baseSet || s == hit2Set || s == hit3Set);

        void OnActionPlayed(PlayerAction action, Vector2 facing, float duration)
        {
            if (action != PlayerAction.Attack || animator == null || !IsComboSet(animator.AnimSet)) return;
            step = Time.time - lastAttack > resetAfter ? 1 : step % 3 + 1;
            lastAttack = Time.time;
            var set = step == 2 ? hit2Set : step == 3 ? hit3Set : baseSet;
            if (set == null) set = baseSet;
            if (animator.AnimSet != set) animator.AnimSet = set;
            animator.Play(PlayerAction.Attack, facing, true, duration);
        }

        void Update()
        {
            // 공격이 끝나 대기나 달리기로 돌아오면 기본 그림 묶음으로 되돌린다.
            if (animator == null || animator.AnimSet == baseSet || !IsComboSet(animator.AnimSet)) return;
            var cur = animator.Current;
            if (cur == PlayerAction.Idle || cur == PlayerAction.Run) animator.AnimSet = baseSet;
        }
    }
}
