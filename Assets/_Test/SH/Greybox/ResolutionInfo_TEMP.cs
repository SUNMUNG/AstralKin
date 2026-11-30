using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace AstralKin.TestSH
{
    /// <summary>
    /// TEMP: SH 1단계 해상도 확인용. 화면 왼쪽 위에 지금 화면 크기, 배율, 실제 게임 화면 크기를 보여 준다.
    /// 에디터에서는 Game 창의 해상도 목록에서 1920×1080, 2560×1440, 1366×768을 골라 확인한다.
    /// 빌드에서는 F9 = 1920×1080 전체 화면, F10 = 2560×1440 전체 화면, F11 = 1366×768 창 모드로 바꿔 볼 수 있다.
    /// F12 = 이 글자 숨기기/보이기. 옵션 화면(5단계)이 나오면 지운다.
    /// </summary>
    public class ResolutionInfo_TEMP : MonoBehaviour
    {
        [SerializeField] PixelPerfectCamera pixelCamera;
        [SerializeField] bool visible = true;

        GUIStyle style;

        void Awake()
        {
            if (pixelCamera == null) pixelCamera = FindAnyObjectByType<PixelPerfectCamera>();
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.f12Key.wasPressedThisFrame) visible = !visible;
#if !UNITY_EDITOR
            if (kb.f9Key.wasPressedThisFrame) Screen.SetResolution(1920, 1080, FullScreenMode.FullScreenWindow);
            if (kb.f10Key.wasPressedThisFrame) Screen.SetResolution(2560, 1440, FullScreenMode.FullScreenWindow);
            if (kb.f11Key.wasPressedThisFrame) Screen.SetResolution(1366, 768, FullScreenMode.Windowed);
#endif
        }

        void OnGUI()
        {
            if (!visible) return;
            style ??= new GUIStyle(GUI.skin.label) { fontSize = 14, normal = { textColor = Color.white } };

            string text = $"화면 {Screen.width}×{Screen.height}";
            if (pixelCamera != null)
            {
                int scale = pixelCamera.pixelRatio;
                int gw = pixelCamera.refResolutionX * scale;
                int gh = pixelCamera.refResolutionY * scale;
                bool exact = gw == Screen.width && gh == Screen.height;
                text += $"  ·  {scale}배  ·  게임 화면 {gw}×{gh}";
                text += exact ? "  (딱 맞음)" : "  (가운데, 남는 곳은 검게)";
            }
            else
            {
                text += "  ·  Pixel Perfect Camera 없음";
            }

            var rect = new Rect(8, 8, 640, 24);
            GUI.color = new Color(0, 0, 0, 0.6f);
            GUI.DrawTexture(new Rect(4, 6, style.CalcSize(new GUIContent(text)).x + 8, 24), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(rect, text, style);
        }
    }
}
