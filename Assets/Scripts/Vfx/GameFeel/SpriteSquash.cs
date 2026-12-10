using System;
using System.Collections.Generic;
using UnityEngine;

namespace AstralKin.Vfx
{
    /// <summary>
    /// 픽셀이 깨지지 않는 찌그러짐·기울기 (GameFeel 1·4·6·8번).
    /// 그림을 통째로 늘리거나 돌리면 픽셀 크기가 들쭉날쭉해져서(짭도트), 대신 "몇 줄을 빼거나 더한 그림", "위쪽을 1~2픽셀 옆으로 민 그림"을
    /// 실행 중에 한 번 만들어 두고 그 그림으로 잠깐 바꿔 끼운다. 그래서 모든 픽셀이 원래 그림과 같은 크기로 보인다.
    /// - dw: 몸 폭을 몇 픽셀 넓힐지 (짝수. 음수면 좁힌다), dh: 몸 키를 몇 줄 늘릴지 (음수면 줄인다), lean: 머리 쪽을 몇 픽셀 옆으로 밀지.
    /// - 발(그림의 가장 아랫줄)은 제자리에 둔다.
    /// - 만든 그림은 (원본, dw, dh, lean)마다 하나씩 남겨 두고 다시 쓴다.
    /// 원본 그림을 못 읽으면(너무 큰 시트 등) 원본을 그대로 돌려준다.
    /// </summary>
    public static class SpriteSquash
    {
        const int Pad = 4;            // 넓어지거나 밀릴 때를 위한 여백 (픽셀)
        const int MaxRect = 160;      // 이보다 큰 그림(보스 등)은 만들지 않는다
        const int MaxCached = 900;    // 이만큼 쌓이면 한 번 비운다 (한 장에 30KB쯤)

        struct Key : IEquatable<Key>
        {
            public Sprite src; // Unity 6.6에서 GetInstanceID()가 컴파일 오류라 그림 자체로 구분한다
            public int dw, dh, lean;
            public bool Equals(Key o) => ReferenceEquals(src, o.src) && dw == o.dw && dh == o.dh && lean == o.lean;
            public override bool Equals(object o) => o is Key k && Equals(k);
            public override int GetHashCode() => (((src != null ? src.GetHashCode() : 0) * 31 + dw) * 31 + dh) * 31 + lean;
        }

        class Source
        {
            public Color32[] px;
            public int w, h;
            public int x0, x1, y0, y1; // 몸이 있는 범위 (칸 안 픽셀, 양 끝 포함). y는 아래가 0.
        }

        static readonly Dictionary<Key, Sprite> baked = new Dictionary<Key, Sprite>();
        static readonly Dictionary<Sprite, Sprite> originalOf = new Dictionary<Sprite, Sprite>();
        static readonly Dictionary<Sprite, Source> sources = new Dictionary<Sprite, Source>();
        static readonly HashSet<Sprite> failed = new HashSet<Sprite>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Clear();

        /// <summary>만들어 둔 그림을 모두 버린다.</summary>
        public static void Clear()
        {
            foreach (var kv in baked)
            {
                if (kv.Value == null) continue;
                var tex = kv.Value.texture;
                UnityEngine.Object.Destroy(kv.Value);
                if (tex != null) UnityEngine.Object.Destroy(tex);
            }
            baked.Clear();
            originalOf.Clear();
            sources.Clear();
            failed.Clear();
        }

        /// <summary>s가 여기서 만든 그림이면 원본을, 아니면 s를 그대로 돌려준다.</summary>
        public static Sprite Original(Sprite s) => s != null && originalOf.TryGetValue(s, out var o) && o != null ? o : s;

        /// <summary>몸의 키 (픽셀). 못 읽으면 0.</summary>
        public static int BodyHeight(Sprite original)
        {
            var src = Read(original);
            return src != null ? src.y1 - src.y0 + 1 : 0;
        }

