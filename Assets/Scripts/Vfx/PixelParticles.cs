using System.Collections.Generic;
using AstralKin.Player;
using UnityEngine;

namespace AstralKin.Vfx
{
    /// <summary>
    /// 픽셀 입자 (SH 12/9 "화면 생동감" 4번): 타격 불꽃과 달릴 때 발먼지.
    /// - 입자 하나 = 1픽셀(1/32 유닛) 스프라이트. 자리는 매 프레임 그림 픽셀 단위로 맞추고 회전하지 않는다 (픽셀아트가 번지지 않게).
    /// - 불꽃은 별 이펙트와 같은 하늘색·금색·흰색 팔레트만 쓰고 FxGlow 재질이라 블룸에 살짝 빛난다. 튀어 올랐다 떨어져 바닥에서 한 번 튕긴다.
    /// - 발먼지는 흐린 회색 점이 발밑에서 조금 떠올랐다 사라진다 (빛나지 않을 만큼 어두운 색).
    /// - 각자 화면에서만 그린다. 한 화면에 최대 MaxParticles개 (넘으면 새 입자를 내지 않는다).
    /// 수치는 모두 TEMP.
    /// </summary>
    public class PixelParticles : MonoBehaviour
    {
        const float PPU = 32f;
        public const int MaxParticles = 300;
        const float Gravity = 10f;              // 유닛/초² (320px/초²)
        const float DustInterval = 0.08f;       // 달리는 동안 발먼지 간격
        const int DustPerPuff = 3;              // 한 번에 나는 먼지 점 수 (12/9 PC 점검: 1개는 거의 안 보였다)
        const float DustMinSpeed = 2.4f;        // 이 속도(유닛/초)보다 빨라야 발먼지가 난다

        static readonly Color[] SparkColors =
        {
            new Color(1f, 0.965f, 0.784f),      // #fff6c8
            new Color(1f, 0.827f, 0.42f),       // #ffd36b
            new Color(0.561f, 0.91f, 1f),       // #8fe8ff
            Color.white,
        };
        // 흐린 회백색. 채도가 낮아서 FxGlow가 밝히지 않는다 (흰색에 가까운 픽셀은 발광 안 함).
        static readonly Color DustColor = new Color(0.74f, 0.75f, 0.82f, 0.7f);

        static PixelParticles instance;

        /// <summary>옵션 '효과 > 픽셀 입자' (12/9): 1 = 전부, 0.5 = 줄임(불꽃 절반, 발먼지 1점), 0 = 끔. 각자 화면에서만.</summary>
        public static float Amount = 1f;

        struct P
        {
            public SpriteRenderer sr;
            public Vector2 pos, vel;
            public float life, maxLife, floorY, gravity, drag;
            public Color color;
            public bool bounce, active;
        }

        readonly List<P> pool = new List<P>();
        int activeCount;
        Sprite pixel;
        readonly Dictionary<PlayerNetwork, (Vector2 last, float timer, SpriteRenderer body)> runners = new Dictionary<PlayerNetwork, (Vector2, float, SpriteRenderer)>();
        readonly List<PlayerNetwork> gone = new List<PlayerNetwork>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            var go = new GameObject("PixelParticles (runtime)");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<PixelParticles>();
        }

