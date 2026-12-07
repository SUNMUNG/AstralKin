using System;
using System.Collections.Generic;
using AstralKin.Player;
using AstralKin.Shared;
using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>보스 연출용 단색 그림 (TEMP: 이펙트 그림이 나오기 전까지 코드로 그린 도형).</summary>
    public static class BossSprites
    {
        static Sprite circle, pixel, soft;

        /// <summary>지름 1 유닛짜리 꽉 찬 원.</summary>
        public static Sprite Circle
        {
            get
            {
                if (circle != null) return circle;
                const int n = 32;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[n * n];
                float r = n / 2f;
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                    px[y * n + x] = d <= r ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
                }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                circle = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
                return circle;
            }
        }

        /// <summary>1 유닛짜리 흰 네모.</summary>
        public static Sprite Pixel
        {
            get
            {
                if (pixel != null) return pixel;
                var tex = new Texture2D(1, 1) { filterMode = FilterMode.Point };
                tex.SetPixel(0, 0, Color.white);
                tex.Apply();
                pixel = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
                return pixel;
            }
        }

        public static SpriteRenderer NewRenderer(string name, Sprite sprite, Color color, int order, Transform parent = null)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = order;
            return sr;
        }
    }

    /// <summary>
    /// 밟으면 느려지는 원 (꽃가루 장판, 거미줄). 모든 PC가 각자 만들고 이 PC의 플레이어만 본다. 피해는 없다.
    /// breakOnDash면 그 안에서 구르면(대시) 이 PC에서 끊어진다 (기획: 거미줄은 구르기로 끊고 지나감).
    /// </summary>
    public class BossSlowZone : MonoBehaviour
    {
        float radius, until, moveMul;
        bool breakOnDash;
        SpriteRenderer sr;
        Color color;

        public static BossSlowZone Spawn(Vector2 at, float radius, float seconds, float moveMul, bool breakOnDash, Color color)
        {
            var go = new GameObject("Boss_SlowZone");
            go.transform.position = at;
            var z = go.AddComponent<BossSlowZone>();
            z.radius = radius;
            z.until = Time.time + seconds;
            z.moveMul = moveMul;
            z.breakOnDash = breakOnDash;
            z.color = color;
            z.sr = BossSprites.NewRenderer("Area", BossSprites.Circle, color, -31050, go.transform);
            z.sr.transform.localScale = Vector3.one * radius * 2f;
            return z;
        }

        void Update()
        {
            float left = until - Time.time;
            if (left <= 0f) { Destroy(gameObject); return; }
            var c = color;
            c.a *= Mathf.Clamp01(left / 0.5f);
            sr.color = c;
            if (moveMul >= 1f) return; // 표시만
            var motor = PlayerMotor.Local;
            if (motor == null) return;
            if (((Vector2)motor.transform.position - (Vector2)transform.position).magnitude > radius) return;
            if (breakOnDash && motor.IsDashing) { Destroy(gameObject); return; }
            motor.SlowMove(moveMul, 0.1f);
        }
    }

    /// <summary>
    /// 방을 덮는 판 (어둠, 위험 구역). 구멍(원) 안은 비어 보인다. 저해상도 텍스처를 매 프레임 다시 칠한다
    /// (스프라이트 마스크는 플레이어 가림 표시(PlayerVisibility)의 스텐실과 겹칠 수 있어 쓰지 않았다).
    /// 구멍 목록은 매 프레임 holes 콜백으로 받는다. damage가 0보다 크면 구멍 밖에 선 이 PC의 플레이어를 tick마다 때린다.
    /// </summary>
    public class BossOverlay : MonoBehaviour
    {
        const float CellsPerUnit = 4f;

        Rect area;
        Color color;
        int order;
        Func<List<(Vector2 center, float radius)>> holes;
        Texture2D tex;
        Color32[] px;
        SpriteRenderer sr;
        int w, h;
        float damage, tick, nextTick, armedAt;
        GameObject source;

        public Color Color { get => color; set => color = value; }
        /// <summary>이 시각 전에는 때리지 않는다 (예고).</summary>
        public float ArmedAt { get => armedAt; set => armedAt = value; }

        public static BossOverlay Spawn(string name, Rect area, Color color, int order, Func<List<(Vector2, float)>> holes,
            float damage = 0f, float tick = 0.5f, GameObject source = null)
        {
            var go = new GameObject(name);
            var o = go.AddComponent<BossOverlay>();
            o.area = area;
            o.color = color;
            o.order = order;
            o.holes = holes;
            o.damage = damage;
            o.tick = Mathf.Max(0.1f, tick);
            o.source = source;
            o.Build();
            return o;
        }

        public void SetArea(Rect r)
        {
            if (r == area) return;
            area = r;
            if (sr != null) Destroy(sr.gameObject);
            Build();
        }

        void Build()
        {
            w = Mathf.Clamp(Mathf.CeilToInt(area.width * CellsPerUnit), 4, 256);
            h = Mathf.Clamp(Mathf.CeilToInt(area.height * CellsPerUnit), 4, 256);
            tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            px = new Color32[w * h];
            var sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), CellsPerUnit);
            sr = BossSprites.NewRenderer("Overlay", sprite, Color.white, order, transform);
            transform.position = area.center;
            sr.transform.localScale = new Vector3(area.width / (w / CellsPerUnit), area.height / (h / CellsPerUnit), 1f);
        }

        void LateUpdate()
        {
            var list = holes != null ? holes() : null;
            Color32 fill = color;
            Color32 clear = new Color32(fill.r, fill.g, fill.b, 0);
            float cw = area.width / w, ch = area.height / h;
            for (int y = 0; y < h; y++)
            {
                float wy = area.yMin + (y + 0.5f) * ch;
                for (int x = 0; x < w; x++)
                {
                    float wx = area.xMin + (x + 0.5f) * cw;
                    float k = 1f;
                    if (list != null)
                        foreach (var (c, r) in list)
                        {
                            float d = Mathf.Sqrt((wx - c.x) * (wx - c.x) + (wy - c.y) * (wy - c.y));
                            if (d < r) { k = 0f; break; }
                            if (d < r + 0.5f) k = Mathf.Min(k, 0.5f); // 가장자리 한 칸은 반투명
                        }
                    px[y * w + x] = k >= 1f ? fill : (k <= 0f ? clear : new Color32(fill.r, fill.g, fill.b, (byte)(fill.a * k)));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false);

            if (damage <= 0f || Time.time < armedAt || Time.time < nextTick) return;
            var motor = PlayerMotor.Local;
            if (motor == null) return;
            var hp = motor.GetComponent<PlayerHealth>();
            if (hp == null || !hp.CanBeHit) return;
            Vector2 p = motor.transform.position;
            if (!area.Contains(p) || Inside(list, p)) return;
            nextTick = Time.time + tick;
            hp.TakeDamage(new DamageInfo { Amount = damage, Knockback = Vector2.zero, SourceTeam = Team.Enemy, Source = source });
        }

        public static bool Inside(List<(Vector2 center, float radius)> list, Vector2 p)
        {
            if (list == null) return false;
            foreach (var (c, r) in list)
                if ((p - c).magnitude <= r) return true;
            return false;
        }

        void OnDestroy()
        {
            if (tex != null) Destroy(tex);
        }
    }

    /// <summary>
    /// 이 PC의 플레이어를 한쪽으로 천천히 민다 (중력 흐름, 숨 들이마시기). 몸으로 밀지 않고 위치만 조금씩 옮긴다.
    /// shelter가 true를 돌려주는 자리(기둥 뒤 등)에서는 밀리지 않는다.
    /// </summary>
    public class BossPull : MonoBehaviour
    {
        Func<Vector2, Vector2> velocityAt;
        Func<Vector2, bool> shelter;
        float until;

        public static BossPull Spawn(float seconds, Func<Vector2, Vector2> velocityAt, Func<Vector2, bool> shelter = null)
        {
            var go = new GameObject("Boss_Pull");
            var p = go.AddComponent<BossPull>();
            p.until = Time.time + seconds;
            p.velocityAt = velocityAt;
            p.shelter = shelter;
            return p;
        }

        public void Extend(float seconds) => until = Mathf.Max(until, Time.time + seconds);

        void FixedUpdate()
        {
            if (Time.time >= until) { Destroy(gameObject); return; }
            var motor = PlayerMotor.Local;
            if (motor == null || motor.IsDowned || motor.IsDashing) return;
            var body = motor.GetComponent<Rigidbody2D>();
            Vector2 pos = body != null ? body.position : (Vector2)motor.transform.position;
            if (shelter != null && shelter(pos)) return;
            Vector2 v = velocityAt(pos);
            if (body != null) body.position = pos + v * Time.fixedDeltaTime;
            else motor.transform.position = pos + v * Time.fixedDeltaTime;
        }
    }
}