        /// <summary>원본을 dw·dh·lean만큼 바꾼 그림. 전부 0이거나 만들 수 없으면 원본.</summary>
        public static Sprite Get(Sprite original, int dw, int dh, int lean)
        {
            if (original == null || (dw == 0 && dh == 0 && lean == 0)) return original;
            var key = new Key { src = original, dw = dw, dh = dh, lean = lean };
            if (baked.TryGetValue(key, out var got) && got != null) return got;
            var src = Read(original);
            if (src == null) return original;
            if (baked.Count >= MaxCached) { Clear(); src = Read(original); if (src == null) return original; }

            int w0 = src.x1 - src.x0 + 1, h0 = src.y1 - src.y0 + 1;
            int w1 = Mathf.Max(1, w0 + dw), h1 = Mathf.Max(1, h0 + dh);
            int W = src.w + Pad * 2, H = src.h + Pad * 2;
            var dst = new Color32[W * H];
            int left = Pad + src.x0 - (w1 - w0) / 2; // 가운데를 지키며 넓히거나 좁힌다
            int bottom = Pad + src.y0;               // 발은 제자리
            int bx0 = W, bx1 = -1, by0 = H, by1 = -1; // 새로 칠한 몸의 범위
            for (int j = 0; j < h1; j++)
            {
                int y = bottom + j;
                if (y < 0 || y >= H) continue;
                if (y < by0) by0 = y;
                if (y > by1) by1 = y;
                int sy = src.y0 + Mathf.Min(h0 - 1, (int)((j + 0.5f) * h0 / h1));
                // 아래 1/3은 그대로, 가운데는 절반, 위 1/3은 전부 민다
                int shift = lean * Mathf.Min(2, j * 3 / h1) / 2;
                for (int i = 0; i < w1; i++)
                {
                    int x = left + i + shift;
                    if (x < 0 || x >= W) continue;
                    if (x < bx0) bx0 = x;
                    if (x > bx1) bx1 = x;
                    int sx = src.x0 + Mathf.Min(w0 - 1, (int)((i + 0.5f) * w0 / w1));
                    dst[y * W + x] = src.px[sy * src.w + sx];
                }
            }

            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
                name = original.name + "_squash"
            };
            tex.SetPixels32(dst);
            tex.Apply(false, true);
            // 그림 칸(rect)을 여백 전체가 아니라 "원본 메시가 덮던 범위 + 새로 칠한 몸의 범위"로 잡는다.
            // 여백까지 덮는 칸으로 두면 메시·범위로 발밑·머리 위를 재는 코드(발 고리 PlayerVisibility.FootY, 머리 위 숫자 DamageNumbers.HeadOf,
            // 동료 이름표 Hud)가 찌그러진 동안 몇 픽셀씩 튄다 (달리는 동안 발 고리가 10px쯤 내려갔다). 실행 중에는 OverrideGeometry가 막혀 있어 칸으로 맞춘다.
            var rect = FitRect(original, bx0, bx1, by0, by1, W, H);
            var pivot = new Vector2((original.pivot.x + Pad - rect.x) / rect.width, (original.pivot.y + Pad - rect.y) / rect.height);
            var sprite = Sprite.Create(tex, rect, pivot, original.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            sprite.name = original.name;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            baked[key] = sprite;
            originalOf[sprite] = original;
            return sprite;
        }

        const int StubKey = 9999;

        /// <summary>
        /// 부서진 밑동 그림 (GameFeel 12번): 원본의 아래쪽 몇 줄만 남기고 윗부분을 들쭉날쭉하게 잘라 낸 그림.
        /// 잘린 자리에는 원본에서 가장 어두운 색으로 한 줄 테두리를 둘러, 새로 그린 것처럼 닫힌 모양이 된다. 만들 수 없으면 null.
        /// </summary>
        public static Sprite GetStub(Sprite original)
        {
            if (original == null) return null;
            var key = new Key { src = original, dw = 0, dh = 0, lean = StubKey };
            if (baked.TryGetValue(key, out var got) && got != null) return got;
            var src = Read(original);
            if (src == null) return null;
            int h0 = src.y1 - src.y0 + 1;
            int baseRows = Mathf.Clamp(Mathf.RoundToInt(h0 * 0.28f), 3, 9);
            // 가장 어두운 색 (테두리 색)
            Color32 dark = new Color32(9, 6, 10, 255);
            int best = int.MaxValue;
            for (int i = 0; i < src.px.Length; i++)
            {
                var c = src.px[i];
                if (c.a < 128) continue;
                int lum = c.r * 3 + c.g * 6 + c.b;
                if (lum < best) { best = lum; dark = c; }
            }
            // 아래쪽이 거의 테두리(어두운 색)뿐인 그림(1맵 파란 버섯 등)은 밑동이 색 없는 자국처럼 보인다 (12/10 PC 확인).
            // 남는 줄 안에 색 있는 픽셀이 충분해질 때까지 조금 더 남긴다 (최대 높이의 절반).
            while (baseRows < h0 / 2)
            {
                int solid = 0, dim = 0;
                for (int y = src.y0; y < src.y0 + baseRows; y++)
                    for (int x = src.x0; x <= src.x1; x++)
                    {
                        var c = src.px[y * src.w + x];
                        if (c.a < 128) continue;
                        solid++;
                        if (Mathf.Max(c.r, Mathf.Max(c.g, c.b)) < 100) dim++;
                    }
                if (solid == 0 || dim * 100 < solid * 85) break;
                baseRows++;
            }
            int W = src.w + Pad * 2, H = src.h + Pad * 2;
            var dst = new Color32[W * H];
            for (int x = src.x0; x <= src.x1; x++)
            {
                // 두 칸씩 같은 높이로 잘라 계단처럼 (한 칸씩 다르면 지저분하다)
                int n = (x - src.x0) / 2;
                int keep = baseRows + ((n * 7 + original.GetHashCode()) & 0x7fffffff) % 3 - (n % 3 == 1 ? 1 : 0);
                keep = Mathf.Clamp(keep, 2, h0);
                for (int j = 0; j < keep; j++)
                {
                    int y = src.y0 + j;
                    var c = src.px[y * src.w + x];
                    if (c.a < 128) continue;
                    bool cutTop = j == keep - 1 && y + 1 <= src.y1 && src.px[(y + 1) * src.w + x].a >= 128;
                    dst[(y + Pad) * W + x + Pad] = cutTop ? dark : c;
                }
            }
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
                name = original.name + "_stub"
            };
            tex.SetPixels32(dst);
            tex.Apply(false, true);
            var pivot = new Vector2((original.pivot.x + Pad) / W, (original.pivot.y + Pad) / H);
            var sprite = Sprite.Create(tex, new Rect(0, 0, W, H), pivot, original.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            sprite.name = original.name;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            baked[key] = sprite;
            originalOf[sprite] = original;
            return sprite;
        }

