using System.Collections.Generic;
using AstralKin.Shared;
using UnityEngine;

namespace AstralKin.Combat
{
    /// <summary>
    /// 스킬 Q: 앞으로 날아가는 초승달 검기. 적을 뚫고 지나가며 한 적은 한 번만 때린다.
    /// cosmetic이면 보여 주기만 하고 피해는 주지 않는다 (멀티에서 다른 사람이 쏜 검기).
    /// Homing이 0보다 크면 가까운 적 쪽으로 초당 Homing도씩 꺾인다 (아이템 공허의 눈).
    /// </summary>
    public class CrescentWave : MonoBehaviour
    {
        DamageInfo damage;
        Vector2 velocity;
        float radius;
        float lifeLeft;
        Team team;
        System.Action<int> onHit;
        bool cosmetic;
        readonly HashSet<IDamageable> hitOnce = new HashSet<IDamageable>();
        readonly List<IDamageable> targets = new List<IDamageable>();

        /// <summary>대상 하나를 맞힐 때마다 (대상, 피해량). 아이템 효과가 듣는다.</summary>
        public System.Action<IDamageable, float> TargetHit;
        /// <summary>적을 따라가는 세기 (초당 도). 0이면 곧게 간다.</summary>
        public float Homing;
        /// <summary>지금 날아가는 속도 (방향 포함). 그림을 따로 그리는 쪽이 방향을 맞추는 데 쓴다.</summary>
        public Vector2 Velocity => velocity;

        public static CrescentWave Spawn(Vector2 position, Vector2 dir, float speed, float range, float radius, DamageInfo damage, float knockback, System.Action<int> onHit, bool cosmetic = false, Color? color = null, float scale = 1f)
        {
            var go = new GameObject("CrescentWave");
            go.transform.position = position;
            go.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
            go.transform.localScale = Vector3.one * scale;
            var sr = AstralKin.Vfx.FxGlow.Apply(go.AddComponent<SpriteRenderer>());
            sr.sprite = ProceduralSprites.Crescent(32, 48); // TEMP: 검기 이펙트 그림으로 교체
            sr.color = color ?? new Color(0.55f, 0.95f, 1f, 0.9f);
            sr.sortingOrder = 5000;
            var w = go.AddComponent<CrescentWave>();
            w.velocity = dir.normalized * speed;
            w.lifeLeft = range / Mathf.Max(0.01f, speed);
            w.radius = radius;
            w.team = damage.SourceTeam;
            damage.Knockback = dir.normalized * knockback;
            w.damage = damage;
            w.onHit = onHit;
            w.cosmetic = cosmetic;
            return w;
        }

        void Update()
        {
            if (!cosmetic && Homing > 0f) velocity = HomingSteer.Steer(transform.position, velocity, Homing, team, hitOnce);
            transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg);
            transform.position += (Vector3)(velocity * Time.deltaTime);
            lifeLeft -= Time.deltaTime;
            if (cosmetic)
            {
                if (lifeLeft <= 0f) Destroy(gameObject);
                return;
            }
            CombatQuery.FindTargets(transform.position, radius, velocity, 360f, team, targets);
            int hits = 0;
            foreach (var t in targets)
            {
                if (!hitOnce.Add(t)) continue;
                t.TakeDamage(damage);
                TargetHit?.Invoke(t, damage.Amount);
                hits++;
            }
            if (hits > 0) onHit?.Invoke(hits);
            if (lifeLeft <= 0f) Destroy(gameObject);
        }
    }
}
