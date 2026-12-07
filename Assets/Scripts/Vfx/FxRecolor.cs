using System.Collections.Generic;
using UnityEngine;

namespace AstralKin.Vfx
{
    /// <summary>
    /// 이펙트 색 바꾸기 (팔레트 교체). 진화 형태마다 이펙트 색을 다르게 보이게 한다 (기획서 진화 표 '모션·이펙트 메모').
    /// 규칙: 푸른 계열(색상 150~320도, 채도 0.15 이상) 점만 밝기 순서대로 ramp의 색으로 바꾼다.
    /// 흰색·회색(채도 낮음), 금색 반짝임, 붉은색은 그대로 둔다. 투명도는 그대로다.
    /// ramp는 어두운 색 → 밝은 색 순서. 비어 있으면 바꾸지 않는다 (1단 색 그대로).
    /// 미리보기 스크립트(Assets/Art/Effects/StarChild/_tools~/recolor_preview.py)도 같은 계산을 한다.
    /// </summary>
    public sealed class FxRecolor
    {
        const float MinSat = 0.15f, HueMin = 150f, HueMax = 320f;
        const float LumLo = 0.15f, LumHi = 0.85f;

        readonly Color32[] ramp;
        readonly Dictionary<int, Color32> cache = new Dictionary<int, Color32>();
        readonly Dictionary<Texture2D, Texture2D> texCache = new Dictionary<Texture2D, Texture2D>();

        FxRecolor(Color32[] r) { ramp = r; }

        /// <summary>ramp가 비어 있으면 null (색을 바꾸지 않음).</summary>
        public static FxRecolor From(Color[] r)
        {
            if (r == null || r.Length == 0) return null;
            var c = new Color32[r.Length];
            for (int i = 0; i < r.Length; i++) c[i] = r[i];
            return new FxRecolor(c);
        }

        /// <summary>같은 ramp인지 (형태가 바뀌어도 색이 같으면 다시 만들지 않으려고).</summary>
        public static bool Same(FxRecolor a, Color[] r)
        {
            if (a == null) return r == null || r.Length == 0;
            if (r == null || r.Length != a.ramp.Length) return false;
            for (int i = 0; i < r.Length; i++)
            {
                Color32 c = r[i];
                if (c.r != a.ramp[i].r || c.g != a.ramp[i].g || c.b != a.ramp[i].b) return false;
            }
            return true;
        }

        public Color32 Map(Color32 c)
        {
            if (c.a == 0) return c;
            int key = (c.r << 16) | (c.g << 8) | c.b;
            if (!cache.TryGetValue(key, out var m))
            {
                m = MapRgb(c);
                cache[key] = m;
            }
            m.a = c.a;
            return m;
        }

        Color32 MapRgb(Color32 c)
        {
            Color.RGBToHSV(c, out float h, out float s, out _);
            float hd = h * 360f;
            if (s < MinSat || hd < HueMin || hd > HueMax) return c;
            float l = (0.299f * c.r + 0.587f * c.g + 0.114f * c.b) / 255f;
            float t = Mathf.Clamp01((l - LumLo) / (LumHi - LumLo));
            int i = (int)(t * (ramp.Length - 1) + 0.5f);
            var o = ramp[Mathf.Clamp(i, 0, ramp.Length - 1)];
            return new Color32(o.r, o.g, o.b, 255);
        }

        public void MapInPlace(Color32[] px)
        {
            if (px == null) return;
            for (int i = 0; i < px.Length; i++) if (px[i].a != 0) px[i] = Map(px[i]);
        }

        /// <summary>
        /// 텍스처의 색을 바꾼 복사본 (같은 텍스처는 한 번만 만든다). 원본의 Read/Write가 꺼져 있으면 원본을 그대로 돌려준다.
        /// 만든 텍스처는 Release()로 지운다.
        /// </summary>
        public Texture2D Texture(Texture2D src)
        {
            if (src == null || !src.isReadable) return src;
            if (texCache.TryGetValue(src, out var t) && t != null) return t;
            var px = src.GetPixels32();
            MapInPlace(px);
            t = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = src.name + " (recolor)",
                hideFlags = HideFlags.HideAndDontSave
            };
            t.SetPixels32(px);
            t.Apply(false, false);
            texCache[src] = t;
            return t;
        }

        public void Release()
        {
            foreach (var t in texCache.Values) if (t != null) Object.Destroy(t);
            texCache.Clear();
        }
    }
}
