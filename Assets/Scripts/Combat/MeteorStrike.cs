using System.Collections.Generic;
using AstralKin.Shared;
using UnityEngine;

namespace AstralKin.Combat
{
    /// <summary>
    /// 궁극기 R의 유성 하나: 떨어질 자리를 잠깐 보여 준 뒤(예고) 범위 피해를 준다.
    /// cosmetic이면 보여 주기만 하고 피해는 주지 않는다 (멀티에서 다른 사람이 쓴 궁극기).
    /// </summary>
    public class MeteorStrike : MonoBehaviour
    {
        float telegraph;
        float radius;
        float hitStop;
        float knockback;
        DamageInfo damage;
        float time;
        bool landed;
        bool cosmetic;
        System.Action<int> onHit;
        SpriteRenderer sr;
        readonly List<IDamageable> targets = new List<IDamageable>();

        /// <summary>대상 하나를 맞힐 때마다 (대상, 피해량). 아이템 효과(기절 등)가 듣는다.</summary>
        public System.Action<IDamageable, float> TargetHit;

        public static MeteorStrike Spawn(Vector2 position, float delay, float telegraph, float radius, DamageInfo damage, float knockback, float hitStop, bool cosmetic = false, System.Action<int> onHit = null)
        {
            var go = new GameObject("MeteorStrike");
            go.transform.position = position;
            go.transform.localScale = Vector3.one * (radius * 2f);
            var m = go.AddComponent<MeteorStrike>();
            m.sr = go.AddComponent<SpriteRenderer>();
            m.sr.sprite = ProceduralSprites.Circle(32); // TEMP: 유성 이펙트 그림으로 교체
            m.sr.color = new Color(1f, 0.85f, 0.4f, 0f);
            m.sr.sortingOrder = -50;
            m.telegraph = telegraph;
            m.radius = radius;
            m.damage = damage;
            m.knockback = knockback;
            m.hitStop = hitStop;
            m.time = -delay;
            m.cosmetic = cosmetic;
            m.onHit = onHit;
            return m;
        }

        void Update()
        {
            time += Time.deltaTime;
            if (time < 0f) return;
            if (!landed)
            {
                sr.color = new Color(1f, 0.85f, 0.4f, Mathf.Lerp(0.15f, 0.5f, time / telegraph));
                if (time >= telegraph) Land();
                return;
            }
            float t = (time - telegraph) / 0.2f;
            sr.color = new Color(1f, 1f, 0.9f, 1f - t);
            if (t >= 1f) Destroy(gameObject);
        }

        void Land()
        {
            landed = true;
            sr.sortingOrder = 5000;
            if (cosmetic) return;
            CombatQuery.FindTargets(transform.position, radius, Vector2.right, 360f, damage.SourceTeam, targets);
            foreach (var t in targets)
            {
                var info = damage;
                Vector2 away = t.HitPoint - (Vector2)transform.position;
                info.Knockback = (away.sqrMagnitude > 0.001f ? away.normalized : Vector2.up) * knockback;
                t.TakeDamage(info);
                TargetHit?.Invoke(t, info.Amount);
            }
            if (targets.Count > 0)
            {
                HitStop.Do(hitStop);
                onHit?.Invoke(targets.Count);
            }
        }
    }
}
