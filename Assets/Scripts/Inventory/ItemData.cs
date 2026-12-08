using System;
using AstralKin.Player;
using UnityEngine;

namespace AstralKin.Inventory
{
    /// <summary>아이템 등급. 숫자가 클수록 높은 등급.</summary>
    public enum ItemGrade
    {
        /// <summary>일반</summary>
        Common = 0,
        /// <summary>희귀</summary>
        Rare = 1,
        /// <summary>전설</summary>
        Legendary = 2,
        /// <summary>신화</summary>
        Mythic = 3
    }

    /// <summary>
    /// 아이템 태그. 같은 태그를 줄 세우면 빙고가 된다 (7단계).
    /// TEMP: 임시 태그 6개 (별·달·유성·성운·태양·공허). 최종 6~8개는 2027-09-01까지 정한다. 저장된 번호가 바뀌지 않게 새 태그는 끝에 더한다.
    /// </summary>
    public enum ItemTag
    {
        None = 0,
        /// <summary>별</summary>
        Star = 1,
        /// <summary>달</summary>
        Moon = 2,
        /// <summary>오로라 (12/2 NK: 유성 → 오로라. 저장 번호 3은 그대로라 예전 유성 아이템이 모두 오로라가 된다)</summary>
        Aurora = 3,
        /// <summary>성운</summary>
        Nebula = 4,
        /// <summary>태양 (12/1 아이템 50종에서 더함)</summary>
        Sun = 5,
        /// <summary>공허 (12/1 아이템 50종에서 더함)</summary>
        Void = 6
    }

    /// <summary>
    /// 아이템 종류. 저장된 번호가 바뀌지 않게 새 종류는 끝에 더한다.
    /// 직업 전용(인장)은 따로 종류를 두지 않고, 궤도 아이템(Passive)에 classOnly를 켠 것이다.
    /// </summary>
    public enum ItemKind
    {
        /// <summary>패시브: 궤도에 넣으면 줄기 스탯·능력치·특수 효과를 주고, 시너지로 센다 (직업 전용 인장도 여기에 classOnly를 켠다)</summary>
        Passive = 0,
        /// <summary>소모품: 소모품 칸에 들어가고, 숫자 키로 쓴다</summary>
        Consumable = 1,
        /// <summary>진화의 돌: 보관함에 들어간다 (궤도·소모품 칸에는 못 넣는다). 3·4층 진화의 방에서 히든 진화를 열 때 쓴다 (9단계)</summary>
        EvolutionStone = 2
    }

    /// <summary>소모품을 쓰면 일어나는 일. 저장된 번호가 바뀌지 않게 새 효과는 끝에 더한다.</summary>
    public enum ConsumableEffect
    {
        /// <summary>최대 체력의 value%만큼 회복한다</summary>
        HealPercent = 0,
        /// <summary>R 스킬 게이지를 최대치의 value%만큼 채운다</summary>
        UltGaugePercent = 1,
        /// <summary>consumableSeconds초 동안 받는 피해가 value% 줄어든다 (달빛 연고)</summary>
        DamageGuard = 2,
        /// <summary>화면 안의 모든 적에게 물리공격력의 value%만큼 피해를 준다 (유성 폭죽)</summary>
        ScreenBlast = 3,
        /// <summary>consumableSeconds초 동안 투명해지고 이동속도가 value% 오른다 (성운 안개병)</summary>
        Stealth = 4
    }

    /// <summary>
    /// 아이템이 주는 능력치 (NK 12/1 목록 14가지). 궤도에 넣으면 어느 줄기에 넣든 그대로 더해진다.
    /// 저장된 번호가 바뀌지 않게 새 능력치는 끝에 더한다.
    /// </summary>
    public enum ItemStat
    {
        /// <summary>체력: 최대 체력 +</summary>
        MaxHealth = 0,
        /// <summary>방어력: 받는 피해 -% (TEMP: 1당 1%)</summary>
        Defense = 1,
        /// <summary>물리공격력 + (기본 공격·강공격 피해가 이 값에 비례한다)</summary>
        PhysicalAttack = 2,
        /// <summary>마법공격력 + (Q·E·R과 아이템 발동 피해가 이 값에 비례한다)</summary>
        MagicAttack = 3,
        /// <summary>치명타확률 +%</summary>
        CritChance = 4,
        /// <summary>치명타피해 +% (치명타 배율에 더한다)</summary>
        CritDamage = 5,
        /// <summary>피해증폭: 주는 피해 +%</summary>
        DamageAmp = 6,
        /// <summary>행운 +</summary>
        Luck = 7,
        /// <summary>이동속도 +%</summary>
        MoveSpeed = 8,
        /// <summary>스타더스트 최대치 +</summary>
        Stardust = 9,
        /// <summary>공격속도 +% (기본 공격 간격이 짧아진다)</summary>
        AttackSpeed = 10,
        /// <summary>흡혈: 준 피해의 %만큼 체력 회복</summary>
        Lifesteal = 11,
        /// <summary>체력 재생: 5초마다 체력 +</summary>
        HealthRegen = 12,
        /// <summary>스타더스트 재생 +%</summary>
        StardustRegen = 13
    }

