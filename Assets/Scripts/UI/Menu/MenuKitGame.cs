using AstralKin.Inventory;
using UnityEngine;
using UnityEngine.UI;

namespace AstralKin.GameUI
{
    /// <summary>
    /// 게임 안 화면(상점, 고르기 카드, 인벤토리, HUD, 지도, 결과)이 같이 쓰는 금빛 장식 조각 (12/8 SH, 메뉴와 같은 그림·같은 글씨 규칙).
    /// 글씨는 12px(본문)과 10px(작은 글) 두 가지뿐. 글자 색은 DimText(연보라)보다 어둡게 쓰지 않는다.
    /// </summary>
    public partial class MenuKit
    {
        public enum SlotState { Normal, On, Empty, Gate }

        public static readonly string[] GradeNames = { "일반", "희귀", "전설", "신화" };
        /// <summary>등급 색: 일반 은회색, 희귀 파랑, 전설 금, 신화 보라.</summary>
        public static readonly Color[] GradeColors = { Hex(0xC0C1DB), Hex(0x6FA0E3), Hex(0xF0BE55), Hex(0xC683ED) };
        /// <summary>시너지 색 (ItemTag 순서: 없음, 별, 달, 오로라, 성운, 태양, 공허).</summary>
        public static readonly Color[] TagColors = { Hex(0xD2E0EC), Hex(0xF2D768), Hex(0xC0C1DB), Hex(0x92E8FA), Hex(0xA08AE2), Hex(0xED967D), Hex(0x9787C0) };
        public static readonly Color Warn = Hex(0xE07E6C);
        public static readonly Color Coral = Hex(0xE07E6C);
        public static readonly Color HealthFill = Hex(0xC9695B);
        public static readonly Color HealthTop = Hex(0xE07E6C);
        public static readonly Color HealthBack = Hex(0x3E0E27);
        public static readonly Color DustFill = Hex(0x7BBDF2);
        public static readonly Color DustTop = Hex(0x92CBF6);
        public static readonly Color Navy = Hex(0x151342);
        public static readonly Color Violet = Hex(0x4A2B7B);
        public static readonly Color VioletLine = Hex(0x60469A);

        public static Color GradeColor(ItemData it) => it == null ? GradeColors[0] : GradeColors[Mathf.Clamp((int)it.grade, 0, 3)];
        public static string GradeName(ItemData it) => it == null ? "" : GradeNames[Mathf.Clamp((int)it.grade, 0, 3)];
        public static Color TagColor(ItemData it) => it == null ? TagColors[0] : TagColors[Mathf.Clamp((int)it.tag, 0, TagColors.Length - 1)];

        /// <summary>아이템·빈 칸. 9-slice 칸 그림 + (있으면) 아이콘 + 아래 등급 색 한 줄.</summary>
        public Image Slot(Transform parent, string name, Vector2 pos, Vector2 size, SlotState state, bool raycast = false)
        {
            var img = Skin(parent, name, pos, size, SlotSprite(state), Back, raycast);
            return img;
        }

        public void SetSlot(Image img, SlotState state)
        {
            var sprite = SlotSprite(state);
            if (sprite != null) SetSprite(img, sprite);
        }

        Sprite SlotSprite(SlotState state)
        {
            switch (state)
            {
                case SlotState.On: return Art.slotOn != null ? Art.slotOn : Art.slot;
                case SlotState.Empty: return Art.slotEmpty != null ? Art.slotEmpty : Art.slot;
                case SlotState.Gate: return Art.slotGate != null ? Art.slotGate : Art.slot;
                default: return Art.slot;
            }
        }

        /// <summary>칸 안에 아이콘(가운데, 원래 크기 이하로)과 등급 한 줄을 넣는다.</summary>
        public Image SlotIcon(Image slot, Sprite icon, int iconSize, ItemData gradeOf = null)
        {
            var size = slot.rectTransform.sizeDelta;
            Image ic = null;
            if (icon != null)
            {
                ic = Box(slot.transform, "Icon", new Vector2(Mathf.Floor((size.x - iconSize) / 2f), Mathf.Floor((size.y - iconSize) / 2f)), new Vector2(iconSize, iconSize), Color.white);
                ic.sprite = icon;
                ic.preserveAspect = true;
            }
            if (gradeOf != null) Box(slot.transform, "Grade", new Vector2(2, 2), new Vector2(size.x - 4, 1), GradeColor(gradeOf));
            return ic;
        }

