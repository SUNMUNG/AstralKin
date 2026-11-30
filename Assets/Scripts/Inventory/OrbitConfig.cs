using UnityEngine;

namespace AstralKin.Inventory
{
    /// <summary>
    /// 궤도 인벤토리의 수치 모음. 밸런스는 코드를 열지 않고 이 파일에서 고친다.
    /// TEMP: 여기 있는 숫자는 기획서에 없어서 넣은 임시값이다 (축 효과의 뜻은 NK가 11/30에 정함).
    /// </summary>
    [CreateAssetMenu(menuName = "AstralKin/Orbit Config", fileName = "OrbitConfig")]
    public class OrbitConfig : ScriptableObject
    {
        [Header("축 효과: 아이템 수치 1이 몇 %가 되는지 (순서: 공격, 치명, 속도, 방어, 흡혈, 행운)")]
        public float[] axisScale = { 1f, 1f, 0.6f, 0.8f, 0.2f, 1f };
        [Tooltip("치명타가 났을 때 피해 배율")]
        public float critMultiplier = 1.5f;
        [Tooltip("방어로 줄일 수 있는 피해의 최대 %")]
        public float maxDefensePercent = 60f;

        [Header("분해하면 받는 재화 (순서: 일반, 희귀, 전설, 신화)")]
        public int[] dismantleValue = { 5, 15, 40, 100 };

        [Header("드랍 확률 가중치 (순서: 일반, 희귀, 전설, 신화)")]
        public float[] chestWeights = { 70f, 25f, 5f, 0f };
        public float[] bossWeights = { 30f, 45f, 20f, 5f };

        public float AxisPercent(OrbitAxis axis, float itemValueSum)
        {
            int i = (int)axis;
            float scale = axisScale != null && i < axisScale.Length ? axisScale[i] : 1f;
            return itemValueSum * scale;
        }

        public int DismantleValue(ItemGrade grade)
        {
            int i = (int)grade;
            return dismantleValue != null && i < dismantleValue.Length ? dismantleValue[i] : 0;
        }
    }
}
