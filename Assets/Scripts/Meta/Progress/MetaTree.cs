using System.Collections.Generic;
using UnityEngine;

namespace AstralKin.Meta
{
    /// <summary>별빛 나무의 갈래 (색과 이름).</summary>
    public enum TreeBranch { Trunk, Attack, Survival, Explore, Tech }

    /// <summary>노드 종류. 고르기는 하데스 "밤의 거울"처럼 둘 중 하나, 큰 별은 아이작처럼 판을 바꾸는 큰 효과.</summary>
    public enum TreeNodeKind { Root, Stat, Unlock, Choice, Keystone }

    /// <summary>노드가 판에 주는 효과. 같은 효과를 가진 노드는 값을 더한다 (MetaTree.Value).</summary>
    public enum TreeEffect
    {
        None,
        // 줄기
        StarlightGain, StartCurrency,
        // 공격
        Attack, CritChance, AttackSpeed, CritDamage, LowHealthDamage, BossDamage, NonBossDamage, FightStartFury,
        // 생존
        MaxHealth, Heal, Defense, RoomClearHeal, MoveSpeed, SoloRevive, SecondHeart,
        // 탐험
        ShopSlot, FreeReroll, CoinFind, StartItem, TreasureChoice, ShopDiscount, Luck, ItemBundle, StarWish,
        // 기술
        StardustMax, StardustRegen, SkillCooldown, EvoPreview, DashCharge, DashCooldown, HurtInvulnerable, DashFury,
        // ---- 12/4 2차 (위로 한 층 더) ----
        FirstStrike, Combo, EliteDamage, CloseDamage, FarDamage, Supernova,
        Lifesteal, Regen, LastStand, StarShield, BossHeal, Unyielding,
        Interest, BossLoot, StartPotion, StartStone, MapFunds, BossStarlight, GoldenRain,
        PhysicalAttack, MagicAttack, DashDistance, SkillEcho, StardustOnKill, FullSky
    }

    /// <summary>나무 노드 하나 (데이터).</summary>
    public class TreeNode
    {
        public string Id;
        public string Name;
        /// <summary>효과 설명. {0}에 지금 값(단계 × 단계당 값)이 들어간다.</summary>
        public string Desc;
        /// <summary>판 밖 화면에 보이는 짧은 이야기 (없으면 비움).</summary>
        public string Flavor = "";
        public TreeBranch Branch;
        public TreeNodeKind Kind;
        public TreeEffect Effect;
        public float PerLevel = 1f;
        public int MaxLevel = 1;
        public int BaseCost;
        public int StepCost;
        /// <summary>이 노드를 사려면 먼저 1단계 이상 있어야 하는 노드 (고르기 짝이면 짝 이름).</summary>
        public string Parent;
        /// <summary>고르기 노드의 짝 이름 (같은 짝 안에서 하나만 켜진다).</summary>
        public string Pair;
        /// <summary>화면 위치 (칸 단위, 왼쪽 아래 0,0).</summary>
        public Vector2 Pos;
        /// <summary>아이콘으로 쓸 아이템 (에셋 파일 이름).</summary>
        public string IconItem;
        /// <summary>아직 효과를 만들지 못했으면 이유 (살 수 없다).</summary>
        public string NotReady;
        /// <summary>아이템 묶음: 단계마다 열리는 아이템 이름 앞부분 (에셋 파일 이름).</summary>
        public string[][] Bundles;

        /// <summary>다음 단계 값 (지금 단계 levelNow에서 하나 올릴 때).</summary>
        public int Cost(int levelNow) => BaseCost + StepCost * Mathf.Max(0, levelNow);
        public string DescribeValue(int level) => string.Format(Desc, (level * PerLevel).ToString("0.##"));
    }

    /// <summary>
    /// 영구 성장 "별빛 나무" (NK 12/4 요청: 세피리아·하데스·아이작처럼 다양한 효과를 나무줄기 노드로). 1차 38개 + 2차 26개 = 64개.
    /// 12/8 NK "너무 강력한 효과는 너프": 별의 분노·끝장 내기·두 번째 심장·혼자 부활·초신성·별빛 방패·불굴·별빛 이자·가득 찬 하늘 등 25개 노드 값을 낮췄다 (TEMP).
    /// - 뿌리(별의 씨앗)에서 줄기 2마디가 자라고, 위에서 공격·생존·탐험·기술 4갈래로 갈라진다.
    /// - 노드는 앞 노드(Parent)를 1단계 이상 산 뒤에 살 수 있다. 값은 별빛.
    /// - 수치 노드(여러 단계), 해금 노드(한 번), 고르기 노드(하데스 "밤의 거울": 짝 중 하나만 켜짐, 마을에서 무료로 바꿈),
    ///   큰 별 노드(아이작식 판을 바꾸는 효과)가 섞여 있다.
    /// - 예전 "영구 강화 6종"과 "선택지 해금 12개"는 모두 노드로 옮겼다 (같은 이름의 저장 값은 그대로 이어진다, MetaData.Fix).
    /// TEMP: 노드 이름·값·별빛 값·위치는 기획서에 없어서 넣은 임시값이다.
    /// 12/9 밸런스 (NK 요청, TEMP): 쉼표 4 → 2%, 별빛 호흡 1 → 0.5, 별의 갈증 0.5 → 0.3%. E 회복(10%·12초)과 별가루 재생(초당 1)을 낮춘 뒤로
    /// 가만히 있어도 차는 회복이 E보다 커져서 맞췄다 (쉼표 3단은 맵 하나에서 방 8개 = 체력 96%였다).
    /// </summary>
    public static class MetaTree
    {
        public const string RootId = "root";

