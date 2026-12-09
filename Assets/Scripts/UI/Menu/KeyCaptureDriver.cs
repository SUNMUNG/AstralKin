using System;
using AstralKin.Player;
using UnityEngine;

namespace AstralKin.GameUI
{
    /// <summary>
    /// 옵션 창(OptionsView, 보통 클래스)이 새 키를 기다릴 때 매 프레임 부르는 작은 부품 (12/9 조작 키 바꾸기).
    /// 창이 닫히면(부품이 지워지면) 키 기다리기를 끝낸다.
    /// </summary>
    public class KeyCaptureDriver : MonoBehaviour
    {
        Action tick;

        public void Setup(Action onTick) => tick = onTick;

        void Update() => tick?.Invoke();

        void OnDestroy() => KeyBindings.EndCapture();
    }
}
