using System.Collections.Generic;
using UnityEngine;

namespace AstralKin.Combat
{
    /// <summary>
    /// 아이템 효과 이펙트 그림 (12/8, PixelLab 이펙트 도구로 만든 1차 그림).
    /// 그림: Assets/Art/Effects/Items/Resources/ItemFx/ (README_TEMP.md에 출처·크기).
    /// 장판(AreaVfx)·고리(RingBurstVfx.SpawnItem)·폭발(PlayBurst)·유성(MeteorStrike)·별 폭발(혜성 별, PlayStarFlash)이 쓴다.
    /// 그림 파일이 없으면 null을 돌려주고, 부르는 쪽은 예전 임시 도형을 그대로 쓴다.
    /// TEMP: 크기는 그림을 게임 반지름에 맞춰 늘이고 줄인다 (정수배 아님). 크기별 그림은 나중에 다시 뽑는다.
    /// </summary>
    public static class ItemFxArt
    {
        public const float PPU = 32f;

        /// <summary>그림 한 장(시트)의 칸 정보. 기준점(ax, ay)은 칸 왼쪽 위에서 잰 픽셀.</summary>
        public struct Sheet
        {
            public string File;
            public int W, H, Frames, Cols;
            public float Fps, Ax, Ay;
            /// <summary>게임 크기(지름)에 맞출 때 쓰는 그림 속 고리·영역의 가로 폭 (픽셀).</summary>
            public float SpanPx;

            public Sheet(string file, int w, int h, int frames, int cols, float fps, float ax, float ay, float spanPx)
            {
                File = file; W = w; H = h; Frames = frames; Cols = cols; Fps = fps; Ax = ax; Ay = ay; SpanPx = spanPx;
            }

            /// <summary>지름 diameter(칸)에 맞추는 배율.</summary>
            public float ScaleFor(float diameter) => Mathf.Max(0.05f, diameter * PPU / SpanPx);
        }

        // 아이템마다 색이 다른 장판·고리는 같은 그림을 색만 바꿔 6벌 뒀다 (star, fire, void, nebula, sun, moon).
        static readonly string[] ColorNames = { "star", "fire", "void", "nebula", "sun", "moon" };
        // PlayerCombat.FxColorOf와 같은 값 (여기서 가장 가까운 색을 고른다)
        static readonly Color[] ColorRefs =
        {
            new Color(1f, 0.95f, 0.6f), new Color(1f, 0.55f, 0.2f), new Color(0.45f, 0.2f, 0.75f),
            new Color(0.95f, 0.5f, 0.9f), new Color(1f, 0.85f, 0.35f), new Color(0.75f, 0.9f, 1f)
        };

        /// <summary>장판 A '밤하늘 웅덩이' (반복). 영역 폭 94px.</summary>
        public static Sheet Area(Color c) => new Sheet("area_A_" + ColorName(c), 100, 56, 12, 4, 12f, 50f, 30f, 94f);
        /// <summary>고리 A '이중 고리' (한 번). 마지막 고리 폭 약 107px.</summary>
        public static Sheet Ring(Color c) => new Sheet("ring_A_" + ColorName(c), 112, 72, 9, 3, 24f, 56f, 38f, 107f);
        /// <summary>폭발 C '별빛 충격파' (한 번). 바닥 파동 폭 약 108px.</summary>
        public static readonly Sheet Burst = new Sheet("burst_C", 116, 66, 12, 4, 16f, 58f, 34f, 108f);
        /// <summary>
        /// 황금 유성 (12/9, 한 번, 1.8초). 공중 시트: 떨어지는 별·섬광·불꽃 폭발·불티·돌 조각·연기 (캐릭터 위에 그린다).
        /// 기준점 = 떨어지는 자리. 크기 기준 폭 80px (구덩이 56px와 흙먼지 124px 사이) → 반지름 1.25칸일 때 1배.
        /// </summary>
        public static readonly Sheet Meteor = new Sheet("fx_meteor_air", 136, 143, 36, 6, 20f, 58f, 124f, 80f);
        /// <summary>황금 유성 바닥 시트: 데워지는 땅(예고)·구덩이·균열·그을음·흙먼지 (캐릭터 아래에 그린다). 공중 시트와 같은 칸 수·속도.</summary>
        public static readonly Sheet MeteorGround = new Sheet("fx_meteor_ground", 128, 57, 36, 6, 20f, 68f, 27f, 80f);
        /// <summary>황금 유성에서 땅에 닿는 칸 (0부터). 이 칸이 예고가 끝나는 순간에 오게 맞춘다.</summary>
        public const int MeteorImpactFrame = 10;
        /// <summary>별 폭발 시작 섬광 (별 폭발 C의 앞 2칸).</summary>
        public static readonly Sheet StarFlash = new Sheet("starburst_flash", 48, 48, 2, 2, 16f, 24f, 24f, 48f);

        static readonly Dictionary<string, Sprite[]> cache = new Dictionary<string, Sprite[]>();
        static readonly HashSet<string> missing = new HashSet<string>();
        static Sprite comet;
        static bool cometLoaded;

