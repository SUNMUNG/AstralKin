using System.Collections.Generic;
using AstralKin.GameUI;
using UnityEngine;

namespace AstralKin.Player
{
    /// <summary>
    /// 쓰러진 플레이어 위에 부활 게이지와 플레이어 색 표시를 띄운다 (플레이어가 잘 보이게 하는 방법 7번).
    /// - 발밑: 플레이어 색 고리가 천천히 깜빡인다.
    /// - 머리 위: 금테 작은 판(메뉴·HUD와 같은 판 그림) 안에 "P2" 같은 자리 이름(플레이어 색)과 부활 게이지(노란 채움 = 일으키는 진행도).
    /// - 내가 일으킬 수 있는 거리 안에 있으면 판 오른쪽에 금빛 F 키가 깜빡이고, 일으키는 동안에는 켜진 채로 있다.
    /// 모든 PC에서 보인다 (쓰러짐과 진행도는 PlayerNetwork가 이미 맞춰 준다).
    /// 12/8 SH: 판·키는 금빛 장식 UI 그림(MenuArt)을 9-slice로 쓴다. 글자·고리는 코드로 그린 임시 도트다.
    /// </summary>
    [DefaultExecutionOrder(10001)]
    public class DownedIndicator : MonoBehaviour
    {
        const float Px = 1f / 32f;
        const int GaugeInner = 22; // TEMP: 게이지 안쪽 길이 (px)
        const int GaugeHeight = 3;

        const int PlateWidth = GaugeInner + 8, PlateHeight = 19; // 판 바깥 크기 (px)
        const int KeySize = 12;

        static readonly Color GaugeBack = new Color32(0x06, 0x07, 0x2C, 255);
        static readonly Color GaugeFill = new Color32(0xF2, 0xD7, 0x68, 255);

        PlayerNetwork net;
        PlayerVisibility visibility;
        Transform top;
        SpriteRenderer ring, plate, back, fill, label, key, keyGlyph;
        int labelSlot = -1;

        void Start()
        {
            net = GetComponent<PlayerNetwork>();
            visibility = GetComponent<PlayerVisibility>();

            ring = Make("_쓰러짐 고리", transform, Sprites.Ring);
            top = new GameObject("_쓰러짐 표시").transform;
            top.SetParent(transform, false);
            var art = MenuArt.Load();
            // 금테 판 (기준점 = 판 아래 가운데)
            plate = Make("이름판", top, art != null ? art.platePlain : null);
            if (plate.sprite != null)
            {
                plate.drawMode = SpriteDrawMode.Sliced;
                plate.size = new Vector2(PlateWidth, PlateHeight) * Px;
            }
            else
            {
                plate.sprite = Sprites.Pixel;
                plate.transform.localScale = new Vector3(PlateWidth, PlateHeight, 1f);
                plate.color = GaugeBack;
            }
            plate.transform.localPosition = plate.sprite == Sprites.Pixel
                ? new Vector3(-PlateWidth * 0.5f * Px, PlateHeight * 0.5f * Px, 0f)
                : new Vector3(0f, PlateHeight * 0.5f * Px, 0f);
            back = Make("게이지 바탕", top, Sprites.Pixel);
            back.transform.localPosition = new Vector3(-GaugeInner * 0.5f * Px, 5.5f * Px, 0f);
            back.transform.localScale = new Vector3(GaugeInner, GaugeHeight, 1f);
            back.color = GaugeBack;
            fill = Make("게이지 채움", top, Sprites.Pixel);
            fill.transform.localPosition = back.transform.localPosition;
            fill.color = GaugeFill;
            label = Make("자리 이름", top, null);
            label.transform.localPosition = new Vector3(0.5f * Px, 8f * Px, 0f); // 9px 폭 글자를 픽셀 격자에 맞춘다
            // 금빛 F 키 (판 오른쪽)
            key = Make("F 키", top, art != null ? art.key : null);
            if (key.sprite != null)
            {
                key.drawMode = SpriteDrawMode.Sliced;
                key.size = new Vector2(KeySize + 1, KeySize) * Px;
                key.transform.localPosition = new Vector3((PlateWidth * 0.5f + 2f + (KeySize + 1) * 0.5f) * Px, (Mathf.Floor((PlateHeight - KeySize) / 2f) + KeySize * 0.5f) * Px, 0f);
                keyGlyph = Make("F 글자", key.transform, Sprites.GlyphFInk);
                keyGlyph.transform.localPosition = new Vector3(0f, 0.5f * Px, 0f);
            }
            else
            {
                key.sprite = Sprites.KeyF;
                key.transform.localPosition = new Vector3((PlateWidth * 0.5f + 2f) * Px, 4f * Px, 0f);
            }
            SetVisible(false);
        }

        static SpriteRenderer Make(string name, Transform parent, Sprite sprite)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            return sr;
        }

        void SetVisible(bool on)
        {
            if (ring.enabled == on && top.gameObject.activeSelf == on) return;
            ring.enabled = on;
            top.gameObject.SetActive(on);
        }

