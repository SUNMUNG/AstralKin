using System.Collections.Generic;
using AstralKin.Enemies;
using UnityEngine;

namespace AstralKin.Vfx
{
    /// <summary>
    /// 몹이 맞을 때의 작은 별 스파크(H1)와 죽을 때의 성운 펑(D2). 모든 적, 모든 PC에 공통으로 나온다.
    /// 그림: Assets/Art/Effects/Enemy/Resources/EnemyFx/ (README 참고).
    /// 캐릭터 전용 명중 그림이 같은 자리에 나왔으면(Claim) 공통 스파크는 그 자리에서 쉰다.
    /// 화면 생동감 3·4번(ScreenJuice): 맞을 때마다 바닥을 비추는 짧은 빛과 1픽셀 불꽃도 낸다. 이건 Claim과 상관없이 나온다.
    /// </summary>
    public class EnemyHitFx : MonoBehaviour
    {
        const float PPU = 32f;
        // 맞는 스파크: 29x33 칸 5장, 별 가운데 = 칸의 (13.5, 16.5).
        const int HitW = 29, HitH = 33;
        static readonly Vector2 HitPivot = new Vector2(13.5f / HitW, 1f - 16.5f / HitH);
        const float HitFps = 16f;
        // 죽는 펑: 80x80 칸 9장, 구름 가운데 = 칸의 (40.5, 40.5). 앞 두 장은 몸이 흰 실루엣으로 번쩍이는 동안.
        const int DeathW = 80, DeathH = 80;
        static readonly Vector2 DeathPivot = new Vector2(40.5f / DeathW, 1f - 40.5f / DeathH);
        const float DeathFps = 16f;
        const float SilhouetteTime = 0.12f;

        // 같은 적에게는 이 간격보다 자주 스파크를 내지 않는다 (예전 무료 이펙트와 같은 값).
        const float PerEnemyGap = 0.08f;
        // 캐릭터 전용 명중 그림이 이만큼 가까이, 이만큼 최근에 나왔으면 공통 스파크를 건너뛴다.
        const float ClaimRadius = 0.35f, ClaimTime = 0.1f;
        const int MaxHits = 24, MaxDeaths = 12;
        // 타격 빛 (TEMP): 별빛 하늘색. sRGB 배수라 바탕 밝기(약 0.57)에 더해진다. 보스는 더 넓게.
        static readonly Vector3 HitLightColor = new Vector3(0.5f, 0.72f, 0.9f);
        const float HitLightRadius = 2.6f, BossHitLightRadius = 3.6f, HitLightTime = 0.25f;
        const int HitSparks = 9, BossHitSparks = 16;
        // 한 프레임에 여러 마리를 맞히면 빛·불꽃이 겹쳐 눈부시다: 타격 빛은 2개, 불꽃은 첫 마리만 다 내고 나머지는 4개씩, 합쳐 24개까지 (TEMP).
        const int MaxHitLightsPerFrame = 2, ExtraEnemySparks = 4, MaxSparksPerFrame = 24;

        static EnemyHitFx instance;
        static readonly List<(Vector2 at, float time)> claims = new List<(Vector2, float)>();

        Sprite[] hitFrames, deathFrames;
        Material fillMaterial;
        readonly List<VfxFlipbook> hits = new List<VfxFlipbook>();
        readonly List<VfxFlipbook> deaths = new List<VfxFlipbook>();
        readonly List<Silhouette> silhouettes = new List<Silhouette>();
        readonly List<Enemy> pending = new List<Enemy>();
        readonly Dictionary<Enemy, float> lastSpark = new Dictionary<Enemy, float>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            instance = null;
            claims.Clear();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            var go = new GameObject("EnemyHitFx");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<EnemyHitFx>();
        }

        /// <summary>캐릭터 전용 명중 그림을 at에 냈다고 알린다. 그 자리의 공통 스파크는 나오지 않는다.</summary>
        public static void Claim(Vector2 at)
        {
            claims.Add((at, Time.time));
        }

