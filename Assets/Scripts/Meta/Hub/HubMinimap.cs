using System;
using System.Collections.Generic;
using AstralKin.GameUI;
using AstralKin.Map;
using AstralKin.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

namespace AstralKin.Meta
{
    /// <summary>
    /// 마을 미니맵 (12/9 NK "마을에 미니맵 추가해 줘").
    /// - 오른쪽 위 작은 지도: 금테 판(112×64, 12/10 NK "미니맵 크기 좀 더 키워 줘"로 80×32에서 키움). 내 캐릭터를 가운데 두고 마을 일부(약 37×21칸)를 보여 준다.
    ///   지도가 커져서 HUD 재화 판은 지도 판 왼쪽 끝에 붙여 옮긴다 (Hud가 MiniLeft를 본다).
    /// - M을 누르고 있으면 마을 전체를 큰 지도로 보여 주고, 장소(출발 포털·상점·관측소·게시판)에 이름을 붙인다.
    ///   12/12 NK "M 지도 전처럼 패널에 넣어서" + "패널 안에 꽉 찬 화면으로": 금테 창(리본 "마을")이 화면을 거의 다 채우고,
    ///   창 안쪽은 마을 그림이 빈틈 없이 채운다. 마을(52×32칸)이 창 안쪽보다 납작해서 위아래 끝 풀밭은 조금 잘린다
    ///   (장소 점·이름이 잘리지 않게 잘라 낼 자리를 고른다). 화면 크기가 바뀌면 M을 누를 때 새 크기로 다시 그린다.
    ///   장소 이름은 서로, 그리고 다른 장소 점과 겹치지 않게 자리를 고른다 (12/12 NK "출발 포털·승천 글자 겹침").
    /// - 표시: 장소 = 색 점 (포털 하늘색, 상점 금색, 해금 보라, 게시판 주황), 나 = 깜빡이는 흰 점(큰 지도는 '지금 있는 곳' 아이콘), 동료 = 초록 점.
    ///   (작은 지도에서 금색 상점 점과 헷갈리지 않게 나는 흰색으로 깜빡인다.)
    /// 지도 그림은 따로 그리지 않고, 마을에 깔린 바닥 타일·풀밭 덧칠·소품 그림을 마을에 들어올 때 한 번 줄여 그린다.
    /// 그래서 SH가 마을 배치나 그림을 바꾸면 지도도 저절로 따라간다 (점·이름 색만 코드로 정한 임시 도형이다).
    /// 던전에 들어가 있는 동안에는 숨기고, 던전 미니맵(MapView)이 그 자리를 쓴다.
    /// TEMP (NK 12/9·12/10): 지도 배율(작은 지도 한 칸 3px, 큰 지도는 창 안을 채우는 배율), 작은 지도 크기, 점 색은 기획서에 없어서 임시로 정했다.
    /// </summary>
    public class HubMinimap : MonoBehaviour
    {
        /// <summary>작은 지도에서 한 칸의 픽셀 수. TEMP (12/10: 2 → 3)</summary>
        const int MiniPx = 3;
        /// <summary>줄여 그릴 때 지도 1픽셀을 몇×몇 점으로 고르게 뽑아 섞을지 (큰 지도 / 작은 지도).</summary>
        const int BigSamples = 3, MiniSamples = 8;
        /// <summary>작은 지도 점 크기 (테두리 빼고).</summary>
        const int MiniDot = 4;

        // 오른쪽 위 (던전 미니맵과 같은 오른쪽·위 여백 8px). 12/10 NK: 80×32 → 112×64. TEMP
        static readonly Vector2 MiniSize = new Vector2(112, 64);
        static readonly Vector2 MiniPos = new Vector2(MenuKit.RefWidth - 8 - MiniSize.x, MenuKit.RefHeight - 8 - MiniSize.y);

        /// <summary>
        /// 작은 지도 금테 판의 왼쪽 끝 (화면 640×360 기준). 작은 지도가 안 보이면 -1.
        /// HUD 재화 판이 이 왼쪽에 붙는다 (던전에서는 던전 미니맵 옆 원래 자리).
        /// </summary>
        public static float MiniLeft { get; private set; } = -1f;

        static readonly Color Back = MenuKit.Back;
        static readonly Color Outline = MenuKit.Ink;
        /// <summary>동료 점 색 (팔레트 초록). TEMP</summary>
        static readonly Color Ally = MenuKit.Hex(0x86BF8F);