        void LateUpdate()
        {
            if (net == null || ring == null) return;
            bool down = net.IsSpawned && net.IsDown;
            SetVisible(down);
            if (!down) return;

            int slot = net.Slot;
            var color = PlayerColors.Get(slot);
            if (slot != labelSlot)
            {
                labelSlot = slot;
                label.sprite = Sprites.Label(slot);
            }

            var body = visibility != null ? visibility.Body : null;
            int bodyOrder = body != null ? body.sortingOrder : 0;
            // 그림의 빈 여백을 빼고 실제로 칠해진 범위를 잰다 (쓰러진 그림은 캔버스 안에서 낮고 넓다)
            Vector3 feet = transform.position, head = transform.position + Vector3.up;
            if (body != null && body.sprite != null) OpaqueEnds(body, out feet, out head);

            // 발밑 고리: 몸 바로 아래에 그리고 천천히 깜빡인다
            float pulse = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.time * 3f));
            var rc = color;
            rc.a = pulse;
            ring.color = rc;
            ring.sortingOrder = bodyOrder - 1;
            ring.transform.position = Snap(feet + Vector3.up * (2f * Px));

            // 머리 위 표시: 픽셀 격자에 맞춰 둔다
            top.position = Snap(head + Vector3.up * (3f * Px));
            int order = PlayerVisibility.TopSortingOrder - 1;
            plate.sortingOrder = order - 3;
            back.sortingOrder = order - 2;
            fill.sortingOrder = order - 1;
            label.sortingOrder = order;
            key.sortingOrder = order;
            if (keyGlyph != null) keyGlyph.sortingOrder = order + 1;

            float p = Mathf.Clamp01(net.ReviveProgress01);
            fill.enabled = p > 0f;
            fill.transform.localScale = new Vector3(Mathf.Max(1f, Mathf.Round(GaugeInner * p)), GaugeHeight, 1f);

            // F 키: 내가 일으킬 수 있으면 깜빡이고, 진행 중이면 켜진 채로
            var me = PlayerNetwork.LocalPlayer;
            bool canRevive = me != null && me != net && !me.IsDown && me.Motor != null && me.Motor.Config != null
                && Vector2.Distance(me.transform.position, transform.position) <= me.Motor.Config.reviveRange;
            bool reviving = me != null && me.ReviveTarget == net;
            key.enabled = reviving || (canRevive && Mathf.FloorToInt(Time.time * 3f) % 2 == 0);
            if (keyGlyph != null) keyGlyph.enabled = key.enabled;
        }

        static readonly Dictionary<Sprite, Rect> opaqueCache = new Dictionary<Sprite, Rect>();

        /// <summary>몸 그림에서 칠해진 부분의 아래 가운데(발)와 위 가운데(머리)를 월드 좌표로 돌려준다.</summary>
        static void OpaqueEnds(SpriteRenderer body, out Vector3 feet, out Vector3 head)
        {
            var sprite = body.sprite;
            if (!opaqueCache.TryGetValue(sprite, out var r))
            {
                r = MeasureOpaque(sprite);
                opaqueCache[sprite] = r;
            }
            float cx = r.center.x * (body.flipX ? -1f : 1f);
            feet = body.transform.TransformPoint(new Vector3(cx, r.yMin, 0f));
            head = body.transform.TransformPoint(new Vector3(cx, r.yMax, 0f));
        }

        /// <summary>
        /// 스프라이트에서 알파가 있는 픽셀을 감싸는 범위 (스프라이트 기준점 기준, 유닛).
        /// 캐릭터 그림은 메시가 사각형 전체(FullRect)라 꼭짓점으로는 알 수 없어서 픽셀을 한 번 읽는다. 스프라이트마다 한 번만 한다.
        /// </summary>
        static Rect MeasureOpaque(Sprite sprite)
        {
            var full = new Rect(sprite.bounds.min, sprite.bounds.size);
            var rect = sprite.textureRect;
            int w = Mathf.RoundToInt(rect.width), h = Mathf.RoundToInt(rect.height);
            if (w <= 0 || h <= 0) return full;

            Color32[] pixels;
            var tex = sprite.texture;
            if (tex.isReadable)
            {
                pixels = System.Array.ConvertAll(tex.GetPixels(Mathf.RoundToInt(rect.x), Mathf.RoundToInt(rect.y), w, h), c => (Color32)c);
            }
            else
            {
                // 읽기 꺼진 텍스처: 그래픽 카드에서 한 번 복사해 읽는다
                var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32);
                var prev = RenderTexture.active;
                Graphics.Blit(tex, rt);
                RenderTexture.active = rt;
                var read = new Texture2D(w, h, TextureFormat.RGBA32, false);
                read.ReadPixels(new Rect(rect.x, rect.y, w, h), 0, 0, false);
                read.Apply(false);
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                pixels = read.GetPixels32();
                if (Application.isPlaying) Object.Destroy(read);
                else Object.DestroyImmediate(read);
            }

            int minX = w, minY = h, maxX = -1, maxY = -1;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (pixels[y * w + x].a < 128) continue;
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }
            if (maxX < 0) return full;
            float ppu = sprite.pixelsPerUnit;
            // 기준점은 스프라이트 사각형 왼쪽 아래 기준 px. 아틀라스에서 잘려 들어간 만큼(textureRectOffset)을 빼 준다.
            var pivot = sprite.pivot - sprite.textureRectOffset;
            return Rect.MinMaxRect((minX - pivot.x) / ppu, (minY - pivot.y) / ppu, (maxX + 1 - pivot.x) / ppu, (maxY + 1 - pivot.y) / ppu);
        }

        static Vector3 Snap(Vector3 v) => new Vector3(Mathf.Round(v.x * 32f) / 32f, Mathf.Round(v.y * 32f) / 32f, v.z);

        /// <summary>표시에 쓰는 임시 도트 (코드로 그린다).</summary>
        static class Sprites
        {
            static Sprite pixel, ring, keyF, glyphFInk;
            static readonly Sprite[] labels = new Sprite[PlayerColors.MaxPlayers];

            static readonly Color32 Outline = new Color32(1, 4, 33, 255); // 기준 외곽선 색 #010421
            static readonly Color32 KeyBack = new Color32(11, 10, 42, 230);

            // 3×5 글자 (위 줄부터)
            static readonly string[] GlyphP = { "111", "101", "111", "100", "100" };
            static readonly string[] GlyphF = { "111", "100", "110", "100", "100" };
            static readonly string[][] Digits =
            {
                new[] { "010", "110", "010", "010", "111" },
                new[] { "111", "001", "111", "100", "111" },
                new[] { "111", "001", "111", "001", "111" },
                new[] { "101", "101", "111", "001", "001" },
            };

            /// <summary>1×1 흰 점. 왼쪽 가운데가 기준점이라 가로로 늘려 게이지 채움에 쓴다.</summary>
            public static Sprite Pixel => pixel != null ? pixel : pixel = Create(1, 1, (x, y) => Color.white, new Vector2(0f, 0.5f), "pv_pixel");

            /// <summary>발밑 타원 고리 30×10 (흰색, 색은 렌더러가 입힌다).</summary>
            public static Sprite Ring => ring != null ? ring : ring = Create(30, 10, (x, y) =>
            {
                float nx = (x + 0.5f - 15f) / 15f, ny = (y + 0.5f - 5f) / 5f;
                float ix = (x + 0.5f - 15f) / 13.5f, iy = (y + 0.5f - 5f) / 3.5f;
                bool outer = nx * nx + ny * ny <= 1f, inner = ix * ix + iy * iy <= 1f;
                return outer && !inner ? Color.white : Color.clear;
            }, new Vector2(0.5f, 0.5f), "pv_downed_ring");

            /// <summary>금빛 키 위에 얹는 "F" 글자 3×5 (남색-검정). 기준점 가운데.</summary>
            public static Sprite GlyphFInk => glyphFInk != null ? glyphFInk : glyphFInk = Create(3, 5, (x, y) =>
                Glyph(GlyphF, x, y) ? (Color)Outline : Color.clear, new Vector2(0.5f, 0.5f), "pv_glyph_f_ink");

            /// <summary>F 키 표시 9×9 (금빛 키 그림이 없을 때만 쓴다).</summary>
            public static Sprite KeyF => keyF != null ? keyF : keyF = Create(9, 9, (x, y) =>
            {
                if (x == 0 || y == 0 || x == 8 || y == 8) return Color.white;
                return Glyph(GlyphF, x - 3, y - 2) ? (Color)Color.white : (Color)KeyBack;
            }, new Vector2(0f, 0f), "pv_key_f");

            /// <summary>"P1"~"P4" (플레이어 색 글자 + 어두운 외곽선) 9×7.</summary>
            public static Sprite Label(int slot)
            {
                slot = Mathf.Clamp(slot, 0, PlayerColors.MaxPlayers - 1);
                if (labels[slot] != null) return labels[slot];
                Color32 c = PlayerColors.Get(slot);
                var digit = Digits[slot];
                bool On(int x, int y) => Glyph(GlyphP, x - 1, y - 1) || Glyph(digit, x - 5, y - 1);
                return labels[slot] = Create(9, 7, (x, y) =>
                {
                    if (On(x, y)) return c;
                    for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                        if (On(x + dx, y + dy)) return Outline;
                    return Color.clear;
                }, new Vector2(0.5f, 0f), "pv_label_p" + (slot + 1));
            }

            /// <summary>글자 칸 안의 (x, y)가 켜졌는지 본다. y는 아래 줄이 0이다.</summary>
            static bool Glyph(string[] rows, int x, int y)
            {
                if (x < 0 || x >= 3 || y < 0 || y >= 5) return false;
                return rows[4 - y][x] == '1';
            }

            static Sprite Create(int w, int h, System.Func<int, int, Color> pixelAt, Vector2 pivot, string name)
            {
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp,
                    name = name,
                    hideFlags = HideFlags.DontSave
                };
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    tex.SetPixel(x, y, pixelAt(x, y));
                tex.Apply(false, true);
                var sprite = Sprite.Create(tex, new Rect(0, 0, w, h), pivot, 32f);
                sprite.name = name;
                sprite.hideFlags = HideFlags.DontSave;
                return sprite;
            }
        }
    }
}