    /// <summary>아이템 능력치 하나 (종류와 크기).</summary>
    [Serializable]
    public struct ItemStatBonus
    {
        public ItemStat stat;
        public float amount;

        public ItemStatBonus(ItemStat stat, float amount)
        {
            this.stat = stat;
            this.amount = amount;
        }

        static readonly string[] Names = { "체력", "방어력", "물리공격력", "마법공격력", "치명타확률", "치명타피해", "피해증폭", "행운", "이동속도", "스타더스트", "공격속도", "흡혈", "체력 재생", "스타더스트 재생" };

        /// <summary>화면에 보일 글 (예: 치명타확률 +5%).</summary>
        public string Text
        {
            get
            {
                string name = (int)stat >= 0 && (int)stat < Names.Length ? Names[(int)stat] : stat.ToString();
                switch (stat)
                {
                    case ItemStat.CritChance:
                    case ItemStat.CritDamage:
                    case ItemStat.DamageAmp:
                    case ItemStat.MoveSpeed:
                    case ItemStat.AttackSpeed:
                    case ItemStat.Lifesteal:
                    case ItemStat.StardustRegen:
                    case ItemStat.Defense:
                        return $"{name} +{amount:0.#}%";
                    case ItemStat.HealthRegen:
                        return $"{name} 5초마다 +{amount:0.#}";
                    default:
                        return $"{name} +{amount:0.#}";
                }
            }
        }
    }

    /// <summary>
    /// 궤도에 넣었을 때 능력치 말고 따로 생기는 효과. 저장된 번호가 바뀌지 않게 새 효과는 끝에 더한다.
    /// 궤도의 어느 칸(고리·바퀴살)에 있든 효과는 같다. 같은 효과 아이템을 여러 개 넣으면 수치가 더해진다.
    /// </summary>
    public enum ItemSpecial
    {
        None = 0,
        /// <summary>기본 공격 때 검기가 하나 더 나간다. specialValue = 검기 피해 (기본 공격 피해의 %)</summary>
        BasicAttackWave = 1,
        /// <summary>강공격(모아 베기) 때 얼음을 부채꼴로 쏜다. specialCount = 개수, specialValue = 개당 피해 (강공격 피해의 %)</summary>
        HeavyIceShards = 2,
        /// <summary>모든 축이 오른다. 넣은 바퀴살 축은 value만큼(빙고 배율 적용), 나머지 다섯 축은 specialValue만큼(배율 없음)</summary>
        AllAxes = 3,