        HubVillage village;
        Rect bounds;
        MenuKit kit;
        CanvasScaler scaler, bigScaler;
        RectTransform root, miniPanel, miniMarks, bigPanel, bigMarks;
        GameObject miniFrame;
        RawImage miniImage, bigImage;
        Texture2D bigTex, miniTex;
        bool shownMini, shownBig;

        // 큰 지도 창: 테두리 두께만큼의 안쪽 여백(옆·아래 / 위), 화면 끝과 창 사이 (옆·아래 / 위는 창 위로 튀어나온 리본 자리까지)
        const float BigPad = 8f, BigTop = 8f, BigEdge = 4f, BigEdgeTop = 10f; // 위도 테두리만 두고, 리본은 지도 위 가운데에 살짝 걸친다
        /// <summary>장소 점 둘레로 꼭 보여야 하는 칸 수 (이름이 점 아래·위에 붙는 자리). 큰 지도를 자를 때 이만큼은 남긴다.</summary>
        const float SpotKeep = 2f;

        // 큰 지도: 어느 화면 크기(캔버스 단위)에 맞춰 그렸는지, 창 안 지도 칸 크기(UI 단위 = 그림 픽셀), 지도 (0,0) = 월드 어디, 한 칸 몇 픽셀
        Vector2 bigCanvas;
        Vector2 bigMapSize;
        Vector2 bigOrigin;
        float bigScale = 8f;
        RectTransform bigWindow, bigMapRect;

        class SpotMark
        {
            public HubSpot Spot;
            public RectTransform Mini, Big;
            public Text Label;
        }
        readonly List<SpotMark> spots = new List<SpotMark>();
        readonly List<RectTransform> miniPlayers = new List<RectTransform>();
        readonly List<RectTransform> bigPlayers = new List<RectTransform>();
        RectTransform miniMe, bigMe;

        void Start()
        {
            village = GetComponent<HubVillage>();
            bounds = village != null ? village.Bounds : new Rect(-26, -16, 52, 32);
            kit = new MenuKit();
            BuildUi();
            try
            {
                BakeMini();
                BakeBig(CanvasSize());
            }
            catch (Exception e)
            {
                // 지도 그림을 못 만들어도 마을은 그대로 돌아가게 한다 (점만 보인다)
                Debug.LogWarning("[HubMinimap] 마을 지도 그림을 만들지 못했다: " + e);
            }
            finally
            {
                readCache.Clear();
            }
        }

        void OnDestroy()
        {
            if (bigTex != null) Destroy(bigTex);
            if (miniTex != null) Destroy(miniTex);
            MiniLeft = -1f;
        }

        /// <summary>지금 화면의 캔버스 크기 (UI 단위). 640×360 정배수 화면이면 딱 640×360이고, 아니면 조금 더 크다.</summary>
        Vector2 CanvasSize()
        {
            var sc = bigScaler != null ? bigScaler : scaler;
            float f = sc != null && sc.scaleFactor > 0f ? sc.scaleFactor : 1f;
            return new Vector2(Mathf.Floor(Mathf.Max(MenuKit.RefWidth, Screen.width / f)), Mathf.Floor(Mathf.Max(MenuKit.RefHeight, Screen.height / f)));
        }

        // ---- 지도 그림 (마을 그림을 줄여 그린다) ----

        class Pixels
        {
            public Color32[] Data;
            public int Width;
        }

        readonly Dictionary<Texture, Pixels> readCache = new Dictionary<Texture, Pixels>();

        // 지금 그리는 지도: 지도 (0,0) 픽셀 = 월드 drawOrigin, 한 유닛 = drawScale 픽셀, 1픽셀당 drawSamples×drawSamples 점
        Vector2 drawOrigin;
        float drawScale;
        int drawSamples;

        /// <summary>작은 지도: 마을 전체를 한 칸 MiniPx 픽셀로.</summary>
        void BakeMini()
        {
            int w = Mathf.RoundToInt(bounds.width * MiniPx), h = Mathf.RoundToInt(bounds.height * MiniPx);
            var buf = Render(bounds.min, MiniPx, MiniSamples, w, h);
            if (miniTex != null) Destroy(miniTex);
            miniTex = MakeTexture(buf, w, h, "HubMap_Mini");
            if (miniImage != null)
            {
                miniImage.texture = miniTex;
                miniImage.enabled = true;
                miniImage.rectTransform.sizeDelta = new Vector2(w, h);
            }
        }