        /// <summary>원본 그림의 윗부분(부서져 날아갈 부분)에서 색을 count개 골라 담는다. 못 읽으면 0개.</summary>
        public static int SampleColors(Sprite original, Color32[] into, int count, int seed)
        {
            var src = Read(original);
            if (src == null || into == null) return 0;
            int h0 = src.y1 - src.y0 + 1, w0 = src.x1 - src.x0 + 1;
            var rng = new System.Random(seed);
            int n = 0;
            for (int tries = 0; n < count && n < into.Length && tries < count * 20; tries++)
            {
                int x = src.x0 + rng.Next(w0), y = src.y0 + h0 / 4 + rng.Next(Mathf.Max(1, h0 - h0 / 4));
                var c = src.px[y * src.w + x];
                if (c.a < 128) continue;
                // 테두리처럼 아주 어두운 색은 조각으로 안 쓴다 (바닥에서 안 보인다)
                if (c.r + c.g + c.b < 120 && tries < count * 12) continue;
                into[n++] = c;
            }
            return n;
        }

        static Rect FitRect(Sprite original, int bx0, int bx1, int by0, int by1, int W, int H)
        {
            float x0 = W, x1 = 0f, y0 = H, y1 = 0f;
            if (bx1 >= bx0 && by1 >= by0) { x0 = bx0; x1 = bx1 + 1; y0 = by0; y1 = by1 + 1; }
            var ov = original.vertices; // 원본 기준점 기준, 유닛
            float ppu = original.pixelsPerUnit;
            for (int i = 0; i < ov.Length; i++)
            {
                float x = ov[i].x * ppu + original.pivot.x + Pad, y = ov[i].y * ppu + original.pivot.y + Pad;
                if (x < x0) x0 = x;
                if (x > x1) x1 = x;
                if (y < y0) y0 = y;
                if (y > y1) y1 = y;
            }
            int ix0 = Mathf.Clamp(Mathf.FloorToInt(x0 + 0.01f), 0, W), ix1 = Mathf.Clamp(Mathf.CeilToInt(x1 - 0.01f), 0, W);
            int iy0 = Mathf.Clamp(Mathf.FloorToInt(y0 + 0.01f), 0, H), iy1 = Mathf.Clamp(Mathf.CeilToInt(y1 - 0.01f), 0, H);
            if (ix1 <= ix0 || iy1 <= iy0) return new Rect(0, 0, W, H);
            return new Rect(ix0, iy0, ix1 - ix0, iy1 - iy0);
        }

        // 원본 그림의 픽셀을 읽는다. 가져오기 설정이 "읽기 가능"이 아니어서 화면 밖 도화지에 한 번 그린 뒤 읽는다.
        static Source Read(Sprite sprite)
        {
            if (sprite == null) return null;
            if (sources.TryGetValue(sprite, out var got)) return got;
            if (failed.Contains(sprite)) return null;
            var tex = sprite.texture;
            Rect r = sprite.rect;
            int w = Mathf.RoundToInt(r.width), h = Mathf.RoundToInt(r.height);
            if (tex == null || sprite.packed || w < 2 || h < 2 || w > MaxRect || h > MaxRect || tex.width > 4096 || tex.height > 4096)
            {
                failed.Add(sprite);
                return null;
            }
            Color32[] px;
            var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var prev = RenderTexture.active;
            Texture2D copy = null;
            try
            {
                rt.filterMode = FilterMode.Point;
                Graphics.Blit(tex, rt);
                RenderTexture.active = rt;
                copy = new Texture2D(w, h, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(Mathf.RoundToInt(r.x), Mathf.RoundToInt(r.y), w, h), 0, 0, false);
                px = copy.GetPixels32();
            }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                if (copy != null) UnityEngine.Object.Destroy(copy);
            }

            var src = new Source { px = px, w = w, h = h, x0 = w, x1 = -1, y0 = h, y1 = -1 };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    if (px[y * w + x].a < 8) continue;
                    if (x < src.x0) src.x0 = x;
                    if (x > src.x1) src.x1 = x;
                    if (y < src.y0) src.y0 = y;
                    if (y > src.y1) src.y1 = y;
                }
            if (src.x1 < 0)
            {
                failed.Add(sprite);
                return null;
            }
            sources[sprite] = src;
            return src;
        }
    }
}
