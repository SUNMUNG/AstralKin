using System.Collections.Generic;
using UnityEngine;

namespace AstralKin.Rooms
{
    /// <summary>
    /// 바닥 모양 접지 그림자 + 발밑 풀 (SH 12/9: "마름모 꼴 소품이 떠 보인다", 코드로 먼저 해결).
    /// 픽셀랩 소품 상당수가 비스듬한(아이소메트릭) 각도로 그려져 바닥이 마름모이고, 아래 꼭짓점 하나만 땅에 닿는다.
    /// 예전 발밑 타원은 가로로 납작해서 들린 양옆 모서리 밖으로 삐져나왔고, 그래서 물건이 그림자 위에 떠 보였다.
    /// 여기서는 그림의 열마다 가장 아래 불투명 픽셀(바닥 윤곽)을 재서, 그 바로 아래 몇 줄에만 그림자를 깐다.
    /// 마름모 소품은 V자 그림자, 정면 소품은 가로 띠가 된다. 풀(Tufts)은 바닥 윤곽 위에 2~4px 풀잎을 세워 딱딱한 밑선을 덮는다.
    /// 소품 그림은 Read/Write가 꺼져 있어서 GPU로 한 번 복사해 읽는다 (그림마다 한 번, 결과는 캐시).
    /// 읽기에 실패하면 null을 돌려준다. 부르는 쪽은 예전 타원으로 돌아간다.
    /// 수치는 TEMP (미리보기로 고른 값).
    /// </summary>
    public static class ContactShadow
    {
        /// <summary>바닥 윤곽 아래 1~4번째 줄의 진하기 (SpriteRenderer.color 알파를 곱한다). 옆 열은 SideFactor배.</summary>
        static readonly float[] Rows = { 1f, 0.65f, 0.32f, 0.13f };
        const float SideFactor = 0.6f;
        const int Pad = 1;              // 좌우 여백 (옆 열 번짐)
        static readonly Color32 Ink = new Color32(6, 6, 29, 255);

        static readonly Dictionary<Sprite, Sprite> shadows = new Dictionary<Sprite, Sprite>();
        static readonly Dictionary<Sprite, int[]> profiles = new Dictionary<Sprite, int[]>();
        static readonly Dictionary<(Sprite, int), Sprite> tufts = new Dictionary<(Sprite, int), Sprite>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            shadows.Clear();
            profiles.Clear();
            tufts.Clear();
        }

        /// <summary>
        /// 그림 픽셀 (아래에서 위로, 줄마다 왼쪽에서 오른쪽). sprite.rect 크기. 실패하면 null.
        /// </summary>
        public static Color32[] ReadPixels(Sprite sprite)
        {
            if (sprite == null || sprite.texture == null) return null;
            var tex = sprite.texture;
            var r = sprite.textureRect;
            int x0 = Mathf.RoundToInt(r.x), y0 = Mathf.RoundToInt(r.y), w = Mathf.RoundToInt(r.width), h = Mathf.RoundToInt(r.height);
            if (w <= 0 || h <= 0) return null;
            try
            {
                if (tex.isReadable) return tex.GetPixels32Region(x0, y0, w, h);
                var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
                var prev = RenderTexture.active;
                Graphics.Blit(tex, rt);
                RenderTexture.active = rt;
                var copy = new Texture2D(w, h, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(x0, y0, w, h), 0, 0, false);
                copy.Apply(false);
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                var px = copy.GetPixels32();
                Object.Destroy(copy);
                return px;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[ContactShadow] {sprite.name} 픽셀을 읽지 못해 예전 타원 그림자를 씁니다: {e.Message}");
                return null;
            }
        }

        static Color32[] GetPixels32Region(this Texture2D tex, int x0, int y0, int w, int h)
        {
            var all = tex.GetPixels32();
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                System.Array.Copy(all, (y0 + y) * tex.width + x0, px, y * w, w);
            return px;
        }

        /// <summary>열마다 가장 아래 불투명 픽셀의 y (그림 rect 기준, 아래가 0). 빈 열은 -1. 실패하면 null.</summary>
        public static int[] Profile(Sprite sprite)
        {
            if (sprite == null) return null;
            if (profiles.TryGetValue(sprite, out var p)) return p;
            var px = ReadPixels(sprite);
            if (px != null)
            {
                int w = Mathf.RoundToInt(sprite.rect.width), h = px.Length / w;
                p = new int[w];
                for (int x = 0; x < w; x++)
                {
                    p[x] = -1;
                    for (int y = 0; y < h; y++)
                        if (px[y * w + x].a > 0) { p[x] = y; break; }
                }
            }
            profiles[sprite] = p;
            return p;
        }

