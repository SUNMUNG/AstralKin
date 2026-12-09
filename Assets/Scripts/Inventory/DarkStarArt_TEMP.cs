using System.Collections.Generic;
using UnityEngine;

namespace AstralKin.Inventory
{
    /// <summary>
    /// TEMP: 암흑성 임시 도트 (12/9 NK, 승천). 코드로 찍은 단순 도형이고 색은 Docs/ArtStyle의 core41 팔레트만 쓴다.
    /// - Icon: 궤도 칸에 띄우는 16px 그림 (종류마다 조금 다르다).
    /// - Altar: 마을 출발 포털 옆에 놓는 승천 오브젝트 (받침돌 위에 뜬 암흑성, 32×48px).
    /// 최종 그림이 필요하다 (SH). 최종 그림이 오면 이 파일을 지우고 그림 파일로 바꾼다.
    /// </summary>
    public static class DarkStarArt_TEMP
    {
        // core41 팔레트
        static readonly Color32 Clear = new Color32(0, 0, 0, 0);
        static readonly Color32 Void = Hex(0x010421);
        static readonly Color32 Night = Hex(0x06072C);
        static readonly Color32 Maroon = Hex(0x3E0E27);
        static readonly Color32 CoralDark = Hex(0xB25654);
        static readonly Color32 Coral = Hex(0xC9695B);
        static readonly Color32 CoralLight = Hex(0xED967D);
        static readonly Color32 Peach = Hex(0xF7CAAA);
        static readonly Color32 PurpleDark = Hex(0x4A2B7B);
        static readonly Color32 Purple = Hex(0x7D52B7);
        static readonly Color32 PurpleLight = Hex(0xC683ED);
        static readonly Color32 StoneDark = Hex(0x2A2760);
        static readonly Color32 Stone = Hex(0x484A80);
        static readonly Color32 StoneLight = Hex(0x7073C7);

        /// <summary>암흑성의 대표 색 (칸 테두리, 글자).</summary>
        public static readonly Color Tint = Hex(0xC9695B);

        static readonly Dictionary<DarkStarKind, Sprite> icons = new Dictionary<DarkStarKind, Sprite>();
        static Sprite altar;

        static Color32 Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        /// <summary>궤도 칸에 띄우는 16px 암흑성 그림.</summary>
        public static Sprite Icon(DarkStarKind kind)
        {
            if (kind == DarkStarKind.None) return null;
            if (icons.TryGetValue(kind, out var s) && s != null) return s;
            const int n = 16;
            var px = new Color32[n * n];
            for (int i = 0; i < px.Length; i++) px[i] = Clear;
            switch (kind)
            {
                case DarkStarKind.Spread:
                    Disc(px, n, n, 7.5f, 7.5f, 4.5f, Void, CoralDark);
                    Spark(px, n, 7, 7, 1, CoralLight, Peach);
                    break;
                case DarkStarKind.Gravity:
                    DottedRing(px, n, n, 7.5f, 7.5f, 7.4f, PurpleLight);
                    Disc(px, n, n, 7.5f, 7.5f, 5.5f, Void, Purple);
                    Spark(px, n, 7, 7, 2, PurpleLight, Peach);
                    break;
                case DarkStarKind.Core:
                    Disc(px, n, n, 7.5f, 7.5f, 7.5f, Maroon, Coral);
                    Disc(px, n, n, 7.5f, 7.5f, 5.5f, Void, PurpleDark);
                    Spark(px, n, 7, 7, 3, CoralLight, Peach);
                    break;
                default:
                    Disc(px, n, n, 7.5f, 7.5f, 6.5f, Void, Coral);
                    Spark(px, n, 7, 7, 3, CoralLight, Peach);
                    break;
            }
            s = Make(px, n, n, new Vector2(0.5f, 0.5f), "DarkStar_" + kind + "_TEMP");
            icons[kind] = s;
            return s;
        }

        /// <summary>마을에 놓는 승천 오브젝트 그림 (32×48px, 기준점은 발밑 가운데).</summary>
        public static Sprite Altar()
        {
            if (altar != null) return altar;
            const int w = 32, h = 48;
            var px = new Color32[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = Clear;
            // 받침돌: 넓은 아랫단, 좁은 윗단
            Rect(px, w, 6, 0, 20, 5, StoneDark);
            Rect(px, w, 7, 1, 18, 3, Stone);
            Rect(px, w, 7, 4, 18, 1, StoneLight);
            Rect(px, w, 10, 5, 12, 8, StoneDark);
            Rect(px, w, 11, 5, 10, 7, Stone);
            Rect(px, w, 11, 12, 10, 1, StoneLight);
            Rect(px, w, 8, 13, 16, 3, StoneDark);
            Rect(px, w, 9, 14, 14, 1, Stone);
            Rect(px, w, 9, 15, 14, 1, StoneLight);
            // 받침돌 위에 뜬 암흑성
            DottedRing(px, w, h, 15.5f, 31.5f, 13.4f, PurpleLight);
            Disc(px, w, h, 15.5f, 31.5f, 10.5f, Night, Coral);
            Disc(px, w, h, 15.5f, 31.5f, 7.5f, Void, Maroon);
            Spark(px, w, 15, 31, 5, CoralLight, Peach);
            altar = Make(px, w, h, new Vector2(0.5f, 0f), "DarkStarAltar_TEMP");
            return altar;
        }

        static Sprite Make(Color32[] px, int w, int h, Vector2 pivot, string name)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = name };
            tex.SetPixels32(px);
            tex.Apply();
            var sprite = Sprite.Create(tex, new Rect(0, 0, w, h), pivot, 32f, 0, SpriteMeshType.FullRect);
            sprite.name = name;
            return sprite;
        }

        static void Set(Color32[] px, int w, int x, int y, Color32 c)
        {
            if (x < 0 || y < 0 || x >= w || y >= px.Length / w) return;
            px[y * w + x] = c;
        }

        static void Rect(Color32[] px, int w, int x0, int y0, int rw, int rh, Color32 c)
        {
            for (int y = y0; y < y0 + rh; y++)
                for (int x = x0; x < x0 + rw; x++)
                    Set(px, w, x, y, c);
        }

        /// <summary>속을 채운 원 + 한 픽셀 테두리.</summary>
        static void Disc(Color32[] px, int w, int h, float cx, float cy, float radius, Color32 fill, Color32 rim)
        {
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    if (d > radius) continue;
                    Set(px, w, x, y, d > radius - 1f ? rim : fill);
                }
        }

        /// <summary>점선 고리 (중력 표시).</summary>
        static void DottedRing(Color32[] px, int w, int h, float cx, float cy, float radius, Color32 c)
        {
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    if (d > radius || d <= radius - 1f) continue;
                    if ((x + y) % 3 != 0) Set(px, w, x, y, c);
                }
        }

        /// <summary>네 갈래 별빛: 가운데 2×2와 위아래·양옆으로 뻗은 2픽셀 굵기 팔 (x, y는 가운데 2×2의 왼쪽 아래).</summary>
        static void Spark(Color32[] px, int w, int x, int y, int arm, Color32 c, Color32 core)
        {
            for (int k = 1; k <= arm; k++)
            {
                Set(px, w, x - k, y, c); Set(px, w, x - k, y + 1, c);
                Set(px, w, x + 1 + k, y, c); Set(px, w, x + 1 + k, y + 1, c);
                Set(px, w, x, y - k, c); Set(px, w, x + 1, y - k, c);
                Set(px, w, x, y + 1 + k, c); Set(px, w, x + 1, y + 1 + k, c);
            }
            Rect(px, w, x, y, 2, 2, core);
        }
    }
}
