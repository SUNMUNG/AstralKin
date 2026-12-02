using UnityEngine;

namespace AstralKin.Inventory
{
    /// <summary>
    /// 궤도 인벤토리의 수치 모음. 밸런스는 코드를 열지 않고 이 파일에서 고친다.
    /// TEMP: 여기 있는 숫자는 기획서에 없어서 넣은 임시값이다 (줄기 스탯 종류는 NK가 12/2에 다시 정함).
    /// 빙고 배율(1.2, 1.44, 1.5)은 기획서 7단계에 있는 값이다 (11단계에서 확정).
    /// </summary>
    [CreateAssetMenu(menuName = "AstralKin/Orbit Config", fileName = "OrbitConfig")]
    public class OrbitConfig : ScriptableObject
    {
        [Header("줄기 끝 기본 스탯: 아이템 수치 1이 몇 %가 되는지 (순서: 공격 속도, 물리 공격력, 마법 공격력, 방어력, 치명타 확률, 행운)")]
        [Tooltip("TEMP: 12/2 스탯 종류를 바꾸면서 넣은 임시값")]
        public float[] axisScale = { 0.6f, 1f, 1f, 0.8f, 1f, 1f };
        [Tooltip("치명타가 났을 때 피해 배율")]
        public float critMultiplier = 1.5f;
        [Tooltip("방어로 줄일 수 있는 피해의 최대 %")]
        public float maxDefensePercent = 60f;

        [Header("빙고 (기획서 7단계)")]
        [Tooltip("바퀴살 빙고: 같은 바퀴살의 네 고리 칸이 같은 태그면 그 축에 곱한다")]
        public float spokeBingoMultiplier = 1.2f;
        [Tooltip("바퀴살 빙고에 핵 칸 태그까지 같으면 대신 곱한다")]
        public float coreBingoMultiplier = 1.44f;
        [Tooltip("궤도 빙고: 한 고리 6칸이 같은 태그면 그 고리 아이템 수치에 곱한다")]
        public float ringBingoMultiplier = 1.5f;

        [Header("소모품")]
        [Tooltip("TEMP: 소모품 칸 하나에 같은 소모품을 몇 개까지 쌓는지")]
        public int consumableStack = 5;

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