        /// <summary>
        /// 바닥 윤곽을 따라가는 그림자 그림. 원래 그림과 기준점(pivot)이 같아서 같은 자리·배율·flipX로 놓으면 겹친다.
        /// 진하기는 SpriteRenderer.color 알파로 준다. 실패하면 null.
        /// </summary>
        public static Sprite For(Sprite sprite)
        {
            if (sprite == null) return null;
            if (shadows.TryGetValue(sprite, out var s)) return s;
            var prof = Profile(sprite);
            if (prof == null) { shadows[sprite] = null; return null; }
            int w = prof.Length, bottom = Rows.Length; // 그림 아래로 Rows만큼 늘린다
            int tw = w + Pad * 2, th = Mathf.RoundToInt(sprite.rect.height) + bottom;
            var a = new float[tw * th];
            for (int x = 0; x < w; x++)
            {
                if (prof[x] < 0) continue;
                for (int k = 0; k < Rows.Length; k++)
                {
                    int y = prof[x] + bottom - 1 - k; // 윤곽 바로 아래 줄부터
                    if (y < 0) break;
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int tx = x + Pad + dx;
                        float v = Rows[k] * (dx == 0 ? 1f : SideFactor);
                        int i = y * tw + tx;
                        if (v > a[i]) a[i] = v;
                    }
                }
            }
            var px = new Color32[tw * th];
            for (int i = 0; i < px.Length; i++)
                px[i] = new Color32(Ink.r, Ink.g, Ink.b, (byte)Mathf.RoundToInt(a[i] * 255f));
            var tex = new Texture2D(tw, th, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px);
            tex.Apply(false);
            var pivot = new Vector2((sprite.pivot.x + Pad) / tw, (sprite.pivot.y + bottom) / th);
            s = Sprite.Create(tex, new Rect(0, 0, tw, th), pivot, sprite.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            s.name = sprite.name + " ContactShadow (runtime)";
            shadows[sprite] = s;
            return s;
        }

        /// <summary>
        /// 바닥 윤곽 위에 세우는 풀잎 그림 (원래 그림 앞에 그린다). 색은 바닥 타일에서 고른 어두운·중간·밝은 색.
        /// 열마다 chance 확률로 풀잎 하나 (키 2~4px, 위쪽은 한 칸 기울기도). seed가 같으면 같은 모양.
        /// </summary>
        public static Sprite Tufts(Sprite sprite, Color32 dark, Color32 mid, Color32 light, int seed, float chance = 0.42f)
        {
            if (sprite == null) return null;
            if (tufts.TryGetValue((sprite, seed), out var s)) return s;
            var prof = Profile(sprite);
            if (prof == null) { tufts[(sprite, seed)] = null; return null; }
            const int below = 1; // 풀잎 뿌리가 윤곽보다 한 줄 아래에서 시작할 수 있다
            int w = prof.Length, tw = w + Pad * 2, th = Mathf.RoundToInt(sprite.rect.height) + below;
            var px = new Color32[tw * th];
            var rnd = new System.Random(seed);
            for (int x = 0; x < w; x++)
            {
                if (prof[x] < 0 || rnd.NextDouble() > chance) continue;
                int root = prof[x] + below - (rnd.Next(3) == 0 ? 1 : 0); // 윤곽 바로 아래 또는 윤곽 줄
                int hgt = new[] { 2, 3, 3, 4 }[rnd.Next(4)];
                for (int k = 0; k < hgt; k++)
                {
                    int lean = k < 2 ? 0 : rnd.Next(3) - 1;
                    int tx = x + Pad + lean, ty = root + k;
                    if (tx < 0 || tx >= tw || ty < 0 || ty >= th) continue;
                    px[ty * tw + tx] = k == hgt - 1 ? light : (k > 0 ? mid : dark);
                }
            }
            var tex = new Texture2D(tw, th, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px);
            tex.Apply(false);
            var pivot = new Vector2((sprite.pivot.x + Pad) / tw, (sprite.pivot.y + below) / th);
            s = Sprite.Create(tex, new Rect(0, 0, tw, th), pivot, sprite.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            s.name = sprite.name + " Tufts (runtime)";
            tufts[(sprite, seed)] = s;
            return s;
        }

        /// <summary>바닥 타일 그림에서 풀잎 색 셋 (밝기 순 1/6, 1/2, 5/6 지점). 실패하면 false.</summary>
        public static bool GroundColors(Sprite tile, out Color32 dark, out Color32 mid, out Color32 light)
        {
            dark = mid = light = default;
            var px = ReadPixels(tile);
            if (px == null || px.Length == 0) return false;
            var list = new List<Color32>(px.Length);
            foreach (var c in px) if (c.a > 0) list.Add(new Color32(c.r, c.g, c.b, 255));
            if (list.Count == 0) return false;
            list.Sort((p, q) => (p.r * 299 + p.g * 587 + p.b * 114).CompareTo(q.r * 299 + q.g * 587 + q.b * 114));
            dark = list[list.Count / 6];
            mid = list[list.Count / 2];
            light = list[Mathf.Min(list.Count - 1, list.Count * 5 / 6)];
            return true;
        }
    }
}
