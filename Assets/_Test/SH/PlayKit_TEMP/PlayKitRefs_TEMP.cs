using UnityEngine;

namespace AstralKin.TestSH
{
    /// <summary>
    /// TEMP: 실제 플레이 흐름(타이틀 → 마을 → 던전)에서 시험 씬(RunTest_TEMP)과 같은 조작감·공격 간격·구르기 시간을 쓰려고 모아 둔 값.
    /// Resources/PlayKitRefs_TEMP.asset 하나만 있다. PlayKit_TEMP가 읽는다. 조작감이 정식으로 정해지면 이 폴더째 지운다.
    /// 별의 아이 그림·이펙트·HUD 아이콘은 Assets/Art/Characters/StarChild/StarChild_Art.asset (플레이어 프리팹의 StarChildKit)으로 옮겼다.
    /// </summary>
    public class PlayKitRefs_TEMP : ScriptableObject
    {
        [Header("시험 씬(RunTest_TEMP)에서 사용자가 확인한 값 그대로 (미정이라 임시값)")]
        public float attackInterval = 0.5f;
        public float dashDuration = 0.4f;
        public bool moveAttackFix = true;
        public bool controlFeel = true;
        public float feelDashDuration = 0.3f;
        public float feelDashInvulnerable = 0.25f;
        public bool localHitStop = true;
        public float hitShakeMin = 0.14f;
        public bool moveResponse = true;
        public float responseFixedStep = 0.01f;
        public float responseSkillMoveMul = 0.6f;
        public float responseSpeedMul = 1.1f;
        [Tooltip("TEMP(미정이라 임시값): 적이 받는 넉백 배율 (Enemy.KnockbackScale_TEMP). 플레이 중 K로 1 → 0.35 → 0을 돌린다.")]
        public float knockbackScale = 0.35f;
    }
}
