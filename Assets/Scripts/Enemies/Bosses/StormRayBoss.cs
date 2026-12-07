using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>
    /// 3맵 보스 후보 C: 폭풍 가오리 왕 (패턴 암기). 시안 m3c_manta.
    /// - 활강 돌진: 줄 예고 뒤 돌진. 지나간 자리에 번개 줄이 남았다가 터진다.
    /// - 낙뢰: 세 곳(사람 발밑 포함)에 원 예고 뒤 떨어진다.
    /// - 체력이 절반 아래면 돌진을 2번 이어서 한다.
    /// 수치 TEMP.
    /// </summary>
    public class StormRayBoss : BossBase
    {
        [SerializeField] float glideWidth = 1.6f;
        [SerializeField] float glideDamage = 16f;
        [SerializeField] float glideSpeed = 15f;
        [SerializeField] float trailDelay = 0.9f;
        [SerializeField] float trailDamage = 12f;
        [SerializeField] float boltRadius = 1.3f;
        [SerializeField] float boltDamage = 14f;

        bool busy, gliding;
        Vector2 glideTo;

        protected override bool Mobile => true;
        protected override bool Busy => busy;
        protected override float HitHeight => 1.0f;

        protected override void ThinkMove()
        {
            if (!gliding) { body.linearVelocity = Vector2.zero; return; }
            Vector2 to = glideTo - (Vector2)transform.position;
            if (to.magnitude < 0.3f) { gliding = false; body.linearVelocity = Vector2.zero; return; }
            body.linearVelocity = to.normalized * glideSpeed;
        }

        protected override float NextPattern(int step)
        {
            switch (step % 3)
            {
                case 0:
                case 2:
                    busy = true;
                    int n = Enraged ? 2 : 1;
                    float t = 0f;
                    for (int i = 0; i < n; i++) { After(t, Glide); t += 1.6f; }
                    After(t + 0.2f, () => busy = false);
                    return 0.6f;
                default: Bolts(); return 0.8f;
            }
        }

        void Glide()
        {
            Vector2 start = transform.position;
            Vector2 aim = TargetPos;
            Vector2 end = ClampToArea(start + (aim - start).normalized * Mathf.Clamp((aim - start).magnitude + 4f, 6f, 16f), 1.2f);
            Line(start, end, glideWidth, 0.8f, 0.25f, glideDamage);
            After(0.8f, () => { glideTo = end; gliding = true; });
            // 지나간 자리의 번개 줄
            After(1.1f, () => Line(start, end, glideWidth * 0.7f, trailDelay, 0.25f, trailDamage));
        }

        void Bolts()
        {
            var pts = PlayerPositions();
            while (pts.Count < (Enraged ? 5 : 3)) pts.Add(RandomPoint(1f));
            Circles(pts.ToArray(), boltRadius, 1.0f, 0.2f, boltDamage);
            if (Enraged) After(0.5f, () => Ring(HitPoint, 10, Random.Range(0f, 360f), 0.8f));
        }
    }
}
