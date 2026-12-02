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
        /// <summary>유성</summary>
        Comet = 3,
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
        /// <summary>패시브: 궤도에 넣으면 축 효과를 준다 (직업 전용 인장도 여기에 classOnly를 켠다)</summary>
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
        UltGaugePercent = 1
    }

    /// <summary>
    /// 궤도에 넣었을 때 축 수치 말고 따로 생기는 효과. 저장된 번호가 바뀌지 않게 새 효과는 끝에 더한다.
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
        AllAxes = 3
    }

    /// <summary>바퀴살 6축. 바퀴살 칸에 넣은 아이템의 수치가 그 축으로 들어간다. (이름은 임시)</summary>
    public enum OrbitAxis
    {
        /// <summary>공격: 주는 피해 +%</summary>
        Attack = 0,
        /// <summary>치명: 치명타 확률 +%</summary>
        Crit = 1,
        /// <summary>속도: 이동 속도 +%</summary>
        Speed = 2,
        /// <summary>방어: 받는 피해 -%</summary>
        Defense = 3,
        /// <summary>흡혈: 준 피해의 %만큼 체력 회복</summary>
        Lifesteal = 4,
        /// <summary>행운: 값만 저장 (효과는 나중에)</summary>
        Luck = 5
    }

    /// <summary>
    /// 아이템 하나. 패시브 아이템에는 수치가 하나만 있고, 어느 바퀴살(축)에 넣느냐에 따라 그 수치가 공격·치명·속도 등으로 바뀐다.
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
        [Tooltip("패시브: 축으로 들어갈 수치. 소모품: 효과의 크기 (예: 회복 %)")]
        public float value = 5f;
        [Tooltip("그림 (없으면 등급 색 상자로 보인다). 최종 그림은 SH")]
        public Sprite icon;

        [Header("직업 전용 (인장)")]
        [Tooltip("켜면 아래 캐릭터만 효과를 받는다. 다른 캐릭터도 얻을 수는 있지만 효과가 없다. 빙고에서는 어느 태그로도 인정된다 (와일드)")]
        public bool classOnly;
        public CharacterDefinition requiredCharacter;

        [Header("소모품")]
        public ConsumableEffect consumableEffect = ConsumableEffect.HealPercent;

        [Header("특수 효과 (궤도에 넣었을 때)")]
        public ItemSpecial special = ItemSpecial.None;
        [Tooltip("효과의 크기. 뜻은 효과마다 다르다 (ItemSpecial 설명 참고)")]
        public float specialValue;
        [Tooltip("개수가 있는 효과의 개수 (예: 얼음 개수)")]
        public int specialCount = 1;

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

        /// <summary>특수 효과 설명 (없으면 빈 문자열).</summary>
        public string SpecialText
        {
            get
            {
                switch (special)
                {
                    case ItemSpecial.BasicAttackWave: return $"기본 공격 때 검기가 하나 더 나간다 (피해 {specialValue:0.#}%)";
                    case ItemSpecial.HeavyIceShards: return $"강공격 때 얼음 {Mathf.Max(1, specialCount)}개를 부채꼴로 쏜다 (개당 피해 {specialValue:0.#}%)";
                    case ItemSpecial.AllAxes: return $"모든 축이 오른다 (넣은 축 +{value:0.#}, 나머지 축 +{specialValue:0.#})";
                    default: return "";
                }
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
