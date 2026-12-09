using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>
    /// 인원에 따른 난이도 (질답지 9-7: 적 체력·적 수를 둘 다 조정, 플레이 테스트하면서 결정).
    /// 체력 배율과 수 배율을 따로 둔다. 칸 순서는 1명, 2명, 3명, 4명.
    /// 값은 기획서 16-3 '인원 보정'(한 명 늘 때마다 적 체력 +60%, 적 수 +30%)을 따른다. 2명 이상은 봇으로 아직 재 보지 않았다.
    /// </summary>
    [CreateAssetMenu(menuName = "AstralKin/Party Scaling", fileName = "PartyScaling")]
    public class PartyScaling : ScriptableObject
    {
        [Tooltip("적 최대 체력 배율. 1명, 2명, 3명, 4명 순서.")]
        public float[] healthMultiplier = { 1f, 1.6f, 2.2f, 2.8f }; // 16-3: 한 명 늘 때마다 +60%

        [Tooltip("웨이브마다 나오는 적 수 배율. 1명, 2명, 3명, 4명 순서. 소수점은 반올림한다.")]
        public float[] countMultiplier = { 1f, 1.3f, 1.6f, 1.9f }; // 16-3: 한 명 늘 때마다 +30%

        [Tooltip("보스·엘리트 체력 배율. 1명, 2명, 3명, 4명 순서. 보스·엘리트는 인원이 많아도 수가 늘지 않아서 일반 몹보다 크게 올린다.")]
        // TEMP (12/9 밸런스 다시 맞추기): 일반 몹은 체력 x1.6에 수 x1.3이라 둘이면 체력 합이 약 2.1배인데, 보스·엘리트는 x1.6뿐이라
        // 사람 기록(RunLogs)에서 둘이 한 보스전이 11~35초에 끝났다 (혼자는 69~91초). 한 명 늘 때마다 +90%로 둔다
        // (Risk of Rain 2는 보스 체력에 살아 있는 인원 수를 그대로 곱한다). 3~4명은 아직 재 보지 않았다. 미정이라 임시값.
        public float[] bossHealthMultiplier = { 1f, 1.9f, 2.8f, 3.7f };

        public float HealthMultiplier(int players) => Pick(healthMultiplier, players);

        /// <summary>보스·엘리트의 인원 체력 배율.</summary>
        public float BossHealthMultiplier(int players) => Pick(bossHealthMultiplier, players);

        /// <summary>일반 몹 배율(HealthMultiplier)이 이미 곱해진 체력을 보스·엘리트 배율로 바꾸려고 더 곱하는 값.</summary>
        public float BossHealthRatio(int players)
        {
            float normal = HealthMultiplier(players);
            return normal > 0f ? BossHealthMultiplier(players) / normal : 1f;
        }

        /// <summary>원래 수(1명 기준)에 인원 배율을 곱해 반올림한 수. 원래 수가 1 이상이면 1 아래로 내려가지 않는다.</summary>
        public int Count(int baseCount, int players)
        {
            if (baseCount <= 0) return 0;
            return Mathf.Max(1, Mathf.FloorToInt(baseCount * Pick(countMultiplier, players) + 0.5f));
        }

        static float Pick(float[] values, int players)
        {
            if (values == null || values.Length == 0) return 1f;
            int i = Mathf.Clamp(players, 1, values.Length) - 1;
            return values[i];
        }
    }
}