        /// <summary>
        /// 큰 지도: 금테 창을 화면(캔버스)에 꽉 차게 놓고, 창 안쪽 칸을 마을 그림으로 빈틈 없이 채운다.
        /// 마을을 칸 가로·세로 중 더 꽉 차는 쪽에 맞추고, 넘치는 쪽은 잘라 낸다. 잘라 낼 자리는 가운데를 기본으로 하되
        /// 장소 점(과 그 둘레 SpotKeep칸)이 칸 안에 들어오게 옮긴다. 칸 1단위 = 그림 1픽셀이라 픽셀이 고르게 보인다.
        /// </summary>
        void BakeBig(Vector2 canvas)
        {
            LayoutWindow(canvas);
            int w = Mathf.RoundToInt(bigMapSize.x), h = Mathf.RoundToInt(bigMapSize.y);
            float scale = Mathf.Max(w / bounds.width, h / bounds.height);
            var view = new Vector2(w, h) / scale; // 칸에 보이는 마을 크기 (유닛)
            var origin = new Vector2(CropStart(bounds.xMin, bounds.width, view.x, true), CropStart(bounds.yMin, bounds.height, view.y, false));
            var buf = Render(origin, scale, BigSamples, w, h);
            if (bigTex != null) Destroy(bigTex);
            bigTex = MakeTexture(buf, w, h, "HubMap_Big");
            bigCanvas = canvas;
            bigOrigin = origin;
            bigScale = scale;
            if (bigImage != null)
            {
                bigImage.texture = bigTex;
                bigImage.enabled = true;
            }
            LayoutBig();
        }

        /// <summary>
        /// 넘치는 쪽을 잘라 낼 때 보이는 칸의 시작 (월드). 가운데 기준으로 자르되, 장소 점 둘레가 다 들어오면 그쪽으로 옮긴다.
        /// </summary>
        float CropStart(float min, float size, float view, bool horizontal)
        {
            if (view >= size) return min + (size - view) / 2f;
            float start = min + (size - view) / 2f;
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var s in FindObjectsByType<HubSpot>())
            {
                if (s == null || s.gameObject.scene != gameObject.scene) continue;
                float v = horizontal ? s.transform.position.x : s.transform.position.y;
                lo = Mathf.Min(lo, v - SpotKeep);
                hi = Mathf.Max(hi, v + SpotKeep);
            }
            if (lo <= hi && hi - lo <= view) start = Mathf.Clamp(start, hi - view, lo);
            return Mathf.Clamp(start, min, min + size - view);
        }

        /// <summary>금테 창을 캔버스에 꽉 차게 놓고 (리본까지 화면 안), 창 안 지도 칸 크기를 정한다.</summary>
        void LayoutWindow(Vector2 canvas)
        {
            var winSize = new Vector2(canvas.x - BigEdge * 2f, canvas.y - BigEdge - BigEdgeTop);
            bigMapSize = new Vector2(winSize.x - BigPad * 2f, winSize.y - BigPad - BigTop);
            if (bigPanel == null) return;
            if (bigWindow != null)
            {
                bigMapRect.SetParent(bigPanel, false); // 지도 칸은 살려 두고 옛 창만 지운다
                bigWindow.gameObject.SetActive(false); // Destroy는 프레임 끝에 지워지니 그동안 새 창을 덮지 않게 먼저 끈다
                Destroy(bigWindow.gameObject);
            }
            bigWindow = kit.Window(bigPanel, "Window", new Vector2(BigEdge, BigEdge), winSize, "마을");
            bigWindow.SetSiblingIndex(1); // 어두운 막 바로 위
            bigMapRect.SetParent(bigWindow, false);
            bigMapRect.anchoredPosition = new Vector2(BigPad, BigPad);
            var ribbon = bigWindow.Find("Ribbon");
            if (ribbon != null) ribbon.SetAsLastSibling(); // 리본 "마을"은 지도 그림 위에 걸친다
            bigMapRect.sizeDelta = bigMapSize;
            bigImage.rectTransform.sizeDelta = bigMapSize;
            bigMarks.sizeDelta = bigMapSize;
        }

