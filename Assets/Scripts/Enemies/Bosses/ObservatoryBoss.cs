using System.Collections.Generic;
using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>
    /// 4맵 보스 후보 A: 대관측기 (탄막 + 부위 파괴). 시안 m4a_observatory.
    /// - 렌즈(objectPrefab) 3개가 몸 둘레에 붙는다. 살아 있는 렌즈마다 레이저(예고선 뒤 발사)가 하나씩 나간다.
    ///   렌즈를 부술수록 패턴이 줄어든다. 렌즈가 다 깨지면 몸이 더 아프게 맞는다.
    /// - 별 지도 탄막: 별자리 모양으로 점이 찍히고 선으로 이어지며 터진다. 별마다 작은 탄이 퍼진다.
    /// 수치 TEMP.
    /// </summary>
    public class ObservatoryBoss : BossBase
    {
        [SerializeField] int lensCount = 3;
        [SerializeField] float laserWidth = 0.9f;
        [SerializeField] float laserLength = 18f;
        [SerializeField] float laserDamage = 14f;
        [SerializeField] int starPoints = 5;
        [SerializeField] float starDamage = 12f;
        [SerializeField] float noLensDamageTaken = 1.4f;

        readonly List<Enemy> lenses = new List<Enemy>();
        bool lensesPlaced;

        protected override float HitHeight => 1.5f;

        protected override void OnBattleStart() => PlaceLenses();

        protected override void DefinePatterns()
        {
            Add("렌즈 레이저", Lasers).Weight(1.5f);
            Add("별 지도", StarMap);
            Add("빛 고리", Rings);
        }

        float Rings()
        {
            Ring(HitPoint, 12 + 4 * AliveLenses(), Random.Range(0f, 360f), 0.8f);
            if (!Enraged) return 0.3f;
            After(0.5f, () => Ring(HitPoint, 12, Random.Range(0f, 360f), 0.8f));
            return 0.8f;
        }

        void PlaceLenses()
        {
            lensesPlaced = true;
            if (objectPrefab == null) return;
            for (int i = 0; i < lensCount; i++)
            {
                float a = 200f + 140f * i / Mathf.Max(1, lensCount - 1); // 몸 아래쪽 반원
                var lens = SpawnAdd(objectPrefab, (Vector2)transform.position + Vector2.up * 1f + Dir(a) * 3f);
                if (lens != null) lenses.Add(lens);
            }
        }

        int AliveLenses()
        {
            lenses.RemoveAll(l => l == null || l.IsDead);
            return lenses.Count;
        }

        float Lasers()
        {
            AliveLenses();
            var origins = new List<Vector2>();
            foreach (var l in lenses) origins.Add(l.transform.position);
            if (origins.Count == 0) origins.Add(HitPoint);
            foreach (var o in origins)
            {
                float a = AngleOf(TargetPos - o) + Random.Range(-8f, 8f);
                Lines(o, new[] { a }, laserLength, laserWidth, 1.0f, 0.3f, laserDamage);
                if (Enraged) After(0.6f, () => Lines(o, new[] { AngleOf(TargetPos - o) }, laserLength, laserWidth, 0.9f, 0.3f, laserDamage));
            }
            return Enraged ? 1.8f : 1.3f;
        }

        float StarMap()
        {
            Vector2 c = TargetPos;
            var pts = new Vector2[starPoints];
            float rot = Random.Range(0f, 360f);
            for (int i = 0; i < starPoints; i++)
                pts[i] = ClampToArea(c + Dir(rot + 360f * i / starPoints + Random.Range(-15f, 15f)) * Random.Range(1.8f, 3.6f));
            Circles(pts, 0.7f, 1.2f, 0.2f, starDamage);
            PatternFx("obs_star", pts, 1.2f);
            for (int i = 0; i < starPoints - 1; i++) Line(pts[i], pts[i + 1], 0.5f, 1.2f + i * 0.12f, 0.2f, starDamage * 0.8f);
            After(1.4f, () => { foreach (var p in pts) Ring(p, 4, Random.Range(0f, 90f), 0.6f, 0.7f); });
            return 1.6f;
        }

        protected override float ModifyIncomingDamage(float amount, Vector2 from)
        {
            if (IsInvulnerable) return 0f;
            return lensesPlaced && AliveLenses() == 0 ? amount * noLensDamageTaken : amount;
        }
    }
}
