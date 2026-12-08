using AstralKin.Vfx;
using UnityEngine;

namespace AstralKin.Player.StarChild
{
    /// <summary>
    /// 몸 그림 위(앞)와 아래(뒤)에 겹치는 256x256 픽셀 판 두 장. 별자리 검, 궤적, 별 잇기 같은 이펙트를 코드로 한 점씩 찍는다.
    /// 웹 목업(기본 공격 별자리 검 v1, 강공격 10차)의 그리기 코드를 그대로 옮긴 것이다.
    /// 좌표는 화면 방식(왼쪽 위가 0,0, 아래로 +y)이고, 80x80 몸 그림의 (0,0)이 판의 (OX, OY)에 온다.
    /// 색은 모두 Docs/ArtStyle 팔레트이고 반투명 픽셀은 없다. 진화 형태의 이펙트 색(Recolor)이 있으면 찍는 순간 바꾼다.
    /// </summary>
    public class StarSwordCanvas
    {
        public const int W = 256, H = 256;
        public const int OX = 88, OY = 88;
        public const float PPU = 32f;
        /// <summary>몸 그림(80x80, 피벗 0.5/0.45)의 피벗이 판에서 오는 자리: x 128, 위에서 132.</summary>
        public static readonly Vector2 Pivot = new Vector2(0.5f, 1f - 132f / 256f);

        static Color32 Hex(uint h) => new Color32((byte)(h >> 16), (byte)(h >> 8), (byte)h, 255);
        public static readonly Color32 N = Hex(0x010421), P = Hex(0x525994), Q = Hex(0x3a3971), B7 = Hex(0x7bbdf2), Wh = Hex(0xf6fdfd),
            L = Hex(0xc0c1db), B = Hex(0x92cbf6), Cy = Hex(0x92e8fa), D = Hex(0x7073c7), V = Hex(0xa094c7), G = Hex(0xf2d768), O = Hex(0xf0be55), D3 = Hex(0x5c67ad);
        static readonly Color32 Clear = new Color32(0, 0, 0, 0);

        /// <summary>별자리 검 모양. n = 별(검 기준 좌표: a는 주먹에서 칼끝 쪽, b는 옆), l = 별을 잇는 선.</summary>
        public class Shape
        {
            public float[][] n;
            public int[][] l;
            public int[][] dl = new int[0][];   // 날 안쪽의 흐린 선
            public int[] big = new int[0], poly = new int[0], tips = new int[0], nostar = new int[0], dot = new int[0], gold = new int[0];
        }

        static float[] F(float a, float b) => new[] { a, b };
        static int[] I(int a, int b) => new[] { a, b };

        /// <summary>기본 별자리 검 (초반 데모와 Q 초승달 검기의 모양: 별 9개, 선 8개).</summary>
        public static readonly Shape Base = new Shape
        {
            n = new[] { F(-3, 0), F(3, 0), F(3, 4), F(3, -4), F(10, 2.6f), F(10, -2.6f), F(18, 2), F(18, -2), F(24, 0) },
            l = new[] { I(0, 1), I(2, 3), I(1, 4), I(1, 5), I(4, 6), I(5, 7), I(6, 8), I(7, 8) },
            big = new[] { 8, 2, 3, 0 },
            poly = new[] { 1, 4, 6, 8, 7, 5 },
            tips = new[] { 8 },
        };

        /// <summary>강공격 검: 시안 4번 '마디 검' (2026-12-06 SH 임시 확정). 날 허리가 잘록하고 안쪽에 별이 하나 있다.</summary>
        public static readonly Shape Heavy = new Shape
        {
            n = new[] { F(-3, 0), F(3, 0), F(3, 4.4f), F(3, -4.4f), F(7, 3.7f), F(7, -3.7f), F(11.5f, 1.2f), F(11.5f, -1.2f), F(18, 3.1f), F(18, -3.1f), F(24, 0), F(18, 0) },
            l = new[] { I(0, 1), I(2, 3), I(1, 4), I(1, 5), I(4, 6), I(5, 7), I(6, 8), I(7, 9), I(8, 10), I(9, 10) },
            dl = new[] { I(6, 7) },
            dot = new[] { 11 },
            gold = new[] { 2, 3 },
            big = new[] { 10, 2, 3, 0 },
            poly = new[] { 1, 4, 6, 8, 10, 9, 7, 5 },
            tips = new[] { 10 },
        };