        void Awake()
        {
            hitFrames = Slice(Resources.Load<Texture2D>("EnemyFx/fx_enemy_hit"), HitW, HitH, HitPivot);
            deathFrames = Slice(Resources.Load<Texture2D>("EnemyFx/fx_enemy_death"), DeathW, DeathH, DeathPivot);
            var fill = Shader.Find("AstralKin/RollFxFill");
            if (fill != null) fillMaterial = new Material(fill) { name = "EnemyHitFx silhouette" };
            Enemy.AnyDamaged += OnDamaged;
            Enemy.AnyDeathShown += OnDeathShown;
        }

        void OnDestroy()
        {
            Enemy.AnyDamaged -= OnDamaged;
            Enemy.AnyDeathShown -= OnDeathShown;
            if (instance == this) instance = null;
        }

        static Sprite[] Slice(Texture2D tex, int w, int h, Vector2 pivot)
        {
            if (tex == null) return null;
            int n = tex.width / w;
            var frames = new Sprite[n];
            for (int i = 0; i < n; i++)
                frames[i] = Sprite.Create(tex, new Rect(i * w, tex.height - h, w, h), pivot, PPU, 0, SpriteMeshType.FullRect);
            return frames;
        }

        void OnDamaged(Enemy enemy)
        {
            if (enemy == null || hitFrames == null || enemy.IsDead) return;
            if (lastSpark.TryGetValue(enemy, out float at) && Time.time - at < PerEnemyGap) return;
            lastSpark[enemy] = Time.time;
            // 캐릭터 전용 명중 그림이 같은 프레임 안에서 앞이든 뒤든 나올 수 있어서, 내는 것은 LateUpdate까지 미룬다.
            if (!pending.Contains(enemy)) pending.Add(enemy);
        }

        void OnDeathShown(Enemy enemy)
        {
            if (enemy == null) return;
            pending.Remove(enemy);
            lastSpark.Remove(enemy);
            var body = MainRenderer(enemy);
            int layer = body != null ? body.sortingLayerID : 0;
            int order = body != null ? body.sortingOrder + 2 : 0;
            if (body != null) ShowSilhouette(body);
            if (deathFrames == null) return;
            float scale = enemy.IsBoss ? 2f : enemy.IsElite ? 1.5f : 1f;
            var fb = Take(deaths, MaxDeaths, "EnemyFx death");
            if (fb == null) return;
            fb.Play(deathFrames, DeathFps, Snap(enemy.HitPoint), layer, order, false, Vector3.zero);
            fb.transform.localScale = new Vector3(scale, scale, 1f);
        }

        void LateUpdate()
        {
            float now = Time.time;
            claims.RemoveAll(c => now - c.time > ClaimTime);
            int lightsThisFrame = 0, sparksThisFrame = 0;
            for (int i = 0; i < pending.Count; i++)
            {
                var enemy = pending[i];
                if (enemy == null || enemy.IsDead) continue;
                Vector2 at = enemy.HitPoint;
                var body = MainRenderer(enemy);
                if (ScreenJuice.Enabled)
                {
                    if (enemy.IsBoss || lightsThisFrame < MaxHitLightsPerFrame)
                    {
                        lightsThisFrame++;
                        AstralKin.Rooms.MoodLighting.Flash(at, HitLightColor, enemy.IsBoss ? BossHitLightRadius : HitLightRadius, HitLightTime);
                    }
                    int want = enemy.IsBoss ? BossHitSparks : (sparksThisFrame == 0 ? HitSparks : ExtraEnemySparks);
                    int sparks = enemy.IsBoss ? want : Mathf.Min(want, MaxSparksPerFrame - sparksThisFrame);
                    if (sparks > 0)
                    {
                        sparksThisFrame += sparks;
                        PixelParticles.Sparks(at, sparks, body != null ? body.sortingLayerID : 0, body != null ? body.sortingOrder : 0, enemy.IsBoss ? 1.3f : 1f);
                    }
                }
                if (Claimed(at)) continue;
                var fb = Take(hits, MaxHits, "EnemyFx hit");
                if (fb == null) break;
                // 매번 같은 자리에 겹치지 않게 1~2픽셀 흔든다.
                at += new Vector2(Random.Range(-2, 3), Random.Range(-2, 3)) / PPU;
                fb.Play(hitFrames, HitFps, Snap(at), body != null ? body.sortingLayerID : 0, body != null ? body.sortingOrder + 2 : 0, Random.value < 0.5f, Vector3.zero);
                float scale = enemy.IsBoss ? 1.5f : 1f;
                fb.transform.localScale = new Vector3(scale, scale, 1f);
            }
            pending.Clear();
            if (lastSpark.Count > 64) lastSpark.Clear();

            for (int i = 0; i < silhouettes.Count; i++)
            {
                var s = silhouettes[i];
                if (s.renderer.gameObject.activeSelf && now >= s.until) s.renderer.gameObject.SetActive(false);
            }
        }

