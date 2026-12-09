using System.Collections.Generic;
using AstralKin.Shared;
using UnityEngine;

namespace AstralKin.Combat
{
    /// <summary>
    /// 궁극기 R의 유성 하나: 떨어질 자리를 잠깐 보여 준 뒤(예고) 범위 피해를 준다.
    /// cosmetic이면 보여 주기만 하고 피해는 주지 않는다 (멀티에서 다른 사람이 쓴 궁극기).
    /// 12/9: 그림은 ItemFxArt '황금 유성' 두 장 (공중 = 캐릭터 위, 바닥 = 캐릭터 아래). 땅에 닿는 칸이 예고가 끝나는 순간에 오게 맞춘다.
    /// 그림이 있으면 예고 원판은 감추고 그림 속 '데워지는 땅'이 예고를 대신한다. 그림이 없으면 예전 원판(임시 도형)을 그대로 쓴다.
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
            m.sr = AstralKin.Vfx.FxGlow.Apply(go.AddComponent<SpriteRenderer>());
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
                    // TEMP: 크기는 반지름에 맞춰 늘이고 줄임 (작은 유성도 보이게 0.75배 아래로는 줄이지 않음).
                    // 정수배에 가까우면 정수배로 맞춰 픽셀이 뭉개지지 않게 한다 (R 유성 반지름 1.2 → 1배, 거대 유성 2.6 → 2배).
                    float scale = Mathf.Max(0.75f, ItemFxArt.Meteor.ScaleFor(radius * 2f));
                    float whole = Mathf.Round(scale);
                    if (whole >= 1f && Mathf.Abs(scale - whole) < 0.2f) scale = whole;
                    var fx = ItemFxArt.Play(ItemFxArt.Meteor, transform.position, scale, Color.white, 4900, impactT - lead);
                    if (fx == null) hasArt = false;
                    // 바닥 시트: 바닥(-32000~)과 적 예고 장판(-31000) 바로 위, 캐릭터(y 정렬, 약 -6000대)보다 아래
                    else ItemFxArt.Play(ItemFxArt.MeteorGround, transform.position, scale, Color.white, -30990, impactT - lead);
                }
            }
            if (!landed)
            {
                // 그림이 있으면 원판은 감춘다 (그림 속 데워지는 땅이 예고)
                sr.color = new Color(1f, 0.85f, 0.4f, hasArt ? 0f : Mathf.Lerp(0.15f, 0.5f, time / telegraph));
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
            // 내 유성이 떨어지면 맞든 안 맞든 내 화면이 흔들린다. 작은 유성일수록 약하게 (궁극기 유성 8개는 쌓여서 우르르 흔들린다).
            CameraShake.Add(CameraShake.Meteor * Mathf.Clamp01(radius / CameraShake.MeteorFullRadius));
            if (targets.Count > 0)
            {
                HitStop.Do(hitStop);
                onHit?.Invoke(targets.Count);
            }
        }
    }
}
