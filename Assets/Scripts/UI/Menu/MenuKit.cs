using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace AstralKin.GameUI
{
    /// <summary>
    /// 메뉴 화면(타이틀, 일시정지, 옵션)을 코드로 만드는 도우미.
    /// HUD와 같이 게임 화면(640×360) 기준 픽셀로 놓고, 화면 크기에 맞는 정수 배율로 키운다.
    /// 위치는 모두 부모의 왼쪽 아래 기준이다.
    /// 12/8: 'C 금빛 장식' 스타일. 글꼴은 HUD와 같은 갈무리(UiFont), 그림은 늘리지 않고 9-slice로 픽셀 그대로 그린다.
    /// </summary>
    public partial class MenuKit
    {
        public const int RefWidth = 640;
        public const int RefHeight = 360;
        /// <summary>본문 글자 크기 (Galmuri11). 10 이하를 주면 작은 글꼴(Galmuri9, 10px)이 된다.</summary>
        public const int FontSize = UiFont.Body;
        public const int SmallSize = UiFont.Small;

        // 공용 팔레트 (Docs/ArtStyle/astralkin_core41_palette)
        public static readonly Color TextColor = Hex(0xF6FDFD);
        public static readonly Color LabelText = Hex(0xD2E0EC);
        public static readonly Color DimText = Hex(0xA094C7);
        public static readonly Color Gold = Hex(0xF0BE55);
        public static readonly Color Yellow = Hex(0xF2D768);
        public static readonly Color Orange = Hex(0xE59936);
        public static readonly Color Cyan = Hex(0x92E8FA);
        public static readonly Color CyanDim = Hex(0x4FA5CC);
        public static readonly Color Back = Hex(0x06072C);
        public static readonly Color Frame = Hex(0x010421);
        public static readonly Color Ink = Hex(0x010421);
        public static readonly Color LineDim = Hex(0x3A3971);
        public static readonly Color LineMid = Hex(0x525994);
        public static readonly Color Fill = Hex(0x7D52B7);
        public static readonly Color FillTop = Hex(0xA08AE2);
        public static readonly Color Shade = new Color(0.004f, 0.016f, 0.13f, 0.70f);

        public readonly MenuArt Art;
        public readonly Font Font;
        readonly Sprite white;

        public MenuKit()
        {
            Art = MenuArt.Load();
            Font = UiFont.Regular;
            white = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4);
            white.name = "MenuWhite";
        }

        // ---- 판 ----

        /// <summary>오버레이 캔버스와 640×360 판(root)을 만든다.</summary>
        public static RectTransform MakeCanvas(GameObject go, int sortingOrder, out CanvasScaler scaler)
        {
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;
            canvas.sortingOrder = sortingOrder;
            scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            go.AddComponent<GraphicRaycaster>();
            var root = new GameObject("Root", typeof(RectTransform)).GetComponent<RectTransform>();
            root.SetParent(go.transform, false);
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(RefWidth, RefHeight);
            UpdateScale(scaler);
            return root;
        }

        /// <summary>Pixel Perfect Camera(Windowbox)와 같은 정수 배율로 맞춘다.</summary>
        public static void UpdateScale(CanvasScaler scaler)
        {
            int scale = Mathf.Max(1, Mathf.Min(Screen.width / RefWidth, Screen.height / RefHeight));
            if (!Mathf.Approximately(scaler.scaleFactor, scale)) scaler.scaleFactor = scale;
        }

        /// <summary>클릭을 받으려면 EventSystem이 하나 있어야 한다. 씬에 없으면 만든다.</summary>
        public static void EnsureEventSystem()
        {
            if (EventSystem.current != null || UnityEngine.Object.FindAnyObjectByType<EventSystem>() != null) return;
            // 지금 씬에 만든다. 씬이 바뀌면 같이 사라져서 다음 씬의 EventSystem과 겹치지 않는다.
            new GameObject("EventSystem (메뉴)", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }

        // ---- 기본 조각 ----

        public RectTransform Rect(Transform parent, string name, Vector2 pos, Vector2 size)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        /// <summary>부모를 꽉 채우는 판.</summary>
        public RectTransform Stretch(Transform parent, string name)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        public Image Box(Transform parent, string name, Vector2 pos, Vector2 size, Color color, bool raycast = false)
        {
            var img = Rect(parent, name, pos, size).gameObject.AddComponent<Image>();
            img.sprite = white;
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        /// <summary>그림이 있으면 9-slice로, 없으면 테두리 있는 색 상자로 그린다.</summary>
        public Image Skin(Transform parent, string name, Vector2 pos, Vector2 size, Sprite sprite, Color fallback, bool raycast = false)
        {
            if (sprite == null)
            {
                var frame = Box(parent, name, pos, size, Frame, raycast);
                Box(frame.transform, "Inside", Vector2.one, size - Vector2.one * 2, fallback);
                return frame;
            }
            var img = Rect(parent, name, pos, size).gameObject.AddComponent<Image>();
            SetSprite(img, sprite);
            img.raycastTarget = raycast;
            return img;
        }

        /// <summary>그림 1픽셀 = 게임 1픽셀로 붙인다 (캔버스 기준 100 / 그림 PPU 32). 테두리가 있으면 9-slice.</summary>
        static void SetSprite(Image img, Sprite sprite)
        {
            img.sprite = sprite;
            img.type = sprite != null && sprite.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
            if (sprite != null) img.pixelsPerUnitMultiplier = 100f / sprite.pixelsPerUnit;
        }

        /// <summary>같은 무늬를 되풀이해 깐다 (별 무늬, 점선).</summary>
        public Image Tiled(Transform parent, string name, Vector2 pos, Vector2 size, Sprite sprite, Color color)
        {
            if (sprite == null) return null;
            var img = Rect(parent, name, pos, size).gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Tiled;
            img.pixelsPerUnitMultiplier = 100f / sprite.pixelsPerUnit;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>그림을 원래 크기 그대로 놓는다.</summary>
        public Image Picture(Transform parent, string name, Vector2 pos, Sprite sprite)
        {
            var size = sprite != null ? sprite.rect.size : new Vector2(16, 16);
            var img = Rect(parent, name, pos, size).gameObject.AddComponent<Image>();
            img.sprite = sprite != null ? sprite : white;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>흰 장식 그림(별, 보석)을 가운데 기준으로 놓고 색을 입힌다.</summary>
        public Image Deco(Transform parent, string name, Vector2 center, Sprite sprite, Color color)
        {
            if (sprite == null) return Box(parent, name, center - Vector2.one, new Vector2(3, 3), color);
            var size = sprite.rect.size;
            var img = Picture(parent, name, center - new Vector2(Mathf.Floor(size.x / 2f), Mathf.Floor(size.y / 2f)), sprite);
            img.color = color;
            return img;
        }

        /// <summary>
        /// 글자. fontSize 10 이하 = 작은 글꼴(10px), 그 밖 = 본문(12px). 예전 코드의 8도 작은 글꼴이 된다.
        /// </summary>
        public Text Label(Transform parent, string name, Vector2 pos, Vector2 size, string text,
            TextAnchor anchor = TextAnchor.MiddleLeft, int fontSize = FontSize, Color? color = null, bool bold = false)
        {
            var t = Rect(parent, name, pos, size).gameObject.AddComponent<Text>();
            int px = fontSize <= SmallSize ? SmallSize : FontSize;
            t.font = UiFont.For(px, bold);
            t.fontSize = px;
            t.color = color ?? LabelText;
            t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.text = Loc.T(text); // 12/8: 영어를 골랐으면 표에 있는 글은 영어로
            var shadow = t.gameObject.AddComponent<Shadow>();
            shadow.effectColor = Frame;
            shadow.effectDistance = new Vector2(0, -1);
            return t;
        }

        /// <summary>배경 그림 위에 바로 쓰는 글자: 8방향 1px 테두리.</summary>
        public Text OutlinedLabel(Transform parent, string name, Vector2 pos, Vector2 size, string text,
            TextAnchor anchor = TextAnchor.MiddleLeft, int fontSize = FontSize, Color? color = null, bool bold = false)
        {
            var t = Label(parent, name, pos, size, text, anchor, fontSize, color, bold);
            UnityEngine.Object.Destroy(t.GetComponent<Shadow>());
            t.gameObject.AddComponent<PixelOutline>().color = Frame;
            return t;
        }

        /// <summary>글자가 실제로 차지하는 가로 폭 (픽셀).</summary>
        public static float TextWidth(Text t) => Mathf.Ceil(t.preferredWidth);

        // ---- 창 ----

        /// <summary>
        /// 금빛 창: 9-slice 테두리(보석 모서리) + 안쪽 별 무늬 + 위 가운데 리본 제목.
        /// pos는 왼쪽 아래 기준. 가운데에 놓으려면 Center()를 부른다.
        /// </summary>
        public RectTransform Window(Transform parent, string name, Vector2 pos, Vector2 size, string title)
        {
            var win = Rect(parent, name, pos, size);
            Skin(win, "Frame", Vector2.zero, size, Art.window, Back, true);
            Tiled(win, "Stars", new Vector2(7, 7), size - new Vector2(14, 14), Art.windowStars, Color.white);
            if (!string.IsNullOrEmpty(title)) WindowTitle(win, size, title);
            return win;
        }

        /// <summary>창을 부모 가운데에 놓는다 (dy만큼 위로).</summary>
        public static void Center(RectTransform win, float dy = 0f)
        {
            win.anchorMin = win.anchorMax = new Vector2(0.5f, 0.5f);
            win.pivot = new Vector2(0.5f, 0.5f);
            win.anchoredPosition = new Vector2(0, dy);
        }

        /// <summary>창 위 테두리에 걸친 리본 이름표.</summary>
        public void WindowTitle(RectTransform win, Vector2 size, string title)
        {
            var probe = Label(win, "TitleText", Vector2.zero, Vector2.zero, title, TextAnchor.MiddleCenter, FontSize, Yellow, true);
            float w = Mathf.Max(64f, TextWidth(probe) + 40f);
            const float h = 22f;
            var ribbon = Skin(win, "Ribbon", new Vector2(Mathf.Round((size.x - w) / 2f), size.y - 14f), new Vector2(w, h), Art.ribbon, Hex(0x4A2B7B));
            probe.transform.SetParent(ribbon.transform, false);
            var rt = probe.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(0, 1);
            rt.offsetMax = new Vector2(0, 1);
            Deco(ribbon.transform, "SparkL", new Vector2(11, 11), Art.sparkSmall, Gold);
            Deco(ribbon.transform, "SparkR", new Vector2(w - 12, 11), Art.sparkSmall, Gold);
        }

        /// <summary>주황 점선 (1px 높이).</summary>
        public Image DotLine(Transform parent, string name, Vector2 pos, float width) =>
            Tiled(parent, name, pos, new Vector2(width, 1), Art.dotLine, Color.white) ?? Box(parent, name, pos, new Vector2(width, 1), Orange);

        // ---- 조작 ----

        /// <summary>
        /// 금테 버튼. 마우스를 올리면 보라 판 + 하늘색 보석 + 노란 글자 (MenuButtonFx).
        /// 좌우 보석은 폭 48 이상일 때만 단다.
        /// </summary>
        public Button Button(Transform parent, string name, Vector2 pos, Vector2 size, string text, Action onClick)
        {
            var img = Skin(parent, name, pos, size, Art.button, Hex(0x151342), true);
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            if (Art.buttonHover != null)
            {
                b.transition = Selectable.Transition.SpriteSwap;
                b.spriteState = new SpriteState
                {
                    highlightedSprite = Art.buttonHover,
                    pressedSprite = Art.buttonPressed != null ? Art.buttonPressed : Art.buttonHover,
                    // 누른 뒤에도 '고른 상태'로 남지 않게 selected는 보통 그림
                    selectedSprite = null,
                    disabledSprite = Art.buttonDisabled,
                };
            }
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            var label = Label(img.transform, "Text", Vector2.zero, size, text, TextAnchor.MiddleCenter);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(0, 1);
            label.rectTransform.offsetMax = new Vector2(0, 1);
            Image gemL = null, gemR = null;
            if (size.x >= 48 && Art.gem != null)
            {
                float cy = Mathf.Floor(size.y / 2f);
                gemL = Deco(img.transform, "GemL", new Vector2(7, cy), Art.gem, Orange);
                gemR = Deco(img.transform, "GemR", new Vector2(size.x - 8, cy), Art.gem, Orange);
            }
            var fx = img.gameObject.AddComponent<MenuButtonFx>();
            fx.Setup(b, label, gemL, gemR, Art.button, Art.buttonHover);
            if (onClick != null) b.onClick.AddListener(() => onClick());
            return b;
        }

        /// <summary>창 안 탭 버튼. SetTab으로 고른 탭을 금색 판으로 바꾼다.</summary>
        public Button Tab(Transform parent, string name, Vector2 pos, Vector2 size, string text, Action onClick)
        {
            var img = Skin(parent, name, pos, size, Art.tab, Hex(0x151342), true);
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var colors = b.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f);
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
            b.colors = colors;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            var label = Label(img.transform, "Text", Vector2.zero, size, text, TextAnchor.MiddleCenter);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = Vector2.zero;
            label.rectTransform.offsetMax = Vector2.zero;
            if (onClick != null) b.onClick.AddListener(() => onClick());
            return b;
        }

        public void SetTab(Button tab, bool on)
        {
            var img = (Image)tab.targetGraphic;
            SetSprite(img, on ? (Art.tabOn != null ? Art.tabOn : Art.tab) : Art.tab);
            var t = tab.GetComponentInChildren<Text>();
            if (t == null) return;
            t.font = UiFont.For(FontSize, on);
            t.color = on ? Ink : DimText;
            var shadow = t.GetComponent<Shadow>();
            if (shadow != null) shadow.enabled = !on;
        }

        /// <summary>고르기 줄의 ◀ ▶ 화살표 버튼 (그림 7×11, 누르는 칸 15×15).</summary>
        public Button Arrow(Transform parent, string name, Vector2 pos, bool right, Action onClick)
        {
            var hit = Box(parent, name, pos, new Vector2(15, 15), Color.clear, true);
            var sprite = right ? Art.arrowRight : Art.arrowLeft;
            Graphic graphic;
            if (sprite != null) graphic = Picture(hit.transform, "Arrow", new Vector2(4, 2), sprite);
            else graphic = Label(hit.transform, "Arrow", Vector2.zero, new Vector2(15, 15), right ? ">" : "<", TextAnchor.MiddleCenter, FontSize, Gold);
            var b = hit.gameObject.AddComponent<Button>();
            b.targetGraphic = graphic;
            var colors = b.colors;
            colors.normalColor = new Color(0.85f, 0.85f, 0.85f);
            colors.highlightedColor = Color.white;
            colors.selectedColor = new Color(0.85f, 0.85f, 0.85f);
            colors.pressedColor = new Color(0.65f, 0.65f, 0.65f);
            colors.disabledColor = new Color(0.4f, 0.4f, 0.5f, 0.5f);
            b.colors = colors;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            if (onClick != null) b.onClick.AddListener(() => onClick());
            return b;
        }

        public Toggle Toggle(Transform parent, string name, Vector2 pos, bool value, Action<bool> onChanged)
        {
            var size = Art.checkOff != null ? Art.checkOff.rect.size : new Vector2(11, 11);
            var bg = Art.checkOff != null ? Picture(parent, name, pos, Art.checkOff) : Skin(parent, name, pos, size, null, Back);
            bg.raycastTarget = true;
            Image on;
            if (Art.checkOn != null) on = Picture(bg.transform, "On", Vector2.zero, Art.checkOn);
            else on = Box(bg.transform, "On", new Vector2(3, 3), size - Vector2.one * 6, Cyan);
            var t = bg.gameObject.AddComponent<Toggle>();
            t.targetGraphic = bg;
            t.graphic = on;
            t.navigation = new Navigation { mode = Navigation.Mode.None };
            t.isOn = value;
            t.onValueChanged.AddListener(v => onChanged?.Invoke(v));
            return t;
        }

        /// <summary>0~1 슬라이더. 높이 16 (홈 7px + 마름모 손잡이 9px).</summary>
        public Slider Slider(Transform parent, string name, Vector2 pos, float width, float value, Action<float> onChanged)
        {
            var root = Rect(parent, name, pos, new Vector2(width, 16));
            var track = Skin(root, "Track", new Vector2(0, 4), new Vector2(width, 7), Art.sliderTrack, Back, true);

            var fillArea = Rect(root, "FillArea", new Vector2(2, 6), new Vector2(width - 4, 3));
            var fill = Box(fillArea, "Fill", Vector2.zero, Vector2.zero, Fill);
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = new Vector2(0, 1);
            fill.rectTransform.sizeDelta = Vector2.zero;
            var top = Box(fill.transform, "Top", Vector2.zero, Vector2.zero, FillTop);
            top.rectTransform.anchorMin = new Vector2(0, 1);
            top.rectTransform.anchorMax = Vector2.one;
            top.rectTransform.pivot = new Vector2(0, 1);
            top.rectTransform.sizeDelta = new Vector2(0, 1);
            top.rectTransform.anchoredPosition = Vector2.zero;

            float knob = Art.sliderKnob != null ? Art.sliderKnob.rect.width : 9f;
            var slideArea = Rect(root, "HandleArea", new Vector2(2, 0), new Vector2(width - 4, 16));
            Image handle;
            if (Art.sliderKnob != null) handle = Picture(slideArea, "Handle", Vector2.zero, Art.sliderKnob);
            else handle = Box(slideArea, "Handle", Vector2.zero, new Vector2(knob, 9), Gold);
            handle.raycastTarget = true;
            // 슬라이더는 손잡이를 위아래로 꽉 채운다(높이 16). 손잡이 그림 높이만큼만 보이게 줄인다.
            float knobH = Art.sliderKnob != null ? Art.sliderKnob.rect.height : 9f;
            handle.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            handle.rectTransform.anchorMin = new Vector2(0, 0);
            handle.rectTransform.anchorMax = new Vector2(0, 1);
            handle.rectTransform.sizeDelta = new Vector2(knob, knobH - 16f);
            handle.rectTransform.anchoredPosition = new Vector2(0, 0);

            var s = root.gameObject.AddComponent<Slider>();
            s.fillRect = fill.rectTransform;
            s.handleRect = handle.rectTransform;
            s.targetGraphic = handle;
            s.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            s.minValue = 0f;
            s.maxValue = 1f;
            s.navigation = new Navigation { mode = Navigation.Mode.None };
            s.SetValueWithoutNotify(value);
            s.onValueChanged.AddListener(v => onChanged?.Invoke(v));
            track.raycastTarget = true;
            return s;
        }

        /// <summary>한 줄 글 입력 칸 (IP 주소 같은 것).</summary>
        public InputField Input(Transform parent, string name, Vector2 pos, Vector2 size, string value)
        {
            var bg = Skin(parent, name, pos, size, Art.field != null ? Art.field : Art.sliderTrack, Back, true);
            var text = Label(bg.transform, "Text", new Vector2(6, 0), size - new Vector2(12, 0), "", TextAnchor.MiddleLeft, FontSize, TextColor);
            text.supportRichText = false;
            var field = bg.gameObject.AddComponent<InputField>();
            field.targetGraphic = bg;
            field.textComponent = text;
            field.lineType = InputField.LineType.SingleLine;
            field.caretColor = Cyan;
            field.selectionColor = new Color(0.31f, 0.65f, 0.8f, 0.5f);
            field.navigation = new Navigation { mode = Navigation.Mode.None };
            field.text = value;
            return field;
        }

        public static Color Hex(int rgb) =>
            new Color32((byte)(rgb >> 16), (byte)(rgb >> 8 & 0xFF), (byte)(rgb & 0xFF), 255);
    }
}