        // ---- 12/1 아이템 50종 효과 (번호는 네이밍 시안 문서의 아이템 번호) ----
        /// <summary>01 별가루 주머니: 적을 처치하면 스타더스트 +specialValue</summary>
        KillStardust = 4,
        /// <summary>02 반짝 단추: 치명타가 나면 specialValue2초 동안 이동속도 +specialValue%</summary>
        CritHaste = 5,
        /// <summary>03 별사탕 병: 방을 클리어하면 체력 specialValue% 회복</summary>
        ClearHeal = 6,
        /// <summary>04 쌍둥이별 펜던트: 기본 공격이 specialValue% 확률로 한 번 더 나간다</summary>
        BasicRepeat = 7,
        /// <summary>05 별자리 지도: 같은 바퀴살에 있는 다른 아이템 수치 +specialValue%</summary>
        SpokeBoost = 8,
        /// <summary>06 북두칠성 검집: 기본 공격 specialCount번째마다 별 specialCount개가 사방으로 퍼진다 (개당 물리공격력 specialValue%)</summary>
        SeventhStars = 9,
        /// <summary>07 첫 번째 별의 심장: 판마다 한 번, 쓰러지면 체력 specialValue%로 일어나고 specialValue2초 무적</summary>
        ReviveOnce = 10,
        /// <summary>09 초승달 머리핀: 대시 뒤 다음 기본 공격 피해 +specialValue%</summary>
        DashEmpower = 11,
        /// <summary>10 토끼 방울: 보상이 한 등급 위로 나올 확률 +specialValue%</summary>
        GradeUp = 12,
        /// <summary>11 월식 목걸이: 체력이 specialValue2% 이하일 때 피해증폭 +specialValue%</summary>
        LowHealthAmp = 13,
        /// <summary>13 만월의 거울: 받은 피해의 specialValue%를 가장 가까운 적에게 되돌린다</summary>
        Reflect = 14,
        /// <summary>14 달의 뒷면 열쇠: 싸움이 시작되면 specialValue초 동안 투명, 투명할 때 첫 공격은 반드시 치명타</summary>
        RoomStealth = 15,
        /// <summary>16 불씨 운석: 기본 공격이 specialValue% 확률로 화상 (specialCount초 동안 초당 마법공격력 specialValue2%)</summary>
        Burn = 16,
        /// <summary>17 혜성 꼬리 실: 대시한 자리에 specialValue2초 동안 불길 (초당 마법공격력 specialValue%)</summary>
        FireTrail = 17,
        /// <summary>18 유성우 팔찌: 적을 처치하면 specialValue% 확률로 근처 적에게 작은 유성 (마법공격력 specialValue2%)</summary>
        KillMeteor = 18,
        /// <summary>20 혜성의 심장: 대시 횟수 +specialCount, 대시로 지나간 적에게 물리공격력 specialValue% 피해</summary>
        DashPierce = 19,
        /// <summary>21 대충돌의 파편: R을 쓰면 거대 유성도 떨어진다 (마법공격력 specialValue%, specialValue2초 기절)</summary>
        UltGiantMeteor = 20,
        /// <summary>23 안개 구슬: 맞은 뒤 무적 시간 +specialValue초</summary>
        HurtInvulnerable = 21,
        /// <summary>25 성운 등불: 몸 주위를 도는 성운 구슬 (닿은 적에게 마법공격력 specialValue%, 적 탄환을 막는다)</summary>
        NebulaOrb = 22,
        /// <summary>26 성운 망토 조각: 방마다 한 번 피해를 완전히 막는 보호막</summary>
        RoomShield = 23,
        /// <summary>27 은하수 왕관: Q·E 재사용 대기시간 -specialValue%</summary>
        SkillCooldown = 24,
        /// <summary>28 별이 태어나는 요람: 방을 클리어하면 specialValue% 확률로 일반 아이템 하나를 보관함에 받는다</summary>
        ClearItem = 25,
        /// <summary>30 홍염 성냥: 강공격 범위 +specialValue%</summary>
        HeavyRange = 26,
        /// <summary>32 코로나 고리: 반지름 specialValue2 안의 적에게 초당 마법공격력 specialValue% (열기)</summary>
        HeatAura = 27,
        /// <summary>33 일출 깃발: 싸움이 시작되고 specialValue2초 동안 공격속도 +specialValue%</summary>
        OpeningHaste = 28,
        /// <summary>34 태양풍 망토: 대시할 때 반지름 specialValue2 안의 적을 밀치고 적 탄환을 지운다</summary>
        DashRepel = 29,
        /// <summary>35 백색왜성 등잔: 기본 공격이 꿰뚫는 광선이 된다 (사거리 ×specialValue2, 피해 -specialValue%)</summary>
        BeamAttack = 30,
        /// <summary>36 빈 유리병: 적을 처치하면 specialValue% 확률로 스타더스트가 가득 찬다</summary>
        KillStardustFull = 31,
        /// <summary>37 그림자 끈: 맞힌 적이 specialValue2초 동안 specialValue% 느려진다</summary>
        HitSlow = 32,
        /// <summary>38 검은 모래시계: 체력이 specialCount% 아래로 떨어지면 주변 적이 specialValue2초 동안 specialValue% 느려진다 (방마다 한 번)</summary>
        LowHealthNova = 33,
        /// <summary>39 중력 추: 강공격이 맞힌 적을 끌어당긴다 (초당 specialValue유닛)</summary>
        HeavyPull = 34,
        /// <summary>40 공허의 눈: 검기·투사체가 적을 따라간다 (초당 specialValue도 꺾인다)</summary>
        Homing = 35,
        /// <summary>41 어둠 나침반: specialCount마리 처치마다 흡혈 +specialValue% (판마다 최대 +specialValue2%)</summary>
        KillLifesteal = 36,
        /// <summary>42 블랙홀의 핵: specialCount초마다 specialValue2초 동안 블랙홀 (끌어당기고 초당 마법공격력 specialValue%)</summary>
        BlackHole = 37,
        /// <summary>45 작은 별 망토: 대시가 끝나면 주위를 별빛으로 벤다 (물리공격력 specialValue%)</summary>
        DashStarSlash = 38,

