using UnityEngine;

namespace AstralKin.Meta
{
    /// <summary>영구 수치 강화 6종 (테스트 기획 Q26, 16-3). 저장 순서라서 새 강화는 끝에 더한다.</summary>
    public enum MetaUpgrade
    {
        MaxHealth = 0,
        Attack = 1,
        StartCurrency = 2,
        StardustMax = 3,
        Heal = 4,
        Starlight = 5
    }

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

        // ---- 영구 수치 강화 (Q26) ----
        public struct Upgrade
        {
            public string Name;
            public float PerLevel;
            public int MaxLevel;
            public string Unit;
        }

        public static readonly Upgrade[] Upgrades =
        {
            new Upgrade { Name = "최대 체력", PerLevel = 5f, MaxLevel = 4, Unit = "%" },
            new Upgrade { Name = "공격력", PerLevel = 3f, MaxLevel = 5, Unit = "%" },
            new Upgrade { Name = "시작 재화", PerLevel = 20f, MaxLevel = 5, Unit = "" },
            new Upgrade { Name = "별가루 최대", PerLevel = 5f, MaxLevel = 4, Unit = "" },
            new Upgrade { Name = "회복량", PerLevel = 5f, MaxLevel = 4, Unit = "%" },
            new Upgrade { Name = "별빛 획득", PerLevel = 5f, MaxLevel = 4, Unit = "%" }
        };

        /// <summary>TEMP: 다음 단계 값 (20, 40, 60, 80, 100). 기획서에 없어 넣은 임시값.</summary>
        public static int UpgradeCost(int levelNow) => 20 + 20 * Mathf.Max(0, levelNow);

        // ---- 선택지 해금 12개 (Q26, 16-3) ----
        public struct Unlock
        {
            public string Id;
            public string Name;
            public string Description;
            /// <summary>TEMP: 값은 기획서에 없어 넣은 임시값.</summary>
            public int Cost;
            /// <summary>아직 효과를 만들지 못한 해금이면 이유 (살 수 없다).</summary>
            public string NotReady;
            /// <summary>아이템 묶음이면 이 이름으로 시작하는 아이템(에셋 파일 이름)이 이 해금을 사야 나온다.</summary>
            public string[] ItemPrefixes;
        }

        public const string StartItem = "start_item";
        public const string FreeReroll = "free_reroll";
        public const string ShopSlot = "shop_slot";
        public const string EvoPreview = "evo_preview";
        public const string TreasureChoice = "treasure_choice";
        public const string SoloRevive = "solo_revive";

        public static readonly Unlock[] Unlocks =
        {
            new Unlock { Id = StartItem, Name = "시작 아이템", Description = "판을 시작할 때 아이템 3개 중 1개를 고른다", Cost = 80 },
            new Unlock { Id = FreeReroll, Name = "첫 리롤 무료", Description = "상점마다 첫 리롤이 무료다", Cost = 50 },
            new Unlock { Id = ShopSlot, Name = "상점 칸 +1", Description = "상점에 물건이 하나 더 놓인다", Cost = 70 },
            new Unlock { Id = EvoPreview, Name = "진화 미리 보기", Description = "맵을 시작할 때 다음 진화 선택지를 알려 준다", Cost = 40 },
            new Unlock { Id = TreasureChoice, Name = "보물 선택지 +1", Description = "보물의 방에서 고를 아이템이 하나 더 나온다", Cost = 70,
                NotReady = "고르기 화면이 카드 3장까지만 그려서 아직 만들지 못했다" },
            new Unlock { Id = SoloRevive, Name = "혼자일 때 부활", Description = "혼자 하는 판에서 한 번, 쓰러지면 체력 50%로 일어난다", Cost = 90 },
            new Unlock { Id = "bundle_pos1", Name = "아이템 묶음: 자리 효과 1", Description = "자리 효과 아이템 5개가 나오기 시작한다", Cost = 40,
                ItemPrefixes = new[] { "Item_L11_", "Item_L12_", "Item_L13_", "Item_L14_", "Item_L15_" } },
            new Unlock { Id = "bundle_pos2", Name = "아이템 묶음: 자리 효과 2", Description = "자리 효과 아이템 5개가 나오기 시작한다", Cost = 40,
                ItemPrefixes = new[] { "Item_L16_", "Item_L17_", "Item_L18_", "Item_L19_", "Item_L20_" } },
            new Unlock { Id = "bundle_pos3", Name = "아이템 묶음: 자리 효과 3", Description = "자리 효과 아이템 5개가 나오기 시작한다", Cost = 40,
                ItemPrefixes = new[] { "Item_L21_", "Item_L22_", "Item_L23_", "Item_L24_", "Item_L25_" } },
            new Unlock { Id = "bundle_pos4", Name = "아이템 묶음: 자리 효과 4", Description = "자리 효과 아이템 5개가 나오기 시작한다", Cost = 40,
                ItemPrefixes = new[] { "Item_L26_", "Item_L27_", "Item_L28_", "Item_L29_", "Item_L30_" } },
            new Unlock { Id = "bundle_legend", Name = "아이템 묶음: 전설", Description = "전설 아이템 6개가 나오기 시작한다", Cost = 60,
                ItemPrefixes = new[] { "Item_L05_", "Item_L06_", "Item_L07_", "Item_L08_", "Item_L09_", "Item_L10_" } },
            new Unlock { Id = "bundle_mythic", Name = "아이템 묶음: 신화", Description = "신화 아이템 4개가 나오기 시작한다 (핵에 넣으면 깨어난다)", Cost = 80,
                ItemPrefixes = new[] { "Item_M04_", "Item_M05_", "Item_M06_", "Item_M07_" } }
        };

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
            "상자에 필요한 조각이 5개가 됨",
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
            "떠돌이 상인의 등장 확률이 절반",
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
        public static int ChestPieces(int level) => Has(level, 5) ? 5 : 4;
        public static float Heal(int level) => Has(level, 7) ? 0.75f : 1f;
        public static float EnemyMoveSpeed(int level) => Has(level, 8) ? 1.1f : 1f;
        public static float GachaMultiplierMin(int level) => Has(level, 9) ? 2f : 0f;
        public static int RerollBaseMin(int level) => Has(level, 13) ? 20 : 0;
        /// <summary>방을 깨고 일어나는 체력 비율 (규칙 15가 없으면 baseRatio 그대로).</summary>
        public static float ReviveOnClear(int level, float baseRatio) => Has(level, 15) ? Mathf.Min(baseRatio, 0.15f) : baseRatio;
        public static float MerchantChance(int level) => Has(level, 17) ? 0.5f : 1f;
        public static float ProjectileSpeed(int level) => Has(level, 18) ? 1.15f : 1f;
        /// <summary>판을 시작할 때의 체력 비율.</summary>
        public static float StartHealth(int level) => Has(level, 19) ? 0.8f : 1f;
    }
}
