using AstralKin.Player;
using AstralKin.Shared;
using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>
    /// 바닥에 뜨는 위험 구역 (예고 → 피해). 보스의 뿌리 찌르기·열매 떨구기, 버섯의 폭발·홀씨 장판에 쓴다.
    /// 네트워크 오브젝트가 아니다. 방장이 "여기에 구역을 만든다"를 보내면 모든 PC가 각자 하나씩 만들고,
    /// 이 PC의 플레이어가 맞았는지는 이 PC에서 정한다 (적 공격과 같은 방식).
    /// - 예고 시간 동안 흐린 빨간 구역이 안쪽부터 차오른다. 다 차면 피해를 준다.
    /// - tickInterval이 0이면 한 번만 때리고, 0보다 크면 지속 시간 동안 그 간격으로 때린다 (장판).
    /// TEMP: 모양과 색은 이펙트 그림이 나오기 전까지 쓰는 단색 도형.
    /// </summary>
    public class EnemyHazard : MonoBehaviour
    {
        public enum Shape : byte { Circle, Box }

        static Sprite circleSprite, boxSprite;
        static readonly Color WarnColor = new Color(0.70f, 0.34f, 0.33f, 0.28f);
        static readonly Color FillColor = new Color(0.70f, 0.34f, 0.33f, 0.45f);
        static readonly Color HitColor = new Color(0.95f, 0.85f, 0.45f, 0.75f);
        static readonly Color SporeColor = new Color(0.49f, 0.32f, 0.72f, 0.40f);

        Shape shape;
        Vector2 size; // Circle: x = 반지름, Box: 가로(방향 쪽 길이)·세로
        float warnTime, activeTime, tickInterval, damage, knockback;
        float startedAt, nextTick;
        bool hitOnce;
        GameObject source;
        SpriteRenderer outline, fill;

        /// <summary>
        /// 위험 구역을 만든다 (모든 PC에서 각자 부른다). angle은 Box의 방향(도). center는 Box의 가운데.
        /// </summary>
        public static EnemyHazard Spawn(Shape shape, Vector2 center, Vector2 size, float angle, float warnTime, float activeTime,
            float damage, float knockback, float tickInterval = 0f, GameObject source = null, bool spore = false)
        {
            var go = new GameObject(shape == Shape.Circle ? "Hazard_Circle" : "Hazard_Box");
            go.transform.SetPositionAndRotation(center, Quaternion.Euler(0f, 0f, angle));
            var h = go.AddComponent<EnemyHazard>();
            h.shape = shape;
            h.size = size;
            h.warnTime = Mathf.Max(0f, warnTime);
            h.activeTime = Mathf.Max(0.05f, activeTime);
            h.damage = damage;
            h.knockback = knockback;
            h.tickInterval = tickInterval;
            h.source = source;
            h.startedAt = Time.time;
            h.nextTick = Time.time + h.warnTime;
            h.Build(spore);
            return h;
        }

        void Build(bool spore)
        {
            var sprite = shape == Shape.Circle ? CircleSprite() : BoxSprite();
            Vector3 scale = shape == Shape.Circle ? new Vector3(size.x * 2f, size.x * 2f, 1f) : new Vector3(size.x, size.y, 1f);
            outline = NewRenderer("Area", sprite, spore ? SporeColor : WarnColor, scale, -31000);
            fill = NewRenderer("Fill", sprite, FillColor, Vector3.zero, -30999);
            if (spore) fill.enabled = false;
        }

        SpriteRenderer NewRenderer(string name, Sprite sprite, Color color, Vector3 scale, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localScale = scale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = order;
            return sr;
        }

        void Update()
        {
            float t = Time.time - startedAt;
            if (t < warnTime)
            {
                // 예고: 안쪽부터 차오른다
                float k = t / Mathf.Max(0.01f, warnTime);
                fill.transform.localScale = shape == Shape.Circle
                    ? new Vector3(size.x * 2f * k, size.x * 2f * k, 1f)
                    : new Vector3(size.x * k, size.y, 1f);
                if (shape == Shape.Box) fill.transform.localPosition = new Vector3(-size.x * (1f - k) / 2f, 0f, 0f);
                return;
            }
            if (t >= warnTime + activeTime)
            {
                Destroy(gameObject);
                return;
            }
            if (fill.enabled)
            {
                fill.transform.localScale = outline.transform.localScale;
                fill.transform.localPosition = Vector3.zero;
                fill.color = HitColor;
            }
            bool tick = tickInterval > 0f;
            if (tick ? Time.time < nextTick : hitOnce) return;
            nextTick = Time.time + tickInterval;
            hitOnce = true;
            TryHitLocalPlayer();
        }

        void TryHitLocalPlayer()
        {
            var motor = PlayerMotor.Local;
            if (motor == null) return;
            var hp = motor.GetComponent<PlayerHealth>();
            if (hp == null || !hp.CanBeHit) return;
            Vector2 p = hp.HitPoint;
            if (!Contains(p)) return;
            Vector2 away = p - (Vector2)transform.position;
            hp.TakeDamage(new DamageInfo
            {
                Amount = damage,
                Knockback = (away.sqrMagnitude > 0.0001f ? away.normalized : Vector2.down) * knockback,
                SourceTeam = Team.Enemy,
                Source = source
            });
        }

        public bool Contains(Vector2 point)
        {
            Vector2 local = transform.InverseTransformPoint(point);
            if (shape == Shape.Circle) return local.magnitude <= size.x;
            return Mathf.Abs(local.x) <= size.x / 2f && Mathf.Abs(local.y) <= size.y / 2f;
        }

        static Sprite CircleSprite()
        {
            if (circleSprite != null) return circleSprite;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            float r = n / 2f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                px[y * n + x] = d <= r ? (d >= r - 2f ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 170)) : new Color32(0, 0, 0, 0);
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            circleSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
            return circleSprite;
        }

        static Sprite BoxSprite()
        {
            if (boxSprite != null) return boxSprite;
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[16];
            for (int i = 0; i < 16; i++) px[i] = new Color32(255, 255, 255, 200);
            tex.SetPixels32(px);
            tex.Apply(false, true);
            boxSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4);
            return boxSprite;
        }
    }
}