        void Awake()
        {
            var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, hideFlags = HideFlags.HideAndDontSave };
            tex.SetPixel(0, 0, Color.white);
            tex.Apply();
            pixel = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0f, 0f), PPU, 0, SpriteMeshType.FullRect);
            pixel.hideFlags = HideFlags.HideAndDontSave;
        }

        /// <summary>at에서 타격 불꽃을 count개 튀긴다. order = 맞은 몸의 정렬 순서 (그 위에 그린다). gold = 금빛 두 색만 (치명타·마무리·재화).</summary>
        public static void Sparks(Vector2 at, int count, int sortingLayerId, int order, float power = 1f, bool gold = false)
        {
            if (instance == null || !ScreenJuice.Enabled || Amount <= 0f) return;
            count = Mathf.CeilToInt(count * Mathf.Clamp01(Amount));
            for (int i = 0; i < count; i++)
            {
                float a = Random.value * Mathf.PI * 2f;
                float v = Random.Range(1.25f, 3.2f) * power;
                var vel = new Vector2(Mathf.Cos(a) * v, Mathf.Sin(a) * v + 1.5f);
                float floor = at.y - Random.Range(0.3f, 0.55f);
                instance.Spawn(at, vel, Random.Range(0.35f, 0.7f), SparkColors[gold ? i % 2 : i % SparkColors.Length], Gravity, 0f, floor, true, sortingLayerId, order + 3);
            }
        }

        /// <summary>
        /// 부서진 조각 (GameFeel 12번): 주어진 색들로 1픽셀 조각을 튀긴다. 불꽃보다 낮게 퍼지고 바닥에 한 번 튕긴 뒤 조금 더 남는다.
        /// </summary>
        public static void Shards(Vector2 at, Color32[] colors, int count, int sortingLayerId, int order, float spread)
        {
            if (instance == null || !ScreenJuice.Enabled || Amount <= 0f || colors == null) return;
            count = Mathf.Min(count, colors.Length);
            if (Amount < 1f) count = Mathf.CeilToInt(count * Mathf.Clamp01(Amount));
            for (int i = 0; i < count; i++)
            {
                float a = Random.value * Mathf.PI * 2f;
                float v = Random.Range(0.8f, 2.4f);
                var from = at + new Vector2(Random.Range(-spread, spread), Random.Range(0f, spread));
                var vel = new Vector2(Mathf.Cos(a) * v, Mathf.Abs(Mathf.Sin(a)) * v + 1.2f);
                float floor = at.y - Random.Range(0.05f, 0.25f);
                instance.Spawn(from, vel, Random.Range(0.5f, 0.9f), colors[i], Gravity, 0f, floor, true, sortingLayerId, order + 1);
            }
        }

        void Spawn(Vector2 at, Vector2 vel, float life, Color color, float gravity, float drag, float floorY, bool bounce, int layer, int order)
        {
            if (activeCount >= MaxParticles) return;
            int slot = -1;
            for (int i = 0; i < pool.Count; i++) if (!pool[i].active) { slot = i; break; }
            if (slot < 0)
            {
                var go = new GameObject("px");
                go.transform.SetParent(transform, false);
                var sr = FxGlow.Apply(go.AddComponent<SpriteRenderer>());
                sr.sprite = pixel;
                pool.Add(new P { sr = sr });
                slot = pool.Count - 1;
            }
            var p = pool[slot];
            p.pos = at; p.vel = vel; p.life = 0f; p.maxLife = life; p.color = color;
            p.gravity = gravity; p.drag = drag; p.floorY = floorY; p.bounce = bounce; p.active = true;
            p.sr.sortingLayerID = layer;
            p.sr.sortingOrder = order;
            p.sr.color = color;
            p.sr.gameObject.SetActive(true);
            pool[slot] = p;
            activeCount++;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            // 걸음 먼지 그림(GameFeel 5번, PlayerFeel)이 켜져 있으면 점 먼지는 쉰다 (둘이 겹치면 지저분하다)
            if (ScreenJuice.Enabled && Amount > 0f && !GameFeel.On(GameFeel.StepDust)) UpdateDust(dt);

            for (int i = 0; i < pool.Count; i++)
            {
                var p = pool[i];
                if (!p.active) continue;
                p.life += dt;
                if (p.life >= p.maxLife || !ScreenJuice.Enabled)
                {
                    p.active = false;
                    p.sr.gameObject.SetActive(false);
                    pool[i] = p;
                    activeCount--;
                    continue;
                }
                p.vel.y -= p.gravity * dt;
                if (p.drag > 0f) p.vel *= Mathf.Max(0f, 1f - p.drag * dt);
                p.pos += p.vel * dt;
                if (p.bounce && p.pos.y < p.floorY && p.vel.y < 0f)
                {
                    p.pos.y = p.floorY;
                    p.vel.y *= -0.35f;
                    p.vel.x *= 0.6f;
                }
                float k = p.life / p.maxLife;
                var c = p.color;
                // 알파는 3단계로만 (반투명 그라데이션 없이 깜빡이듯 사라지게)
                c.a *= k < 0.6f ? 1f : k < 0.85f ? 0.6f : 0.3f;
                p.sr.color = c;
                // 처음 0.06초는 2픽셀로 크게 튄다
                float size = p.bounce && p.life < 0.06f ? 2f : 1f;
                var t = p.sr.transform;
                t.position = new Vector3(Mathf.Round(p.pos.x * PPU) / PPU, Mathf.Round(p.pos.y * PPU) / PPU, 0f);
                t.localScale = new Vector3(size, size, 1f);
                pool[i] = p;
            }
        }

        void UpdateDust(float dt)
        {
            if (dt <= 0f) return;
            var players = PlayerNetwork.All;
            for (int i = 0; i < players.Count; i++)
            {
                var pl = players[i];
                if (pl == null || !pl.isActiveAndEnabled) continue;
                Vector2 now = pl.transform.position;
                if (!runners.TryGetValue(pl, out var r) || r.body == null)
                {
                    r = (now, 0f, MainRenderer(pl));
                    runners[pl] = r;
                    continue;
                }
                float speed = (now - r.last).magnitude / dt;
                r.timer -= dt;
                if (speed > DustMinSpeed && speed < 20f && r.timer <= 0f && r.body != null)
                {
                    r.timer = DustInterval;
                    // 움직이는 반대쪽(발 뒤)으로 조금 밀려나며 떠오른다
                    Vector2 back = (r.last - now).normalized * 0.6f;
                    int puff = Amount >= 1f ? DustPerPuff : 1;
                    for (int d = 0; d < puff; d++)
                    {
                        var at = now + new Vector2(Random.Range(-4, 5) / PPU, Random.Range(-1, 2) / PPU);
                        var vel = back + new Vector2(Random.Range(-0.3f, 0.3f), Random.Range(0.2f, 0.55f));
                        Spawn(at, vel, Random.Range(0.35f, 0.5f), DustColor, 0f, 2.5f, float.NegativeInfinity, false, r.body.sortingLayerID, r.body.sortingOrder - 1);
                    }
                }
                r.last = now;
                runners[pl] = r;
            }
            if (runners.Count > players.Count)
            {
                gone.Clear();
                foreach (var kv in runners) if (kv.Key == null) gone.Add(kv.Key);
                foreach (var g in gone) runners.Remove(g);
            }
        }

        /// <summary>몸 그림: 켜져 있는 SpriteRenderer 중 가장 큰 것.</summary>
        static SpriteRenderer MainRenderer(Component c)
        {
            SpriteRenderer best = null;
            float bestArea = 0f;
            foreach (var sr in c.GetComponentsInChildren<SpriteRenderer>())
            {
                if (!sr.enabled || sr.sprite == null) continue;
                var size = sr.bounds.size;
                float area = size.x * size.y;
                if (area > bestArea) { bestArea = area; best = sr; }
            }
            return best;
        }
    }
}
