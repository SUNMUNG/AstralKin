using System.Collections.Generic;
using AstralKin.Shared;
using UnityEngine;

namespace AstralKin.Combat
{
    /// <summary>
    /// 고드름 아이템의 얼음 조각: 앞으로 날아가다가 처음 맞힌 적에게 피해를 주고 사라진다.
    /// cosmetic이면 보여 주기만 하고 피해는 주지 않는다 (멀티에서 다른 사람이 쏜 얼음).
    /// TEMP: 그림은 코드로 그린 얼음색 마름모다. 최종 이펙트 그림은 SH 담당이다.
    /// 아이템 별(북두칠성 검집)도 그림만 바꿔서(SetLook) 이것을 쓴다.
    /// </summary>
    public class IceShard : MonoBehaviour
    {
        public static readonly Color IceColor = new Color(0.72f, 0.92f, 1f, 1f);

        DamageInfo damage;
        Vector2 velocity;
        float radius;
        float lifeLeft;
        Team team;
        System.Action<int> onHit;
        bool cosmetic;
        readonly List<IDamageable> targets = new List<IDamageable>();
        SpriteRenderer sr;

        /// <summary>대상을 맞혔을 때 (대상, 피해량). 아이템 효과가 듣는다.</summary>
        public System.Action<IDamageable, float> TargetHit;
        /// <summary>적을 따라가는 세기 (초당 도). 0이면 곧게 간다.</summary>
        public float Homing;

        /// <summary>그림과 색을 바꾼다.</summary>
        public void SetLook(Sprite sprite, Color color)
        {
            if (sr == null) return;
            sr.sprite = sprite;
            sr.color = color;
        }

        public static IceShard Spawn(Vector2 position, Vector2 dir, float speed, float range, float radius, DamageInfo damage, float knockback, System.Action<int> onHit, bool cosmetic = false)
        {
            var go = new GameObject("IceShard");
            go.transform.position = position;
            go.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
            var sr = AstralKin.Vfx.FxGlow.Apply(go.AddComponent<SpriteRenderer>());
            sr.sprite = ProceduralSprites.Diamond(14, 6);
            sr.color = IceColor;
            sr.sortingOrder = 5000;
            var s = go.AddComponent<IceShard>();
            s.sr = sr;
            s.velocity = dir.normalized * speed;
            s.lifeLeft = range / Mathf.Max(0.01f, speed);
            s.radius = radius;
            s.team = damage.SourceTeam;
            damage.Knockback = dir.normalized * knockback;
            s.damage = damage;
            s.onHit = onHit;
            s.cosmetic = cosmetic;
            return s;
        }

        void Update()
        {
            if (!cosmetic && Homing > 0f)
            {
                velocity = HomingSteer.Steer(transform.position, velocity, Homing, team, null);
                transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg);
            }
            transform.position += (Vector3)(velocity * Time.deltaTime);
            lifeLeft -= Time.deltaTime;
            if (!cosmetic)
            {
                CombatQuery.FindTargets(transform.position, radius, velocity, 360f, team, targets);
                if (targets.Count > 0)
                {
                    targets[0].TakeDamage(damage);
                    TargetHit?.Invoke(targets[0], damage.Amount);
                    onHit?.Invoke(1);
                    Destroy(gameObject);
                    return;
                }
            }
            if (lifeLeft <= 0f) Destroy(gameObject);
        }
    }
}