        /// <summary>마을 그림(바닥 타일맵 + 스프라이트)을 지도 버퍼에 줄여 그린다.</summary>
        Color[] Render(Vector2 origin, float scale, int samples, int w, int h)
        {
            drawOrigin = origin;
            drawScale = scale;
            drawSamples = samples;
            var buf = new Color[w * h];
            for (int i = 0; i < buf.Length; i++) buf[i] = Back;

            // 1) 바닥 타일맵 (그림이 있는 타일맵만, 그리는 순서대로)
            var maps = new List<TilemapRenderer>();
            foreach (var r in FindObjectsByType<TilemapRenderer>())
                if (r.enabled && r.gameObject.activeInHierarchy && r.gameObject.scene == gameObject.scene) maps.Add(r);
            maps.Sort((a, b) => a.sortingOrder.CompareTo(b.sortingOrder));
            foreach (var r in maps) DrawTilemap(buf, w, h, r.GetComponent<Tilemap>());

            // 2) 풀밭 덧칠·땅 장식·소품 (스프라이트). 캐릭터(네트워크 오브젝트), 마을 주민·그림자(HubVillage 아래), 카메라에 붙은 것은 뺀다
            var sprites = new List<SpriteRenderer>();
            foreach (var sr in FindObjectsByType<SpriteRenderer>())
            {
                if (sr.sprite == null || !sr.enabled || !sr.gameObject.activeInHierarchy || sr.gameObject.scene != gameObject.scene) continue;
                if (sr.transform.IsChildOf(transform)) continue;
                if (sr.GetComponentInParent<NetworkObject>() != null || sr.GetComponentInParent<Camera>() != null) continue;
                if (sr.drawMode != SpriteDrawMode.Simple) continue;
                sprites.Add(sr);
            }
            sprites.Sort((a, b) =>
            {
                int layer = SortingLayer.GetLayerValueFromID(a.sortingLayerID).CompareTo(SortingLayer.GetLayerValueFromID(b.sortingLayerID));
                return layer != 0 ? layer : a.sortingOrder.CompareTo(b.sortingOrder);
            });
            foreach (var sr in sprites)
            {
                var box = sr.bounds;
                DrawSprite(buf, w, h, sr.sprite, sr.transform.worldToLocalMatrix, sr.flipX, sr.flipY, sr.color,
                    new Rect(box.min.x, box.min.y, box.size.x, box.size.y));
            }
            return buf;
        }

        void DrawTilemap(Color[] buf, int w, int h, Tilemap map)
        {
            if (map == null) return;
            var toLocal = map.transform.worldToLocalMatrix;
            var cells = map.cellBounds;
            foreach (var cell in cells.allPositionsWithin)
            {
                var sprite = map.GetSprite(cell);
                if (sprite == null) continue;
                Vector3 center = map.GetCellCenterLocal(cell);
                var m = map.GetTransformMatrix(cell).inverse * Matrix4x4.Translate(-center) * toLocal;
                Vector3 world = map.transform.TransformPoint(center);
                float half = Mathf.Max(sprite.bounds.extents.x, sprite.bounds.extents.y) + 0.01f;
                DrawSprite(buf, w, h, sprite, m, false, false, map.color * map.GetColor(cell),
                    new Rect(world.x - half, world.y - half, half * 2f, half * 2f));
            }
        }

        /// <summary>
        /// 그림 하나를 지도 버퍼에 줄여 덧그린다. 지도 1픽셀마다 drawSamples×drawSamples 점을 그림에서 뽑아 섞는다.
        /// toLocal = 월드 → 그림 기준점(pivot) 좌표 (유닛).
        /// </summary>
        void DrawSprite(Color[] buf, int w, int h, Sprite sprite, Matrix4x4 toLocal, bool flipX, bool flipY, Color tint, Rect world)
        {
            var pix = Read(sprite.texture);
            if (pix == null) return;
            var tr = sprite.textureRect;
            int rx0 = Mathf.RoundToInt(tr.xMin), ry0 = Mathf.RoundToInt(tr.yMin), rx1 = Mathf.RoundToInt(tr.xMax), ry1 = Mathf.RoundToInt(tr.yMax);
            float ppu = sprite.pixelsPerUnit;
            float baseX = tr.x - sprite.textureRectOffset.x + sprite.pivot.x;
            float baseY = tr.y - sprite.textureRectOffset.y + sprite.pivot.y;
            float m00 = toLocal.m00, m01 = toLocal.m01, m03 = toLocal.m03, m10 = toLocal.m10, m11 = toLocal.m11, m13 = toLocal.m13;

            float ox = drawOrigin.x, oy = drawOrigin.y, scale = drawScale;
            int samples = Mathf.Max(1, drawSamples);
            int x0 = Mathf.Max(0, Mathf.FloorToInt((world.xMin - ox) * scale));
            int y0 = Mathf.Max(0, Mathf.FloorToInt((world.yMin - oy) * scale));
            int x1 = Mathf.Min(w - 1, Mathf.CeilToInt((world.xMax - ox) * scale));
            int y1 = Mathf.Min(h - 1, Mathf.CeilToInt((world.yMax - oy) * scale));
            float n = samples * samples;
            for (int py = y0; py <= y1; py++)
            for (int px = x0; px <= x1; px++)
            {
                float r = 0, g = 0, b = 0, a = 0;
                for (int sy = 0; sy < samples; sy++)
                for (int sx = 0; sx < samples; sx++)
                {
                    float wx = ox + (px + (sx + 0.5f) / samples) / scale;
                    float wy = oy + (py + (sy + 0.5f) / samples) / scale;
                    float lx = m00 * wx + m01 * wy + m03;
                    float ly = m10 * wx + m11 * wy + m13;
                    if (flipX) lx = -lx;
                    if (flipY) ly = -ly;
                    int tx = Mathf.FloorToInt(baseX + lx * ppu), ty = Mathf.FloorToInt(baseY + ly * ppu);
                    if (tx < rx0 || tx >= rx1 || ty < ry0 || ty >= ry1) continue;
                    var c = pix.Data[ty * pix.Width + tx];
                    if (c.a == 0) continue;
                    float ca = c.a / 255f * tint.a;
                    r += c.r / 255f * tint.r * ca;
                    g += c.g / 255f * tint.g * ca;
                    b += c.b / 255f * tint.b * ca;
                    a += ca;
                }
                if (a <= 0f) continue;
                r /= n; g /= n; b /= n; a /= n;
                int i = py * w + px;
                var d = buf[i];
                buf[i] = new Color(r + d.r * (1f - a), g + d.g * (1f - a), b + d.b * (1f - a), 1f);
            }
        }

