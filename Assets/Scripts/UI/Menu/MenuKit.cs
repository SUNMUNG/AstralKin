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
    /// </summary>
    public class MenuKit
    {
        public const int RefWidth = 640;
        public const int RefHeight = 360;
        public const int FontSize = 8;

        public static readonly Color TextColor = Hex(0xF6FDFD);
        public static readonly Color DimText = Hex(0xA094C7);
        public static readonly Color Gold = Hex(0xF0BE55);
        public static readonly Color Cyan = Hex(0x92E8FA);
        public static readonly Color Back = Hex(0x151342);
        public static readonly Color Frame = Hex(0x010407);
        public static readonly Color Fill = Hex(0x7BBDF2);
        public static readonly Color Shade = new Color(0.004f, 0.016f, 0.08f, 0.72f);

        public readonly MenuArt Art;
        public readonly Font Font;
        readonly Sprite white;

        public MenuKit()
        {
            Art = MenuArt.Load();
            Font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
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
            img.sprite = sprite;
            img.type = sprite.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
            // 그림 1픽셀 = 게임 1픽셀 (캔버스 기준 100 / 그림 PPU 32)
            img.pixelsPerUnitMultiplier = 100f / sprite.pixelsPerUnit;
            img.raycastTarget = raycast;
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

        public Text Label(Transform parent, string name, Vector2 pos, Vector2 size, string text,
            TextAnchor anchor = TextAnchor.MiddleLeft, int fontSize = FontSize, Color? color = null)
        {
            var t = Rect(parent, name, pos, size).gameObject.AddComponent<Text>();
            t.font = Font;
            t.fontSize = fontSize;
            t.color = color ?? TextColor;
            t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.text = text;
            var shadow = t.gameObject.AddComponent<Shadow>();
            shadow.effectColor = Frame;
            shadow.effectDistance = new Vector2(1, -1);
            return t;
        }

        // ---- 조작 ----

        public Button Button(Transform parent, string name, Vector2 pos, Vector2 size, string text, Action onClick)
        {
            var img = Skin(parent, name, pos, size, Art.button, Back, true);
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var colors = b.colors;
            colors.normalColor = new Color(0.82f, 0.82f, 0.92f);
            colors.highlightedColor = Color.white;
            colors.selectedColor = new Color(0.82f, 0.82f, 0.92f);
            colors.pressedColor = new Color(0.6f, 0.6f, 0.75f);
            colors.disabledColor = new Color(0.4f, 0.4f, 0.5f, 0.8f);
            b.colors = colors;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            var label = Label(img.transform, "Text", new Vector2(0, 1), size, text, TextAnchor.MiddleCenter);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(0, 1);
            label.rectTransform.offsetMax = new Vector2(0, 1);
            if (onClick != null) b.onClick.AddListener(() => onClick());
            return b;
        }

        public Toggle Toggle(Transform parent, string name, Vector2 pos, bool value, Action<bool> onChanged)
        {
            var size = Art.checkOff != null ? Art.checkOff.rect.size : new Vector2(12, 12);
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

        /// <summary>0~1 슬라이더. 높이 16.</summary>
        public Slider Slider(Transform parent, string name, Vector2 pos, float width, float value, Action<float> onChanged)
        {
            var root = Rect(parent, name, pos, new Vector2(width, 16));
            var track = Skin(root, "Track", new Vector2(0, 2), new Vector2(width, 12), Art.sliderTrack, Back, true);

            var fillArea = Rect(root, "FillArea", new Vector2(4, 5), new Vector2(width - 8, 6));
            var fill = Box(fillArea, "Fill", Vector2.zero, Vector2.zero, Fill);
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = new Vector2(0, 1);
            fill.rectTransform.sizeDelta = Vector2.zero;

            float knob = Art.sliderKnob != null ? Art.sliderKnob.rect.width : 10f;
            var slideArea = Rect(root, "HandleArea", new Vector2(knob / 2f, 0), new Vector2(width - knob, 16));
            Image handle;
            if (Art.sliderKnob != null)
            {
                handle = Picture(slideArea, "Handle", Vector2.zero, Art.sliderKnob);
            }
            else handle = Box(slideArea, "Handle", Vector2.zero, new Vector2(knob, 12), Gold);
            handle.raycastTarget = true;
            // 슬라이더는 손잡이를 위아래로 꽉 채운다(높이 16). 손잡이 그림 높이만큼만 보이게 줄인다.
            float knobH = Art.sliderKnob != null ? Art.sliderKnob.rect.height : 12f;
            handle.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            handle.rectTransform.anchorMin = new Vector2(0, 0);
            handle.rectTransform.anchorMax = new Vector2(0, 1);
            handle.rectTransform.sizeDelta = new Vector2(knob, knobH - 16f);
            handle.rectTransform.anchoredPosition = Vector2.zero;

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
            var bg = Skin(parent, name, pos, size, Art.sliderTrack, Back, true);
            var text = Label(bg.transform, "Text", new Vector2(6, 0), size - new Vector2(12, 0), "", TextAnchor.MiddleLeft);
            text.supportRichText = false;
            var field = bg.gameObject.AddComponent<InputField>();
            field.targetGraphic = bg;
            field.textComponent = text;
            field.lineType = InputField.LineType.SingleLine;
            field.navigation = new Navigation { mode = Navigation.Mode.None };
            field.text = value;
            return field;
        }

        public static Color Hex(int rgb) =>
            new Color32((byte)(rgb >> 16), (byte)(rgb >> 8 & 0xFF), (byte)(rgb & 0xFF), 255);
    }
}