        /// <summary>HUD·이름판 같은 작은 금테 판.</summary>
        public Image Plate(Transform parent, string name, Vector2 pos, Vector2 size, bool gems = true, bool raycast = false) =>
            Skin(parent, name, pos, size, gems ? Art.plate : (Art.platePlain != null ? Art.platePlain : Art.plate), Back, raycast);

        /// <summary>알림·툴팁·문 표시용 깎은 모서리 판.</summary>
        public Image Toast(Transform parent, string name, Vector2 pos, Vector2 size, bool raycast = false) =>
            Skin(parent, name, pos, size, Art.toast != null ? Art.toast : Art.button, Navy, raycast);

        /// <summary>키 모양 (13×12) + 10px 글자.</summary>
        public Image Key(Transform parent, string name, Vector2 pos, string key)
        {
            var img = Skin(parent, name, pos, new Vector2(13, 12), Art.key, Orange);
            var t = Label(img.transform, "Key", new Vector2(0, 1), new Vector2(13, 11), key, TextAnchor.MiddleCenter, SmallSize, Ink);
            Object.Destroy(t.GetComponent<Shadow>());
            return img;
        }

        /// <summary>
        /// Key로 만든 금빛 키의 글자를 바꾸고 글자에 맞게 폭을 넓힌다 (12/9 조작 키 바꾸기: "Spc"처럼 긴 키). 바뀐 폭을 돌려준다.
        /// </summary>
        public static float SetKeyText(Image key, string text)
        {
            if (key == null) return 13f;
            var t = key.transform.Find("Key")?.GetComponent<Text>();
            if (t == null) return key.rectTransform.sizeDelta.x;
            t.text = text;
            float w = Mathf.Max(13f, TextWidth(t) + 6f);
            key.rectTransform.sizeDelta = new Vector2(w, key.rectTransform.sizeDelta.y);
            t.rectTransform.sizeDelta = new Vector2(w, t.rectTransform.sizeDelta.y);
            return w;
        }

        /// <summary>칸 왼쪽 위에 붙는 작은 키 글자 (1~4, Q·E·R). 10px 금색 + 테두리.</summary>
        public Text CornerKey(Transform parent, string key) =>
            OutlinedLabel(parent, "KeyText", new Vector2(2, 0), new Vector2(12, 12), key, TextAnchor.UpperLeft, SmallSize, Gold);

        /// <summary>등급 칩 (등급 색 바탕 + 검은 글자). 너비를 돌려준다.</summary>
        public float GradeChip(Transform parent, Vector2 pos, ItemData it)
        {
            var probe = Label(parent, "GradeText", pos + new Vector2(3, 0), new Vector2(0, 11), GradeName(it), TextAnchor.MiddleLeft, SmallSize, Ink);
            float w = TextWidth(probe) + 6;
            var bg = Box(parent, "Grade", pos, new Vector2(w, 11), GradeColor(it));
            bg.transform.SetSiblingIndex(probe.transform.GetSiblingIndex());
            Object.Destroy(probe.GetComponent<Shadow>());
            return w;
        }

        /// <summary>시너지 칩 (시너지 색 1px 테 + 같은 색 글자). 너비를 돌려준다.</summary>
        public float TagChip(Transform parent, Vector2 pos, string label, Color color)
        {
            if (string.IsNullOrEmpty(label)) return 0f;
            var t = Label(parent, "TagText", pos + new Vector2(3, 0), new Vector2(0, 11), label, TextAnchor.MiddleLeft, SmallSize, color);
            float w = TextWidth(t) + 6;
            Box(parent, "TagT", pos + new Vector2(0, 10), new Vector2(w, 1), color);
            Box(parent, "TagB", pos, new Vector2(w, 1), color);
            Box(parent, "TagL", pos, new Vector2(1, 11), color);
            Box(parent, "TagR", pos + new Vector2(w - 1, 0), new Vector2(1, 11), color);
            return w;
        }