        // ---- 자리 효과 (테스트 기획 Q13, 12/3). 궤도의 어느 칸에 있느냐에 따라 다른 칸을 키운다. 별자리 지도(SpokeBoost)도 자리 효과다 ----
        /// <summary>같은 고리의 양옆 칸 아이템 수치 +specialValue%</summary>
        NeighborBoost = 39,
        /// <summary>같은 고리의 다른 아이템 수치 +specialValue%</summary>
        RingBoost = 40,
        /// <summary>같은 줄기의 바로 안쪽·바깥쪽 칸 아이템 수치 +specialValue%</summary>
        RadialBoost = 41,
        /// <summary>붙어 있는 칸(양옆·안팎)의 같은 시너지 아이템 수치 +specialValue%</summary>
        SameTagBoost = 42,
        /// <summary>붙어 있는 칸(양옆·안팎)의 일반 등급 아이템 수치 +specialValue%</summary>
        CommonBoost = 43,
        /// <summary>양옆 칸이 비어 있으면 빈 칸 하나당 이 아이템 수치 +specialValue%</summary>
        LonelySelf = 44,
        /// <summary>붙어 있는 칸(양옆·안팎)에 아이템이 있으면 하나당 이 아이템 수치 +specialValue%</summary>
        CrowdSelf = 45,
        /// <summary>같은 고리 맞은편 칸 아이템 수치의 specialValue%를 이 줄기에도 더한다</summary>
        MirrorAxis = 46,
        /// <summary>같은 고리의 양옆 칸 아이템 능력치(stats) +specialValue%</summary>
        NeighborStats = 47,
        /// <summary>같은 줄기의 다른 아이템 능력치(stats) +specialValue%</summary>
        SpokeStats = 48,

        // ---- 12/8 NK "강공격 강화 아이템 여러 개" ----
        /// <summary>강공격 피해 +specialValue%</summary>
        HeavyDamage = 49,
        /// <summary>강공격 모으는 시간 -specialValue% (합쳐서 최대 70%)</summary>
        HeavyChargeSpeed = 50,
        /// <summary>강공격이 맞힌 적 하나당 별가루 +specialValue</summary>
        HeavyStardust = 51,
        /// <summary>가득 모은 강공격은 반드시 치명타, 치명타 피해 +specialValue%</summary>
        HeavyFullCrit = 52,
        /// <summary>가득 모은 강공격이 충격파를 일으킨다: 반지름 specialValue2 안의 적에게 물리공격력 specialValue%</summary>
        HeavyShockwave = 53,
        /// <summary>강공격에 맞은 적이 specialValue초 동안 기절</summary>
        HeavyStun = 54,
        /// <summary>강공격을 모으는 동안 받는 피해 -specialValue%</summary>
        HeavyChargeGuard = 55,
        /// <summary>강공격이 반대쪽도 한 번 더 벤다 (피해 specialValue%)</summary>
        HeavyMirror = 56
    }

    /// <summary>
    /// 바퀴살 6축 = 줄기 끝 기본 스탯 (12/2 NK). 바퀴살 칸에 넣은 아이템의 수치가 그 줄기의 스탯으로 들어간다.
    /// 저장 번호는 예전 6축(공격·치명·속도·방어·흡혈·행운)과 같은 자리다.
    /// </summary>
    public enum OrbitAxis
    {
        /// <summary>공격 속도 +%</summary>
        AttackSpeed = 0,
        /// <summary>물리 공격력 +%</summary>
        PhysicalAttack = 1,
        /// <summary>마법 공격력 +%</summary>
        MagicAttack = 2,
        /// <summary>방어력: 받는 피해 -% (방어 상한까지)</summary>
        Defense = 3,
        /// <summary>치명타 확률 +%</summary>
        CritChance = 4,
        /// <summary>행운</summary>
        Luck = 5
    }

