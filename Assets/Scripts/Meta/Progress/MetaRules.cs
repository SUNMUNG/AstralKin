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
        // 12/9 밸런스 (TEMP): 맵 클리어·보스 처치 10 → 15. 별빛 나무 64노드를 다 사려면 약 8,500이 드는데 6맵을 다 깬 판이 170이라
        // 50판이 넘게 걸렸다. 한 판 약 240(3맵만 열린 판은 90)으로 올려 30~40판쯤에 다 채워지게 한다. 보스 첫 처치·블랙홀 값은 그대로.
        public const int PerMapClear = 15;
        public const int PerBossKill = 15;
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

        // ---- 재화 설명 (12/9 NK: 별빛에 마우스를 올리면 뜬다) ----
        public const string CurrencyTipTitle = Currency + " · 영구 성장 재화";

        /// <summary>별빛 설명 글. 숫자는 위 상수에서 읽어서 값이 바뀌어도 맞는다 (값 자체는 TEMP).</summary>
        public static string CurrencyTip()
        {
            var maps = new System.Text.StringBuilder();
            for (int m = BaseOpenMaps + 1; m <= LastMap; m++)
                maps.Append(m > BaseOpenMaps + 1 ? "·" : "").Append(MapName(m));
            return $"판이 끝나면 진행한 만큼 받고, 판이 끝나도 사라지지 않는다.\n" +
                   $"맵 클리어 +{PerMapClear}, 보스 처치 +{PerBossKill}, 보스 첫 처치 +{FirstBossKill}, 블랙홀 클리어 +{BlackHoleClear}\n" +
                   $"별빛 나무에서 영구 강화를 사고, {maps} 열기에 쓴다.";
        }

        // ---- 승천 (Q29, 16-3) ----
        public const int MaxAscension = 20;
        /// <summary>진짜 엔딩이 나오는 승천 단계 (Q30).</summary>
        public const int TrueEndingAscension = 5;

        public static readonly string[] AscensionRules =
        {
            "적 체력 +15%",
            "엘리트가 별똥을 떨어뜨림 (패턴 하나 더)",
            "상점 값 +20%",
            "적 피해 +15%",
            "몹이 떨어뜨리는 재화 -20%", // 12/7 사용자 선택 (상자 조각 자리), 수치 TEMP
            "보스 체력 +25%",
            "회복량 -25%",
            "일반 몹의 이동 속도 +10%",
            "뽑기 값이 2배씩 오름",
            "모든 보스가 체력 66%·33%에서 부하 3마리를 부름 (새 패턴)",
            "적 체력 +15% 더",
            "맵마다 전투 방 2곳에 엘리트가 섞임",
            "리롤이 20부터 시작",
            "적 피해 +15% 더",
            "방을 깨고 일어나는 동료의 체력이 15%가 됨",
            "보스 체력 +25% 더",
            "몹이 죽은 자리가 잠시 뒤 작게 터짐", // 12/7 사용자 선택 (떠돌이 상인 자리), 수치 TEMP
            "적 투사체 속도 +15%",
            "시작 체력 -20%",
            "최종 보스에 3번째 페이즈 (무너지는 블랙홀)"
        };

        /// <summary>규칙이 효과를 내는지. 12/7부터 20개 모두 효과가 있다 (2·5·10·12·17·20은 12/7 시안, 수치 TEMP).</summary>
        public static bool AscensionRuleReady(int rule) => rule >= 1 && rule <= MaxAscension;
    }

    /// <summary>승천 단계가 판에 주는 값 (규칙 번호는 16-3의 순서). 단계 N이면 규칙 1~N이 모두 켜진다.</summary>
    public static class Ascension
    {
        public static bool Has(int level, int rule) => level >= rule;

        /// <summary>지금 판의 승천 단계 (판 밖이면 0). RunDirector가 모든 PC에서 넣는다. 적 패턴과 재화 드랍이 읽는다.</summary>
        public static int Current;
        public static bool Now(int rule) => Current >= rule;

        // ---- 12/7 시안 규칙의 수치 (TEMP) ----
        /// <summary>규칙 2: 엘리트의 별똥 간격, 예고, 반지름.</summary>
        public const float EliteMeteorInterval = 4f, EliteMeteorWarn = 0.8f, EliteMeteorRadius = 0.9f;
        /// <summary>규칙 5: 몹이 떨어뜨리는 재화 배율.</summary>
        public const float CurrencyDropRule5 = 0.8f;
        /// <summary>규칙 10: 보스가 부하를 부르는 체력 비율과 한 번에 부르는 수 (12/7 사용자 선택: 부하 부르기).</summary>
        public static readonly float[] BossAddsAt = { 0.66f, 0.33f };
        public const int BossAddsCount = 3;
        /// <summary>규칙 12: 맵마다 엘리트가 섞이는 전투 방 수.</summary>
        public const int EliteMixRooms = 2;
        /// <summary>규칙 17: 몹이 죽은 자리 폭발의 예고, 반지름, 피해(그 몹 공격력 배율, 최소값).</summary>
        public const float DeathBurstWarn = 0.8f, DeathBurstRadius = 1f, DeathBurstScale = 0.6f, DeathBurstMin = 6f;
        /// <summary>규칙 20: 최종 보스가 다시 일어나는 체력, 바닥이 무너지는 간격, 한 번에 무너지는 폭(유닛), 최대 횟수, 초당 피해.</summary>
        public const float FinalReviveRatio = 0.3f, CollapseInterval = 5f, CollapseStep = 1.5f, CollapseDps = 10f;
        public const int CollapseSteps = 4;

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

        // ---- 암흑성 (12/9 NK, 기획 페이지 "승천 기획 예시" ①안. 규칙은 Inventory/OrbitDarkStars.cs) ----
        // 승천 규칙 1~20과 따로 같이 붙는다: 1·5·9·13·17단계에서 하나씩 세진다. 단계와 수치 모두 TEMP.
        // 12/9 NK: 박히는 칸은 판마다 무작위, 정화(보스 처치로 없애기)와 보상은 없고 판이 끝날 때까지 남는다.

        /// <summary>암흑성이 세지는 단계: 1개, 2개 + 옮겨 감, 3개 + 번짐, 중력 암흑성, 블랙홀 핵.</summary>
        public const int DarkStarFirstLevel = 1, DarkStarDriftLevel = 5, DarkStarSpreadLevel = 9, DarkStarGravityLevel = 13, DarkStarCoreLevel = 17;
        /// <summary>번진 암흑성이 한 판에 가장 많이 생기는 수. TEMP (정화가 없어서 끝없이 늘지 않게 막는다)</summary>
        public const int DarkStarSpreadMax = 3;
        /// <summary>중력 암흑성이 같은 줄기 아이템의 수치·능력치를 줄이는 비율. TEMP</summary>
        public const float DarkStarGravityPenalty = 0.2f;

        /// <summary>판을 시작할 때 박히는 암흑성 수 (중력 암흑성·블랙홀 핵은 따로).</summary>
        public static int DarkStarCount(int level) =>
            level >= DarkStarSpreadLevel ? 3 : level >= DarkStarDriftLevel ? 2 : level >= DarkStarFirstLevel ? 1 : 0;
        /// <summary>맵이 바뀔 때마다 암흑성이 한 칸씩 옮겨 가는지.</summary>
        public static bool DarkStarDrift(int level) => level >= DarkStarDriftLevel;
        /// <summary>맵을 깰 때마다 암흑성이 옆 빈 칸으로 번지는지.</summary>
        public static bool DarkStarSpread(int level) => level >= DarkStarSpreadLevel;
        /// <summary>중력 암흑성이 박히는지.</summary>
        public static bool DarkStarGravity(int level) => level >= DarkStarGravityLevel;
        /// <summary>블랙홀 핵이 핵 칸을 막는지.</summary>
        public static bool DarkStarCore(int level) => level >= DarkStarCoreLevel;

        /// <summary>그 단계에서 새로 생기는 암흑성 규칙 글 (없으면 null). 승천 창의 규칙 목록에 쓴다.</summary>
        public static string DarkStarRule(int level)
        {
            switch (level)
            {
                case DarkStarFirstLevel: return "암흑성 1개가 궤도 칸을 막음 (그 줄기 일반 시너지 -1단)";
                case DarkStarDriftLevel: return "암흑성 2개, 맵이 바뀔 때마다 한 칸씩 옮겨 감";
                case DarkStarSpreadLevel: return $"암흑성 3개, 맵을 깰 때마다 옆 빈 칸으로 번짐 (최대 {DarkStarSpreadMax}개)";
                case DarkStarGravityLevel: return $"중력 암흑성이 가장 안쪽 고리에 박힘 (같은 줄기 아이템 효과 -{DarkStarGravityPenalty * 100f:0}%)";
                case DarkStarCoreLevel: return "블랙홀 핵이 핵 칸을 막음";
                default: return null;
            }
        }

        /// <summary>그 단계의 암흑성을 한 줄로 (0단계면 빈 글). 승천 창의 요약에 쓴다.</summary>
        public static string DarkStarSummary(int level)
        {
            int count = DarkStarCount(level);
            if (count <= 0) return "";
            string text = $"암흑성 {count}개";
            if (DarkStarDrift(level)) text += " · 옮겨 감";
            if (DarkStarSpread(level)) text += " · 번짐";
            if (DarkStarGravity(level)) text += " · 중력";
            if (DarkStarCore(level)) text += " · 핵 막힘";
            return text;
        }
    }
}