        /// <summary>창 밖에 따로 놓는 리본 제목 (가운데 x, 아래 y 기준).</summary>
        public Image Ribbon(Transform parent, string name, float centerX, float y, string text, bool small = false, Color? color = null)
        {
            var probe = Label(parent, name + "Text", Vector2.zero, Vector2.zero, text, TextAnchor.MiddleCenter, small ? SmallSize : FontSize, color ?? Yellow, !small);
            float w = Mathf.Max(64f, TextWidth(probe) + (small ? 30f : 40f));
            const float h = 22f;
            var ribbon = Skin(parent, name, new Vector2(Mathf.Round(centerX - w / 2f), y), new Vector2(w, h), Art.ribbon, Violet);
            probe.transform.SetParent(ribbon.transform, false);
            var rt = probe.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(0, 1);
            rt.offsetMax = new Vector2(0, 1);
            Deco(ribbon.transform, "SparkL", new Vector2(11, 11), Art.sparkSmall, Gold);
            Deco(ribbon.transform, "SparkR", new Vector2(w - 12, 11), Art.sparkSmall, Gold);
            return ribbon;
        }

        /// <summary>체력·별가루 막대: 잉크 테 + 바탕 + 채움(+ 위 1px 밝은 줄). 채움 Image를 돌려준다 (fillAmount로 조절).</summary>
        public Image Bar(Transform parent, string name, Vector2 pos, Vector2 size, Color fill, Color top, Color back)
        {
            var frame = Box(parent, name, pos, size, Ink);
            Box(frame.transform, "Back", Vector2.one, size - Vector2.one * 2, back);
            var f = Box(frame.transform, "Fill", Vector2.one, size - Vector2.one * 2, fill);
            f.type = Image.Type.Filled;
            f.fillMethod = Image.FillMethod.Horizontal;
            f.fillOrigin = 0;
            var t = Box(f.transform, "Top", new Vector2(0, size.y - 3), new Vector2(size.x - 2, 1), top);
            t.type = Image.Type.Filled;
            t.fillMethod = Image.FillMethod.Horizontal;
            return f;
        }

        public static void SetBar(Image fill, float value01)
        {
            value01 = Mathf.Clamp01(value01);
            fill.fillAmount = value01;
            if (fill.transform.childCount > 0)
            {
                var top = fill.transform.GetChild(0).GetComponent<Image>();
                if (top != null) top.fillAmount = value01;
            }
        }

        /// <summary>
        /// 재화 판 (12/8 SH): 금테 작은 판 안에 16px 아이콘 + 숫자. HUD·상점·별빛 나무가 같은 모양을 쓴다.
        /// Set으로 숫자를 바꾸면 글 길이에 맞춰 판 폭이 바뀐다 (오른쪽 맞춤이면 오른쪽 끝을 지킨다).
        /// </summary>
        public class Chip
        {
            public Image Back;
            public Text Value;
            public float AnchorX;
            public bool RightAligned;
            public float TextX;

            public void Set(string text)
            {
                if (Value.text == text) return;
                Value.text = text;
                float w = TextX + Mathf.Ceil(Value.preferredWidth) + 7f;
                var rt = Back.rectTransform;
                rt.sizeDelta = new Vector2(w, ChipHeight);
                rt.anchoredPosition = new Vector2(RightAligned ? AnchorX - w : AnchorX, rt.anchoredPosition.y);
            }

            /// <summary>기준 x(오른쪽 맞춤이면 오른쪽 끝)를 옮긴다. 세로 자리는 그대로 둔다 (12/10 마을 미니맵이 커져서 재화 판을 옆으로 비킨다).</summary>
            public void MoveAnchorX(float x)
            {
                if (Mathf.Approximately(AnchorX, x)) return;
                AnchorX = x;
                var rt = Back.rectTransform;
                rt.anchoredPosition = new Vector2(RightAligned ? AnchorX - rt.sizeDelta.x : AnchorX, rt.anchoredPosition.y);
            }
        }

        public const float ChipHeight = 20f;

