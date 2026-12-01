using AstralKin.Combat;
using AstralKin.Player;
using AstralKin.Shared;
using UnityEngine;

namespace AstralKin.TestNK
{
    /// <summary>
    /// TEMP: SH의 적 탄이 나오면 교체. 원거리 가짜 적이 쏘는 탄.
    /// authoritative(방장의 탄)만 피해를 준다. 나머지 PC의 탄은 보여 주기만 한다.
    /// </summary>
    public class StubBullet : MonoBehaviour
    {
        Vector2 velocity;
        float damage;
        float life = 4f;
        bool authoritative;

        public static void Spawn(Vector2 pos, Vector2 dir, float speed, float damage, bool authoritative)
        {
            var go = new GameObject("StubBullet");
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * 0.35f;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ProceduralSprites.Circle(32);
            sr.color = new Color(1f, 0.45f, 0.35f, 1f);
            sr.sortingOrder = 4000;
            var b = go.AddComponent<StubBullet>();
            b.velocity = dir.normalized * speed;
            b.damage = damage;
            b.authoritative = authoritative;
        }

        // 아이템 효과(성운 등불, 태양풍 망토)가 지울 수 있게 등록한다
        void OnEnable() => ClearableBullets.Register(this);
        void OnDisable() => ClearableBullets.Unregister(this);

        void Update()
        {
            transform.position += (Vector3)(velocity * Time.deltaTime);
            life -= Time.deltaTime;
            foreach (var p in PlayerNetwork.All)
            {
                IDamageable hp = p.Health;
                if (!hp.CanBeHit || Vector2.Distance(hp.HitPoint, transform.position) >= 0.45f) continue;
                if (authoritative)
                    hp.TakeDamage(new DamageInfo { Amount = damage, Knockback = velocity.normalized * 0.3f, SourceTeam = Team.Enemy, Source = gameObject });
                Destroy(gameObject);
                return;
            }
            var wall = Physics2D.OverlapPoint(transform.position);
            if (wall != null && !wall.isTrigger && wall.GetComponentInParent<IDamageable>() == null) life = 0f;
            if (life <= 0f) Destroy(gameObject);
        }
    }
}