        static bool Claimed(Vector2 at)
        {
            foreach (var c in claims)
                if ((c.at - at).sqrMagnitude <= ClaimRadius * ClaimRadius) return true;
            return false;
        }

        static Vector3 Snap(Vector2 p) => new Vector3(Mathf.Round(p.x * PPU) / PPU, Mathf.Round(p.y * PPU) / PPU, 0f);

        static VfxFlipbook Take(List<VfxFlipbook> pool, int max, string name)
        {
            foreach (var f in pool) if (f != null && !f.Playing) return f;
            pool.RemoveAll(f => f == null);
            if (pool.Count >= max) return null;
            var nf = VfxFlipbook.Create(instance != null ? instance.transform : null, name);
            pool.Add(nf);
            return nf;
        }

        /// <summary>몸 그림: 켜져 있는 SpriteRenderer 중 가장 큰 것 (그림자·표시 같은 작은 것 말고).</summary>
        static SpriteRenderer MainRenderer(Enemy enemy)
        {
            SpriteRenderer best = null;
            float bestArea = 0f;
            foreach (var sr in enemy.GetComponentsInChildren<SpriteRenderer>())
            {
                if (!sr.enabled || sr.sprite == null) continue;
                var size = sr.bounds.size;
                float area = size.x * size.y;
                if (area > bestArea) { bestArea = area; best = sr; }
            }
            return best;
        }

        /// <summary>죽는 순간 몸을 흰 실루엣으로 덮는다 (펑의 앞 두 장 동안).</summary>
        void ShowSilhouette(SpriteRenderer body)
        {
            if (fillMaterial == null) return;
            Silhouette slot = null;
            foreach (var s in silhouettes) if (!s.renderer.gameObject.activeSelf) { slot = s; break; }
            if (slot == null)
            {
                if (silhouettes.Count >= MaxDeaths) return;
                var go = new GameObject("EnemyFx silhouette");
                go.transform.SetParent(transform, false);
                slot = new Silhouette { renderer = go.AddComponent<SpriteRenderer>() };
                slot.renderer.sharedMaterial = fillMaterial;
                silhouettes.Add(slot);
            }
            var r = slot.renderer;
            var t = body.transform;
            r.transform.SetPositionAndRotation(t.position, t.rotation);
            r.transform.localScale = t.lossyScale;
            r.sprite = body.sprite;
            r.flipX = body.flipX;
            r.flipY = body.flipY;
            r.color = new Color(0.965f, 0.992f, 0.992f, 1f); // #f6fdfd
            r.sortingLayerID = body.sortingLayerID;
            r.sortingOrder = body.sortingOrder + 1;
            slot.until = Time.time + SilhouetteTime;
            r.gameObject.SetActive(true);
        }

        class Silhouette
        {
            public SpriteRenderer renderer;
            public float until;
        }
    }
}
