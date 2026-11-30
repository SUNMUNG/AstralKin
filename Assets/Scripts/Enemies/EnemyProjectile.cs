using System.Collections.Generic;
using AstralKin.Shared;
using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>
    /// 적이 쏘는 투사체. 곧게 날아가다 플레이어 편에 맞으면 피해를 주고, 벽에 닿거나 수명이 끝나면 사라진다.
    /// </summary>
    public class EnemyProjectile : MonoBehaviour
    {
        [SerializeField] float radius = 0.15f;
        [SerializeField] float lifetime = 4f;

        static readonly List<Collider2D> hits = new List<Collider2D>(16);

        Vector2 velocity;
        float damage;
        float knockback;
        GameObject source;
        float dieAt;

        public void Launch(Vector2 direction, float speed, float damage, float knockback, GameObject source)
        {
            velocity = direction.normalized * speed;
            this.damage = damage;
            this.knockback = knockback;
            this.source = source;
            dieAt = Time.time + lifetime;
        }

        void Update()
        {
            transform.position += (Vector3)(velocity * Time.deltaTime);
            if (Time.time >= dieAt) { Destroy(gameObject); return; }

            var filter = ContactFilter2D.noFilter;
            filter.useTriggers = false;
            hits.Clear();
            Physics2D.OverlapCircle(transform.position, radius, filter, hits);
            foreach (var col in hits)
            {
                var target = col.GetComponentInParent<IDamageable>();
                if (target != null)
                {
                    if (target.Team == Team.Enemy) continue;
                    if (!target.CanBeHit) continue;
                    target.TakeDamage(new DamageInfo
                    {
                        Amount = damage,
                        Knockback = velocity.normalized * knockback,
                        SourceTeam = Team.Enemy,
                        Source = source
                    });
                    Destroy(gameObject);
                    return;
                }
                // 맞을 수 없는 단단한 물체(벽)에 닿으면 사라진다.
                Destroy(gameObject);
                return;
            }
        }
    }
}
