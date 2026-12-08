using AstralKin.Player;

namespace AstralKin.Inventory
{
    /// <summary>
    /// 줄기 일반 시너지 6종 (12/8 NK 요청: "일반 시너지 6종, 효과는 알아서, 줄기 끝에 글자, 그 줄기에 아이템 2개 이상이면 켜진다").
    /// - 줄기(바퀴살)마다 일반 시너지가 하나씩 정해져 있다 (바퀴살 번호 = 일반 시너지 번호). 화면에서는 줄기 끝 스탯 글자 위에 이름이 보인다.
    /// - 그 줄기의 네 고리 칸 + 핵에 아이템이 2개 이상 들어 있으면 켜진다. 태그는 상관없다 (어느 아이템이든 센다).
    ///   단계 = 아이템 수: 2개 2단 … 5개 5단 (12/8 NK "일반 시너지 5단": 핵은 모든 줄기의 다섯째 칸으로 센다).
    ///   이 캐릭터에게 효과가 없는 전용 아이템은 세지 않는다.
    /// - 12/8 NK: 효과를 전체적으로 너프했다 (새 5단이 예전 4단의 3분의 2쯤).
    /// - 특수 시너지(별·달·오로라·성운·태양·공허)의 "하나만 켜진다" 규칙과 상관없다. 일반 시너지는 여섯 줄기 모두 동시에 켜질 수 있다.
    /// - 고리를 돌리면 아이템이 다른 줄기로 옮겨 가서 줄기마다 개수가 바뀐다 (고리를 돌릴 이유 중 하나).
    /// TEMP: 이름·효과·수치·"줄기마다 고정" 방식 모두 기획서에 없어서 Claude가 정한 임시안이다. 효과는 이미 있는 능력치만 쓴다.
    /// </summary>
    public static class SpokeSynergies
    {
        /// <summary>일반 시너지 수 (= 줄기 수).</summary>
        public const int Count = OrbitInventory.Spokes;
        /// <summary>켜지는 최소 아이템 수.</summary>
        public const int MinTier = 2;
        /// <summary>가장 높은 단계 (한 줄기 네 고리 칸 + 핵이 모두 찼을 때).</summary>
        public const int MaxTier = OrbitInventory.Rings + 1;

        /// <summary>일반 시너지 이름 (바퀴살 순서: 0 공속, 1 물공, 2 마공, 3 방어, 4 치확, 5 행운 줄기). TEMP</summary>
        public static readonly string[] Names = { "혜성", "초신성", "별자리", "중력", "쌍성", "북극성" };

        // ---- 단계별 수치 (배열 번호 = 단계 2~5, 0·1은 쓰지 않음). 모두 TEMP, 12/8 너프 ----
        // 0 혜성 (공속 줄기)
        static readonly float[] CometAttackSpeed = { 0, 0, 3, 5, 7, 10 };      // 공격속도 +%
        static readonly float[] CometMoveSpeed = { 0, 0, 2, 3, 5, 6 };         // 이동속도 +%
        // 1 초신성 (물공 줄기)
        static readonly float[] NovaDamageAmp = { 0, 0, 2, 4, 6, 8 };          // 주는 피해 +%
        // 2 별자리 (마공 줄기)
        static readonly float[] ConstellationCooldown = { 0, 0, 3, 5, 7, 10 }; // 스킬 대기시간 -%
        static readonly float[] ConstellationStardust = { 0, 0, 5, 8, 12, 15 }; // 스타더스트 재생 +%
        // 3 중력 (방어 줄기)
        static readonly float[] GravityHealth = { 0, 0, 4, 6, 9, 12 };         // 최대 체력 +% (기본 체력 기준)
        static readonly float[] GravityRegen = { 0, 0, 0.5f, 1, 1.5f, 2 };            // 5초마다 체력 +
        // 4 쌍성 (치확 줄기)
        static readonly float[] BinaryCritDamage = { 0, 0, 8, 12, 18, 25 };     // 치명타 피해 +%
        // 5 북극성 (행운 줄기)
        static readonly float[] PolarisLuck = { 0, 0, 1, 2, 3, 5 };             // 행운 +
        static readonly float[] PolarisLifesteal = { 0, 0, 0.5f, 0.8f, 1.2f, 1.5f };  // 흡혈 +%

