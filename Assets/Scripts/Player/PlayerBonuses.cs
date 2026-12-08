namespace AstralKin.Player
{
    /// <summary>
    /// 아이템으로 받는 보너스.
    /// - 궤도 인벤토리의 6축(%)과 아이템 능력치(ItemStat)를 인벤토리가 넣는다.
    /// - Temp로 시작하는 값은 잠깐 생기는 효과(치명타 뒤 이동속도 등)로, 아이템 효과(ItemEffects)가 매 프레임 넣는다.
    /// 이동·전투·체력 코드가 읽는다.
    /// </summary>
    public class PlayerBonuses
    {
        /// <summary>TEMP: 물리공격력·마법공격력의 기본값 (NK 12/1, 미정이라 임시값). 피해는 (공격력 / 이 값)배가 된다.</summary>
        public const float BaseAttack = 10f;

        /// <summary>공격: 주는 피해 +%</summary>
        public float DamagePercent;
        /// <summary>치명: 치명타 확률 %</summary>
        public float CritChancePercent;
        /// <summary>치명타가 났을 때 피해 배율</summary>
        public float CritMultiplier = 1.5f;
        /// <summary>속도: 이동 속도 +%</summary>
        public float MoveSpeedPercent;
        /// <summary>방어: 받는 피해 -%</summary>
        public float DamageReductionPercent;
        /// <summary>흡혈: 준 피해의 %만큼 체력 회복</summary>
        public float LifestealPercent;
        /// <summary>행운: 값만 저장 (보상 등급 올리기는 토끼 방울 효과로 따로 있다)</summary>
        public float Luck;

        // ---- 아이템 능력치 (ItemStat) ----
        /// <summary>물리공격력: 기본 공격·강공격·대시 피해</summary>
        public float PhysicalAttack = BaseAttack;
        /// <summary>마법공격력: Q·E·R과 아이템 발동 피해</summary>
        public float MagicAttack = BaseAttack;
        /// <summary>치명타피해 +% (치명타 배율에 더한다. 20이면 1.5배 → 1.7배)</summary>
        public float CritDamagePercent;
        /// <summary>피해증폭: 주는 피해 +% (공격 축과 따로 곱한다)</summary>
        public float DamageAmpPercent;
        /// <summary>공격속도 +%</summary>
        public float AttackSpeedPercent;
        /// <summary>체력 재생: 5초마다 회복하는 양</summary>
        public float HealthRegenPer5s;
        /// <summary>스타더스트 최대치 +</summary>
        public float StardustMaxBonus;
        /// <summary>스타더스트 재생 +%</summary>
        public float StardustRegenPercent;
        /// <summary>최대 체력 +</summary>
        public float MaxHealthBonus;

        // ---- 아이템 특수 효과 (궤도에 넣은 아이템) ----
        /// <summary>기본 공격 때 추가 검기의 피해 (기본 공격 피해의 %). 0이면 검기가 없다</summary>
        public float BasicAttackWavePercent;
        /// <summary>강공격 때 쏘는 얼음 개수. 0이면 없다</summary>
        public int HeavyIceShardCount;
        /// <summary>얼음 하나의 피해 (강공격 피해의 %)</summary>
        public float HeavyIceShardPercent;
        /// <summary>Q·E 재사용 대기시간 -%</summary>
        public float SkillCooldownReductionPercent;
        /// <summary>강공격 범위 +%</summary>
        public float HeavyRangePercent;
        // ---- 12/8 강공격 강화 아이템 (인벤토리가 넣는다) ----
        /// <summary>강공격 피해 +%</summary>
        public float HeavyDamagePercent;
        /// <summary>강공격 모으는 시간 -% (최대 70)</summary>
        public float HeavyChargeSpeedPercent;
        /// <summary>가득 모은 강공격은 반드시 치명타인지, 그때 치명타 피해 +%</summary>
        public bool HeavyFullCrit;
        public float HeavyFullCritDamagePercent;
        /// <summary>가득 모은 강공격의 충격파: 물리공격력 %, 반지름(유닛)</summary>
        public float HeavyShockwavePercent;
        public float HeavyShockwaveRadius;
        /// <summary>강공격을 모으는 동안 받는 피해 -%</summary>
        public float HeavyChargeGuardPercent;
        /// <summary>강공격이 반대쪽도 한 번 더 벨 때의 피해 %</summary>
        public float HeavyMirrorPercent;
        /// <summary>맞은 뒤 무적 시간 + (초)</summary>
        public float ExtraHurtInvulnerable;
        /// <summary>대시 횟수 +</summary>
        public int ExtraDashCharges;
        /// <summary>대시로 지나간 적에게 주는 피해 (물리공격력의 %). 0이면 없다</summary>
        public float DashPiercePercent;

        // ---- 잠깐 생기는 효과 (ItemEffects가 매 프레임 넣는다) ----
        /// <summary>이동속도 +% (치명타 뒤, 투명 등)</summary>
        public float TempMoveSpeedPercent;
        /// <summary>공격속도 +% (싸움 시작 직후 등)</summary>
        public float TempAttackSpeedPercent;
        /// <summary>피해증폭 +% (체력이 낮을 때 등)</summary>
        public float TempDamageAmpPercent;
        /// <summary>받는 피해 -% (소모품 등)</summary>
        public float TempDamageTakenReductionPercent;
        /// <summary>흡혈 +% (처치로 쌓이는 흡혈 등)</summary>
        public float TempLifestealPercent;

        // ---- 궤도 시너지 (12/2, SynergyEffects가 매 프레임 넣는다) ----
        /// <summary>주는 피해 +% (공허)</summary>
        public float SynergyDamageAmpPercent;
        /// <summary>이동속도 +% (달 은신)</summary>
        public float SynergyMoveSpeedPercent;
        /// <summary>받는 피해 -% (달 월식, 오로라 은하 횡단, 태양 한낮)</summary>
        public float SynergyDamageTakenReductionPercent;
        /// <summary>치명타 피해 +% (달 은신 공격)</summary>
        public float SynergyCritDamagePercent;
        /// <summary>마법공격력 +% (성운)</summary>
        public float SynergyMagicAttackPercent;
        /// <summary>대시 거리 +% (오로라)</summary>
        public float DashDistancePercent;
        /// <summary>대시 재사용 대기시간 -% (오로라)</summary>
        public float DashCooldownReductionPercent;
        /// <summary>대시 재사용 대기시간 -% (별빛 나무, 인벤토리가 넣는다. 오로라와 더한다)</summary>
        public float MetaDashCooldownReductionPercent;
        /// <summary>대시 거리 +% (별빛 나무 "긴 도약", 인벤토리가 넣는다. 오로라는 DashDistancePercent를 매 프레임 덮어써서 따로 둔다)</summary>
        public float MetaDashDistancePercent;
        /// <summary>잠깐 오르는 공격 속도 +% (별빛 나무 "별의 메아리", MetaHooks가 넣고 뺀다)</summary>
        public float MetaTempAttackSpeedPercent;
        /// <summary>대시 횟수 최소값 (오로라 4단: 3회). 0이면 없음</summary>
        public int MinDashCharges;
        /// <summary>대시로 지나간 적에게 주는 피해 (물리공격력 %, 오로라). 아이템(혜성의 심장)과 더한다</summary>
        public float SynergyDashDamagePercent;
        /// <summary>맞아도 히트스톱·경직이 없다 (오로라)</summary>
        public bool NoHurtStagger;
        /// <summary>대시하는 동안 내내 무적 (오로라 3단: 적 투사체도 통과)</summary>
        public bool DashFullInvulnerable;

        /// <summary>물리 피해 배율 (물리공격력 / 기본값).</summary>
        public float PhysicalMultiplier => PhysicalAttack / BaseAttack;
        /// <summary>마법 피해 배율 (마법공격력 / 기본값).</summary>
        public float MagicMultiplier => MagicAttack * (1f + SynergyMagicAttackPercent / 100f) / BaseAttack;
        /// <summary>치명타피해까지 넣은 치명타 배율.</summary>
        public float TotalCritMultiplier => CritMultiplier + (CritDamagePercent + SynergyCritDamagePercent) / 100f;
        /// <summary>공격 간격에 곱하는 값 (공격속도가 오르면 작아진다).</summary>
        public float AttackIntervalMultiplier => 1f / (1f + UnityEngine.Mathf.Max(-50f, AttackSpeedPercent + TempAttackSpeedPercent + MetaTempAttackSpeedPercent) / 100f);

        public void Clear()
        {
            DamagePercent = CritChancePercent = MoveSpeedPercent = DamageReductionPercent = LifestealPercent = Luck = 0f;
            CritMultiplier = 1.5f;
            PhysicalAttack = MagicAttack = BaseAttack;
            CritDamagePercent = DamageAmpPercent = AttackSpeedPercent = HealthRegenPer5s = StardustMaxBonus = StardustRegenPercent = MaxHealthBonus = 0f;
            BasicAttackWavePercent = HeavyIceShardPercent = 0f;
            HeavyIceShardCount = 0;
            SkillCooldownReductionPercent = HeavyRangePercent = ExtraHurtInvulnerable = DashPiercePercent = 0f;
            ExtraDashCharges = 0;
            HeavyDamagePercent = HeavyChargeSpeedPercent = HeavyFullCritDamagePercent = HeavyShockwavePercent = HeavyShockwaveRadius = HeavyChargeGuardPercent = HeavyMirrorPercent = 0f;
            HeavyFullCrit = false;
        }
    }
}