    /// <summary>
    /// 아이템 하나. 패시브 아이템은 수치(value) 하나와 태그(시너지) 하나를 가진다.
    /// 수치는 넣은 줄기의 기본 스탯(공속·물공·마공·방어·치확·행운)으로 들어가고, 한 줄기에 같은 시너지가 모이면 특수 시너지 단계가 오른다 (12/2).
    /// 능력치(stats)와 특수 효과(special)는 어느 칸에 넣든 그대로 들어간다.
    /// 소모품은 value가 효과의 크기다 (예: 체력 회복 %).
    /// </summary>
    [CreateAssetMenu(menuName = "AstralKin/Item", fileName = "Item")]
    public class ItemData : ScriptableObject
    {
        public string displayName = "";
        [TextArea(1, 3)] public string description = "";
        public ItemKind kind = ItemKind.Passive;
        public ItemGrade grade = ItemGrade.Common;
        public ItemTag tag = ItemTag.None;
        [Tooltip("패시브: 넣은 줄기의 기본 스탯으로 들어갈 수치. 소모품: 효과의 크기 (예: 회복 %)")]
        public float value = 5f;
        [Tooltip("그림 (없으면 등급 색 상자로 보인다). 최종 그림은 SH")]
        public Sprite icon;

        [Header("직업 전용 (인장)")]
        [Tooltip("켜면 아래 캐릭터만 효과를 받는다. 다른 캐릭터도 얻을 수는 있지만 효과가 없다. 빙고에서는 어느 태그로도 인정된다 (와일드)")]
        public bool classOnly;
        public CharacterDefinition requiredCharacter;

        [Header("능력치 (궤도에 넣었을 때 그대로 더해진다)")]
        public ItemStatBonus[] stats = new ItemStatBonus[0];

        [Header("소모품")]
        public ConsumableEffect consumableEffect = ConsumableEffect.HealPercent;
        [Tooltip("시간이 있는 소모품 효과의 길이 (초)")]
        public float consumableSeconds;

        [Header("특수 효과 (궤도에 넣었을 때)")]
        public ItemSpecial special = ItemSpecial.None;
        [Tooltip("효과의 크기. 뜻은 효과마다 다르다 (ItemSpecial 설명 참고)")]
        public float specialValue;
        [Tooltip("두 번째 크기 (지속 시간, 반지름 등). 뜻은 효과마다 다르다")]
        public float specialValue2;
        [Tooltip("개수가 있는 효과의 개수 (예: 얼음 개수)")]
        public int specialCount = 1;

        [Header("신화: 핵에 넣으면 깨어난다 (테스트 기획 Q14)")]
        [Tooltip("핵 칸에 넣으면 이 아이템 대신 여기 넣은 아이템의 능력치와 특수 효과가 난다. 깨어난 모습은 아이템 목록(ItemDatabase)에 넣지 않는다")]
        public ItemData awakened;

        /// <summary>
        /// 아이템 id (에셋 파일 이름). 바닥 아이템(SH의 WorldItem)과 네트워크로 주고받을 때 쓴다.
        /// 출시 뒤에는 에셋 파일 이름을 바꾸지 않는다.
        /// </summary>
        public string Id => name;

        /// <summary>궤도에 넣을 수 있는 아이템인지 (패시브와 직업 전용).</summary>
        public bool IsOrbitItem => kind == ItemKind.Passive;

        /// <summary>이 캐릭터가 이 아이템의 효과를 받는지.</summary>
        public bool WorksFor(CharacterDefinition character) => !classOnly || requiredCharacter == null || requiredCharacter == character;

        /// <summary>빙고에서 어느 태그로도 인정되는지 (그 캐릭터에게 효과가 있는 인장).</summary>
        public bool IsWildFor(CharacterDefinition character) => classOnly && WorksFor(character);

        /// <summary>핵에 넣으면 깨어나는 아이템인지 (신화 등급이고 깨어난 모습이 있다).</summary>
        public bool CanAwaken => grade == ItemGrade.Mythic && awakened != null;

        /// <summary>자리 효과 아이템인지 (다른 칸을 키우거나, 둘레 칸에 따라 자기가 커진다).</summary>
        public bool IsPositionEffect => special == ItemSpecial.SpokeBoost || (special >= ItemSpecial.NeighborBoost && special <= ItemSpecial.SpokeStats);

        /// <summary>핵에서 깨어났을 때의 설명 (깨어나지 않는 아이템이면 빈 문자열).</summary>
        public string AwakenText
        {
            get
            {
                if (!CanAwaken) return "";
                string text = awakened.StatText;
                string sp = awakened.SpecialText;
                if (!string.IsNullOrEmpty(sp)) text = string.IsNullOrEmpty(text) ? sp : text + ", " + sp;
                return text;
            }
        }

