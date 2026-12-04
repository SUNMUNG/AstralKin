using UnityEngine;

namespace AstralKin.Meta
{
    /// <summary>
    /// 판 밖 진행의 숫자와 목록 (테스트 기획 9장, 16-3).
    /// TEMP: 강화 값·해금 값처럼 기획서에 없는 숫자는 임시값이다 (주석에 TEMP).
    /// </summary>
    public static class MetaRules
    {
        /// <summary>영구 화폐 이름 (16장 제안).</summary>
        public const string Currency = "별빛";

        // ---- 영구 화폐 (Q28, 16-3) ----
        public const int PerMapClear = 10;
        public const int PerBossKill = 10;
        public const int FirstBossKill = 30;
        public const int BlackHoleClear = 50;

        // 영구 수치 강화와 선택지 해금은 별빛 나무(MetaTree)로 옮겼다 (12/4 NK).

        // ---- 맵 해금 (질답지 10, 16-3) ----
        /// <summary>처음부터 열려 있는 맵 수 (1~3맵).</summary>
        public const int BaseOpenMaps = 3;
        /// <summary>마지막 맵 번호 (6 = 블랙홀).</summary>
        public const int LastMap = 6;

        /// <summary>그 맵(4, 5, 6)을 여는 값. 앞 맵 보스를 한 번 잡아야 살 수 있다.</summary>
        public static int MapCost(int map) => map == 4 ? 100 : map == 5 ? 150 : map == 6 ? 200 : 0;

        public static string MapName(int map) => map >= LastMap ? "블랙홀" : map + "맵";

        // ---- 승천 (Q29, 16-3) ----
        public const int MaxAscension = 20;
        /// <summary>진짜 엔딩이 나오는 승천 단계 (Q30).</summary>
        public const int TrueEndingAscension = 5;

        public static readonly string[] AscensionRules =
        {
            "적 체력 +15%",
            "엘리트의 패턴이 하나 더 늘어남",
            "상점 값 +20%",
            "적 피해 +15%",
            "(미정) 아직 정해지지 않은 규칙. 지금은 효과가 없음", // TEMP: 상자 조각을 없애서 비었다 (12/3 NK 결정: 방마다 항상 상자). 새 규칙이 필요하다
            "보스 체력 +25%",
            "회복량 -25%",
            "일반 몹의 이동 속도 +10%",
            "뽑기 값이 2배씩 오름",
            "모든 보스에 새 패턴 하나",
            "적 체력 +15% 더",
            "전투 방에 엘리트가 가끔 섞임",
            "리롤이 20부터 시작",
            "적 피해 +15% 더",
            "방을 깨고 일어나는 동료의 체력이 15%가 됨",
            "보스 체력 +25% 더",
            "(미정) 아직 정해지지 않은 규칙. 지금은 효과가 없음", // TEMP: 떠돌이 상인을 빼서 비었다. 새 규칙이 필요하다 (12/3 최종 기획서 16-3)
            "적 투사체 속도 +15%",
            "시작 체력 -20%",
            "최종 보스에 3번째 페이즈"
        };

        /// <summary>TEMP: 새 패턴이 필요해서 아직 효과가 없는 규칙 (2, 10, 12, 20). 단계는 오르지만 그 규칙은 아무 일도 하지 않는다.</summary>
        public static bool AscensionRuleReady(int rule) => rule != 2 && rule != 10 && rule != 12 && rule != 20;
    }

    /// <summary>승천 단계가 판에 주는 값 (규칙 번호는 16-3의 순서). 단계 N이면 규칙 1~N이 모두 켜진다.</summary>
    public static class Ascension
    {
        public static bool Has(int level, int rule) => level >= rule;

        public static float EnemyHealth(int level) => (Has(level, 1) ? 1.15f : 1f) * (Has(level, 11) ? 1.15f : 1f);
        public static float EnemyDamage(int level) => (Has(level, 4) ? 1.15f : 1f) * (Has(level, 14) ? 1.15f : 1f);
        public static float BossHealth(int level) => (Has(level, 6) ? 1.25f : 1f) * (Has(level, 16) ? 1.25f : 1f);
        public static float ShopPrice(int level) => Has(level, 3) ? 1.2f : 1f;
        public static float Heal(int level) => Has(level, 7) ? 0.75f : 1f;
        public static float EnemyMoveSpeed(int level) => Has(level, 8) ? 1.1f : 1f;
        public static float GachaMultiplierMin(int level) => Has(level, 9) ? 2f : 0f;
        public static int RerollBaseMin(int level) => Has(level, 13) ? 20 : 0;
        /// <summary>방을 깨고 일어나는 체력 비율 (규칙 15가 없으면 baseRatio 그대로).</summary>
        public static float ReviveOnClear(int level, float baseRatio) => Has(level, 15) ? Mathf.Min(baseRatio, 0.15f) : baseRatio;
        public static float ProjectileSpeed(int level) => Has(level, 18) ? 1.15f : 1f;
        /// <summary>판을 시작할 때의 체력 비율.</summary>
        public static float StartHealth(int level) => Has(level, 19) ? 0.8f : 1f;
    }
}
