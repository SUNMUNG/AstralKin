using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>
    /// 무리 몹 (1층 ⑥ 그림자 나방, TEMP: 아트 에셋 목록의 임시 컨셉): 작고 약하다. 플레이어 둘레를 맴돌다가
    /// 가끔 플레이어 쪽으로 짧게 달려들고, 달려드는 동안 닿으면 아프다. 방에는 3마리씩 넣는다.
    /// 멀티: 움직임은 방장이 정하고 위치는 NetworkTransform으로, "닿으면 아픔"은 네트워크 변수로 보낸다.
    /// </summary>
    public class SwarmEnemy : Enemy
    {
        float angle;
        float dashUntil = -1f;
        float nextDash;
        Vector2 dashDir;
        int spin;

        protected override void Awake()
        {
            base.Awake();
            angle = Random.Range(0f, 360f);
            spin = Random.value < 0.5f ? -1 : 1;
            nextDash = Time.time + Random.Range(1.5f, 3f);
        }

        protected override void Think()
        {
            Vector2 dir = ToTarget(out float dist);
            if (dashUntil > 0f)
            {
                body.linearVelocity = dashDir * config.dashSpeed;
                if (Time.time >= dashUntil)
                {
                    dashUntil = -1f;
                    SetHarmful(false);
                    nextDash = Time.time + Random.Range(2f, 3.5f);
                    angle = Mathf.Atan2(-dir.y, -dir.x) * Mathf.Rad2Deg;
                }
                return;
            }
            // 벽 너머에 있으면 달려들지도 맴돌지도 않고, 돌아서 다가간다 (NK 12/9).
            bool inSight = TargetInSight(config.bodyRadius);
            if (!inSight)
            {
                body.linearVelocity = ChaseDirection() * (config.moveSpeed * AstralKin.Shared.RunModifiers.EnemyMoveSpeedMultiplier);
                return;
            }
            if (Time.time >= nextDash && dist < config.orbitRadius * 2.5f)
            {
                dashDir = dir;
                dashUntil = Time.time + config.dashTime;
                SetHarmful(true);
                return;
            }
            // 플레이어 둘레의 한 점을 돌면서 쫓아간다.
            angle += spin * config.orbitSpeed * Time.fixedDeltaTime;
            Vector2 goal = (Vector2)Target.position + new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad)) * config.orbitRadius;
            Vector2 to = goal - (Vector2)transform.position;
            // 맴도는 점이 장애물 속·너머면 돌아서 간다 (벽에 비비지 않게)
            body.linearVelocity = to.magnitude > 0.1f ? PathDirectionTo(goal) * (config.moveSpeed * AstralKin.Shared.RunModifiers.EnemyMoveSpeedMultiplier) : Vector2.zero;
        }

        protected override void OnInterrupted()
        {
            if (dashUntil <= 0f) return;
            dashUntil = -1f;
            SetHarmful(false);
            nextDash = Time.time + 1.5f;
        }
    }
}
