using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>원거리 몹: 플레이어와 거리를 두고, 일정 간격으로 투사체를 쏜다.</summary>
    public class RangedEnemy : Enemy
    {
        [SerializeField] EnemyProjectile projectilePrefab;

        float nextFire;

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
            body.linearVelocity = move * config.moveSpeed;

            if (Time.time >= nextFire)
            {
                nextFire = Time.time + config.fireInterval;
                Fire(dir);
            }
        }

        void Fire(Vector2 dir)
        {
            if (projectilePrefab == null || dir == Vector2.zero) return;
            var p = Instantiate(projectilePrefab, HitPoint, Quaternion.identity);
            p.Launch(dir, config.projectileSpeed, config.projectileDamage, config.projectileKnockback, gameObject);
        }
    }
}
