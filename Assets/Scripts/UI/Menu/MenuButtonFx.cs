using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AstralKin.GameUI
{
    /// <summary>
    /// 금테 버튼(MenuKit.Button)의 글자·보석 색을 상태에 맞춘다.
    /// 그림은 Button의 SpriteSwap이 바꾸고, 여기서는 그림이 못 바꾸는 것만 한다:
    /// 보통 = 옅은 글자 + 주황 보석, 마우스를 올림 = 노란 글자 + 하늘색 보석, 못 누름 = 흐린 글자.
    /// Highlighted를 켜면 마우스가 없어도 고른 상태로 그린다 (타이틀 메뉴를 키보드로 고를 때).
    /// </summary>
    public class MenuButtonFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        Button button;
        Text label;
        Image gemL, gemR;
        Sprite normalSprite, hoverSprite;
        bool hover, forced;
        bool lastInteractable = true;

        public void Setup(Button b, Text text, Image left, Image right, Sprite normal = null, Sprite hovered = null)
        {
            button = b;
            normalSprite = normal;
            hoverSprite = hovered;
            label = text;
            gemL = left;
            gemR = right;
            lastInteractable = b.interactable;
            Apply();
        }

        /// <summary>마우스와 상관없이 고른 상태로 그린다.</summary>
        public bool Highlighted
        {
            get => forced;
            set
            {
                if (forced == value) return;
                forced = value;
                if (button != null && button.targetGraphic is Image img && normalSprite != null && hoverSprite != null)
                    img.sprite = forced ? hoverSprite : normalSprite;
                Apply();
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            hover = true;
            Apply();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            hover = false;
            Apply();
        }

        void OnDisable()
        {
            hover = false;
            Apply();
        }

        void Update()
        {
            if (button != null && button.interactable != lastInteractable)
            {
                lastInteractable = button.interactable;
                Apply();
            }
        }

        void Apply()
        {
            if (button == null) return;
            bool on = button.interactable && (hover || forced);
            if (label != null)
                label.color = !button.interactable ? MenuKit.LineMid : on ? MenuKit.Yellow : MenuKit.LabelText;
            var gem = !button.interactable ? MenuKit.LineDim : on ? MenuKit.Cyan : MenuKit.Orange;
            if (gemL != null) gemL.color = gem;
            if (gemR != null) gemR.color = gem;
        }
    }
}