        /// <summary>재화 판을 만든다. x는 오른쪽 맞춤이면 오른쪽 끝, 아니면 왼쪽 끝. y는 아래쪽.</summary>
        public Chip CurrencyChip(Transform parent, string name, float x, float y, bool rightAligned, Sprite icon, Color color)
        {
            var back = Skin(parent, name, new Vector2(x, y), new Vector2(40, ChipHeight), Art.platePlain, Navy);
            float textX = 7f;
            if (icon != null)
            {
                Picture(back.transform, "Icon", new Vector2(4, 2), icon);
                textX = 23f;
            }
            var value = Label(back.transform, "Value", new Vector2(textX, 4), new Vector2(0, 12), "", TextAnchor.MiddleLeft, FontSize, color, true);
            var chip = new Chip { Back = back, Value = value, AnchorX = x, RightAligned = rightAligned, TextX = textX };
            chip.Set("0");
            return chip;
        }

        /// <summary>장식 구분선: 주황 점선 + 양 끝 금빛 보석 (12/8 캐릭터 UI 장식). pos.y = 점선 줄.</summary>
        public Image Divider(Transform parent, string name, Vector2 pos, float width)
        {
            var line = DotLine(parent, name, pos + new Vector2(6, 0), width - 12);
            Deco(parent, name + "GemL", pos + new Vector2(2, 0), Art.gem, Gold);
            Deco(parent, name + "GemR", pos + new Vector2(width - 3, 0), Art.gem, Gold);
            return line;
        }

        /// <summary>캐릭터 그림 칸: 칸 그림(고르면 금테) + 안쪽 별 무늬. 그림은 이 위에 놓는다.</summary>
        public Image FigureFrame(Transform parent, string name, Vector2 pos, Vector2 size, bool on)
        {
            var slot = Slot(parent, name, pos, size, on ? SlotState.On : SlotState.Normal);
            Tiled(slot.transform, "Stars", new Vector2(3, 3), size - new Vector2(6, 6), Art.windowStars, Color.white);
            return slot;
        }

        /// <summary>칸 왼쪽 위·오른쪽 아래 모서리에 노란 별 반짝이 (그림 위에 오도록 마지막에 부른다).</summary>
        public void CornerSparks(Transform parent, Vector2 pos, Vector2 size, bool small = false)
        {
            var sprite = small ? Art.sparkSmall : Art.spark;
            Deco(parent, "SparkTL", pos + new Vector2(1, size.y - 2), sprite, Yellow);
            Deco(parent, "SparkBR", pos + new Vector2(size.x - 2, 1), sprite, Yellow);
        }

        /// <summary>고른 줄 띠 (반투명 보라 + 위아래 연보라 1px).</summary>
        public Image Band(Transform parent, string name, Vector2 pos, Vector2 size)
        {
            var b = Box(parent, name, pos, size, new Color(Violet.r, Violet.g, Violet.b, 0.6f));
            Box(b.transform, "T", new Vector2(0, size.y - 1), new Vector2(size.x, 1), VioletLine);
            Box(b.transform, "B", Vector2.zero, new Vector2(size.x, 1), VioletLine);
            return b;
        }

        /// <summary>창 뒤 화면을 어둡게 (클릭도 막는다).</summary>
        public Image Dim(Transform parent, float alpha = 0.72f) =>
            Box(parent, "Dim", new Vector2(-RefWidth, -RefHeight), new Vector2(RefWidth * 3, RefHeight * 3), new Color(Shade.r, Shade.g, Shade.b, alpha), true);

        /// <summary>여러 줄 글 (줄바꿈 + 너비 안에서 감기).</summary>
        public Text Para(Transform parent, string name, Vector2 pos, Vector2 size, string text, int fontSize = SmallSize, Color? color = null, TextAnchor anchor = TextAnchor.UpperLeft)
        {
            var t = Label(parent, name, pos, size, text, anchor, fontSize, color);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.lineSpacing = 1.1f;
            return t;
        }

        /// <summary>버튼 글자를 바꾼다.</summary>
        public static void SetButtonText(Button b, string text)
        {
            var t = b.GetComponentInChildren<Text>();
            if (t != null) t.text = text;
        }
    }
}
