using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>
    /// 2맵 보스 후보 B: 달토끼 장군 (패턴 암기). 시안 m2b_rabbit.
    /// - 창 3연속 찌르기: 노리는 사람 쪽으로 직선 예고선 3번.
    /// - 분신 돌진: 잔상 3개가 순서대로 돌진 (줄 예고), 마지막이 진짜로 그 줄을 따라 달린다.
    /// - 높이 뛰어 내려찍기: 몸이 사라지고 착지 지점에 그림자(원 예고), 착지 때 피해. 공중에서는 맞지 않는다.
    /// - 패턴 사이에는 천천히 다가온다.
    /// 수치 TEMP.
    /// </summary>
    public class MoonRabbitBoss : BossBase
    {
        [SerializeField] float walkSpeed = 1.4f;
        [SerializeField] float thrustLength = 6f;
        [SerializeField] float thrustWidth = 1f;
        [SerializeField] float thrustDamage = 14f;
        [SerializeField] float dashWidth = 1.4f;
        [SerializeField] float dashDamage = 16f;
        [SerializeField] float dashSpeed = 16f;
        [SerializeField] float leapRadius = 2.2f;
        [SerializeField] float leapDamage = 18f;
        [SerializeField] float leapAirTime = 1.2f;

        bool busy;
        Vector2 dashTo;
        bool dashing;

        protected override bool Mobile => true;
        protected override bool Busy => busy;
        protected override float HitHeight => 1.1f;

        protected override void ThinkMove()
        {
            Vector2 pos = transform.position;
            if (dashing)
            {
                Vector2 to = dashTo - pos;
                if (to.magnitude < 0.3f) { dashing = false; body.linearVelocity = Vector2.zero; }
                else body.linearVelocity = to.normalized * dashSpeed;
                return;
            }
            if (busy) { body.linearVelocity = Vector2.zero; return; }
            WalkToward(walkSpeed, 2.5f);
        }

        protected override void DefinePatterns()
        {
            // 가까우면 찌르기, 중간이면 분신 돌진, 뒤에 있는 사람에게는 뛰어 내려찍기로 거리를 좁힌다
            Add("창 3연속 찌르기", Thrusts).Range(0f, thrustLength - 0.5f).Weight(1.5f).Target(Aim.Nearest);
            Add("분신 돌진", CloneDash).Range(3f).Cooldown(3f);
            Add("뛰어 내려찍기", Leap).Cooldown(5f).Target(Aim.Farthest).Windup(0.3f);
        }

        float Thrusts()
        {
            busy = true;
            int n = Enraged ? 4 : 3;
            for (int i = 0; i < n; i++)
            {
                After(i * 0.55f, () =>
                {
                    Vector2 from = HitPoint + Vector2.down * 0.4f;
                    Line(from, from + (TargetPos - from).normalized * thrustLength, thrustWidth, 0.5f, 0.15f, thrustDamage);
                });
            }
            After(n * 0.55f + 0.4f, () => busy = false);
            return n * 0.55f + 0.4f;
        }

        float CloneDash()
        {
            busy = true;
            Vector2 start = transform.position;
            Vector2 aim = TargetPos;
            float baseAngle = AngleOf(aim - start);
            float len = Mathf.Clamp((aim - start).magnitude + 3f, 5f, 14f);
            float[] offsets = { -28f, 28f, 0f };
            for (int i = 0; i < 3; i++)
            {
                float a = baseAngle + offsets[i];
                bool real = i == 2;
                After(i * 0.45f, () =>
                {
                    Vector2 end = ClampBody(start + Dir(a) * len);
                    Line(start, end, dashWidth, 0.7f, 0.2f, dashDamage);
                    if (real) After(0.7f, () => { dashTo = end; dashing = true; });
                });
            }
            After(2 * 0.45f + 1.4f, () => { dashing = false; busy = false; });
            return 2 * 0.45f + 1.4f;
        }

        float Leap()
        {
            busy = true;
            SetInvulnerable(true);
            SetVisualAlpha(0.15f);
            // 사람 바로 위에 내려앉으면 몸에 끼어 밀리므로, 원 가운데는 사람 쪽에 두고 몸은 조금 떨어진 곳에 내린다
            Vector2 from = transform.position;
            Vector2 aim = TargetPos;
            Vector2 land = ClampBody(aim + (from - aim).normalized * 1.4f);
            Circle(Vector2.Lerp(land, aim, 0.5f), leapRadius, leapAirTime, 0.2f, leapDamage);
            PatternFx("rabbit_leap", Vector2.Lerp(land, aim, 0.5f), leapAirTime);
            After(leapAirTime * 0.6f, () => { transform.position = land; body.position = land; });
            After(leapAirTime, () =>
            {
                SetInvulnerable(false);
                SetVisualAlpha(1f);
                if (Enraged) Ring(HitPoint, 12, Random.Range(0f, 360f), 0.8f);
            });
            After(leapAirTime + 0.5f, () => busy = false);
            return leapAirTime + 0.5f;
        }
    }
}
