using System.Collections.Generic;
using AstralKin.Shared;
using UnityEngine;

namespace AstralKin.Combat
{
    /// <summary>
    /// 궁극기 R의 유성 하나: 떨어질 자리를 잠깐 보여 준 뒤(예고) 범위 피해를 준다.
    /// cosmetic이면 보여 주기만 하고 피해는 주지 않는다 (멀티에서 다른 사람이 쓴 궁극기).
    /// 12/8: 떨어지는 그림은 ItemFxArt 유성 B '별똥별'. 땅에 닿는 칸이 예고가 끝나는 순간에 오게 맞춘다.
    /// 예고 원판(금색)은 아직 임시 도형이고, 그림이 없으면 착지 섬광도 예전 원판으로 낸다.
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
        bool artSpawned;
        bool hasArt;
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
            m.sr.sortingOrder = -30995; // 바닥 예고 자리 (캐릭터보다 아래). 예전 -50은 던전 방에서 캐릭터 위에 그려졌다
            m.telegraph = telegraph;
            m.radius = radius;
            m.damage = damage;
            m.knockback = knockback;
            m.hitStop = hitStop;
            m.time = -delay;
            m.cosmetic = cosmetic;
            m.onHit = onHit;
            m.hasArt = ItemFxArt.Frames(ItemFxArt.Meteor) != null;
            return m;
        }

        void Update()
        {
            time += Time.deltaTime;
            if (time < 0f) return;
            if (hasArt && !artSpawned)
            {
                // 그림의 착지 칸까지 걸리는 시간. 예고가 그보다 짧으면 그림을 중간부터 튼다.
                float impactT = ItemFxArt.MeteorImpactFrame / ItemFxArt.Meteor.Fps;
                float lead = Mathf.Min(telegraph, impactT);
                if (time >= telegraph - lead)
                {
                    artSpawned = true;
                    // TEMP: 크기는 반지름에 맞춰 늘이고 줄임 (작은 유성도 보이게 0.75배 아래로는 줄이지 않음)
                    float scale = Mathf.Max(0.75f, ItemFxArt.Meteor.ScaleFor(radius * 2f));
                    var fx = ItemFxArt.Play(ItemFxArt.Meteor, transform.position, scale, Color.white, 4900, impactT - lead);
                    if (fx == null) hasArt = false;
                }
            }
            if (!landed)
            {
                sr.color = new Color(1f, 0.85f, 0.4f, Mathf.Lerp(0.15f, 0.5f, time / telegraph));
                if (time >= telegraph) Land();
                return;
            }
            float t = (time - telegraph) / 0.2f;
            sr.color = hasArt ? new Color(1f, 1f, 0.9f, 0f) : new Color(1f, 1f, 0.9f, 1f - t);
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
