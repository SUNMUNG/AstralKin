using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace AstralKin.GameUI
{
    /// <summary>
    /// 옵션 창의 줄 하나(투명 판)에 마우스가 들어오고 나갈 때 부른다 (12/9 옵션 설명 줄).
    /// 안의 버튼·슬라이더 위에 있어도 줄 안이면 들어온 것으로 친다 (자식이라서).
    /// </summary>
    public class OptionRowHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        Action enter, exit;

        public void Setup(Action onEnter, Action onExit) { enter = onEnter; exit = onExit; }

        public void OnPointerEnter(PointerEventData e) => enter?.Invoke();

        public void OnPointerExit(PointerEventData e) => exit?.Invoke();
    }
}