        /// <summary>특수 효과 설명 (없으면 빈 문자열).</summary>
        public string SpecialText
        {
            get
            {
                switch (special)
                {
                    case ItemSpecial.BasicAttackWave: return $"기본 공격 때 검기가 하나 더 나간다 (피해 {specialValue:0.#}%)";
                    case ItemSpecial.HeavyIceShards: return $"강공격 때 얼음 {Mathf.Max(1, specialCount)}개를 부채꼴로 쏜다 (개당 피해 {specialValue:0.#}%)";
                    case ItemSpecial.AllAxes: return $"모든 줄기 스탯이 오른다 (넣은 줄기 +{value:0.#}, 나머지 줄기 +{specialValue:0.#})";
                    case ItemSpecial.KillStardust: return $"적을 처치하면 스타더스트 +{specialValue:0.#}";
                    case ItemSpecial.CritHaste: return $"치명타가 나면 {specialValue2:0.#}초 동안 이동속도 +{specialValue:0.#}%";
                    case ItemSpecial.ClearHeal: return $"방을 클리어하면 체력 {specialValue:0.#}% 회복";
                    case ItemSpecial.BasicRepeat: return $"기본 공격이 {specialValue:0.#}% 확률로 한 번 더 나간다";
                    case ItemSpecial.SpokeBoost: return $"자리 효과: 같은 줄기에 있는 다른 아이템 수치 +{specialValue:0.#}%";
                    case ItemSpecial.SeventhStars: return $"기본 공격 {Mathf.Max(1, specialCount)}번째마다 별 {Mathf.Max(1, specialCount)}개가 퍼진다 (개당 물리공격력 {specialValue:0.#}%)";
                    case ItemSpecial.ReviveOnce: return $"판마다 한 번, 쓰러지면 체력 {specialValue:0.#}%로 일어나고 {specialValue2:0.#}초 무적";
                    case ItemSpecial.DashEmpower: return $"대시 뒤 다음 기본 공격 피해 +{specialValue:0.#}%";
                    case ItemSpecial.GradeUp: return $"보상이 한 등급 위로 나올 확률 +{specialValue:0.#}%";
                    case ItemSpecial.LowHealthAmp: return $"체력이 {specialValue2:0.#}% 이하일 때 피해증폭 +{specialValue:0.#}%";
                    case ItemSpecial.Reflect: return $"받은 피해의 {specialValue:0.#}%를 가장 가까운 적에게 되돌린다";
                    case ItemSpecial.RoomStealth: return $"싸움이 시작되면 {specialValue:0.#}초 동안 투명, 투명할 때 첫 공격은 반드시 치명타";
                    case ItemSpecial.Burn: return $"기본 공격이 {specialValue:0.#}% 확률로 화상 ({Mathf.Max(1, specialCount)}초 동안 초당 마법공격력 {specialValue2:0.#}%)";
                    case ItemSpecial.FireTrail: return $"대시한 자리에 {specialValue2:0.#}초 동안 불길 (초당 마법공격력 {specialValue:0.#}%)";
                    case ItemSpecial.KillMeteor: return $"적을 처치하면 {specialValue:0.#}% 확률로 근처 적에게 작은 유성 (마법공격력 {specialValue2:0.#}%)";
                    case ItemSpecial.DashPierce: return $"대시 횟수 +{Mathf.Max(1, specialCount)}, 대시로 지나간 적에게 물리공격력 {specialValue:0.#}%";
                    case ItemSpecial.UltGiantMeteor: return $"R을 쓰면 거대 유성도 떨어진다 (마법공격력 {specialValue:0.#}%, {specialValue2:0.#}초 기절)";
                    case ItemSpecial.HurtInvulnerable: return $"맞은 뒤 무적 시간 +{specialValue:0.#}초";
                    case ItemSpecial.NebulaOrb: return $"몸 주위를 도는 성운 구슬 (마법공격력 {specialValue:0.#}%, 적 탄환을 막는다)";
                    case ItemSpecial.RoomShield: return "방마다 한 번 피해를 완전히 막는 보호막";
                    case ItemSpecial.SkillCooldown: return $"Q·E 재사용 대기시간 -{specialValue:0.#}%";
                    case ItemSpecial.ClearItem: return $"방을 클리어하면 {specialValue:0.#}% 확률로 일반 아이템을 받는다";
                    case ItemSpecial.HeavyRange: return $"강공격 범위 +{specialValue:0.#}%";
                    case ItemSpecial.HeatAura: return $"주변 열기: 가까운 적에게 초당 마법공격력 {specialValue:0.#}%";
                    case ItemSpecial.OpeningHaste: return $"싸움이 시작되고 {specialValue2:0.#}초 동안 공격속도 +{specialValue:0.#}%";
                    case ItemSpecial.DashRepel: return "대시할 때 주변 적을 밀치고 적 탄환을 지운다";
                    case ItemSpecial.BeamAttack: return $"기본 공격이 꿰뚫는 광선이 된다 (사거리 ×{specialValue2:0.#}, 피해 -{specialValue:0.#}%)";
                    case ItemSpecial.KillStardustFull: return $"적을 처치하면 {specialValue:0.#}% 확률로 스타더스트가 가득 찬다";
                    case ItemSpecial.HitSlow: return $"맞힌 적이 {specialValue2:0.#}초 동안 {specialValue:0.#}% 느려진다";
                    case ItemSpecial.LowHealthNova: return $"체력이 {Mathf.Max(1, specialCount)}% 아래로 떨어지면 주변 적이 {specialValue2:0.#}초 동안 {specialValue:0.#}% 느려진다 (방마다 한 번)";
                    case ItemSpecial.HeavyPull: return "강공격이 맞힌 적을 끌어당긴다";
                    case ItemSpecial.Homing: return "검기·투사체가 적을 따라간다";
                    case ItemSpecial.KillLifesteal: return $"{Mathf.Max(1, specialCount)}마리 처치마다 흡혈 +{specialValue:0.#}% (판마다 최대 +{specialValue2:0.#}%)";
                    case ItemSpecial.BlackHole: return $"{Mathf.Max(1, specialCount)}초마다 {specialValue2:0.#}초 동안 블랙홀 (끌어당기고 초당 마법공격력 {specialValue:0.#}%)";
                    case ItemSpecial.DashStarSlash: return $"대시가 끝나면 주위를 별빛으로 벤다 (물리공격력 {specialValue:0.#}%)";
                    case ItemSpecial.NeighborBoost: return $"자리 효과: 같은 고리의 양옆 칸 아이템 수치 +{specialValue:0.#}%";
                    case ItemSpecial.RingBoost: return $"자리 효과: 같은 고리의 다른 아이템 수치 +{specialValue:0.#}%";
                    case ItemSpecial.RadialBoost: return $"자리 효과: 같은 줄기의 바로 안쪽·바깥쪽 칸 아이템 수치 +{specialValue:0.#}%";
                    case ItemSpecial.SameTagBoost: return $"자리 효과: 붙어 있는 칸(양옆·안팎)의 같은 시너지 아이템 수치 +{specialValue:0.#}%";
                    case ItemSpecial.CommonBoost: return $"자리 효과: 붙어 있는 칸(양옆·안팎)의 일반 등급 아이템 수치 +{specialValue:0.#}%";
                    case ItemSpecial.LonelySelf: return $"자리 효과: 양옆 칸이 비어 있으면 빈 칸 하나당 이 아이템 수치 +{specialValue:0.#}%";
                    case ItemSpecial.CrowdSelf: return $"자리 효과: 붙어 있는 칸(양옆·안팎)에 아이템이 있으면 하나당 이 아이템 수치 +{specialValue:0.#}%";
                    case ItemSpecial.MirrorAxis: return $"자리 효과: 같은 고리 맞은편 칸 아이템 수치의 {specialValue:0.#}%를 이 줄기에도 더한다";
                    case ItemSpecial.NeighborStats: return $"자리 효과: 같은 고리의 양옆 칸 아이템 능력치 +{specialValue:0.#}%";
                    case ItemSpecial.SpokeStats: return $"자리 효과: 같은 줄기의 다른 아이템 능력치 +{specialValue:0.#}%";
                    case ItemSpecial.HeavyDamage: return $"강공격 피해 +{specialValue:0.#}%";
                    case ItemSpecial.HeavyChargeSpeed: return $"강공격을 {specialValue:0.#}% 더 빨리 모은다";
                    case ItemSpecial.HeavyStardust: return $"강공격이 맞힌 적 하나당 별가루 +{specialValue:0.#}";
                    case ItemSpecial.HeavyFullCrit: return $"가득 모은 강공격은 반드시 치명타, 그때 치명타 피해 +{specialValue:0.#}%";
                    case ItemSpecial.HeavyShockwave: return $"가득 모은 강공격이 충격파를 일으킨다 (주위 {specialValue2:0.#}칸, 물리공격력 {specialValue:0.#}%)";
                    case ItemSpecial.HeavyStun: return $"강공격에 맞은 적이 {specialValue:0.#}초 동안 기절한다";
                    case ItemSpecial.HeavyChargeGuard: return $"강공격을 모으는 동안 받는 피해 -{specialValue:0.#}%";
                    case ItemSpecial.HeavyMirror: return $"강공격이 반대쪽도 한 번 더 벤다 (피해 {specialValue:0.#}%)";
                    default: return "";
                }
            }
        }

