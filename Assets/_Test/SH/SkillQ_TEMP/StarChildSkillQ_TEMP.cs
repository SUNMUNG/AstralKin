using AstralKin.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AstralKin.TestSH
{
    /// <summary>
    /// TEMP: 별의 아이 Q 초승달 검기 몸동작(은색 별자리 검을 그림에 구워 넣은 시험본)을 SH 테스트 씬에서만 보기 위한 연결.
    /// Q를 쓰면 그림 묶음을 Q 그림이 든 TEMP 묶음으로 잠깐 바꿔 끼우고, 대기나 달리기로 돌아오거나 다른 동작이 시작되면 원래 묶음으로 되돌린다.
    /// 0 키로 장 수(12장 → 8장 → 17장)를 바꿔 가며 비교한다.
    /// 판정, 데미지, 검기 발사, 동작 길이(0.3초)는 NK의 PlayerCombat 그대로이고 그림만 바꾼다.
    /// NK가 형태 그림 묶음에 SkillQ 동작을 넣으면 지운다.
    /// 다른 사람의 플레이어에도 붙는다 (받은 동작 신호로 같은 그림을 튼다, PlayKit_TEMP). 1단(별의 아이) 그림 묶음일 때만 바꾼다.
    /// </summary>
    public class StarChildSkillQ_TEMP : MonoBehaviour
    {
        PlayerMotor motor;
        DirectionalSpriteAnimator animator;
        CharacterAnimSet[] variants;
        CharacterAnimSet[] allowed;
        CharacterAnimSet restoreTo;
        int pick;
        float labelUntil;

        static readonly int[] Counts = { 12, 8, 17 };

        /// <param name="qSets">Q 그림 묶음들 (12장, 8장, 17장 순서).</param>
        /// <param name="replaceable">이 묶음을 쓰고 있을 때만 Q 그림으로 바꾼다 (1단 기본 + 콤보 2·3타 묶음).</param>
        public void Init(PlayerMotor m, DirectionalSpriteAnimator a, CharacterAnimSet[] qSets, params CharacterAnimSet[] replaceable)
        {
            if (motor != null) motor.ActionPlayed -= OnActionPlayed;
            motor = m;
            animator = a;
            variants = qSets;
            allowed = replaceable;
            if (motor != null) motor.ActionPlayed += OnActionPlayed;
        }

        void OnDestroy()
        {
            if (motor != null) motor.ActionPlayed -= OnActionPlayed;
        }

        bool IsVariant(CharacterAnimSet s) => s != null && variants != null && System.Array.IndexOf(variants, s) >= 0;
        bool IsAllowed(CharacterAnimSet s) => s != null && allowed != null && System.Array.IndexOf(allowed, s) >= 0;

        /// <summary>
        /// Q 그림 묶음이 끼워져 있으면 지금 바로 원래 묶음으로 되돌린다 (되돌렸으면 true).
        /// Q 동작이 대기·달리기를 거치지 않고 다른 동작(꾹 누른 기본 공격, 구르기, 피격, R)으로 넘어가면 Q 묶음이 그대로 남아,
        /// 그 묶음에 든 예전 검 든 공격 그림이 나오고 별자리 검 연결도 꺼졌다. 다른 동작이 시작될 때 이걸 불러 막는다.
        /// 되돌리면 그림이 처음부터 다시 재생되므로, 부른 쪽이 동작 길이를 넣어 다시 틀어야 한다.
        /// </summary>
        public bool RestoreNow_TEMP()
        {
            if (animator == null || restoreTo == null || !IsVariant(animator.AnimSet)) return false;
            animator.AnimSet = restoreTo;
            return true;
        }

        void OnActionPlayed(PlayerAction action, Vector2 facing, float duration)
        {
            if (action != PlayerAction.SkillQ)
            {
                // 별자리 검 컴포넌트가 없을 때를 위한 것 (있으면 그쪽이 먼저 되돌린다: 이 이벤트를 먼저 받기 때문).
                if (RestoreNow_TEMP()) animator.Play(action, facing, true, duration);
                return;
            }
            if (animator == null || variants == null || variants.Length == 0) return;
            var cur = animator.AnimSet;
            if (!IsVariant(cur))
            {
                if (!IsAllowed(cur)) return;
                restoreTo = cur;
            }
            var set = variants[Mathf.Clamp(pick, 0, variants.Length - 1)];
            if (set == null) return;
            if (cur != set) animator.AnimSet = set;
            animator.Play(PlayerAction.SkillQ, facing, true, duration);
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && (motor == null || !motor.IsRemote) && kb.digit0Key.wasPressedThisFrame && variants != null && variants.Length > 0)
            {
                pick = (pick + 1) % variants.Length;
                labelUntil = Time.time + 2f;
            }
            // Q가 끝나 대기나 달리기로 돌아오면 원래 그림 묶음으로 되돌린다.
            if (animator == null || !IsVariant(animator.AnimSet) || restoreTo == null) return;
            var c = animator.Current;
            if (c == PlayerAction.Idle || c == PlayerAction.Run) animator.AnimSet = restoreTo;
        }

        void OnGUI()
        {
            if (Time.time > labelUntil) return;
            int n = pick < Counts.Length ? Counts[pick] : 0;
            GUI.Label(new Rect(20, Screen.height - 160 - RunTest_TEMP.GuiLift_TEMP, 400, 30), $"TEMP Q 그림: {n}장 (0 키로 바꾸기)");
        }
    }
}
