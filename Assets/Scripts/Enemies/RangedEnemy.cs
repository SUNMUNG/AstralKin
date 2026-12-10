using Unity.Netcode;
using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>
    /// 원거리 몹: 플레이어와 거리를 두고, 일정 간격으로 투사체를 쏜다.
    /// 멀티: 언제 어디로 쏠지는 방장이 정하고, 모든 PC가 같은 투사체를 각자 만들어 날린다.
    /// 투사체가 플레이어를 맞혔는지는 맞는 사람 화면에서 정한다 (EnemyProjectile).
    /// </summary>
    public class RangedEnemy : Enemy
    {
        [SerializeField] EnemyProjectile projectilePrefab;
        [Tooltip("쏘기 전에 몸이 밝아지는 예고 시간 (초). 0이면 예고 없음")]
        [SerializeField] float aimTime = 0.35f;

        readonly NetworkVariable<bool> netAiming = new NetworkVariable<bool>(false);
        float nextFire;
        bool aiming;
        bool inSight = true;
        float sightHoldUntil;
        const float SightHold = 0.3f;

        protected override void Awake()
        {
            base.Awake();
            nextFire = Time.time + Random.Range(0.8f, 1.6f);
        }

        protected override void Think()
        {
            Vector2 dir = ToTarget(out float dist);

            // 벽·장애물 너머에 있으면 쏘지 않고, 플레이어가 보이는 곳까지 돌아서 다가간다 (NK 12/9).
            // 시야선이 모서리를 아슬아슬하게 스치면 보임/안 보임이 프레임마다 바뀌어 제자리에서 떨고 못 쐈다 (12/10 시험).
            // 그래서 판정이 바뀐 뒤 SightHold초 동안은 그대로 둔다.
            bool seenNow = TargetInSight(0.15f);
            if (seenNow != inSight && Time.time >= sightHoldUntil)
            {
                inSight = seenNow;
                sightHoldUntil = Time.time + SightHold;
            }
            Vector2 move = Vector2.zero;
            if (!inSight) move = ChaseDirection();
            else if (dist < config.keepDistance - config.distanceSlack)
            {
                // 뒤에 벽이 있으면 옆으로 비켜 물러난다. 물러난 자리에서 플레이어가 안 보이게 되면 물러나지 않고 그 자리에서 쏜다.
                move = SteerClear(-dir);
                if (move != Vector2.zero && !TargetInSightFrom(BodyCenter + move * 0.6f, 0.15f)) move = Vector2.zero;
            }
            else if (dist > config.keepDistance + config.distanceSlack) move = ChaseDirection();
            body.linearVelocity = move * (config.moveSpeed * AstralKin.Shared.RunModifiers.EnemyMoveSpeedMultiplier);

            // 안 보이는 동안은 쏠 차례를 미룬다 (보이게 된 뒤 예고 시간을 거쳐 쏜다).
            if (!inSight && Time.time >= nextFire - aimTime) nextFire = Time.time + aimTime + 0.1f;
            bool aimNow = aimTime > 0f && Time.time >= nextFire - aimTime;
            if (aimNow != aiming)
            {
                aiming = aimNow;
                if (IsSpawned && IsServer) netAiming.Value = aimNow;
            }

            if (Time.time >= nextFire)
            {
                nextFire = Time.time + config.fireInterval;
                if (dir != Vector2.zero)
                {
                    if (IsSpawned) FireRpc(HitPoint, dir);
                    else Launch(HitPoint, dir, true);
                }
            }
        }

        protected override void Update()
        {
            base.Update();
            // TEMP: 모션 대신 쏘기 직전에 몸을 밝게 해서 예고한다.
            if (visual == null || IsDead) return;
            bool on = IsSpawned && !IsServer ? netAiming.Value : aiming;
            SetTint(on ? new Color(1f, 0.95f, 0.65f, 1f) : Color.white);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void FireRpc(Vector2 from, Vector2 dir) => Launch(from, dir, IsServer);

        void Launch(Vector2 from, Vector2 dir, bool authoritative)
        {
            if (projectilePrefab == null) return;
            var p = Instantiate(projectilePrefab, from, Quaternion.identity);
            p.Launch(dir, config.projectileSpeed * AstralKin.Shared.RunModifiers.EnemyProjectileSpeedMultiplier, config.projectileDamage, config.projectileKnockback, gameObject, authoritative);
        }
    }
}
