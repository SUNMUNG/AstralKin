using System.Collections.Generic;
using UnityEngine;

namespace AstralKin.Combat
{
    /// <summary>
    /// TEMP: 이펙트 그림이 나오기 전까지 쓰는 단색 도형 스프라이트 (원, 초승달).
    /// PixelLab 이펙트로 교체하면 이 클래스는 지운다.
    /// </summary>
    public static class ProceduralSprites
    {
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        /// <summary>지름 size 픽셀의 원 (테두리만 진하게).</summary>
        public static Sprite Circle(int size)
        {
            string key = "circle" + size;
            if (cache.TryGetValue(key, out var s) && s != null) return s;
            var tex = NewTex(size, size);
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                float a = d > r ? 0f : (d > r - 1.5f ? 1f : 0.35f);
                tex.SetPixel(x, y, new Color(1, 1, 1, a));
            }
            return Finish(key, tex, new Vector2(0.5f, 0.5f));
        }

        /// <summary>오른쪽(+x)을 향해 휘어진 초승달. width×height 픽셀.</summary>
        public static Sprite Crescent(int width, int height)
        {
            string key = "crescent" + width + "x" + height;
            if (cache.TryGetValue(key, out var s) && s != null) return s;
            var tex = NewTex(width, height);
            var c1 = new Vector2(width * 0.30f, height * 0.5f);
            var c2 = new Vector2(width * 0.05f, height * 0.5f);
            float r1 = height * 0.55f, r2 = height * 0.60f;
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                bool inOuter = (p - c1).magnitude <= r1 && p.x >= c1.x - 1f;
                bool inInner = (p - c2).magnitude <= r2;
                tex.SetPixel(x, y, inOuter && !inInner ? Color.white : Color.clear);
            }
            return Finish(key, tex, new Vector2(0.25f, 0.5f));
        }

        /// <summary>오른쪽(+x)을 향한 마름모 (얼음 조각). width×height 픽셀, 가장자리 1픽셀은 조금 어둡게.</summary>
        public static Sprite Diamond(int width, int height)
        {
            string key = "diamond" + width + "x" + height;
            if (cache.TryGetValue(key, out var s) && s != null) return s;
            var tex = NewTex(width, height);
            float cx = width * 0.5f, cy = height * 0.5f;
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float d = Mathf.Abs(x + 0.5f - cx) / cx + Mathf.Abs(y + 0.5f - cy) / cy;
                tex.SetPixel(x, y, d > 1f ? Color.clear : d > 0.7f ? new Color(0.75f, 0.85f, 1f, 1f) : Color.white);
            }
            return Finish(key, tex, new Vector2(0.5f, 0.5f));
        }

        /// <summary>속이 찬 원 (가장자리 1픽셀은 진하게, 안쪽은 반투명). 영역 이펙트용.</summary>
        public static Sprite Disc(int size)
        {
            string key = "disc" + size;
            if (cache.TryGetValue(key, out var s) && s != null) return s;
            var tex = NewTex(size, size);
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                float a = d > r ? 0f : (d > r - 1.2f ? 0.9f : 0.45f);
                tex.SetPixel(x, y, new Color(1, 1, 1, a));
            }
            return Finish(key, tex, new Vector2(0.5f, 0.5f));
        }

        /// <summary>다섯 꼭짓점 별. size×size 픽셀.</summary>
        public static Sprite Star(int size)
        {
            string key = "star" + size;
            if (cache.TryGetValue(key, out var s) && s != null) return s;
            var tex = NewTex(size, size);
            var c = new Vector2(size * 0.5f, size * 0.5f);
            float outer = size * 0.5f, inner = size * 0.22f;
            var pts = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float a = (90f + 36f * i) * Mathf.Deg2Rad;
                float r = i % 2 == 0 ? outer : inner;
                pts[i] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
            }
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                tex.SetPixel(x, y, Inside(pts, new Vector2(x + 0.5f, y + 0.5f)) ? Color.white : Color.clear);
            return Finish(key, tex, new Vector2(0.5f, 0.5f));
        }

        /// <summary>가로 1픽셀 막대 (광선 이펙트, 늘려서 쓴다).</summary>
        public static Sprite Bar()
        {
            const string key = "bar";
            if (cache.TryGetValue(key, out var s) && s != null) return s;
            var tex = NewTex(4, 4);
            for (int y = 0; y < 4; y++)
            for (int x = 0; x < 4; x++)
                tex.SetPixel(x, y, y == 0 || y == 3 ? new Color(1, 1, 1, 0.6f) : Color.white);
            tex.Apply();
            var sp = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0f, 0.5f), 4f);
            sp.name = key;
            cache[key] = sp;
            return sp;
        }

        static bool Inside(Vector2[] poly, Vector2 p)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                    p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                    inside = !inside;
            }
            return inside;
        }

        static Texture2D NewTex(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            return tex;
        }

        static Sprite Finish(string key, Texture2D tex, Vector2 pivot)
        {
            tex.Apply();
            var sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), pivot, 32f);
            sp.name = key;
            cache[key] = sp;
            return sp;
        }
    }
}