        readonly Color32[] front = new Color32[W * H], back = new Color32[W * H];
        Color32[] cur;
        bool usedFront, usedBack, shownFront, shownBack;
        readonly Texture2D texFront, texBack;

        public Sprite SpriteFront { get; }
        public Sprite SpriteBack { get; }
        /// <summary>화면 흔들림 (픽셀). 찍는 모든 점이 이만큼 옆으로 밀린다.</summary>
        public int Shake;
        /// <summary>반짝임용 틱 (0.04초마다 1씩).</summary>
        public int Twinkle;
        public bool HasFront => shownFront;
        public bool HasBack => shownBack;
        /// <summary>진화 형태의 이펙트 색 (null이면 1단 색 그대로).</summary>
        public FxRecolor Recolor;

        public StarSwordCanvas()
        {
            texFront = Make("StarSwordFx front");
            texBack = Make("StarSwordFx back");
            SpriteFront = Sprite.Create(texFront, new Rect(0, 0, W, H), Pivot, PPU, 0, SpriteMeshType.FullRect);
            SpriteBack = Sprite.Create(texBack, new Rect(0, 0, W, H), Pivot, PPU, 0, SpriteMeshType.FullRect);
            cur = front;
        }

        static Texture2D Make(string name)
        {
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = name };
            t.SetPixels32(new Color32[W * H]);
            t.Apply(false);
            return t;
        }

        public void Destroy()
        {
            Object.Destroy(SpriteFront);
            Object.Destroy(SpriteBack);
            Object.Destroy(texFront);
            Object.Destroy(texBack);
        }

        public void Begin()
        {
            if (usedFront) System.Array.Clear(front, 0, front.Length);
            if (usedBack) System.Array.Clear(back, 0, back.Length);
            usedFront = usedBack = false;
            Shake = 0;
            cur = front;
        }

        /// <summary>그린 것을 텍스처에 올린다. 비어 있던 판이 계속 비어 있으면 올리지 않는다.</summary>
        public void End()
        {
            if (usedFront || shownFront) { texFront.SetPixels32(front); texFront.Apply(false); }
            if (usedBack || shownBack) { texBack.SetPixels32(back); texBack.Apply(false); }
            shownFront = usedFront;
            shownBack = usedBack;
        }

        /// <summary>몸 뒤 판에 그릴지 (true) 몸 앞 판에 그릴지 (false).</summary>
        public void Layer(bool behind) => cur = behind ? back : front;

        /// <summary>화면 각도(도)로 가리키는 것은, 위쪽(카메라에서 먼 쪽)을 향하면 몸 뒤에 그린다.</summary>
        public void LayerByAngle(float deg) => Layer(Mathf.Sin(deg * Mathf.Deg2Rad) < -0.1f);

        static int Rnd(float v) => Mathf.FloorToInt(v + 0.5f);

        public void Set(float x, float y, Color32 c)
        {
            int X = Rnd(x) + Shake, Y = Rnd(y);
            if (X < 0 || Y < 0 || X >= W || Y >= H) return;
            cur[(H - 1 - Y) * W + X] = Recolor != null ? Recolor.Map(c) : c;
            if (cur == front) usedFront = true; else usedBack = true;
        }

        public void Plus(float x, float y, int r, Color32 c, Color32 c2)
        {
            Set(x, y, c);
            for (int i = 1; i <= r; i++)
            {
                Set(x + i, y, c2); Set(x - i, y, c2); Set(x, y + i, c2); Set(x, y - i, c2);
            }
        }