        public static string ColorName(Color c)
        {
            int best = 0;
            float bestD = float.MaxValue;
            for (int i = 0; i < ColorRefs.Length; i++)
            {
                float dr = c.r - ColorRefs[i].r, dg = c.g - ColorRefs[i].g, db = c.b - ColorRefs[i].b;
                float d = dr * dr + dg * dg + db * db;
                if (d < bestD) { bestD = d; best = i; }
            }
            return ColorNames[best];
        }

        /// <summary>시트를 칸마다 잘라 돌려준다. 그림이 없으면 null.</summary>
        public static Sprite[] Frames(Sheet s)
        {
            if (cache.TryGetValue(s.File, out var got)) return got;
            if (missing.Contains(s.File)) return null;
            var tex = Resources.Load<Texture2D>("ItemFx/" + s.File);
            if (tex == null)
            {
                missing.Add(s.File);
                Debug.LogWarning("[ItemFxArt] 그림을 못 찾았습니다: ItemFx/" + s.File + " (임시 도형으로 대신합니다)");
                return null;
            }
            tex.filterMode = FilterMode.Point;
            var frames = new Sprite[s.Frames];
            var pivot = new Vector2(s.Ax / s.W, 1f - s.Ay / s.H);
            for (int f = 0; f < s.Frames; f++)
            {
                var rect = new Rect(f % s.Cols * s.W, tex.height - (f / s.Cols + 1) * s.H, s.W, s.H);
                frames[f] = Sprite.Create(tex, rect, pivot, PPU, 0, SpriteMeshType.FullRect);
                frames[f].name = s.File + "_" + f;
            }
            cache[s.File] = frames;
            return frames;
        }

        /// <summary>별 폭발에서 날아가는 혜성 별 (머리가 +x 쪽). 없으면 null.</summary>
        public static Sprite Comet
        {
            get
            {
                if (cometLoaded) return comet;
                cometLoaded = true;
                var tex = Resources.Load<Texture2D>("ItemFx/starburst_comet");
                if (tex == null) return null;
                tex.filterMode = FilterMode.Point;
                // 머리 가운데(오른쪽 끝에서 5px)를 기준점으로: 맞는 자리가 머리에 오게
                comet = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2((tex.width - 5f) / tex.width, 0.5f), PPU, 0, SpriteMeshType.FullRect);
                comet.name = "starburst_comet";
                return comet;
            }
        }

        /// <summary>한 번 재생하고 사라지는 이펙트. 그림이 없으면 null.</summary>
        public static SheetFx Play(Sheet s, Vector2 position, float scale, Color tint, int sortingOrder, float startTime = 0f)
        {
            var frames = Frames(s);
            if (frames == null) return null;
            return SheetFx.Create(frames, s.Fps, false, position, scale, tint, sortingOrder, startTime);
        }

        /// <summary>폭발 C (E 돌진 끝 폭발 등). 그림이 없으면 예전 고리를 쓴다. 색은 불투명도만 쓴다.</summary>
        public static void PlayBurst(Vector2 position, float size, Color color, float fallbackLife)
        {
            var fx = Play(Burst, position, Burst.ScaleFor(size), new Color(1f, 1f, 1f, color.a > 0f ? Mathf.Min(1f, color.a / 0.9f) : 0f), 5000);
            if (fx == null) RingBurstVfx.Spawn(position, size, color, fallbackLife);
        }

        /// <summary>별 폭발 시작 섬광.</summary>
        public static void PlayStarFlash(Vector2 position, float alpha = 1f)
        {
            Play(StarFlash, position, 1f, new Color(1f, 1f, 1f, alpha), 5000);
        }
    }

    /// <summary>시트 그림을 칸마다 넘기는 단순한 재생기. 반복이 아니면 끝에서 사라진다.</summary>
    public class SheetFx : MonoBehaviour
    {
        Sprite[] frames;
        float fps;
        bool loop;
        float time;
        SpriteRenderer sr;

        public SpriteRenderer Renderer => sr;

        public static SheetFx Create(Sprite[] frames, float fps, bool loop, Vector2 position, float scale, Color tint, int sortingOrder, float startTime = 0f)
        {
            var go = new GameObject("SheetFx");
            go.transform.position = position;
            go.transform.localScale = Vector3.one * scale;
            var fx = go.AddComponent<SheetFx>();
            fx.sr = go.AddComponent<SpriteRenderer>();
            fx.sr.color = tint;
            fx.sr.sortingOrder = sortingOrder;
            fx.frames = frames;
            fx.fps = Mathf.Max(1f, fps);
            fx.loop = loop;
            fx.time = Mathf.Max(0f, startTime);
            fx.Apply();
            return fx;
        }

        void Update()
        {
            time += Time.deltaTime;
            Apply();
        }

        void Apply()
        {
            int i = Mathf.FloorToInt(time * fps);
            if (!loop && i >= frames.Length) { Destroy(gameObject); return; }
            sr.sprite = frames[((i % frames.Length) + frames.Length) % frames.Length];
        }
    }
}
