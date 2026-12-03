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

        protected override void Awake()
        {
            base.Awake();
            nextFire = Time.time + Random.Range(0.8f, 1.6f);
        }

        protected override void Think()
        {
            Vector2 dir = ToTarget(out float dist);

            Vector2 move = Vector2.zero;
            if (dist < config.keepDistance - config.distanceSlack) move = -dir;
            else if (dist > config.keepDistance + config.distanceSlack) move = dir;
            body.linearVelocity = move * (config.moveSpeed * AstralKin.Shared.RunModifiers.EnemyMoveSpeedMultiplier);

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
