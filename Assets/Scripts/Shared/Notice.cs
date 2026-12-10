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

        /// <summary>
        /// 플레이를 시작할 때마다 비운다. 이 프로젝트는 에디터에서 플레이할 때 도메인 리로드를 끄고 있어서(Enter Play Mode Options)
        /// 정적 값이 지난 플레이에서 그대로 남는다. 그런데 Time.unscaledTime은 플레이마다 0부터 다시 세므로,
        /// 지난 플레이 끝 무렵의 알림(예: "승천 1단계: 적 체력 +15%")이 다음 플레이의 타이틀·마을에서 몇 분씩 떠 있었다 (12/10 NK).
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay()
        {
            Text = "";
            Until = 0f;
        }

        public static void Show(string text, float seconds = 3.5f)
        {
            Text = text ?? "";
            Until = Time.unscaledTime + seconds;
            Debug.Log("[알림] " + Text);
        }
    }
}
