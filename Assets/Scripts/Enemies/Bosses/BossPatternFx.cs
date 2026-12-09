using System.Collections.Generic;
using AstralKin.Vfx;
using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>
    /// 보스 패턴 이펙트 (12/9 임시 적용, PixelLab vfx_workbench로 만든 16종).
    ///
    /// 그림: Assets/Art/Effects/Boss/Resources/BossFx/bossfx_&lt;키&gt;.png (한 장 크기 w×h를 왼쪽 위부터 줄줄이, 한 줄 최대 2048px).
    /// - 그림 안의 기준점(ax, ay = 장판 가운데·발밑, 왼쪽 위 기준 px)이 월드 위치에 오게 놓는다. 32px = 1칸, 크기는 바꾸지 않는다
    ///   (그림 속 경고 고리 반지름 = 패턴 장판 반지름으로 그렸다. radius 값 참고).
    /// - impact = 맞는 순간(장판이 터지는 장)까지의 초. Play의 impactIn에 '지금부터 장판이 터질 때까지'를 주면 그 순간이 맞도록 늦게 시작한다.
    /// - 반복 이펙트(장판·빨아들이기 등)는 loopSeconds 동안 돈다.
    /// 판정·경고 장판은 지금처럼 코드(EnemyHazard 등)가 그린다. 이 그림은 보기만 한다. 수치 TEMP.
    /// </summary>
    public static class BossPatternFx
    {
        public struct Def
        {
            public int w, h, frames, fps, ax, ay, radius;
            public bool loop;
            public float impact;
            public Def(int w, int h, int frames, int fps, bool loop, int ax, int ay, float impact, int radius)
            { this.w = w; this.h = h; this.frames = frames; this.fps = fps; this.loop = loop; this.ax = ax; this.ay = ay; this.impact = impact; this.radius = radius; }
        }

        // 키, 크기, 장 수, fps, 반복, 기준점, 맞는 순간(초), 그림 속 장판 반지름(px)
        static readonly Dictionary<string, Def> Defs = new Dictionary<string, Def>
        {
            { "queen_pollen", new Def(128, 116, 24, 12, true, 64, 58, 0.0f, 48) },
            { "firefly_ring", new Def(144, 144, 20, 20, false, 72, 72, 0.0f, 0) },
            { "tree_circle", new Def(224, 216, 24, 20, false, 112, 108, 0.05f, 102) },
            { "golem_slam", new Def(192, 184, 22, 20, false, 96, 92, 0.03f, 70) },
            { "rabbit_leap", new Def(192, 232, 26, 20, false, 96, 150, 0.47f, 70) },
            { "spider_web", new Def(120, 116, 16, 8, true, 60, 58, 0.0f, 48) },
            { "whale_drop", new Def(96, 156, 24, 20, false, 48, 120, 0.36f, 29) },
            { "mirage_mirror", new Def(96, 104, 24, 20, false, 48, 52, 0.0f, 0) },
            { "ray_bolt", new Def(128, 220, 22, 20, false, 64, 172, 0.5f, 42) }, // 번개 줄기가 땅에 닿는 장(10장째)에 맞춤 (PC 확인: 0.4초면 1~2장 늦게 닿음)
            { "obs_star", new Def(96, 160, 24, 20, false, 48, 134, 0.5f, 22) },
            { "warden_ring", new Def(160, 224, 24, 20, false, 80, 150, 0.48f, 58) }, // v4: 맞은 뒤에도 안전 장판(58px) 밖으로 퍼지지 않음
            { "devourer_inhale", new Def(168, 168, 16, 12, true, 84, 84, 0.0f, 0) }, // 입 둘레 모든 쪽에서 빨려 듦 (v4)
            { "giant_flare", new Def(128, 200, 24, 20, false, 64, 148, 0.43f, 42) },
            { "knight_flame", new Def(48, 64, 19, 20, false, 24, 50, 0.15f, 0) },  // 불길 줄을 따라 놓는 불기둥 하나 (v4)
            { "knight_fireloop", new Def(48, 48, 12, 12, true, 24, 38, 0.0f, 0) }, // 남는 불길 장판 (v4)
            { "beast_roar", new Def(192, 192, 20, 20, false, 96, 96, 0.04f, 0) },
            { "swallower_void", new Def(176, 176, 16, 12, true, 88, 88, 0.0f, 0) },
        };

        static readonly Dictionary<string, Sprite[]> cache = new Dictionary<string, Sprite[]>();

        static Sprite[] Frames(string key, Def d)
        {
            if (cache.TryGetValue(key, out var got)) return got;
            Sprite[] frames = null;
            var tex = Resources.Load<Texture2D>("BossFx/bossfx_" + key);
            if (tex != null)
            {
                int cols = Mathf.Max(1, tex.width / d.w);
                frames = new Sprite[d.frames];
                var pivot = new Vector2(d.ax / (float)d.w, 1f - d.ay / (float)d.h);
                for (int i = 0; i < d.frames; i++)
                {
                    int cx = i % cols, cy = i / cols;
                    var rect = new Rect(cx * d.w, tex.height - (cy + 1) * d.h, d.w, d.h);
                    if (rect.y < 0) { frames = null; break; }
                    frames[i] = Sprite.Create(tex, rect, pivot, 32f, 0, SpriteMeshType.FullRect);
                    frames[i].name = key + "_" + i;
                }
            }
            if (frames == null) Debug.LogWarning($"[보스 이펙트] {key} 그림을 못 찾았다 (Resources/BossFx/bossfx_{key})");
            cache[key] = frames;
            return frames;
        }

        /// <summary>모든 PC에서 각자 부른다 (BossBase.PatternFx가 RPC로 보낸다).</summary>
        public static void Play(string key, Vector2 at, float impactIn, float loopSeconds, bool flipX, int sortingLayerId, int sortingOrder)
        {
            if (!Defs.TryGetValue(key, out var d)) { Debug.LogWarning($"[보스 이펙트] 모르는 키 {key}"); return; }
            var frames = Frames(key, d);
            if (frames == null) return;
            var go = new GameObject("BossFx_" + key);
            go.transform.position = new Vector3(at.x, at.y, 0f);
            var sr = FxGlow.Apply(go.AddComponent<SpriteRenderer>());
            sr.sortingLayerID = sortingLayerId;
            sr.sortingOrder = sortingOrder;
            sr.flipX = flipX;
            sr.enabled = false;
            var p = go.AddComponent<BossPatternFxPlayer>();
            // 맞는 순간을 맞춘다: 시작 = 지금 + (장판이 터질 때까지 - 그림 속 맞는 순간). 늦었으면 앞 장을 건너뛴다.
            p.Begin(sr, frames, d.fps, impactIn - d.impact, d.loop ? Mathf.Max(0.1f, loopSeconds) : 0f);
        }
    }

    /// <summary>BossPatternFx 하나를 재생하고 스스로 지운다.</summary>
    public sealed class BossPatternFxPlayer : MonoBehaviour
    {
        SpriteRenderer sr;
        Sprite[] frames;
        float fps, t, loopFor;

        public void Begin(SpriteRenderer sr, Sprite[] frames, float fps, float startDelay, float loopFor)
        {
            this.sr = sr; this.frames = frames; this.fps = Mathf.Max(1f, fps); this.loopFor = loopFor;
            t = -startDelay; // 0보다 작으면 기다리고, 크면 그만큼 앞 장을 건너뛴다
            Tick();
        }

        void Update() { t += Time.deltaTime; Tick(); }

        void Tick()
        {
            if (frames == null) { Destroy(gameObject); return; }
            if (t < 0f) { sr.enabled = false; return; }
            int i = Mathf.FloorToInt(t * fps);
            if (loopFor > 0f)
            {
                if (t >= loopFor) { Destroy(gameObject); return; }
                i %= frames.Length;
            }
            else if (i >= frames.Length) { Destroy(gameObject); return; }
            sr.sprite = frames[i];
            sr.enabled = true;
        }
    }
}