        /// <summary>능력치 설명 (없으면 빈 문자열). 여러 개면 쉼표로 잇는다.</summary>
        public string StatText
        {
            get
            {
                if (stats == null || stats.Length == 0) return "";
                var parts = new string[stats.Length];
                for (int i = 0; i < stats.Length; i++) parts[i] = stats[i].Text;
                return string.Join(", ", parts);
            }
        }

        /// <summary>시너지 이름 (태그 순서: 없음, 별, 달, 오로라, 성운, 태양, 공허).</summary>
        public static readonly string[] SynergyNames = { "", "별", "달", "오로라", "성운", "태양", "공허" };

        /// <summary>
        /// 어느 시너지로 세는지 (12/8 NK: 상점·보상 카드에 시너지가 안 보여서 더했다). 궤도 아이템이 아니면 빈 문자열.
        /// 와일드(직업 전용 인장)는 어느 시너지로도 센다.
        /// </summary>
        public string SynergyLabel
        {
            get
            {
                if (kind != ItemKind.Passive) return "";
                if (classOnly) return "와일드 (모든 시너지)";
                int t = (int)tag;
                return t > 0 && t < SynergyNames.Length ? SynergyNames[t] + " 시너지" : "";
            }
        }

        /// <summary>소모품을 쓰면 일어나는 일 (12/8 NK: 상점에서 별빛 물약이 '수치 30'으로만 보여서 효과로 적는다).</summary>
        public string ConsumableText
        {
            get
            {
                if (kind != ItemKind.Consumable) return "";
                switch (consumableEffect)
                {
                    case ConsumableEffect.HealPercent: return $"마시면 최대 체력의 {value:0.#}%를 회복한다";
                    case ConsumableEffect.UltGaugePercent: return $"마시면 R 게이지가 {value:0.#}% 찬다";
                    case ConsumableEffect.DamageGuard: return $"{consumableSeconds:0.#}초 동안 받는 피해 -{value:0.#}%";
                    case ConsumableEffect.ScreenBlast: return $"화면 안의 모든 적에게 물리공격력 {value:0.#}% 피해";
                    case ConsumableEffect.Stealth: return $"{consumableSeconds:0.#}초 동안 투명해지고 이동속도 +{value:0.#}%";
                    default: return "";
                }
            }
        }

