using System;
using UnityEngine;

namespace AstralKin.Shared
{
    /// <summary>
    /// 판 밖 진행(영구 강화, 선택지 해금, 승천 규칙)이 판 안 규칙에 주는 값 모음 (테스트 기획 Q26, Q29).
    /// 메타 쪽(AstralKin.Meta.MetaHooks)이 채우고, 각 기능(체력, 상점, 적)이 읽기만 한다.
    /// 영구 강화와 선택지 해금은 PC마다 자기 세이브를 따르고, 승천 규칙은 방장의 단계를 모두가 같이 따른다.
    /// </summary>
    public static class RunModifiers
    {
        // ---- 영구 수치 강화 (각자) ----
        /// <summary>최대 체력 +%</summary>
        public static float MaxHealthPercent;
        /// <summary>물리·마법 공격력 +%</summary>
        public static float AttackPercent;
        /// <summary>별가루 최대 +</summary>
        public static float StardustMax;
        /// <summary>회복량 배율 (영구 강화와 승천 규칙 7을 곱한 값)</summary>
        public static float HealMultiplier = 1f;

        // ---- 별빛 나무 수치 (각자, 12/4 NK) ----
        /// <summary>치명타 확률 +%</summary>
        public static float CritChancePercent;
        /// <summary>치명타 피해 +%</summary>
        public static float CritDamagePercent;
        /// <summary>공격 속도 +%</summary>
        public static float AttackSpeedPercent;
        /// <summary>이동 속도 +%</summary>
        public static float MoveSpeedPercent;
        /// <summary>받는 피해 -% (방어. 아이템 방어와 합쳐 상한을 넘지 않는다)</summary>
        public static float DefensePercent;
        /// <summary>별가루 재생 +%</summary>
        public static float StardustRegenPercent;
        /// <summary>Q·E 재사용 대기시간 -%</summary>
        public static float SkillCooldownPercent;
        /// <summary>대시 횟수 +</summary>
        public static int ExtraDashCharges;
        /// <summary>대시 재사용 대기시간 -%</summary>
        public static float DashCooldownPercent;
        /// <summary>행운 +</summary>
        public static float Luck;
        /// <summary>맞은 뒤 무적 시간 + (초)</summary>
        public static float HurtInvulnerable;
        /// <summary>재화를 주울 때 1개 더 나올 확률 %</summary>
        public static float CoinFindPercent;
        /// <summary>흡혈 +% (2차 노드 "별의 갈증")</summary>
        public static float LifestealPercent;
        /// <summary>5초마다 체력 회복 + (2차 노드 "별빛 호흡")</summary>
        public static float HealthRegenPer5s;
        /// <summary>물리 공격력 +% (2차 선택 "검의 길")</summary>
        public static float PhysicalAttackPercent;
        /// <summary>마법 공격력 +% (2차 선택 "별의 길")</summary>
        public static float MagicAttackPercent;
        /// <summary>대시 거리 +% (2차 노드 "긴 도약")</summary>
        public static float DashDistancePercent;

        // ---- 선택지 해금 (각자) ----
        /// <summary>상점마다 첫 리롤이 무료</summary>
        public static bool FreeFirstReroll;
        /// <summary>상점 물건 칸 +</summary>
        public static int ExtraShopSlots;

        // ---- 승천 규칙 (방장의 단계) ----
        public static float ShopPriceMultiplier = 1f;
        public static float EnemyMoveSpeedMultiplier = 1f;
        public static float EnemyProjectileSpeedMultiplier = 1f;
        /// <summary>뽑기 값이 오르는 배율의 아래쪽 한계 (승천 9: 2배씩). 0이면 상점 설정 그대로</summary>
        public static float GachaMultiplierMin;
        /// <summary>리롤 첫 값의 아래쪽 한계 (승천 13: 20부터). 0이면 상점 설정 그대로</summary>
        public static int RerollBaseMin;

        /// <summary>값이 바뀌었을 때 (능력치를 다시 계산할 쪽이 듣는다).</summary>
        public static event Action Changed;

        public static void NotifyChanged() => Changed?.Invoke();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Init()
        {
            MaxHealthPercent = AttackPercent = StardustMax = 0f;
            HealMultiplier = ShopPriceMultiplier = EnemyMoveSpeedMultiplier = EnemyProjectileSpeedMultiplier = 1f;
            FreeFirstReroll = false;
            ExtraShopSlots = 0;
            CritChancePercent = CritDamagePercent = AttackSpeedPercent = MoveSpeedPercent = DefensePercent = 0f;
            StardustRegenPercent = SkillCooldownPercent = DashCooldownPercent = Luck = HurtInvulnerable = CoinFindPercent = 0f;
            ExtraDashCharges = 0;
            LifestealPercent = HealthRegenPer5s = PhysicalAttackPercent = MagicAttackPercent = DashDistancePercent = 0f;
            GachaMultiplierMin = 0f;
            RerollBaseMin = 0;
            Changed = null;
        }
    }
}
