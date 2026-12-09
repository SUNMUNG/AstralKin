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
        [Tooltip("방어로 줄일 수 있는 피해의 최대 %. TEMP (12/7 밸런스 봇: 60%까지 쌓인 판은 4맵부터 거의 안 맞았다)")]
        public float maxDefensePercent = 50f;

        [Header("빙고 (기획서 7단계)")]
        [Tooltip("바퀴살 빙고: 같은 바퀴살의 네 고리 칸이 같은 태그면 그 축에 곱한다")]
        public float spokeBingoMultiplier = 1.2f;
        [Tooltip("바퀴살 빙고에 핵 칸 태그까지 같으면 대신 곱한다")]
        public float coreBingoMultiplier = 1.44f;
        [Tooltip("궤도 빙고: 한 고리 6칸이 같은 태그면 그 고리 아이템 수치에 곱한다")]
        public float ringBingoMultiplier = 1.5f;

        [Header("입구 칸 (12/8 NK A안: 고리를 돌릴 이유)")]
        [Tooltip("켜면 새 아이템은 각 고리의 입구 칸으로만 넣는다. 원하는 줄기로 보내려면 고리를 돌린다. 끄면 예전처럼 아무 빈 칸에나 넣는다")]
        public bool useEntryGate = true;
        [Tooltip("TEMP: 입구가 있는 바퀴살 번호 (0 공격 속도 = 맨 위 12시). 이 줄기가 잠기면 시계 방향 다음 잠기지 않은 줄기가 입구가 된다")]
        [Range(0, 5)] public int entryGateSpoke = 0;

        [Header("별자리 잇기 (12/9 NK 시험, F1 치트에서 켠다)")]
        [Tooltip("TEMP: 선 길이(아이템 수)별로 선 위 아이템 수치에 더하는 %. 번호 = 길이 (0·1은 쓰지 않음, 마지막 값이 그 이상)")]
        public float[] constellationBonus = { 0f, 0f, 10f, 20f, 35f, 50f };
        [Tooltip("TEMP: 선이 핵까지 닿으면 더하는 %")]
        public float constellationCoreBonus = 15f;
        [Tooltip("TEMP: 두 아이템이 서로를 가리킬 때(쌍성) 둘 다 받는 %")]
        public float constellationPairBonus = 25f;
        [Tooltip("TEMP: 별자리 이음 하나(선 위 화살표 하나, 핵까지 닿은 선은 하나 더)마다 최대 체력 +%")]
        public float constellationHealthPerLink = 2f;
        [Tooltip("TEMP: 별자리 이음 하나마다 물리·마법 공격력 +%. 12/9 밸런스: 2 → 1.5 (이음 12개면 +24%가 다른 배율과 곱해져 과했다. 체력·방어는 그대로)")]
        public float constellationAttackPerLink = 1.5f;
        [Tooltip("TEMP: 별자리 이음 하나마다 방어력 + (방어 1 = 받는 피해 -1%, 방어 상한 안에서)")]
        public float constellationDefensePerLink = 1f;

        [Header("소모품")]
        [Tooltip("TEMP: 소모품 칸 하나에 같은 소모품을 몇 개까지 쌓는지")]
        public int consumableStack = 5;

        [Header("분해하면 받는 재화 (순서: 일반, 희귀, 전설, 신화)")]
        [Tooltip("TEMP (12/9 밸런스): 5·15·40·100 → 5·12·25·50. 전설·신화 분해가 상점에서 파는 값과 같거나 더 커서, 궤도가 다 찬 뒤에는 고르기 보상을 분해하는 것만으로 재화가 남았다. 사는 값의 약 25~28% (상점에서 팔면 50%)")]
        public int[] dismantleValue = { 5, 12, 25, 50 };

        [Header("드랍 확률 가중치 (순서: 일반, 희귀, 전설, 신화)")]
        [Tooltip("1맵 기준 상자 확률. 테스트 기획 16-3은 60/30/9/1. 12/8 NK \"전설·신화 드랍률 많이 낮게\"로 68/28.5/3.2/0.3 (TEMP)")]
        public float[] chestWeights = { 68f, 28.5f, 3.2f, 0.3f };
        [Tooltip("보스 보상 확률. 예전 30/45/20/5, 12/8 NK로 40/48/10.5/1.5 (TEMP)")]
        public float[] bossWeights = { 40f, 48f, 10.5f, 1.5f };
        [Tooltip("맵이 하나 오를 때마다 상자의 일반 확률에서 위 등급으로 옮겨 가는 양 (%p, 16-3)")]
        public float chestShiftPerMap = 5f;
        [Tooltip("TEMP: 옮겨 간 양을 희귀·전설·신화가 나눠 갖는 비율 (기획서에 없어 넣은 임시값)")]
        public float[] chestShiftShare = { 0.85f, 0.13f, 0.02f }; // 12/8 NK: 예전 0.6/0.3/0.1 (전설·신화가 맵마다 덜 오르게)
        [Tooltip("보물상자 방 상자의 확률: 그 맵의 전투 방 상자(0)와 보스(1) 사이 어디인지. TEMP: 기획서에는 '전투 방 상자보다 좋고 보스 상자보다 낮다'만 있다")]
        [Range(0f, 1f)] public float treasureBlend = 0.5f;

        [Header("행운 (테스트 기획 Q15, 16-3)")]
        [Tooltip("행운 1당 보상이 한 등급 위로 나올 확률 (%)")]
        public float luckGradeUpPerPoint = 1f;
        public float luckGradeUpCap = 30f;

        /// <summary>그 맵(1부터)의 상자 등급 가중치. 맵이 오를수록 일반이 줄고 위 등급이 는다.</summary>
        public float[] ChestWeightsAt(int map)
        {
            var w = new float[4];
            for (int g = 0; g < 4; g++) w[g] = chestWeights != null && g < chestWeights.Length ? Mathf.Max(0f, chestWeights[g]) : 0f;
            float move = Mathf.Min(w[0], chestShiftPerMap * Mathf.Max(0, map - 1));
            if (move <= 0f) return w;
            float shareSum = 0f;
            for (int g = 1; g < 4; g++) shareSum += Share(g);
            if (shareSum <= 0f) return w;
            w[0] -= move;
            for (int g = 1; g < 4; g++) w[g] += move * Share(g) / shareSum;
            return w;
        }

        /// <summary>보물상자 방 상자의 등급 가중치: 그 맵의 전투 방 상자와 보스 사이 (treasureBlend).</summary>
        public float[] TreasureWeightsAt(int map)
        {
            var chest = ChestWeightsAt(map);
            var w = new float[4];
            float t = Mathf.Clamp01(treasureBlend);
            for (int g = 0; g < 4; g++)
            {
                float boss = bossWeights != null && g < bossWeights.Length ? Mathf.Max(0f, bossWeights[g]) : 0f;
                w[g] = Mathf.Lerp(chest[g], boss, t);
            }
            return w;
        }

        /// <summary>그 맵에서 그 보상의 등급 가중치.</summary>
        public float[] WeightsFor(DropSource source, int map)
        {
            switch (source)
            {
                case DropSource.Boss: return bossWeights;
                case DropSource.Treasure: return TreasureWeightsAt(map);
                default: return ChestWeightsAt(map);
            }
        }

        float Share(int grade) => chestShiftShare != null && grade - 1 < chestShiftShare.Length ? Mathf.Max(0f, chestShiftShare[grade - 1]) : 0f;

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