        // 예전 해금 id (저장 값과 같다)
        public const string StartItem = "start_item";
        public const string FreeReroll = "free_reroll";
        public const string ShopSlot = "shop_slot";
        public const string EvoPreview = "evo_preview";
        public const string TreasureChoice = "treasure_choice";
        public const string SoloRevive = "solo_revive";

        static string[] Pre(params string[] p) => p;

        public static readonly TreeNode[] Nodes =
        {
            // ---- 줄기 ----
            new TreeNode { Id = RootId, Name = "별의 씨앗", Desc = "별빛 나무의 뿌리. 여기서 모든 갈래가 자란다", Branch = TreeBranch.Trunk, Kind = TreeNodeKind.Root,
                Pos = new Vector2(6f, 0f), IconItem = "Item_M07_StellarCradle" },
            new TreeNode { Id = "starlight", Name = "별빛 수액", Desc = "판이 끝날 때 받는 별빛 +{0}%", Branch = TreeBranch.Trunk, Kind = TreeNodeKind.Stat, Effect = TreeEffect.StarlightGain,
                PerLevel = 5f, MaxLevel = 4, BaseCost = 20, StepCost = 20, Parent = RootId, Pos = new Vector2(6f, 1f), IconItem = "Item_C15_StarCandyJar" },
            new TreeNode { Id = "start_currency", Name = "나이테", Desc = "판을 시작할 때 재화 +{0}", Branch = TreeBranch.Trunk, Kind = TreeNodeKind.Stat, Effect = TreeEffect.StartCurrency,
                PerLevel = 15f, MaxLevel = 5, BaseCost = 20, StepCost = 20, Parent = "starlight", Pos = new Vector2(6f, 2f), IconItem = "Item_C13_StardustPouch" },

            // ---- 공격: 별검 가지 ----
            new TreeNode { Id = "atk", Name = "별의 날", Desc = "물리·마법 공격력 +{0}%", Branch = TreeBranch.Attack, Kind = TreeNodeKind.Stat, Effect = TreeEffect.Attack,
                PerLevel = 3f, MaxLevel = 5, BaseCost = 20, StepCost = 20, Parent = "start_currency", Pos = new Vector2(4.6f, 3.1f), IconItem = "Item_R09_SwordManual" },
            new TreeNode { Id = "crit_chance", Name = "치명의 별빛", Desc = "치명타 확률 +{0}%", Branch = TreeBranch.Attack, Kind = TreeNodeKind.Stat, Effect = TreeEffect.CritChance,
                PerLevel = 2f, MaxLevel = 3, BaseCost = 30, StepCost = 20, Parent = "atk", Pos = new Vector2(3.9f, 4.1f), IconItem = "Item_C27_SunspotLens" },
            new TreeNode { Id = "atk_speed", Name = "빠른 손", Desc = "공격 속도 +{0}%", Branch = TreeBranch.Attack, Kind = TreeNodeKind.Stat, Effect = TreeEffect.AttackSpeed,
                PerLevel = 4f, MaxLevel = 3, BaseCost = 30, StepCost = 20, Parent = "atk", Pos = new Vector2(5.1f, 4.2f), IconItem = "Item_C19_CometFeather" },
            new TreeNode { Id = "crit_damage", Name = "깊은 상처", Desc = "치명타 피해 +{0}%", Branch = TreeBranch.Attack, Kind = TreeNodeKind.Stat, Effect = TreeEffect.CritDamage,
                PerLevel = 10f, MaxLevel = 3, BaseCost = 40, StepCost = 25, Parent = "crit_chance", Pos = new Vector2(3.6f, 5.1f), IconItem = "Item_R10_Icicle" },
            new TreeNode { Id = "execute", Name = "끝장 내기", Desc = "체력이 30% 아래인 적에게 주는 피해 +{0}%", Branch = TreeBranch.Attack, Kind = TreeNodeKind.Unlock, Effect = TreeEffect.LowHealthDamage,
                PerLevel = 15f, MaxLevel = 1, BaseCost = 70, Parent = "atk_speed", Pos = new Vector2(5.1f, 5.2f), IconItem = "Item_R21_VoidEye" },
            new TreeNode { Id = "hunter_boss", Name = "보스 사냥꾼", Desc = "보스에게 주는 피해 +{0}%", Branch = TreeBranch.Attack, Kind = TreeNodeKind.Choice, Effect = TreeEffect.BossDamage,
                PerLevel = 15f, MaxLevel = 1, BaseCost = 80, Parent = "crit_damage", Pair = "hunter", Pos = new Vector2(3.1f, 6.1f), IconItem = "Item_L05_BigDipperScabbard" },
            new TreeNode { Id = "hunter_horde", Name = "무리 사냥꾼", Desc = "보스가 아닌 적에게 주는 피해 +{0}%", Branch = TreeBranch.Attack, Kind = TreeNodeKind.Choice, Effect = TreeEffect.NonBossDamage,
                PerLevel = 10f, MaxLevel = 1, BaseCost = 80, Parent = "crit_damage", Pair = "hunter", Pos = new Vector2(4.1f, 6.1f), IconItem = "Item_R14_MeteorShowerBracelet" },
            new TreeNode { Id = "fury", Name = "별의 분노", Desc = "싸움이 시작되고 6초 동안 주는 피해 +{0}%", Flavor = "큰 별: 방에 들어서는 순간 별이 타오른다",
                Branch = TreeBranch.Attack, Kind = TreeNodeKind.Keystone, Effect = TreeEffect.FightStartFury,
                PerLevel = 20f, MaxLevel = 1, BaseCost = 150, Parent = "execute", Pos = new Vector2(5.2f, 6.9f), IconItem = "Item_M06_ImpactShard" },

            // ---- 생존: 달빛 가지 ----
            new TreeNode { Id = "hp", Name = "질긴 별빛", Desc = "최대 체력 +{0}%", Branch = TreeBranch.Survival, Kind = TreeNodeKind.Stat, Effect = TreeEffect.MaxHealth,
                PerLevel = 5f, MaxLevel = 4, BaseCost = 20, StepCost = 20, Parent = "start_currency", Pos = new Vector2(7.4f, 3.1f), IconItem = "Item_C16_MoonlightPebble" },
            new TreeNode { Id = "heal", Name = "치유의 달", Desc = "받는 회복량 +{0}%", Branch = TreeBranch.Survival, Kind = TreeNodeKind.Stat, Effect = TreeEffect.Heal,
                PerLevel = 5f, MaxLevel = 4, BaseCost = 20, StepCost = 20, Parent = "hp", Pos = new Vector2(6.9f, 4.2f), IconItem = "Item_P01_StarlightPotion" },
            new TreeNode { Id = "defense", Name = "별껍질", Desc = "받는 피해 -{0}%", Branch = TreeBranch.Survival, Kind = TreeNodeKind.Stat, Effect = TreeEffect.Defense,
                PerLevel = 3f, MaxLevel = 3, BaseCost = 30, StepCost = 20, Parent = "hp", Pos = new Vector2(8.1f, 4.1f), IconItem = "Item_L06_FullMoonMirror" },
            new TreeNode { Id = "room_heal", Name = "쉼표", Desc = "싸움이 있는 방을 깨면 최대 체력의 {0}% 회복", Branch = TreeBranch.Survival, Kind = TreeNodeKind.Stat, Effect = TreeEffect.RoomClearHeal,
                PerLevel = 2f, MaxLevel = 3, BaseCost = 30, StepCost = 25, Parent = "heal", Pos = new Vector2(6.9f, 5.2f), IconItem = "Item_P03_MoonlightSalve" },
            new TreeNode { Id = SoloRevive, Name = "혼자일 때 부활", Desc = "혼자 하는 판에서 한 번, 쓰러지면 체력 30%로 일어난다", Branch = TreeBranch.Survival, Kind = TreeNodeKind.Unlock, Effect = TreeEffect.SoloRevive,
                MaxLevel = 1, BaseCost = 90, Parent = "defense", Pos = new Vector2(8.4f, 5.1f), IconItem = "Item_R11_TwinStarPendant" },
            new TreeNode { Id = "guard_steel", Name = "강철 피부", Desc = "받는 피해 -{0}%", Branch = TreeBranch.Survival, Kind = TreeNodeKind.Choice, Effect = TreeEffect.Defense,
                PerLevel = 8f, MaxLevel = 1, BaseCost = 80, Parent = SoloRevive, Pair = "guard", Pos = new Vector2(7.9f, 6.1f), IconItem = "Item_R20_GravityWeight" },
            new TreeNode { Id = "guard_swift", Name = "날쌘 발", Desc = "이동 속도 +{0}%", Branch = TreeBranch.Survival, Kind = TreeNodeKind.Choice, Effect = TreeEffect.MoveSpeed,
                PerLevel = 10f, MaxLevel = 1, BaseCost = 80, Parent = SoloRevive, Pair = "guard", Pos = new Vector2(8.9f, 6.1f), IconItem = "Item_R19_SolarWindCloak" },
            new TreeNode { Id = "second_heart", Name = "두 번째 심장", Desc = "판마다 한 번, 쓰러지면 체력 {0}%로 일어난다 (협동에서도)", Flavor = "큰 별: 꺼진 별이 한 번 더 빛난다",
                Branch = TreeBranch.Survival, Kind = TreeNodeKind.Keystone, Effect = TreeEffect.SecondHeart,
                PerLevel = 30f, MaxLevel = 1, BaseCost = 180, Parent = "room_heal", Pos = new Vector2(6.8f, 6.9f), IconItem = "Item_M04_HeartOfFirstStar" },

            // ---- 탐험: 혜성 가지 ----
            new TreeNode { Id = ShopSlot, Name = "상점 칸 +1", Desc = "상점에 물건이 {0}개 더 놓인다", Branch = TreeBranch.Explore, Kind = TreeNodeKind.Unlock, Effect = TreeEffect.ShopSlot,
                MaxLevel = 1, BaseCost = 70, Parent = "start_currency", Pos = new Vector2(9.7f, 3f), IconItem = "Item_C14_TwinkleButton" },
            new TreeNode { Id = FreeReroll, Name = "첫 리롤 무료", Desc = "상점마다 첫 리롤이 무료다", Branch = TreeBranch.Explore, Kind = TreeNodeKind.Unlock, Effect = TreeEffect.FreeReroll,
                MaxLevel = 1, BaseCost = 50, Parent = ShopSlot, Pos = new Vector2(10.8f, 3.6f), IconItem = "Item_C18_RabbitBell" },
            new TreeNode { Id = "coin_find", Name = "반짝이 줍기", Desc = "재화를 주울 때 {0}% 확률로 1개 더", Branch = TreeBranch.Explore, Kind = TreeNodeKind.Stat, Effect = TreeEffect.CoinFind,
                PerLevel = 10f, MaxLevel = 3, BaseCost = 30, StepCost = 20, Parent = ShopSlot, Pos = new Vector2(9.5f, 4.2f), IconItem = "Item_C21_CometTailThread" },
            new TreeNode { Id = StartItem, Name = "시작 아이템", Desc = "판을 시작할 때 아이템 3개 중 1개를 고른다", Branch = TreeBranch.Explore, Kind = TreeNodeKind.Unlock, Effect = TreeEffect.StartItem,
                MaxLevel = 1, BaseCost = 80, Parent = FreeReroll, Pos = new Vector2(11.4f, 4.6f), IconItem = "Item_S03_LittleStarCloak" },
            new TreeNode { Id = "trade_friend", Name = "상인의 친구", Desc = "상점 값 -{0}%", Branch = TreeBranch.Explore, Kind = TreeNodeKind.Choice, Effect = TreeEffect.ShopDiscount,
                PerLevel = 15f, MaxLevel = 1, BaseCost = 80, Parent = "coin_find", Pair = "trade", Pos = new Vector2(9.1f, 5.3f), IconItem = "Item_C24_GalaxyRibbon" },
            new TreeNode { Id = "trade_luck", Name = "보물 감각", Desc = "행운 +{0} (보상이 한 등급 위로 나올 확률이 오른다)", Branch = TreeBranch.Explore, Kind = TreeNodeKind.Choice, Effect = TreeEffect.Luck,
                PerLevel = 10f, MaxLevel = 1, BaseCost = 80, Parent = "coin_find", Pair = "trade", Pos = new Vector2(10.1f, 5.3f), IconItem = "Item_C23_MistBead" },
            new TreeNode { Id = TreasureChoice, Name = "보물 선택지 +1", Desc = "보물의 방에서 고를 아이템이 하나 더 나온다", Branch = TreeBranch.Explore, Kind = TreeNodeKind.Unlock, Effect = TreeEffect.TreasureChoice,
                MaxLevel = 1, BaseCost = 70, Parent = StartItem, Pos = new Vector2(12.3f, 5.3f), IconItem = "Item_R22_DarkCompass",
                NotReady = "고르기 화면이 카드 3장까지만 그려서 아직 만들지 못했다" },
            new TreeNode { Id = "bundle_pos", Name = "도감: 자리 효과", Desc = "자리 효과 아이템 묶음 {0}개가 나오기 시작한다 (한 단계에 5개씩)", Branch = TreeBranch.Explore, Kind = TreeNodeKind.Stat, Effect = TreeEffect.ItemBundle,
                PerLevel = 1f, MaxLevel = 4, BaseCost = 40, StepCost = 0, Parent = StartItem, Pos = new Vector2(11.2f, 5.9f), IconItem = "Item_R12_ConstellationMap",
                Bundles = new[]
                {
                    Pre("Item_L11_", "Item_L12_", "Item_L13_", "Item_L14_", "Item_L15_"),
                    Pre("Item_L16_", "Item_L17_", "Item_L18_", "Item_L19_", "Item_L20_"),
                    Pre("Item_L21_", "Item_L22_", "Item_L23_", "Item_L24_", "Item_L25_"),
                    Pre("Item_L26_", "Item_L27_", "Item_L28_", "Item_L29_", "Item_L30_")
                } },
            new TreeNode { Id = "bundle_legend", Name = "도감: 전설", Desc = "전설 아이템 6개가 나오기 시작한다", Branch = TreeBranch.Explore, Kind = TreeNodeKind.Unlock, Effect = TreeEffect.ItemBundle,
                MaxLevel = 1, BaseCost = 60, Parent = "bundle_pos", Pos = new Vector2(11.7f, 6.8f), IconItem = "Item_L08_MilkyWayCrown",
                Bundles = new[] { Pre("Item_L05_", "Item_L06_", "Item_L07_", "Item_L08_", "Item_L09_", "Item_L10_") } },
            new TreeNode { Id = "bundle_mythic", Name = "도감: 신화", Desc = "신화 아이템 4개가 나오기 시작한다 (핵에 넣으면 깨어난다)", Branch = TreeBranch.Explore, Kind = TreeNodeKind.Unlock, Effect = TreeEffect.ItemBundle,
                MaxLevel = 1, BaseCost = 80, Parent = "bundle_legend", Pos = new Vector2(12.6f, 6.9f), IconItem = "Item_M05_FarSideKey",
                Bundles = new[] { Pre("Item_M04_", "Item_M05_", "Item_M06_", "Item_M07_") } },
            new TreeNode { Id = "star_wish", Name = "별똥별 소원", Desc = "판을 시작할 때 희귀 이상 아이템 하나를 받는다", Flavor = "큰 별: 떨어지는 별에 빈 소원이 이루어진다",
                Branch = TreeBranch.Explore, Kind = TreeNodeKind.Keystone, Effect = TreeEffect.StarWish,
                PerLevel = 1f, MaxLevel = 1, BaseCost = 160, Parent = "trade", Pos = new Vector2(9.6f, 6.6f), IconItem = "Item_L07_CometHeart" },

            // ---- 기술: 성운 가지 ----
            new TreeNode { Id = "stardust", Name = "별가루 그릇", Desc = "별가루 최대 +{0}", Branch = TreeBranch.Tech, Kind = TreeNodeKind.Stat, Effect = TreeEffect.StardustMax,
                PerLevel = 5f, MaxLevel = 4, BaseCost = 20, StepCost = 20, Parent = "start_currency", Pos = new Vector2(2.3f, 3f), IconItem = "Item_R15_NebulaLantern" },
            new TreeNode { Id = "stardust_regen", Name = "별가루 샘", Desc = "별가루 재생 +{0}%", Branch = TreeBranch.Tech, Kind = TreeNodeKind.Stat, Effect = TreeEffect.StardustRegen,
                PerLevel = 10f, MaxLevel = 3, BaseCost = 30, StepCost = 20, Parent = "stardust", Pos = new Vector2(1.2f, 3.6f), IconItem = "Item_P05_NebulaMistFlask" },
            new TreeNode { Id = "skill_cd", Name = "별자리 연습", Desc = "Q·E 재사용 대기시간 -{0}%", Branch = TreeBranch.Tech, Kind = TreeNodeKind.Stat, Effect = TreeEffect.SkillCooldown,
                PerLevel = 5f, MaxLevel = 3, BaseCost = 30, StepCost = 25, Parent = "stardust", Pos = new Vector2(2.5f, 4.2f), IconItem = "Item_C30_BlackHourglass" },
            new TreeNode { Id = EvoPreview, Name = "진화 미리 보기", Desc = "맵을 시작할 때 다음 진화 선택지를 알려 준다", Branch = TreeBranch.Tech, Kind = TreeNodeKind.Unlock, Effect = TreeEffect.EvoPreview,
                MaxLevel = 1, BaseCost = 40, Parent = "stardust_regen", Pos = new Vector2(0.6f, 4.6f), IconItem = "Item_E01_EvolutionStone" },
            new TreeNode { Id = "dash_more", Name = "긴 꼬리", Desc = "대시 횟수 +{0}", Branch = TreeBranch.Tech, Kind = TreeNodeKind.Choice, Effect = TreeEffect.DashCharge,
                PerLevel = 1f, MaxLevel = 1, BaseCost = 80, Parent = "skill_cd", Pair = "dash", Pos = new Vector2(2f, 5.3f), IconItem = "Item_C29_ShadowString" },
            new TreeNode { Id = "dash_fast", Name = "빠른 꼬리", Desc = "대시 재사용 대기시간 -{0}%", Branch = TreeBranch.Tech, Kind = TreeNodeKind.Choice, Effect = TreeEffect.DashCooldown,
                PerLevel = 20f, MaxLevel = 1, BaseCost = 80, Parent = "skill_cd", Pair = "dash", Pos = new Vector2(3f, 5.3f), IconItem = "Item_P02_EnergyDrink" },
            new TreeNode { Id = "afterimage", Name = "잔상", Desc = "맞은 뒤 무적 시간 +{0}초", Branch = TreeBranch.Tech, Kind = TreeNodeKind.Stat, Effect = TreeEffect.HurtInvulnerable,
                PerLevel = 0.15f, MaxLevel = 2, BaseCost = 40, StepCost = 30, Parent = EvoPreview, Pos = new Vector2(0.9f, 5.9f), IconItem = "Item_C17_CrescentHairpin" },
            new TreeNode { Id = "dash_fury", Name = "별의 흐름", Desc = "대시한 뒤 1.5초 동안 주는 피해 +{0}%", Flavor = "큰 별: 꼬리를 그으며 지나간 자리에 힘이 남는다",
                Branch = TreeBranch.Tech, Kind = TreeNodeKind.Keystone, Effect = TreeEffect.DashFury,
                PerLevel = 15f, MaxLevel = 1, BaseCost = 150, Parent = "dash", Pos = new Vector2(2.4f, 6.6f), IconItem = "Item_R17_CoronaRing" },

            // ======== 12/4 2차: 갈래마다 위로 한 층 더 (NK: "노드 다양성을 더") ========

            // ---- 공격 ----
            new TreeNode { Id = "first_strike", Name = "첫 일격", Desc = "체력이 가득한 적에게 주는 피해 +{0}%", Branch = TreeBranch.Attack, Kind = TreeNodeKind.Unlock, Effect = TreeEffect.FirstStrike,
                PerLevel = 25f, MaxLevel = 1, BaseCost = 90, Parent = "hunter", Pos = new Vector2(3.7f, 7.3f), IconItem = "Item_C20_EmberMeteorite" },
            new TreeNode { Id = "combo", Name = "연타", Desc = "같은 적을 1.5초 안에 이어 때릴 때마다 피해 +{0}% (최대 5번 쌓임)", Branch = TreeBranch.Attack, Kind = TreeNodeKind.Stat, Effect = TreeEffect.Combo,
                PerLevel = 1f, MaxLevel = 3, BaseCost = 40, StepCost = 30, Parent = "first_strike", Pos = new Vector2(3.2f, 8.2f), IconItem = "Item_C26_FlareMatch" },
            new TreeNode { Id = "elite_hunter", Name = "엘리트 사냥꾼", Desc = "엘리트에게 주는 피해 +{0}%", Branch = TreeBranch.Attack, Kind = TreeNodeKind.Stat, Effect = TreeEffect.EliteDamage,
                PerLevel = 8f, MaxLevel = 2, BaseCost = 50, StepCost = 40, Parent = "first_strike", Pos = new Vector2(4.4f, 8.2f), IconItem = "Item_S01_StarChildSeal" },
            new TreeNode { Id = "range_close", Name = "맞붙기", Desc = "2칸 안의 가까운 적에게 주는 피해 +{0}%", Branch = TreeBranch.Attack, Kind = TreeNodeKind.Choice, Effect = TreeEffect.CloseDamage,
                PerLevel = 10f, MaxLevel = 1, BaseCost = 100, Parent = "combo", Pair = "range", Pos = new Vector2(2.8f, 9.2f), IconItem = "Item_R13_EclipseNecklace" },
            new TreeNode { Id = "range_far", Name = "저격", Desc = "4칸 밖의 먼 적에게 주는 피해 +{0}%", Branch = TreeBranch.Attack, Kind = TreeNodeKind.Choice, Effect = TreeEffect.FarDamage,
                PerLevel = 10f, MaxLevel = 1, BaseCost = 100, Parent = "combo", Pair = "range", Pos = new Vector2(3.8f, 9.2f), IconItem = "Item_R18_SunriseFlag" },
            new TreeNode { Id = "supernova", Name = "초신성", Desc = "적을 처치하면 그 자리가 터져 둘레의 적에게 물리공격력 {0}% 피해 (0.5초에 한 번)", Flavor = "큰 별: 죽어 가는 별은 가장 밝게 터진다",
                Branch = TreeBranch.Attack, Kind = TreeNodeKind.Keystone, Effect = TreeEffect.Supernova,
                PerLevel = 35f, MaxLevel = 1, BaseCost = 220, Parent = "elite_hunter", Pos = new Vector2(4.8f, 10.1f), IconItem = "Item_P04_MeteorFirecracker" },

            // ---- 생존 ----
            new TreeNode { Id = "lifesteal", Name = "별의 갈증", Desc = "흡혈 +{0}% (준 피해만큼 회복)", Branch = TreeBranch.Survival, Kind = TreeNodeKind.Stat, Effect = TreeEffect.Lifesteal,
                PerLevel = 0.3f, MaxLevel = 3, BaseCost = 40, StepCost = 30, Parent = "guard", Pos = new Vector2(8.4f, 7.2f), IconItem = "Item_L10_BlackHoleCore" },
            new TreeNode { Id = "regen", Name = "별빛 호흡", Desc = "5초마다 체력 +{0}", Branch = TreeBranch.Survival, Kind = TreeNodeKind.Stat, Effect = TreeEffect.Regen,
                PerLevel = 0.5f, MaxLevel = 3, BaseCost = 40, StepCost = 30, Parent = "lifesteal", Pos = new Vector2(7.5f, 8.1f), IconItem = "Item_C22_NebulaThread" },
            new TreeNode { Id = "last_stand", Name = "위기 감각", Desc = "체력이 30% 아래일 때 받는 피해 -{0}%", Branch = TreeBranch.Survival, Kind = TreeNodeKind.Unlock, Effect = TreeEffect.LastStand,
                PerLevel = 15f, MaxLevel = 1, BaseCost = 90, Parent = "lifesteal", Pos = new Vector2(8.8f, 8.1f), IconItem = "Item_R16_NebulaCloakPiece" },
            new TreeNode { Id = "ward_shield", Name = "별빛 방패", Desc = "싸움이 시작될 때마다 첫 피해 한 번을 절반으로 줄인다", Branch = TreeBranch.Survival, Kind = TreeNodeKind.Choice, Effect = TreeEffect.StarShield,
                PerLevel = 1f, MaxLevel = 1, BaseCost = 100, Parent = "regen", Pair = "ward", Pos = new Vector2(6.9f, 9.1f), IconItem = "Item_C25_SunbeamCharm" },
            new TreeNode { Id = "ward_vital", Name = "생명의 별", Desc = "최대 체력 +{0}%", Branch = TreeBranch.Survival, Kind = TreeNodeKind.Choice, Effect = TreeEffect.MaxHealth,
                PerLevel = 10f, MaxLevel = 1, BaseCost = 100, Parent = "regen", Pair = "ward", Pos = new Vector2(7.9f, 9.1f), IconItem = "Item_L07_CometHeart" },
            new TreeNode { Id = "boss_heal", Name = "승리의 숨", Desc = "보스를 잡으면 최대 체력의 {0}% 회복", Branch = TreeBranch.Survival, Kind = TreeNodeKind.Unlock, Effect = TreeEffect.BossHeal,
                PerLevel = 20f, MaxLevel = 1, BaseCost = 80, Parent = "last_stand", Pos = new Vector2(8.9f, 9.15f), IconItem = "Item_C28_EmptyBottle" },
            new TreeNode { Id = "unyielding", Name = "불굴", Desc = "맵마다 한 번, 쓰러질 만큼 맞아도 체력 1로 버틴다", Flavor = "큰 별: 꺼지기 직전의 별은 쉽게 꺼지지 않는다",
                Branch = TreeBranch.Survival, Kind = TreeNodeKind.Keystone, Effect = TreeEffect.Unyielding,
                PerLevel = 1f, MaxLevel = 1, BaseCost = 220, Parent = "boss_heal", Pos = new Vector2(8.4f, 10.1f), IconItem = "Item_R20_GravityWeight" },

            // ---- 탐험 ----
            new TreeNode { Id = "interest", Name = "별빛 이자", Desc = "싸움이 있는 방을 깨면 가진 재화의 {0}%를 더 받는다 (한 번에 최대 6)", Branch = TreeBranch.Explore, Kind = TreeNodeKind.Stat, Effect = TreeEffect.Interest,
                PerLevel = 2f, MaxLevel = 3, BaseCost = 40, StepCost = 30, Parent = "trade", Pos = new Vector2(10.6f, 7.4f), IconItem = "Item_C13_StardustPouch" },
            new TreeNode { Id = "boss_loot", Name = "보스 전리품", Desc = "보스를 잡으면 재화 +{0}", Branch = TreeBranch.Explore, Kind = TreeNodeKind.Unlock, Effect = TreeEffect.BossLoot,
                PerLevel = 40f, MaxLevel = 1, BaseCost = 70, Parent = "interest", Pos = new Vector2(10.3f, 8.3f), IconItem = "Item_L08_MilkyWayCrown" },
            new TreeNode { Id = "start_potion", Name = "비상 물약", Desc = "판을 시작할 때 별빛 물약 {0}개를 받는다", Branch = TreeBranch.Explore, Kind = TreeNodeKind.Stat, Effect = TreeEffect.StartPotion,
                PerLevel = 1f, MaxLevel = 2, BaseCost = 60, StepCost = 40, Parent = "interest", Pos = new Vector2(11.5f, 8.0f), IconItem = "Item_P01_StarlightPotion" },
            new TreeNode { Id = "start_stone", Name = "진화의 씨앗", Desc = "판을 시작할 때 진화의 돌 {0}개를 받는다", Branch = TreeBranch.Explore, Kind = TreeNodeKind.Unlock, Effect = TreeEffect.StartStone,
                PerLevel = 1f, MaxLevel = 1, BaseCost = 120, Parent = "start_potion", Pos = new Vector2(12.4f, 8.7f), IconItem = "Item_E01_EvolutionStone" },
            new TreeNode { Id = "funds_travel", Name = "여행 자금", Desc = "맵을 시작할 때마다 재화 +{0}", Branch = TreeBranch.Explore, Kind = TreeNodeKind.Choice, Effect = TreeEffect.MapFunds,
                PerLevel = 20f, MaxLevel = 1, BaseCost = 100, Parent = "boss_loot", Pair = "funds", Pos = new Vector2(10.0f, 9.3f), IconItem = "Item_C19_CometFeather" },
            new TreeNode { Id = "funds_harvest", Name = "별빛 수확", Desc = "보스를 잡을 때마다 별빛 +{0} (바로 쌓인다)", Branch = TreeBranch.Explore, Kind = TreeNodeKind.Choice, Effect = TreeEffect.BossStarlight,
                PerLevel = 5f, MaxLevel = 1, BaseCost = 100, Parent = "boss_loot", Pair = "funds", Pos = new Vector2(11.0f, 9.3f), IconItem = "Item_C15_StarCandyJar" },
            new TreeNode { Id = "golden_rain", Name = "황금 별비", Desc = "적을 처치하면 {0}% 확률로 재화 +3", Flavor = "큰 별: 별이 질 때마다 금빛 비가 내린다",
                Branch = TreeBranch.Explore, Kind = TreeNodeKind.Keystone, Effect = TreeEffect.GoldenRain,
                PerLevel = 10f, MaxLevel = 1, BaseCost = 200, Parent = "start_stone", Pos = new Vector2(12.0f, 9.9f), IconItem = "Item_S02_PowerOfStars" },

            // ---- 기술 ----
            new TreeNode { Id = "path_blade", Name = "검의 길", Desc = "물리 공격력 +{0}%", Branch = TreeBranch.Tech, Kind = TreeNodeKind.Choice, Effect = TreeEffect.PhysicalAttack,
                PerLevel = 6f, MaxLevel = 1, BaseCost = 100, Parent = "afterimage", Pair = "path", Pos = new Vector2(0.6f, 7.0f), IconItem = "Item_R09_SwordManual" },
            new TreeNode { Id = "path_star", Name = "별의 길", Desc = "마법 공격력 +{0}%", Branch = TreeBranch.Tech, Kind = TreeNodeKind.Choice, Effect = TreeEffect.MagicAttack,
                PerLevel = 6f, MaxLevel = 1, BaseCost = 100, Parent = "afterimage", Pair = "path", Pos = new Vector2(1.6f, 7.0f), IconItem = "Item_R15_NebulaLantern" },
            new TreeNode { Id = "dash_dist", Name = "긴 도약", Desc = "대시 거리 +{0}%", Branch = TreeBranch.Tech, Kind = TreeNodeKind.Stat, Effect = TreeEffect.DashDistance,
                PerLevel = 10f, MaxLevel = 2, BaseCost = 50, StepCost = 30, Parent = "dash_fury", Pos = new Vector2(2.5f, 7.6f), IconItem = "Item_C29_ShadowString" },
            new TreeNode { Id = "skill_echo", Name = "별의 메아리", Desc = "Q·E·R을 쓰면 3초 동안 공격 속도 +{0}%", Branch = TreeBranch.Tech, Kind = TreeNodeKind.Unlock, Effect = TreeEffect.SkillEcho,
                PerLevel = 15f, MaxLevel = 1, BaseCost = 90, Parent = "path", Pos = new Vector2(1.1f, 8.0f), IconItem = "Item_C30_BlackHourglass" },
            new TreeNode { Id = "stardust_kill", Name = "별가루 회수", Desc = "적을 처치하면 별가루 +{0}", Branch = TreeBranch.Tech, Kind = TreeNodeKind.Stat, Effect = TreeEffect.StardustOnKill,
                PerLevel = 1f, MaxLevel = 3, BaseCost = 40, StepCost = 30, Parent = "dash_dist", Pos = new Vector2(2.1f, 8.8f), IconItem = "Item_P05_NebulaMistFlask" },
            new TreeNode { Id = "full_sky", Name = "가득 찬 하늘", Desc = "맵을 시작할 때 R 게이지가 절반 차고, 싸움이 있는 방을 깰 때마다 R 게이지 +{0}%", Flavor = "큰 별: 하늘이 별로 가득 차면 쏟아진다",
                Branch = TreeBranch.Tech, Kind = TreeNodeKind.Keystone, Effect = TreeEffect.FullSky,
                PerLevel = 8f, MaxLevel = 1, BaseCost = 200, Parent = "skill_echo", Pos = new Vector2(1.3f, 9.7f), IconItem = "Item_L09_WhiteDwarfLamp" },
        };

