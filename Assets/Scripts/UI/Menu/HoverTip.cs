using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AstralKin.GameUI
{
    /// <summary>
    /// 마우스를 올리면 작은 설명 창이 뜨는 칸 (12/9 NK: 별빛 재화 설명).
    /// 대상 그림에 붙인다 (raycastTarget을 켠다). 설명 창은 그 캔버스의 맨 위(layer)에 그리고, 마우스가 나가면 지운다.
    /// TEMP: 설명 창 모양(작은 판 + 글자)과 위치·크기는 느낌 보기용 임시값이다.
    /// </summary>
    public class HoverTip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        const float Pad = 6f;     // 판 안쪽 여백
        const float Gap = 3f;     // 대상과 설명 창 사이
        const float TitleH = 14f;

        MenuKit kit;
        RectTransform layer;
        float width;
        string title;
        System.Func<string> body;
        RectTransform tip;

        /// <summary>target에 마우스를 올리면 title·body 설명 창을 layer(캔버스 Root) 위에 띄운다. body는 뜰 때마다 다시 읽는다.</summary>
        public static HoverTip Add(MenuKit kit, Graphic target, RectTransform layer, string title, System.Func<string> body, float width = 230f)
        {
            target.raycastTarget = true;
            var h = target.gameObject.AddComponent<HoverTip>();
            h.kit = kit;
            h.layer = layer;
            h.title = title;
            h.body = body;
            h.width = width;
            return h;
        }

        public void OnPointerEnter(PointerEventData e) => Show();
        public void OnPointerExit(PointerEventData e) => Hide();
        void OnDisable() => Hide();
        void OnDestroy() => Hide();

        void Show()
        {
            Hide();
            if (kit == null || layer == null) return;
            float inner = width - Pad * 2;

            tip = kit.Rect(layer, "HoverTip", Vector2.zero, new Vector2(width, 10));
            var bodyText = kit.Label(tip, "Body", new Vector2(Pad, Pad), new Vector2(inner, 10), body != null ? body() : "", TextAnchor.UpperLeft, MenuKit.SmallSize, MenuKit.TextColor);
            bodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
            float bodyH = Mathf.Ceil(bodyText.preferredHeight);
            bodyText.rectTransform.sizeDelta = new Vector2(inner, bodyH);
            kit.Label(tip, "Title", new Vector2(Pad, Pad + bodyH + 2), new Vector2(inner, TitleH), title, TextAnchor.MiddleLeft, MenuKit.FontSize, MenuKit.Gold, true);
            float h = Pad + bodyH + 2 + TitleH + Pad;
            var back = kit.Skin(tip, "Back", Vector2.zero, new Vector2(width, h), kit.Art != null ? kit.Art.platePlain : null, MenuKit.Navy);
            back.transform.SetAsFirstSibling();
            tip.sizeDelta = new Vector2(width, h);

            // 대상 바로 아래에 놓는다. 화면 아래로 넘치면 위에, 옆으로 넘치면 안쪽으로 민다.
            var corners = new Vector3[4];
            ((RectTransform)transform).GetWorldCorners(corners);
            Vector2 origin = layer.rect.size * layer.pivot; // layer 안 좌표 → 왼쪽 아래 기준 좌표
            Vector2 bottomLeft = (Vector2)layer.InverseTransformPoint(corners[0]) + origin;
            Vector2 topLeft = (Vector2)layer.InverseTransformPoint(corners[1]) + origin;
            float y = bottomLeft.y - Gap - h;
            if (y < 2f) y = topLeft.y + Gap;
            float x = Mathf.Clamp(bottomLeft.x, 2f, MenuKit.RefWidth - width - 2f);
            tip.anchoredPosition = new Vector2(Mathf.Round(x), Mathf.Round(y));
            tip.SetAsLastSibling();
        }

        void Hide()
        {
            if (tip != null) Destroy(tip.gameObject);
            tip = null;
        }
    }
}