        /// <summary>
        /// 그림 픽셀을 읽는다. 마을 그림은 '읽기 가능'이 꺼져 있어서(메모리 절약) GPU에서 한 번 읽어 온다.
        /// </summary>
        Pixels Read(Texture2D tex)
        {
            if (tex == null) return null;
            if (readCache.TryGetValue(tex, out var cached)) return cached;
            Pixels result = null;
            if (tex.isReadable)
                result = new Pixels { Data = tex.GetPixels32(), Width = tex.width };
            else
            {
                // 그림 형식(RGB24 등)에 따라 바로 못 읽는 것이 있어서, 늘 RGBA32 렌더 텍스처에 옮겨 그린 뒤 읽는다
                var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                Graphics.Blit(tex, rt);
                var req = AsyncGPUReadback.Request(rt, 0, TextureFormat.RGBA32);
                req.WaitForCompletion();
                if (!req.hasError) result = new Pixels { Data = req.GetData<Color32>().ToArray(), Width = tex.width };
                RenderTexture.ReleaseTemporary(rt);
            }
            if (result == null) Debug.LogWarning("[HubMinimap] 그림을 읽지 못했다: " + tex.name);
            readCache[tex] = result;
            return result;
        }

        static Texture2D MakeTexture(Color[] colors, int w, int h, string name)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels(colors);
            tex.Apply(false);
            return tex;
        }

        // ---- 화면 ----

        void BuildUi()
        {
            var go = new GameObject("HubMinimapUI");
            go.transform.SetParent(transform, false);
            // 마을 안내 글·캐릭터 선택 창(90)과 HUD(100) 아래에 깐다. 창이 열리면 창이 지도를 덮는다.
            root = MenuKit.MakeCanvas(go, 85, out scaler);

            // 작은 지도 (금테 작은 판). 그림은 BakeMini가 넣는다.
            miniFrame = kit.Plate(root, "HubMinimapFrame", MiniPos - Vector2.one * 4, MiniSize + Vector2.one * 8).gameObject;
            miniPanel = kit.Box(root, "HubMinimap", MiniPos, MiniSize, Back).rectTransform;
            miniPanel.gameObject.AddComponent<RectMask2D>();
            miniImage = Raw(miniPanel, "Map", Vector2.zero, new Vector2(bounds.width * MiniPx, bounds.height * MiniPx), null);
            miniMarks = kit.Rect(miniPanel, "Marks", Vector2.zero, MiniSize);

            // 큰 지도 (M을 누르고 있을 때): 어두운 막 + 화면을 거의 다 채운 금테 창(리본 "마을") + 창 안을 꽉 채운 마을 그림.
            // 창과 그림은 BakeBig이 화면 크기에 맞춰 넣는다. 따로 캔버스를 두고 HUD(100)보다 위(110)에 그린다
            // (M을 누르고 있는 동안만 보이고, 창이 열려 있으면 안 뜬다)
            var bigGo = new GameObject("HubBigMapUI");
            bigGo.transform.SetParent(transform, false);
            MenuKit.MakeCanvas(bigGo, 110, out bigScaler);
            bigPanel = kit.Stretch(bigGo.transform, "HubBigMap");
            var dim = kit.Stretch(bigPanel, "Dim").gameObject.AddComponent<Image>();
            dim.color = new Color(MenuKit.Shade.r, MenuKit.Shade.g, MenuKit.Shade.b, 0.6f);
            dim.raycastTarget = false;
            bigMapRect = kit.Box(bigPanel, "MapBack", Vector2.zero, Vector2.one, Back).rectTransform;
            bigImage = Raw(bigMapRect, "Map", Vector2.zero, Vector2.one, null);
            bigMarks = kit.Rect(bigMapRect, "Marks", Vector2.zero, Vector2.one);
            LayoutWindow(CanvasSize());

            // 장소 표시 (점 + 큰 지도 이름)
            var found = new List<HubSpot>(FindObjectsByType<HubSpot>());
            found.Sort((a, b) => a.SpotKind.CompareTo(b.SpotKind));
            foreach (var s in found)
                if (s.gameObject.scene == gameObject.scene) AddSpotMark(s);

            miniMe = Dot(miniMarks, "Me", MiniDot, MenuKit.TextColor);
            var here = kit.Art != null ? kit.Art.hereIcon : null;
            if (here != null)
            {
                var img = kit.Box(bigMarks, "Me", Vector2.zero, new Vector2(12, 12), Color.white);
                img.sprite = here;
                bigMe = img.rectTransform;
            }
            else bigMe = Dot(bigMarks, "Me", 6, MenuKit.Yellow);

            root.gameObject.SetActive(false);
            miniFrame.SetActive(false);
            miniPanel.gameObject.SetActive(false);
            bigPanel.gameObject.SetActive(false);
        }

        /// <summary>장소 하나의 점(작은 지도·큰 지도)과 큰 지도 이름을 만든다. 큰 지도 자리는 LayoutBig이 잡는다.</summary>
        void AddSpotMark(HubSpot s)
        {
            var color = SpotColor(s.SpotKind);
            var mark = new SpotMark { Spot = s, Mini = Dot(miniMarks, "Spot", MiniDot, color) };
            mark.Big = Dot(bigMarks, "Spot", 6, color);
            mark.Label = kit.OutlinedLabel(bigMarks, "SpotName", Vector2.zero, new Vector2(0, 12), s.Title, TextAnchor.MiddleCenter, MenuKit.SmallSize, color);
            spots.Add(mark);
            PlaceBigSpot(mark);
        }

        /// <summary>큰 지도 그림이 (다시) 그려진 뒤 장소 점·이름 자리를 다시 잡는다.</summary>
        void LayoutBig()
        {
            foreach (var m in spots)
                if (m.Spot != null) m.Big.anchoredPosition = Snap(ToBig(m.Spot.transform.position), 6);
            for (int i = 0; i < spots.Count; i++) PlaceLabel(i);
        }

        void PlaceBigSpot(SpotMark m)
        {
            if (m.Spot == null) return;
            m.Big.anchoredPosition = Snap(ToBig(m.Spot.transform.position), 6);
            PlaceLabel(spots.IndexOf(m));
        }

        /// <summary>
        /// 장소 이름 자리: 점 아래 → 위 → 오른쪽 → 왼쪽 → 더 아래 → 더 위 → 비스듬히 순서로, 다른 장소 점이나 앞서 놓은 이름과
        /// 겹치지 않는 첫 자리에 둔다 (출발 포털 바로 옆 승천 오브젝트처럼 장소가 붙어 있을 때 글자가 겹치지 않게).
        /// 다 막혀 있으면 겹치는 넓이가 가장 작은 자리에 둔다.
        /// </summary>
        void PlaceLabel(int index)
        {
            if (index < 0) return;
            var m = spots[index];
            if (m.Spot == null) return;
            Vector2 at = ToBig(m.Spot.transform.position);
            float lw = MenuKit.TextWidth(m.Label);
            float cx = Mathf.Round(at.x - lw / 2f), cy = Mathf.Round(at.y);
            float rx = Mathf.Round(at.x + 6), lx = Mathf.Round(at.x - 6 - lw);
            var tries = new[]
            {
                new Vector2(cx, cy - 16), new Vector2(cx, cy + 5),
                new Vector2(rx, cy - 6), new Vector2(lx, cy - 6),
                new Vector2(cx, cy - 29), new Vector2(cx, cy + 18),
                new Vector2(rx, cy - 19), new Vector2(lx, cy - 19), new Vector2(rx, cy + 7), new Vector2(lx, cy + 7),
            };
            Vector2 pick = Vector2.zero;
            float best = float.MaxValue;
            foreach (var t in tries)
            {
                var r = LabelRect(t, lw);
                float o = Overlap(r, index);
                if (o < best) { best = o; pick = r.position; }
                if (o <= 0f) break;
            }
            m.Label.rectTransform.sizeDelta = new Vector2(lw, 12);
            m.Label.rectTransform.anchoredPosition = pick;
        }

        /// <summary>이름 칸 (지도 칸 밖으로 나가지 않게 밀어 넣는다).</summary>
        Rect LabelRect(Vector2 at, float w) => new Rect(
            Mathf.Clamp(at.x, 2f, Mathf.Max(2f, bigMapSize.x - w - 2f)),
            Mathf.Clamp(at.y, 2f, Mathf.Max(2f, bigMapSize.y - 14f)), w, 12);

        /// <summary>이 이름 칸이 다른 장소 점(1px 띄움)·앞서 놓은 이름(2px 띄움)과 겹치는 넓이의 합.</summary>
        float Overlap(Rect r, int index)
        {
            float sum = 0f;
            for (int j = 0; j < spots.Count; j++)
            {
                var o = spots[j];
                if (o.Spot == null) continue;
                if (j != index) sum += Area(r, Grow(new Rect(o.Big.anchoredPosition, o.Big.sizeDelta), 1f));
                if (j < index) sum += Area(r, Grow(new Rect(o.Label.rectTransform.anchoredPosition, o.Label.rectTransform.sizeDelta), 2f));
            }
            return sum;
        }

        static Rect Grow(Rect r, float d) => new Rect(r.x - d, r.y - d, r.width + d * 2f, r.height + d * 2f);

        static float Area(Rect a, Rect b)
        {
            float w = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
            float h = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
            return w > 0f && h > 0f ? w * h : 0f;
        }

        /// <summary>지도를 만든 뒤에 나타난 장소를 더한다 (코드로 만드는 승천 오브젝트, 12/9 NK). 이미 있으면 그대로 둔다. 점이 지도에 있으면 true.</summary>
        public bool AddSpot(HubSpot s)
        {
            if (s == null || miniMarks == null || bigMarks == null) return false; // 지도가 아직 안 만들어졌다 (나중에 다시 부른다)
            foreach (var m in spots) if (m.Spot == s) return true;
            AddSpotMark(s);
            LayoutBig(); // 이름 자리는 모든 장소를 함께 보고 다시 고른다 (늦게 생긴 승천 이름이 포털 이름과 겹치지 않게)
            return true;
        }

        RawImage Raw(Transform parent, string name, Vector2 pos, Vector2 size, Texture tex)
        {
            var rt = kit.Rect(parent, name, pos, size);
            var raw = rt.gameObject.AddComponent<RawImage>();
            raw.texture = tex;
            raw.raycastTarget = false;
            raw.enabled = tex != null; // 그림이 없으면 흰 네모 대신 바탕색이 보이게 끈다
            return raw;
        }

        /// <summary>테두리 1px이 있는 네모 점. 위치는 가운데 기준으로 Snap()에 넘긴다.</summary>
        RectTransform Dot(Transform parent, string name, int size, Color color)
        {
            var outer = kit.Box(parent, name, Vector2.zero, new Vector2(size + 2, size + 2), Outline);
            kit.Box(outer.transform, "Fill", Vector2.one, new Vector2(size, size), color);
            return outer.rectTransform;
        }

        static Vector2 Snap(Vector2 center, int size) =>
            new Vector2(Mathf.Round(center.x - (size + 2) / 2f), Mathf.Round(center.y - (size + 2) / 2f));

        Vector2 ToBig(Vector2 world) => (world - bigOrigin) * bigScale;
        Vector2 ToMini(Vector2 world) => (world - bounds.min) * MiniPx;

        static Color SpotColor(HubSpot.Kind kind) => kind switch
        {
            HubSpot.Kind.Portal => MenuKit.Cyan,
            HubSpot.Kind.Shop => MenuKit.Gold,
            HubSpot.Kind.Unlock => MenuKit.FillTop,
            HubSpot.Kind.Ascension => MenuKit.Hex(0xC9695B), // 암흑성 색 (TEMP)
            _ => MenuKit.Orange,
        };

        void Update()
        {
            if (root == null) return;
            MenuKit.UpdateScale(scaler);
            MenuKit.UpdateScale(bigScaler);

            var run = RunDirector.Instance;
            bool inVillage = (run == null || run.CurrentPhase == RunDirector.Phase.Idle) && Rooms.Room.Current == null;
            var me = PlayerMotor.Local;
            bool show = inVillage && me != null;
            var kb = Keyboard.current;
            bool big = show && kb != null && kb.mKey.isPressed && me.InputEnabled && !PauseMenu.IsOpen && !MetaView.IsOpen;
            bool mini = show && !big;
            if (root.gameObject.activeSelf != show) root.gameObject.SetActive(show);
            if (shownMini != mini)
            {
                shownMini = mini;
                miniFrame.SetActive(mini);
                miniPanel.gameObject.SetActive(mini);
            }
            MiniLeft = mini ? MiniPos.x - 4f : -1f;
            if (big && CanvasSize() != bigCanvas)
            {
                // 화면 크기가 바뀌었으면 (창 크기·해상도 변경) 큰 지도 창과 그림을 새 크기에 맞춰 다시 그린다
                try { BakeBig(CanvasSize()); }
                catch (Exception e) { Debug.LogWarning("[HubMinimap] 큰 지도를 다시 그리지 못했다: " + e); bigCanvas = CanvasSize(); }
                finally { readCache.Clear(); }
            }
            if (shownBig != big)
            {
                shownBig = big;
                bigPanel.gameObject.SetActive(big);
            }
            if (!show) return;

            Vector2 mePos = me.transform.position;
            if (mini) UpdateMini(mePos, me);
            if (big) UpdateBig(mePos, me);
        }

        static bool IsMe(PlayerNetwork p, PlayerMotor me) =>
            p == PlayerNetwork.LocalPlayer || (me != null && p.gameObject == me.gameObject);

        /// <summary>작은 지도: 나를 가운데에 두고, 마을 끝에서는 지도가 멈춘다.</summary>
        void UpdateMini(Vector2 mePos, PlayerMotor me)
        {
            var texSize = new Vector2(bounds.width * MiniPx, bounds.height * MiniPx);
            Vector2 c = ToMini(mePos);
            var origin = new Vector2(
                Mathf.Round(Mathf.Clamp(c.x - MiniSize.x / 2f, 0f, Mathf.Max(0f, texSize.x - MiniSize.x))),
                Mathf.Round(Mathf.Clamp(c.y - MiniSize.y / 2f, 0f, Mathf.Max(0f, texSize.y - MiniSize.y))));
            if (miniImage != null) miniImage.rectTransform.anchoredPosition = -origin;

            foreach (var s in spots)
            {
                if (s.Spot == null) continue;
                s.Mini.anchoredPosition = Snap(ToMini(s.Spot.transform.position) - origin, MiniDot);
            }
            int used = 0;
            foreach (var p in PlayerNetwork.All)
            {
                if (p == null || IsMe(p, me)) continue;
                if (used >= miniPlayers.Count) miniPlayers.Add(Dot(miniMarks, "Ally", MiniDot, Ally));
                var d = miniPlayers[used++];
                d.gameObject.SetActive(true);
                d.anchoredPosition = Snap(ToMini(p.transform.position) - origin, MiniDot);
            }
            for (int i = used; i < miniPlayers.Count; i++) miniPlayers[i].gameObject.SetActive(false);
            miniMe.anchoredPosition = Snap(c - origin, MiniDot);
            miniMe.SetAsLastSibling();
            bool blinkOn = Mathf.Repeat(Time.unscaledTime, 0.8f) < 0.55f; // 0.55초 보이고 0.25초 꺼진다. TEMP
            if (miniMe.gameObject.activeSelf != blinkOn) miniMe.gameObject.SetActive(blinkOn);
        }

        /// <summary>큰 지도: 창 안을 채운 마을 전체. 장소 점·이름은 그릴 때 자리를 잡았고, 사람만 옮긴다.</summary>
        void UpdateBig(Vector2 mePos, PlayerMotor me)
        {
            int used = 0;
            foreach (var p in PlayerNetwork.All)
            {
                if (p == null || IsMe(p, me)) continue;
                if (used >= bigPlayers.Count) bigPlayers.Add(Dot(bigMarks, "Ally", 4, Ally));
                var d = bigPlayers[used++];
                d.gameObject.SetActive(true);
                d.anchoredPosition = Snap(ToBig(p.transform.position), 4);
            }
            for (int i = used; i < bigPlayers.Count; i++) bigPlayers[i].gameObject.SetActive(false);
            Vector2 at = ToBig(mePos);
            bigMe.anchoredPosition = bigMe.sizeDelta.x >= 12 ? new Vector2(Mathf.Round(at.x - 6), Mathf.Round(at.y - 6)) : Snap(at, 6);
            bigMe.SetAsLastSibling();
        }
    }
}