        static Dictionary<string, TreeNode> byId;

        public static TreeNode Find(string id)
        {
            if (byId == null)
            {
                byId = new Dictionary<string, TreeNode>();
                foreach (var n in Nodes) byId[n.Id] = n;
            }
            return id != null && byId.TryGetValue(id, out var node) ? node : null;
        }

        /// <summary>그 짝의 노드 두 개.</summary>
        public static IEnumerable<TreeNode> PairNodes(string pair)
        {
            foreach (var n in Nodes) if (n.Pair == pair) yield return n;
        }

        public static string BranchName(TreeBranch b) =>
            b == TreeBranch.Attack ? "공격" : b == TreeBranch.Survival ? "생존" : b == TreeBranch.Explore ? "탐험" : b == TreeBranch.Tech ? "기술" : "줄기";

        public static string KindName(TreeNodeKind k) =>
            k == TreeNodeKind.Stat ? "수치" : k == TreeNodeKind.Unlock ? "해금" : k == TreeNodeKind.Choice ? "고르기" : k == TreeNodeKind.Keystone ? "큰 별" : "뿌리";

        /// <summary>효과가 켜져 있는 노드들의 값 합 (고르기는 고른 쪽만).</summary>
        public static float Value(TreeEffect effect)
        {
            float sum = 0f;
            foreach (var n in Nodes)
            {
                if (n.Effect != effect) continue;
                int level = MetaSave.ActiveLevel(n);
                if (level > 0) sum += level * n.PerLevel;
            }
            return sum;
        }

        public static bool Has(TreeEffect effect) => Value(effect) > 0f;
    }
}