        /// <summary>궤도 아이템의 줄기 수치 (넣은 줄기 끝 기본 스탯에 더해지는 값). 상점 카드가 좁아서 짧게 적는다.</summary>
        public string AxisValueText => kind == ItemKind.Passive ? $"줄기 수치 +{value:0.#}" : "";

        /// <summary>
        /// 보상 카드·상점 카드·인벤토리에 보일 설명. 줄바꿈으로 잇는다.
        /// 궤도 아이템: 줄기 수치, 능력치, 특수 효과, 와일드 안내, 깨어남. 소모품: 효과와 쓰는 법. 진화의 돌: 쓰는 곳.
        /// </summary>
        public string SummaryText
        {
            get
            {
                string text = "";
                void Add(string line)
                {
                    if (string.IsNullOrEmpty(line)) return;
                    text = string.IsNullOrEmpty(text) ? line : text + "\n" + line;
                }
                switch (kind)
                {
                    case ItemKind.Consumable:
                        Add(ConsumableText);
                        Add("소모품 칸에 넣고 숫자 키(1~4)로 쓴다");
                        break;
                    case ItemKind.EvolutionStone:
                        Add("3·4맵 진화의 방에서 히든 진화를 열 때 쓴다");
                        break;
                    default:
                        Add(AxisValueText);
                        Add(StatText);
                        Add(SpecialText);
                        if (classOnly)
                        {
                            string who = requiredCharacter != null && !string.IsNullOrEmpty(requiredCharacter.displayName) ? requiredCharacter.displayName : "정해진 캐릭터";
                            Add($"{who} 전용 인장: 어느 줄기에 넣어도 그 줄기의 시너지로 센다");
                        }
                        if (CanAwaken) Add("핵에 넣으면 깨어난다: " + AwakenText);
                        break;
                }
                Add(description);
                return text;
            }
        }

        /// <summary>화면에 보일 종류 이름.</summary>
        public string KindName
        {
            get
            {
                switch (kind)
                {
                    case ItemKind.Consumable: return "소모품";
                    case ItemKind.EvolutionStone: return "진화의 돌";
                    default: return classOnly ? "직업 전용" : "패시브";
                }
            }
        }
    }
}