        public void Plus(float x, float y, int r, Color32 c) => Plus(x, y, r, c, c);

        public void Gold(float x, float y, int r)
        {
            Set(x + r, y + r, G); Set(x - r, y - r, G); Set(x + r, y - r, G); Set(x - r, y + r, G);
        }

        public void Line(float x0, float y0, float x1, float y1, Color32 c, int every = 0)
        {
            int n = Mathf.Max(1, Rnd(Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0))));
            for (int i = 0; i <= n; i++)
            {
                if (every > 0 && i % every != 0) continue;
                Set(x0 + (x1 - x0) * i / n, y0 + (y1 - y0) * i / n, c);
            }
        }

        /// <summary>
        /// 이펙트 시트의 한 칸을 판에 그대로 찍는다 (투명하지 않은 점만). px는 Texture2D.GetPixels32()로 읽은 것(아래 줄부터)이다.
        /// </summary>
        public void Sheet(Color32[] px, int tw, int th, int index, int fw, int fh, float x0, float y0)
        {
            if (px == null || index < 0) return;
            int cols = Mathf.Max(1, tw / fw), sx = (index % cols) * fw, sy = (index / cols) * fh;
            if (sy + fh > th) return;
            int X0 = Rnd(x0) + Shake, Y0 = Rnd(y0);
            bool any = false;
            for (int y = 0; y < fh; y++)
            {
                int Y = Y0 + y;
                if (Y < 0 || Y >= H) continue;
                int srow = (th - 1 - (sy + y)) * tw + sx, drow = (H - 1 - Y) * W;
                for (int x = 0; x < fw; x++)
                {
                    var c = px[srow + x];
                    if (c.a == 0) continue;
                    int X = X0 + x;
                    if (X < 0 || X >= W) continue;
                    c.a = 255;
                    cur[drow + X] = Recolor != null ? Recolor.Map(c) : c;
                    any = true;
                }
            }
            if (any) { if (cur == front) usedFront = true; else usedBack = true; }
        }

        readonly float[] pa = new float[16], pb = new float[16];

        /// <summary>
        /// 별자리 검을 그린다. f = 주먹(판 좌표), (ux, uy) = 검 방향(세로는 원근으로 줄인 값), len = 길이(px).
        /// stage: 0 별만 반짝임, 1 흐린 선이 별을 이음, 2 검 전체가 한 번 하얗게 번쩍, 3 완성. hot = 다 모았을 때의 빛나는 색.
        /// thin = 기본 공격 방식(검이 위아래를 향하면 폭도 같이 줄임), 아니면 강공격 방식(폭 고정).
        /// </summary>
        public void Sword(Vector2 f, float ux, float uy, float len, bool hot, int stage, int tw, Shape Z, bool thin)
        {
            float lu = Mathf.Sqrt(ux * ux + uy * uy);
            if (lu < 0.0001f) return;
            float ex = ux / lu, ey = uy / lu, vx = -ey, vy = ex, sa = len / 24f * lu;
            float sb = thin ? Mathf.Max(0.7f, Mathf.Min(1f, 0.45f + lu * 0.55f)) : 1.15f;
            int cnt = Z.n.Length, R = Mathf.CeilToInt(len + 10f);
            for (int k = 0; k < cnt; k++) { pa[k] = Z.n[k][0] * sa; pb[k] = Z.n[k][1] * sb; }

            if (stage > 0)
            {
                int x0 = Rnd(f.x), y0 = Rnd(f.y);
                for (int y = y0 - R; y <= y0 + R; y++)
                    for (int x = x0 - R; x <= x0 + R; x++)
                    {
                        float dx = x - f.x, dy = y - f.y, A = dx * ex + dy * ey, Bv = dx * vx + dy * vy;
                        if (A < -10f || A > len + 6f || Bv < -12f || Bv > 12f) continue;
                        float d = Dist(Z.l, A, Bv), d2 = Z.dl.Length > 0 ? Dist(Z.dl, A, Bv) : 9f;
                        bool inn = Inside(Z.poly, A, Bv);
                        if (stage == 1)
                        {
                            if (d <= 0.6f) Set(x, y, D); else if (d <= 1.5f) Set(x, y, Q);
                        }
                        else if (stage == 2)
                        {
                            if (d <= 1.1f || inn) Set(x, y, Wh); else if (d <= 2.2f) Set(x, y, B7);
                        }
                        else if (hot)
                        {
                            if (d <= 0.55f) Set(x, y, Wh);
                            else if (d <= 1.25f) Set(x, y, Cy);
                            else if (d2 <= 0.55f) Set(x, y, Wh);
                            else if (inn) Set(x, y, D);
                            else if (d <= 2.2f) Set(x, y, B7);
                            else if (d <= 3.1f) Set(x, y, N);
                        }
                        else
                        {
                            if (d <= 0.5f) Set(x, y, Wh);
                            else if (d <= 1.1f) Set(x, y, L);
                            else if (d2 <= 0.55f) Set(x, y, D);
                            else if (d <= 2f) Set(x, y, P);
                        }
                    }
            }
            if (stage == 2) return;

            for (int k = 0; k < cnt; k++)
            {
                if (Has(Z.nostar, k)) continue;
                float qx = f.x + pa[k] * ex + pb[k] * vx, qy = f.y + pa[k] * ey + pb[k] * vy;
                if (Has(Z.dot, k))
                {
                    if (stage == 3) Set(qx, qy, (k + (Twinkle >> 2)) % 3 != 0 ? Wh : Cy);
                    continue;
                }
                int r = Has(Z.big, k) ? 2 : 1;
                if (thin && lu < 0.7f && r > 1 && k != 8) r = 1;
                if (stage == 0)
                {
                    if ((k + tw) % 2 != 0) { Set(qx, qy, Wh); continue; }
                    r = 1;
                }
                Plus(qx, qy, r, Wh, stage == 1 ? L : Wh);
            }
            if (stage != 3) return;
            foreach (int k in Z.gold)
                Gold(f.x + pa[k] * ex + pb[k] * vx, f.y + pa[k] * ey + pb[k] * vy, 1);
            if (!hot) return;
            foreach (int k in Z.tips)
            {
                float qx = f.x + pa[k] * ex + pb[k] * vx, qy = f.y + pa[k] * ey + pb[k] * vy;
                Plus(qx, qy, 3, Wh, Cy);
                Plus(qx, qy, 1, Wh);
                Gold(qx, qy, 2);
            }
            for (int k = 2; k <= 3; k++)
                Gold(f.x + pa[k] * ex + pb[k] * vx, f.y + pa[k] * ey + pb[k] * vy, 1);
        }

        float Dist(int[][] lines, float A, float Bv)
        {
            float d = 9f;
            foreach (var ln in lines)
            {
                int i = ln[0], j = ln[1];
                float px = pa[j] - pa[i], py = pb[j] - pb[i];
                float t = Mathf.Clamp01(((A - pa[i]) * px + (Bv - pb[i]) * py) / (px * px + py * py));
                float qx = A - pa[i] - t * px, qy = Bv - pb[i] - t * py;
                float q = Mathf.Sqrt(qx * qx + qy * qy);
                if (q < d) d = q;
            }
            return d;
        }

        bool Inside(int[] poly, float A, float Bv)
        {
            bool c = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                float ax = pa[poly[i]], ay = pb[poly[i]], bx = pa[poly[j]], by = pb[poly[j]];
                if ((ay > Bv) != (by > Bv) && A < (bx - ax) * (Bv - ay) / (by - ay) + ax) c = !c;
            }
            return c;
        }

        static bool Has(int[] a, int v)
        {
            for (int i = 0; i < a.Length; i++) if (a[i] == v) return true;
            return false;
        }
    }
}
