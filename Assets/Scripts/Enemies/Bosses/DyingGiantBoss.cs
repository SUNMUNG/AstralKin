using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>
    /// 5맵 보스 후보 A: 스러지는 거성 (탄막). 시안 m5a_redgiant.
    /// - 열 고리: 틈이 여러 개 있는 고리 탄이 바깥으로 퍼진다 (협동이면 서로 다른 틈으로).
    /// - 플레어: 노리는 방향으로 불기둥이 차례로 솟는다.
    /// - 체력이 줄수록 몸이 작아지고 빨라진다. 죽을 때 별 조각 탄으로 흩어진다.
    /// 수치 TEMP.
    /// </summary>
    public class DyingGiantBoss : BossBase
    {
        [SerializeField] int ringBullets = 28;
        [SerializeField] int ringGaps = 3;
        [SerializeField] int gapWidth = 2;
        [SerializeField] float flareRadius = 1.3f;
        [SerializeField] float flareDamage = 14f;
        [SerializeField] int flareSteps = 6;
        [SerializeField] float minScale = 0.6f;

        float HealthFrac => MaxHealth > 0f ? Health / MaxHealth : 1f;
        protected override float HitHeight => 1.4f * Mathf.Lerp(minScale, 1f, HealthFrac);

        /// <summary>작아질수록 빨라진다 (빈틈이 짧아짐).</summary>
        protected override float TempoMul => Mathf.Lerp(0.5f, 1f, HealthFrac);

        protected override void DefinePatterns()
        {
            Add("열 고리", HeatRings).Weight(2f);
            Add("플레어", Flare);
        }

        float HeatRings()
        {
            HeatRing();
            if (!Enraged) return 0.3f;
            After(0.6f * TempoMul, HeatRing);
            return 0.6f * TempoMul + 0.3f;
        }

        void HeatRing()
        {
            float start = Random.Range(0f, 360f);
            var skip = new bool[ringBullets];
            for (int g = 0; g < ringGaps; g++)
            {
                int at = Random.Range(0, ringBullets);
                for (int k = 0; k < gapWidth; k++) skip[(at + k) % ringBullets] = true;
            }
            var a = new System.Collections.Generic.List<float>();
            for (int i = 0; i < ringBullets; i++) if (!skip[i]) a.Add(start + 360f * i / ringBullets);
            var arr = a.ToArray();
            var sp = new float[arr.Length];
            for (int i = 0; i < sp.Length; i++) sp[i] = 0.75f;
            Shots(HitPoint, arr, sp);
        }

        float Flare()
        {
            Vector2 from = transform.position;
            float baseA = AngleOf(TargetPos - from);
            int arms = Enraged ? 3 : 1;
            for (int arm = 0; arm < arms; arm++)
            {
                float a = baseA + (arm - (arms - 1) / 2f) * 35f;
                for (int i = 1; i <= flareSteps; i++)
                {
                    Vector2 p = ClampToArea(from + Dir(a) * (i * 1.6f));
                    float delay = i * 0.12f;
                    After(delay, () => { Circle(p, flareRadius, 0.7f, 0.25f, flareDamage); PatternFx("giant_flare", p, 0.7f); });
                }
            }
            return flareSteps * 0.12f + 0.95f;
        }

        protected override void ServerTick() => SetVisualScale(Mathf.Lerp(minScale, 1f, HealthFrac));

        protected override void OnBossDeath()
        {
            Ring(HitPoint, 18, Random.Range(0f, 360f), 0.6f, 0.6f);
        }
    }
}
