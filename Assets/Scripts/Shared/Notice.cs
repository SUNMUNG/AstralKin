using UnityEngine;

namespace AstralKin.Shared
{
    /// <summary>
    /// 화면 위쪽에 잠깐 뜨는 한 줄 알림 (이 PC에만). 예: "떠돌이 상인이 나타났어요", "히든 진화 해금".
    /// HUD가 읽어서 보여 준다. TEMP: 알림 모양은 UI 그림이 나오면 바꾼다.
    /// </summary>
    public static class Notice
    {
        public static string Text { get; private set; } = "";
        public static float Until { get; private set; }
        public static bool Active => !string.IsNullOrEmpty(Text) && Time.unscaledTime < Until;

        public static void Show(string text, float seconds = 3.5f)
        {
            Text = text ?? "";
            Until = Time.unscaledTime + seconds;
            Debug.Log("[알림] " + Text);
        }
    }
}
