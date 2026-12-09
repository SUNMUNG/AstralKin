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
    /// - 오른쪽 위 작은 지도: 던전 미니맵과 같은 자리·크기(80×32)·금테 판. 내 캐릭터를 가운데 두고 마을 일부(40×16칸)를 보여 준다.
    /// - M을 누르고 있으면 마을 전체를 큰 지도(금테 창, 리본 "마을")로 보여 주고, 장소(출발 포털·상점·관측소·게시판)에 이름을 붙인다.
    /// - 표시: 장소 = 색 점 (포털 하늘색, 상점 금색, 해금 보라, 게시판 주황), 나 = 깜빡이는 흰 점(큰 지도는 '지금 있는 곳' 아이콘), 동료 = 초록 점.
    ///   (작은 지도에서 금색 상점 점과 헷갈리지 않게 나는 흰색으로 깜빡인다.)
    /// 지도 그림은 따로 그리지 않고, 마을에 깔린 바닥 타일·풀밭 덧칠·소품 그림을 마을에 들어올 때 한 번 줄여 그린다.
    /// 그래서 SH가 마을 배치나 그림을 바꾸면 지도도 저절로 따라간다 (점·이름 색만 코드로 정한 임시 도형이다).
    /// 던전에 들어가 있는 동안에는 숨기고, 던전 미니맵(MapView)이 그 자리를 쓴다.
    /// TEMP (NK 12/9): 지도 배율(작은 지도 한 칸 2px, 큰 지도 한 칸 8px), 보이는 범위, 점 색은 기획서에 없어서 임시로 정했다.
    /// </summary>
    public class HubMinimap : MonoBehaviour
    {
        /// <summary>큰 지도에서 한 칸(1유닛)의 픽셀 수. TEMP</summary>
        const int BigPx = 8;
        /// <summary>작은 지도에서 한 칸의 픽셀 수. TEMP</summary>
        const int MiniPx = 2;
        /// <summary>줄여 그릴 때 큰 지도 1픽셀을 몇×몇 점으로 고르게 뽑아 섞을지.</summary>
        const int Samples = 4;

        // 던전 미니맵(MapView)과 같은 자리·크기. 아래에는 HUD 재화 칩이 있다.
        static readonly Vector2 MiniPos = new Vector2(MenuKit.RefWidth - 88, MenuKit.RefHeight - 40);
        static readonly Vector2 MiniSize = new Vector2(80, 32);

        static readonly Color Back = MenuKit.Back;
        static readonly Color Outline = MenuKit.Ink;
        /// <summary>동료 점 색 (팔레트 초록). TEMP</summary>
        static readonly Color Ally = MenuKit.Hex(0x86BF8F);

        HubVillage village;
        Rect bounds;
        MenuKit kit;
        CanvasScaler scaler;
        RectTransform root, miniPanel, miniMarks, bigPanel, bigMarks;
        GameObject miniFrame;
        RawImage miniImage, bigImage;
        Texture2D bigTex, miniTex;
        bool shownMini, shownBig;

        class SpotMark
        {
            public HubSpot Spot;
            public RectTransform Mini, Big;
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
            try
            {
                Bake();
            }
            catch (Exception e)
            {
                // 지도 그림을 못 만들어도 마을은 그대로 돌아가게 한다 (점만 보인다)
                Debug.LogWarning("[HubMinimap] 마을 지도 그림을 만들지 못했다: " + e);
            }
            BuildUi();
        }

        void OnDestroy()
        {
            if (bigTex != null) Destroy(bigTex);
            if (miniTex != null) Destroy(miniTex);
        }

        // ---- 지도 그림 (마을 그림을 줄여 그린다) ----

        class Pixels
        {
            public Color32[] Data;
            public int Width;
        }

        readonly Dictionary<Texture, Pixels> readCache = new Dictionary<Texture, Pixels>();

        void Bake()
        {
            int w = Mathf.RoundToInt(bounds.width * BigPx), h = Mathf.RoundToInt(bounds.height * BigPx);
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
            readCache.Clear();

            bigTex = MakeTexture(buf, w, h, "HubMap_Big");
            miniTex = MakeTexture(Shrink(buf, w, h, BigPx / MiniPx), w * MiniPx / BigPx, h * MiniPx / BigPx, "HubMap_Mini");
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
        /// 그림 하나를 지도 버퍼에 줄여 덧그린다. 큰 지도 1픽셀마다 Samples×Samples 점을 그림에서 뽑아 섞는다.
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

            int x0 = Mathf.Max(0, Mathf.FloorToInt((world.xMin - bounds.x) * BigPx));
            int y0 = Mathf.Max(0, Mathf.FloorToInt((world.yMin - bounds.y) * BigPx));
            int x1 = Mathf.Min(w - 1, Mathf.CeilToInt((world.xMax - bounds.x) * BigPx));
            int y1 = Mathf.Min(h - 1, Mathf.CeilToInt((world.yMax - bounds.y) * BigPx));
            const float n = Samples * Samples;
            for (int py = y0; py <= y1; py++)
            for (int px = x0; px <= x1; px++)
            {
                float r = 0, g = 0, b = 0, a = 0;
                for (int sy = 0; sy < Samples; sy++)
                for (int sx = 0; sx < Samples; sx++)
                {
                    float wx = bounds.x + (px + (sx + 0.5f) / Samples) / BigPx;
                    float wy = bounds.y + (py + (sy + 0.5f) / Samples) / BigPx;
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

        static Color[] Shrink(Color[] src, int w, int h, int f)
        {
            int sw = w / f, sh = h / f;
            var dst = new Color[sw * sh];
            float n = f * f;
            for (int y = 0; y < sh; y++)
            for (int x = 0; x < sw; x++)
            {
                float r = 0, g = 0, b = 0;
                for (int j = 0; j < f; j++)
                for (int i = 0; i < f; i++)
                {
                    var c = src[(y * f + j) * w + x * f + i];
                    r += c.r; g += c.g; b += c.b;
                }
                dst[y * sw + x] = new Color(r / n, g / n, b / n, 1f);
            }
            return dst;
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

            // 작은 지도 (던전 미니맵과 같은 금테 작은 판)
            miniFrame = kit.Plate(root, "HubMinimapFrame", MiniPos - Vector2.one * 4, MiniSize + Vector2.one * 8).gameObject;
            miniPanel = kit.Box(root, "HubMinimap", MiniPos, MiniSize, Back).rectTransform;
            miniPanel.gameObject.AddComponent<RectMask2D>();
            if (miniTex != null) miniImage = Raw(miniPanel, "Map", Vector2.zero, new Vector2(miniTex.width, miniTex.height), miniTex);
            miniMarks = kit.Rect(miniPanel, "Marks", Vector2.zero, MiniSize);

            // 큰 지도 (M을 누르고 있을 때): 어두운 막 + 금테 창(리본 "마을") + 마을 전체 그림
            var mapSize = new Vector2(Mathf.Round(bounds.width * BigPx), Mathf.Round(bounds.height * BigPx));
            bigPanel = kit.Box(root, "HubBigMap", Vector2.zero, new Vector2(MenuKit.RefWidth, MenuKit.RefHeight), new Color(0.004f, 0.016f, 0.08f, 0.6f)).rectTransform;
            const float pad = 12f, top = 22f;
            var winSize = new Vector2(mapSize.x + pad * 2f, mapSize.y + pad + top);
            var winPos = new Vector2(Mathf.Round((MenuKit.RefWidth - winSize.x) / 2f), Mathf.Round((MenuKit.RefHeight - winSize.y) / 2f) - 4);
            var win = kit.Window(bigPanel, "Window", winPos, winSize, "마을");
            var mapRect = kit.Box(win, "MapBack", new Vector2(pad, pad), mapSize, Back).rectTransform;
            if (bigTex != null) bigImage = Raw(mapRect, "Map", Vector2.zero, mapSize, bigTex);
            bigMarks = kit.Rect(mapRect, "Marks", Vector2.zero, mapSize);

            // 장소 표시 (점 + 큰 지도 이름)
            var found = new List<HubSpot>(FindObjectsByType<HubSpot>());
            found.Sort((a, b) => a.SpotKind.CompareTo(b.SpotKind));
            foreach (var s in found)
                if (s.gameObject.scene == gameObject.scene) AddSpotMark(s);

            miniMe = Dot(miniMarks, "Me", 3, MenuKit.TextColor);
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

        /// <summary>장소 하나의 점(작은 지도·큰 지도)과 큰 지도 이름을 만든다.</summary>
        void AddSpotMark(HubSpot s)
        {
            var mapSize = new Vector2(Mathf.Round(bounds.width * BigPx), Mathf.Round(bounds.height * BigPx));
            var color = SpotColor(s.SpotKind);
            var mark = new SpotMark { Spot = s, Mini = Dot(miniMarks, "Spot", 3, color) };
            mark.Big = Dot(bigMarks, "Spot", 6, color);
            Vector2 at = ToBig(s.transform.position);
            mark.Big.anchoredPosition = Snap(at, 6);
            var label = kit.OutlinedLabel(bigMarks, "SpotName", Vector2.zero, new Vector2(0, 12), s.Title, TextAnchor.MiddleCenter, MenuKit.SmallSize, color);
            float lw = MenuKit.TextWidth(label);
            float lx = Mathf.Clamp(Mathf.Round(at.x - lw / 2f), 0f, mapSize.x - lw);
            label.rectTransform.sizeDelta = new Vector2(lw, 12);
            label.rectTransform.anchoredPosition = new Vector2(lx, Mathf.Round(at.y) - 16);
            spots.Add(mark);
        }

        /// <summary>지도를 만든 뒤에 나타난 장소를 더한다 (코드로 만드는 승천 오브젝트, 12/9 NK). 이미 있으면 그대로 둔다. 점이 지도에 있으면 true.</summary>
        public bool AddSpot(HubSpot s)
        {
            if (s == null || miniMarks == null || bigMarks == null) return false; // 지도가 아직 안 만들어졌다 (나중에 다시 부른다)
            foreach (var m in spots) if (m.Spot == s) return true;
            AddSpotMark(s);
            return true;
        }

        RawImage Raw(Transform parent, string name, Vector2 pos, Vector2 size, Texture tex)
        {
            var rt = kit.Rect(parent, name, pos, size);
            var raw = rt.gameObject.AddComponent<RawImage>();
            raw.texture = tex;
            raw.raycastTarget = false;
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

        Vector2 ToBig(Vector2 world) => (world - bounds.min) * BigPx;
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
                s.Mini.anchoredPosition = Snap(ToMini(s.Spot.transform.position) - origin, 3);
            }
            int used = 0;
            foreach (var p in PlayerNetwork.All)
            {
                if (p == null || IsMe(p, me)) continue;
                if (used >= miniPlayers.Count) miniPlayers.Add(Dot(miniMarks, "Ally", 3, Ally));
                var d = miniPlayers[used++];
                d.gameObject.SetActive(true);
                d.anchoredPosition = Snap(ToMini(p.transform.position) - origin, 3);
            }
            for (int i = used; i < miniPlayers.Count; i++) miniPlayers[i].gameObject.SetActive(false);
            miniMe.anchoredPosition = Snap(c - origin, 3);
            miniMe.SetAsLastSibling();
            bool blinkOn = Mathf.Repeat(Time.unscaledTime, 0.8f) < 0.55f; // 0.55초 보이고 0.25초 꺼진다. TEMP
            if (miniMe.gameObject.activeSelf != blinkOn) miniMe.gameObject.SetActive(blinkOn);
        }

        /// <summary>큰 지도: 마을 전체. 장소 점·이름은 만들 때 자리를 잡았고, 사람만 옮긴다.</summary>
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
