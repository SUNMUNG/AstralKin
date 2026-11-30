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
    /// TEMP: 임시 태그 4개. 최종 6~8개는 2027-09-01까지 정한다. 저장된 번호가 바뀌지 않게 새 태그는 끝에 더한다.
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
        Nebula = 4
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
    /// 아이템 하나. 아이템에는 수치가 하나만 있고, 어느 바퀴살(축)에 넣느냐에 따라 그 수치가 공격·치명·속도 등으로 바뀐다.
    /// </summary>
    [CreateAssetMenu(menuName = "AstralKin/Item", fileName = "Item")]
    public class ItemData : ScriptableObject
    {
        public string displayName = "";
        [TextArea(1, 3)] public string description = "";
        public ItemGrade grade = ItemGrade.Common;
        public ItemTag tag = ItemTag.None;
        [Tooltip("축으로 들어갈 수치. 넣은 바퀴살의 축 효과로 바뀐다")]
        public float value = 5f;
        [Tooltip("그림 (없으면 등급 색 상자로 보인다). 최종 그림은 SH")]
        public Sprite icon;

        [Header("직업 전용 (인장)")]
        [Tooltip("켜면 아래 캐릭터만 효과를 받는다. 다른 캐릭터도 얻을 수는 있지만 효과가 없다")]
        public bool classOnly;
        public CharacterDefinition requiredCharacter;

        /// <summary>
        /// 아이템 id (에셋 파일 이름). 바닥 아이템(SH의 WorldItem)과 네트워크로 주고받을 때 쓴다.
        /// 출시 뒤에는 에셋 파일 이름을 바꾸지 않는다.
        /// </summary>
        public string Id => name;

        /// <summary>이 캐릭터가 이 아이템의 효과를 받는지.</summary>
        public bool WorksFor(CharacterDefinition character) => !classOnly || requiredCharacter == null || requiredCharacter == character;
    }
}
