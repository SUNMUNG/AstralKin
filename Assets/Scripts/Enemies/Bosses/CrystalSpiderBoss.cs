using System.Collections.Generic;
using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>
    /// 2맵 보스 후보 C: 수정 거미 여왕 (탄막 + 함정). 시안 m2c_spider.
    /// - 수정 파편 부채꼴 탄.
    /// - 바닥에 감속 거미줄. 그 안에서 구르면 끊고 지나간다.
    /// - 알 주머니(objectPrefab): 시간이 지나면 새끼(minionPrefab, TEMP: 그림자 나방)가 부화한다.
    /// TEMP: 거미줄에 걸린 동료를 F로 풀어 주기는 아직 없다 (감속만).
    /// 수치 TEMP.
    /// </summary>
    public class CrystalSpiderBoss : BossBase
    {
        [SerializeField] int fanBullets = 7;
        [SerializeField] float fanSpread = 70f;
        [SerializeField] int webCount = 4;
        [SerializeField] float webRadius = 1.5f;
        [SerializeField] float webTime = 9f;
        [SerializeField] int eggCount = 2;
        [SerializeField] float hatchTime = 7f;
        [SerializeField] int hatchlings = 2;
        [SerializeField] int maxMinions = 6;

        readonly List<(Enemy egg, float hatchAt)> eggs = new List<(Enemy, float)>();

        protected override float HitHeight => 0.9f;

        protected override void DefinePatterns()
        {
            Add("수정 파편", Shards).Weight(2f);
            Add("거미줄", Webs).Cooldown(6f).Windup(0.3f);
            Add("알 주머니", LayEggs).Cooldown(10f).NoChain().When(() => objectPrefab != null && eggs.Count < 3);
        }

        float Shards()
        {
            int volleys = Enraged ? 3 : 2;
            for (int i = 0; i < volleys; i++)
            {
                float offset = i % 2 == 0 ? 0f : fanSpread / (fanBullets - 1) / 2f;
                After(i * 0.45f, () => Fan(HitPoint, AngleOf(TargetPos - HitPoint) + offset, fanBullets, fanSpread));
            }
            return (volleys - 1) * 0.45f + 0.4f;
        }

        float Webs()
        {
            var points = new List<Vector2>();
            var players = PlayerPositions();
            if (players.Count > 0) points.Add(players[Random.Range(0, players.Count)]);
            for (int i = 0; i < webCount; i++) points.Add(RandomPoint(1.5f));
            SlowZones(points.ToArray(), webRadius, webTime, 0.35f, true, new Color(0.75f, 0.93f, 1f, 0.22f));
            PatternFx("spider_web", points.ToArray(), 0f, webTime);
            return 0.3f;
        }

        float LayEggs()
        {
            if (objectPrefab == null) return Webs();
            for (int i = 0; i < eggCount + (Enraged ? 1 : 0); i++)
            {
                var egg = SpawnAdd(objectPrefab, RandomPoint(2f));
                if (egg != null) eggs.Add((egg, Time.time + hatchTime));
            }
            return 0.4f;
        }

        protected override void ServerTick()
        {
            for (int i = eggs.Count - 1; i >= 0; i--)
            {
                var (egg, at) = eggs[i];
                if (egg == null || egg.IsDead) { eggs.RemoveAt(i); continue; }
                if (Time.time < at) continue;
                Vector2 p = egg.transform.position;
                eggs.RemoveAt(i);
                RemoveAdd(egg);
                for (int k = 0; k < hatchlings; k++)
                    if (minionPrefab != null && AliveAdds(minionPrefab) < maxMinions) SpawnAdd(minionPrefab, p + Random.insideUnitCircle * 0.6f);
            }
        }
    }
}
