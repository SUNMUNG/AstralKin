using System.Collections.Generic;
using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>
    /// 1맵 보스 후보 B: 별꽃 여왕 (기믹). 시안 boss-concepts m1b_flowerqueen.
    /// - 꽃봉오리: 방 곳곳에 봉오리(objectPrefab)를 심는다. 다 피기 전에 꺾지 않으면 별꽃 꼬마(minionPrefab)가 나온다.
    /// - 꽃잎 회오리: 몸 둘레를 도는 나선 탄.
    /// - 꽃가루 장판: 플레이어 발밑에 밟으면 느려지는 장판 (피해 조금).
    /// 수치 TEMP.
    /// </summary>
    public class FlowerQueenBoss : BossBase
    {
        [SerializeField] int budCount = 3;
        [SerializeField] float budBloomTime = 8f;
        [SerializeField] int maxMinions = 4;
        [SerializeField] int spiralArms = 3;
        [SerializeField] int spiralSteps = 10;
        [SerializeField] float pollenRadius = 1.6f;
        [SerializeField] float pollenTime = 5f;
        [SerializeField] float pollenTickDamage = 3f;

        readonly List<(Enemy bud, float bloomAt)> buds = new List<(Enemy, float)>();

        protected override float HitHeight => 1.3f;

        protected override void DefinePatterns()
        {
            Add("꽃봉오리", PlantBuds).Cooldown(10f).NoChain().When(() => objectPrefab != null && buds.Count < budCount);
            Add("꽃잎 회오리", PetalSpiral).Weight(1.5f);
            Add("꽃가루 장판", Pollen).Target(Aim.Random);
        }

        float PlantBuds()
        {
            if (objectPrefab == null) return PetalSpiral();
            int n = budCount + (Enraged ? 1 : 0);
            for (int i = 0; i < n; i++)
            {
                var bud = SpawnAdd(objectPrefab, RandomPoint(1.5f));
                if (bud != null) buds.Add((bud, Time.time + budBloomTime));
            }
            Debug.Log($"[Boss] {DisplayName} 꽃봉오리 {n}개");
            return 0.4f;
        }

        float PetalSpiral()
        {
            float start = Random.Range(0f, 360f);
            float dirSign = Random.value < 0.5f ? 1f : -1f;
            int steps = spiralSteps + (Enraged ? 4 : 0);
            for (int s = 0; s < steps; s++)
            {
                float a0 = start + dirSign * s * 14f;
                After(s * 0.12f, () =>
                {
                    var angles = new float[spiralArms];
                    for (int k = 0; k < spiralArms; k++) angles[k] = a0 + 360f * k / spiralArms;
                    Shots(HitPoint, angles, null, 0.8f);
                });
            }
            return steps * 0.12f;
        }

        float Pollen()
        {
            var points = PlayerPositions();
            for (int i = 0; i < (Enraged ? 3 : 2); i++) points.Add(RandomPoint(1.5f));
            var arr = points.ToArray();
            Circles(arr, pollenRadius, 0.8f, pollenTime, pollenTickDamage, 1f, true);
            SlowZones(arr, pollenRadius, pollenTime + 0.8f, 0.55f, false, new Color(0.95f, 0.84f, 0.41f, 0.18f));
            PatternFx("queen_pollen", arr, 0f, pollenTime + 0.8f);
            return 1.0f; // 장판은 남지만 보스는 다음으로 넘어간다
        }

        protected override void ServerTick()
        {
            for (int i = buds.Count - 1; i >= 0; i--)
            {
                var (bud, at) = buds[i];
                if (bud == null || bud.IsDead) { buds.RemoveAt(i); continue; }
                if (Time.time < at) continue;
                // 다 피었다: 봉오리 자리에 별꽃 꼬마
                Vector2 p = bud.transform.position;
                buds.RemoveAt(i);
                RemoveAdd(bud);
                if (minionPrefab != null && AliveAdds(minionPrefab) < maxMinions) SpawnAdd(minionPrefab, p);
            }
        }
    }
}
