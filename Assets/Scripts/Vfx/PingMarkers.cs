using System.Collections.Generic;
using AstralKin.GameUI;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace AstralKin.Vfx
{
    /// <summary>
    /// 핑: 마우스 휠 클릭(키 바꾸기 '핑 찍기')으로 마우스가 가리키는 땅에 표시를 찍어 동료에게 알린다.
    /// 찍은 사람의 자리 색(P1~P4)으로 칠하고, 모든 PC에서 같은 자리에 보인다 (보내기는 PlayerNetwork.PingRpc).
    /// 12/10 NK: 누가 찍었는지 알 수 있게 했다.
    ///  - 그림을 곱하기로 물들이지 않고, 밝기에 따라 자리 색 단계로 다시 칠한다 (푸른 빛줄기·별 가운데도 자리 색이 된다. 남색 테두리는 그대로).
    ///  - 별 위에 찍은 사람 이름(스팀 이름, 없으면 P1~P4)을 자리 색 글씨로 띄운다. 동료 이름표·카드도 같은 이름과 색을 쓴다 (Hud).
    /// 옵션 '다른 사람 이펙트'를 꺼도 핑은 보인다 (소통용이라서).
    /// 그림: Assets/Art/Effects/Ping/Resources/PingFx/ (PixelLab, TEMP). 그림이 없으면 코드로 그린 별과 고리로 대신한다.
    /// </summary>
    public static class PingMarkers
    {
        /// <summary>TEMP(미정이라 임시값): 핑이 떠 있는 시간 (초).</summary>
        public const float Lifetime_TEMP = 3f;
        /// <summary>TEMP(미정이라 임시값): 한 사람이 동시에 띄울 수 있는 핑 수. 넘으면 가장 오래된 것부터 지운다.</summary>
        public const int MaxPerPlayer_TEMP = 3;
        /// <summary>TEMP(미정이라 임시값): 핑을 다시 찍을 수 있을 때까지의 시간 (초). 도배를 막는다.</summary>
        public const float Cooldown_TEMP = 0.4f;

        const float PPU = 32f;
        const int Cell = 64;
        // 캐릭터·이펙트(5000)보다 위에 그린다.
        const int SortingOrder = 5200;

        static readonly Dictionary<int, List<PingMarker>> active = new Dictionary<int, List<PingMarker>>();
        static float nextLocalPing;
        static Sprite[] appearFrames, loopFrames;
        static bool loaded;

        /// <summary>내가 지금 핑을 찍을 수 있는지 (다시 찍기 대기 시간). 찍을 수 있으면 대기 시간을 새로 건다.</summary>
        public static bool TryConsumeLocalCooldown()
        {
            if (Time.unscaledTime < nextLocalPing) return false;
            nextLocalPing = Time.unscaledTime + Cooldown_TEMP;
            return true;
        }

        /// <summary>position(월드)에 slot번 플레이어의 핑을 띄운다. label은 별 위에 띄울 찍은 사람 이름 (비면 글씨 없음).</summary>
        public static void Show(Vector2 position, int slot, Color color, string label)
        {
            if (!active.TryGetValue(slot, out var list))
            {
                list = new List<PingMarker>();
                active[slot] = list;
            }
            list.RemoveAll(m => m == null);
            while (list.Count >= MaxPerPlayer_TEMP)
            {
                if (list[0] != null) Object.Destroy(list[0].gameObject);
                list.RemoveAt(0);
            }
            Load();
            var set = FramesFor(color);
            list.Add(PingMarker.Create(position, color, set.Appear, set.Loop, set.Recolored, label, SortingOrder));
            AstralKin.Sound.Sfx.Play("ping");
        }

        static void Load()
        {
            if (loaded) return;
            loaded = true;
            // PixelLab 이펙트 도구로 뽑은 시트 (64x64 칸, 왼쪽 위부터 가로로 줄줄이). 나타나기 그림은 없어도 된다.
            appearFrames = Slice("ping_appear", 9);
            loopFrames = Slice("ping_loop", 12);
            if (loopFrames == null)
            {
                Debug.LogWarning("[PingMarkers] 핑 그림을 못 찾았습니다: PingFx/ping_loop (임시 도형으로 대신합니다)");
                appearFrames = null;
            }
        }

        /// <summary>64x64 칸 시트를 칸마다 자른다. 기준점은 칸 위에서 48px (= 아래에서 1/4, 땅에 닿는 자리).</summary>
        static Sprite[] Slice(string file, int count)
        {
            var tex = Resources.Load<Texture2D>("PingFx/" + file);
            if (tex == null) return null;
            tex.filterMode = FilterMode.Point;
            int cols = Mathf.Max(1, tex.width / Cell);
            var frames = new Sprite[count];
            for (int i = 0; i < count; i++)
            {
                var rect = new Rect(i % cols * Cell, tex.height - (i / cols + 1) * Cell, Cell, Cell);
                frames[i] = Sprite.Create(tex, rect, new Vector2(0.5f, 0.25f), PPU, 0, SpriteMeshType.FullRect);
                frames[i].name = file + "_" + i;
            }
            return frames;
        }

        // ---- 자리 색으로 다시 칠한 그림 ----

        struct FrameSet
        {
            public Sprite[] Appear, Loop;
            /// <summary>true면 그림이 이미 자리 색이라 SpriteRenderer는 흰색(투명도만)으로 그린다.</summary>
            public bool Recolored;
        }

        static readonly Dictionary<int, FrameSet> recolored = new Dictionary<int, FrameSet>();
        static readonly Color32 Ink = new Color32(1, 4, 33, 255);

        static FrameSet FramesFor(Color color)
        {
            var plain = new FrameSet { Appear = appearFrames, Loop = loopFrames, Recolored = false };
            if (loopFrames == null) return plain;
            Color32 key = color;
            int id = (key.r << 16) | (key.g << 8) | key.b;
            if (recolored.TryGetValue(id, out var set) && set.Loop != null && set.Loop[0] != null && set.Loop[0].texture != null) return set;
            set = new FrameSet
            {
                Appear = Recolor(appearFrames, key),
                Loop = Recolor(loopFrames, key),
                Recolored = true,
            };
            // 픽셀을 못 읽으면 예전처럼 곱하기로 물들인다
            if (set.Loop == null || (appearFrames != null && set.Appear == null)) return plain;
            recolored[id] = set;
            return set;
        }

        /// <summary>
        /// 시트를 자리 색으로 다시 칠한 복사본을 만들어 같은 칸으로 자른다.
        /// 남색 테두리(아주 어두운 점)는 그대로, 나머지는 밝기에 따라 자리 색의 어두운 단계 / 자리 색 / 밝은 단계로 바꾼다.
        /// 원본은 Read/Write가 꺼져 있어 화면 버퍼로 한 번 그려서 읽는다 (ContactShadow와 같은 방법).
        /// </summary>
        static Sprite[] Recolor(Sprite[] src, Color32 slot)
        {
            if (src == null || src.Length == 0 || src[0] == null) return null;
            var tex = src[0].texture;
            var px = ReadAll(tex);
            if (px == null) return null;
            Color s = slot;
            Color ink = Ink;
            // 어두운 → 밝은 단계 (팔레트 테두리 남색과 섞어 어둡게, 흰색과 섞어 밝게)
            Color32[] ramp =
            {
                Color.Lerp(ink, s, 0.45f),
                Color.Lerp(ink, s, 0.7f),
                s,
                Color.Lerp(s, Color.white, 0.55f),
            };
            for (int i = 0; i < px.Length; i++)
            {
                var c = px[i];
                if (c.a == 0) continue;
                float l = (0.299f * c.r + 0.587f * c.g + 0.114f * c.b) / 255f;
                if (l < 0.18f) continue; // 테두리
                // 지금 그림의 점: 어두운 보라 → [0], 보라 → [1], 하늘빛 줄기 → 자리 색, 푸른 흰빛(별 가운데) → 밝은 단계,
                // 가장 흰 점(퍼지는 고리, 가장 많다) → 자리 색. 고리가 자리 색이어야 멀리서도 누구 것인지 보인다.
                Color32 o = l < 0.4f ? ramp[0] : l < 0.62f ? ramp[1] : l < 0.85f ? ramp[2] : l < 0.95f ? ramp[3] : ramp[2];
                o.a = c.a;
                px[i] = o;
            }
            var copy = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = tex.name + "_slot",
                hideFlags = HideFlags.HideAndDontSave,
            };
            copy.SetPixels32(px);
            copy.Apply(false, false);
            var frames = new Sprite[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                frames[i] = Sprite.Create(copy, src[i].rect, new Vector2(0.5f, 0.25f), PPU, 0, SpriteMeshType.FullRect);
                frames[i].name = src[i].name + "_slot";
            }
            return frames;
        }

        static Color32[] ReadAll(Texture2D tex)
        {
            if (tex == null) return null;
            try
            {
                if (tex.isReadable) return tex.GetPixels32();
                var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
                var prev = RenderTexture.active;
                Graphics.Blit(tex, rt);
                RenderTexture.active = rt;
                var copy = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0, false);
                copy.Apply(false);
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                var px = copy.GetPixels32();
                Object.Destroy(copy);
                return px;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[PingMarkers] 핑 그림 픽셀을 못 읽어 곱하기 색으로 칠합니다: {e.Message}");
                return null;
            }
        }

        // ---- 찍은 사람 이름 글씨 ----

        static RectTransform labelRoot;
        static CanvasScaler labelScaler;
        static PixelPerfectCamera pixelCamera;
        const int RefWidth = 640, RefHeight = 360;

        /// <summary>
        /// 이름 글씨를 올릴 화면 판. HUD처럼 게임 해상도(640×360) 픽셀 기준으로 두고 Pixel Perfect Camera와 같은 정수 배율로 키운다.
        /// HUD(100)보다 뒤에 그린다.
        /// </summary>
        internal static RectTransform LabelRoot()
        {
            if (labelRoot != null) return labelRoot;
            var go = new GameObject("PingLabels");
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;
            canvas.sortingOrder = 90;
            labelScaler = go.AddComponent<CanvasScaler>();
            labelScaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            var root = new GameObject("Root", typeof(RectTransform)).GetComponent<RectTransform>();
            root.SetParent(go.transform, false);
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(RefWidth, RefHeight);
            labelRoot = root;
            return root;
        }

        /// <summary>화면 배율을 Pixel Perfect Camera에 맞춘다 (글씨가 번지지 않게).</summary>
        internal static void SyncLabelScale()
        {
            if (labelScaler == null) return;
            if (pixelCamera == null) pixelCamera = Object.FindAnyObjectByType<PixelPerfectCamera>();
            float scale = AstralKin.Rooms.ScreenFit.UiScale; // 12/12: ê²ì íë©´ê³¼ ê°ì ë°°ì¨ (ì ì²´ íë©´ì ê½ ì±ì°ë©´ ì ìê° ìë ì ìë¤)
            if (!Mathf.Approximately(labelScaler.scaleFactor, scale)) labelScaler.scaleFactor = scale;
        }

        internal static Text NewLabel(string text, Color color)
        {
            var root = LabelRoot();
            var rt = new GameObject("PingLabel", typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(root, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(80, 12);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = UiFont.SmallFont;
            t.fontSize = UiFont.Small;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.text = text;
            t.color = color;
            rt.gameObject.AddComponent<PixelOutline>().color = Ink;
            return t;
        }
    }

    /// <summary>핑 하나. 나타나기 그림을 한 번 재생한 뒤 떠 있기 그림을 반복하고, 끝에서 흐려지며 사라진다.</summary>
    public class PingMarker : MonoBehaviour
    {
        const float AppearFps = 18f;
        const float LoopFps = 12f;
        const float FadeTime = 0.4f;

        /// <summary>이름 글씨의 아랫변: 핑 기준점(땅)에서 이만큼 위 (픽셀). 그림의 별 꼭대기 바로 위.</summary>
        const float LabelHeightPx = 35f;
        const float LabelHeightFallbackPx = 30f;

        Sprite[] appear, loop;
        SpriteRenderer sr;
        Color color;
        bool recolored;
        float time;
        Text label;
        // 그림이 없을 때 쓰는 임시 도형
        SpriteRenderer ring;
        Transform starT;

        public static PingMarker Create(Vector2 position, Color color, Sprite[] appear, Sprite[] loop, bool recolored, string label, int sortingOrder)
        {
            var go = new GameObject("Ping");
            go.transform.position = new Vector3(Mathf.Round(position.x * 32f) / 32f, Mathf.Round(position.y * 32f) / 32f, 0f);
            var m = go.AddComponent<PingMarker>();
            m.color = color;
            m.appear = appear;
            m.loop = loop;
            m.recolored = recolored;
            if (!string.IsNullOrEmpty(label)) m.label = PingMarkers.NewLabel(label, color);
            m.sr = go.AddComponent<SpriteRenderer>();
            m.sr.sortingOrder = sortingOrder;
            if (loop == null) m.BuildFallback(sortingOrder);
            m.Apply();
            return m;
        }

        void BuildFallback(int sortingOrder)
        {
            // 코드로 그린 임시 표시: 바닥에서 퍼지는 고리 + 위아래로 떠 있는 별
            sr.sprite = null;
            var ringGo = new GameObject("Ring_TEMP");
            ringGo.transform.SetParent(transform, false);
            ring = ringGo.AddComponent<SpriteRenderer>();
            ring.sprite = AstralKin.Combat.ProceduralSprites.Circle(32);
            ring.sortingOrder = sortingOrder;
            var starGo = new GameObject("Star_TEMP");
            starGo.transform.SetParent(transform, false);
            starT = starGo.transform;
            var star = starGo.AddComponent<SpriteRenderer>();
            star.sprite = AstralKin.Combat.ProceduralSprites.Star(16);
            star.sortingOrder = sortingOrder + 1;
            star.color = color;
        }

        void Update()
        {
            time += Time.deltaTime;
            if (time >= PingMarkers.Lifetime_TEMP)
            {
                Destroy(gameObject);
                return;
            }
            Apply();
        }

        void LateUpdate()
        {
            // 카메라가 움직인 뒤에 글씨 자리를 맞춘다
            PlaceLabel();
        }

        void OnDestroy()
        {
            if (label != null) Destroy(label.gameObject);
        }

        /// <summary>이름 글씨를 핑 별 위 화면 자리에 둔다. 화면 밖이면 숨긴다.</summary>
        void PlaceLabel()
        {
            if (label == null) return;
            var cam = Camera.main;
            if (cam == null) { label.enabled = false; return; }
            PingMarkers.SyncLabelScale();
            float up = (loop != null ? LabelHeightPx : LabelHeightFallbackPx) / 32f;
            var screen = cam.WorldToScreenPoint(transform.position + new Vector3(0f, up, 0f));
            bool visible = screen.z >= 0f && cam.pixelRect.Contains(screen);
            label.enabled = visible;
            if (!visible) return;
            var parent = (RectTransform)label.rectTransform.parent;
            var canvas = label.canvas;
            var uiCam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, uiCam, out var local);
            label.rectTransform.anchoredPosition = new Vector2(Mathf.Round(local.x), Mathf.Round(local.y));
        }

        void Apply()
        {
            float alpha = Mathf.Clamp01((PingMarkers.Lifetime_TEMP - time) / FadeTime);
            var c = color;
            c.a *= alpha;
            if (label != null) label.color = c;

            if (loop == null)
            {
                // 임시 도형: 고리는 0.8초마다 퍼지고, 별은 위아래로 흔들린다
                float t = time % 0.8f / 0.8f;
                ring.transform.localScale = new Vector3(0.6f + t * 1.2f, (0.6f + t * 1.2f) * 0.5f, 1f);
                var rc = color;
                rc.a = alpha * (1f - t);
                ring.color = rc;
                starT.localPosition = new Vector3(0f, 0.6f + Mathf.Sin(time * 6f) * 0.08f, 0f);
                starT.GetComponent<SpriteRenderer>().color = c;
                return;
            }

            // 자리 색으로 다시 칠한 그림이면 색은 그대로, 투명도만 바꾼다
            sr.color = recolored ? new Color(1f, 1f, 1f, alpha) : c;
            int appearCount = appear != null ? appear.Length : 0;
            int frame = Mathf.FloorToInt(time * AppearFps);
            if (frame < appearCount) sr.sprite = appear[frame];
            else
            {
                float loopTime = time - appearCount / AppearFps;
                sr.sprite = loop[Mathf.FloorToInt(loopTime * LoopFps) % loop.Length];
            }
        }
    }
}
