using System.Collections.Generic;
using AstralKin.Player;
using AstralKin.Shared;
using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>
    /// 적이 쏘는 투사체. 곧게 날아가다 플레이어 편에 맞으면 피해를 주고, 벽에 닿거나 수명이 끝나면 사라진다.
    /// 네트워크 오브젝트가 아니다. 방장이 "쐈다"를 보내면 모든 PC가 각자 하나씩 만든다.
    /// - 플레이어: 이 PC에서 조종하는 플레이어만 피해를 받는다. 다른 사람 복사본에 닿으면 보여 주기만 하고 사라진다.
    ///   (각자 자기 화면에서 피했는지가 그대로 통한다. 그 사람 PC에서는 그 사람의 투사체가 판정한다.)
    /// - 플레이어가 아닌 대상: authoritative(방장·혼자일 때 만든 투사체)만 피해를 준다.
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
        bool authoritative = true;

        public void Launch(Vector2 direction, float speed, float damage, float knockback, GameObject source, bool authoritative = true)
        {
            velocity = direction.normalized * speed;
            this.damage = damage;
            this.knockback = knockback;
            this.source = source;
            this.authoritative = authoritative;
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
                    if (ShouldDamage(col, target))
                    {
                        target.TakeDamage(new DamageInfo
                        {
                            Amount = damage,
                            Knockback = velocity.normalized * knockback,
                            SourceTeam = Team.Enemy,
                            Source = source
                        });
                    }
                    Destroy(gameObject);
                    return;
                }
                // 맞을 수 없는 단단한 물체(벽)에 닿으면 사라진다.
                Destroy(gameObject);
                return;
            }
        }

        bool ShouldDamage(Collider2D col, IDamageable target)
        {
            if (target is PlayerHealth)
            {
                var motor = col.GetComponentInParent<PlayerMotor>();
                return motor != null && motor == PlayerMotor.Local;
            }
            return authoritative;
        }
    }
}