        /// <summary>그 단계의 효과 글 (단계 2~5). 설명창에 쓴다.</summary>
        public static string EffectText(int synergy, int tier)
        {
            if (tier < MinTier || tier > MaxTier) return "";
            switch (synergy)
            {
                case 0: return $"공격속도 +{CometAttackSpeed[tier]:0.#}%, 이동속도 +{CometMoveSpeed[tier]:0.#}%";
                case 1: return $"주는 피해 +{NovaDamageAmp[tier]:0.#}%";
                case 2: return $"스킬 대기시간 -{ConstellationCooldown[tier]:0.#}%, 스타더스트 재생 +{ConstellationStardust[tier]:0.#}%";
                case 3: return $"최대 체력 +{GravityHealth[tier]:0.#}%, 5초마다 체력 +{GravityRegen[tier]:0.#}";
                case 4: return $"치명타 피해 +{BinaryCritDamage[tier]:0.#}%";
                case 5: return $"행운 +{PolarisLuck[tier]:0.#}, 흡혈 +{PolarisLifesteal[tier]:0.#}%";
                default: return "";
            }
        }

        /// <summary>그 단계의 짧은 효과 글 (좁은 카드용, 예: "공속+3% 이속+2%").</summary>
        public static string ShortEffectText(int synergy, int tier)
        {
            if (tier < MinTier || tier > MaxTier) return "";
            switch (synergy)
            {
                case 0: return $"공속+{CometAttackSpeed[tier]:0.#}% 이속+{CometMoveSpeed[tier]:0.#}%";
                case 1: return $"피해+{NovaDamageAmp[tier]:0.#}%";
                case 2: return $"스킬대기-{ConstellationCooldown[tier]:0.#}% 별가루+{ConstellationStardust[tier]:0.#}%";
                case 3: return $"체력+{GravityHealth[tier]:0.#}% 재생+{GravityRegen[tier]:0.#}";
                case 4: return $"치명피해+{BinaryCritDamage[tier]:0.#}%";
                case 5: return $"행운+{PolarisLuck[tier]:0.#} 흡혈+{PolarisLifesteal[tier]:0.#}%";
                default: return "";
            }
        }

        /// <summary>
        /// 켜진 일반 시너지의 효과를 능력치에 더한다. PlayerInventory.Recalculate가 아이템 능력치를 다 넣은 뒤에 부른다.
        /// baseMaxHealth는 캐릭터 기본 최대 체력 (중력의 % 계산에 쓴다).
        /// </summary>
        public static void Apply(OrbitInventory orbit, PlayerBonuses b, float baseMaxHealth)
        {
            if (orbit == null || b == null) return;
            for (int s = 0; s < Count; s++)
            {
                int t = orbit.SpokeSynergyTier(s);
                if (t < MinTier) continue;
                switch (s)
                {
                    case 0:
                        b.AttackSpeedPercent += CometAttackSpeed[t];
                        b.MoveSpeedPercent += CometMoveSpeed[t];
                        break;
                    case 1:
                        b.DamageAmpPercent += NovaDamageAmp[t];
                        break;
                    case 2:
                        b.SkillCooldownReductionPercent += ConstellationCooldown[t];
                        b.StardustRegenPercent += ConstellationStardust[t];
                        break;
                    case 3:
                        b.MaxHealthBonus += baseMaxHealth * GravityHealth[t] / 100f;
                        b.HealthRegenPer5s += GravityRegen[t];
                        break;
                    case 4:
                        b.CritDamagePercent += BinaryCritDamage[t];
                        break;
                    case 5:
                        b.Luck += PolarisLuck[t];
                        b.LifestealPercent += PolarisLifesteal[t];
                        break;
                }
            }
        }
    }
}
