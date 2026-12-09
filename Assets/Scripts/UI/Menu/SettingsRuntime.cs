using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace AstralKin.GameUI
{
    /// <summary>
    /// 옵션 중 계속 돌아야 하는 것 (12/9 옵션 화면):
    /// - FPS 표시: 화면 왼쪽 아래 작은 숫자 (0.5초마다 바뀐다). 옵션 '화면 > FPS 표시'.
    /// - 창이 뒤로 가면 소리 끄기: OnApplicationFocus를 GameSettings에 알린다. 옵션 '소리 > 다른 창을 볼 때 소리 끄기'.
    /// - 모니터 옮기기: 옵션 '화면 > 모니터'. 옮긴 뒤 화면 모드·크기를 다시 맞춘다. (어느 모니터였는지는 Unity가 스스로 기억한다.)
    /// 씬에 놓지 않는다. 게임이 켜질 때 스스로 하나 만들어 씬이 바뀌어도 남는다.
    /// </summary>
    public class SettingsRuntime : MonoBehaviour
    {
        static SettingsRuntime instance;

        CanvasScaler scaler;
        RectTransform root;
        Text fpsText;
        float fpsTime;
        int fpsFrames;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            var go = new GameObject("[SettingsRuntime]");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<SettingsRuntime>();
        }

        void Awake()
        {
            var kit = new MenuKit();
            root = MenuKit.MakeCanvas(gameObject, 400, out scaler);
            fpsText = kit.OutlinedLabel(root, "Fps", new Vector2(4, 2), new Vector2(80, 12), "", TextAnchor.MiddleLeft, MenuKit.SmallSize, MenuKit.Yellow);
            fpsText.gameObject.SetActive(false);
        }

        void Update()
        {
            MenuKit.UpdateScale(scaler);
            bool show = GameSettings.ShowFps;
            if (fpsText.gameObject.activeSelf != show) fpsText.gameObject.SetActive(show);
            if (!show) { fpsFrames = 0; fpsTime = 0f; return; }
            fpsFrames++;
            fpsTime += Time.unscaledDeltaTime;
            if (fpsTime >= 0.5f)
            {
                fpsText.text = $"FPS {Mathf.RoundToInt(fpsFrames / fpsTime)}";
                fpsFrames = 0;
                fpsTime = 0f;
            }
        }

        void OnApplicationFocus(bool focus) => GameSettings.SetAppFocused(focus);

        // ---- 모니터 ----

        static readonly List<DisplayInfo> displays = new List<DisplayInfo>();

        /// <summary>연결된 모니터 목록 (이름). 에디터나 모니터 하나면 1개.</summary>
        public static List<DisplayInfo> Displays()
        {
            displays.Clear();
            Screen.GetDisplayLayout(displays);
            return displays;
        }

        /// <summary>지금 게임 창이 있는 모니터의 순번 (목록에서). 못 찾으면 0.</summary>
        public static int CurrentDisplayIndex()
        {
            var list = Displays();
            var cur = Screen.mainWindowDisplayInfo;
            for (int i = 0; i < list.Count; i++)
                if (list[i].name == cur.name && list[i].width == cur.width && list[i].height == cur.height && list[i].workArea.Equals(cur.workArea)) return i;
            return 0;
        }

        /// <summary>게임 창을 index번 모니터로 옮긴다 (창 모드면 가운데에). 다 옮기면 onDone.</summary>
        public static void MoveToDisplay(int index, System.Action onDone)
        {
            if (instance == null || Application.isEditor) return;
            var list = Displays();
            if (index < 0 || index >= list.Count) return;
            instance.StartCoroutine(instance.Move(list[index], onDone));
        }

        IEnumerator Move(DisplayInfo display, System.Action onDone)
        {
            var pos = Vector2Int.zero;
            if (!GameSettings.FullScreen)
            {
                var size = GameSettings.WindowSize;
                pos = new Vector2Int(Mathf.Max(0, (display.width - size.x) / 2), Mathf.Max(0, (display.height - size.y) / 2));
            }
            var op = Screen.MoveMainWindowTo(display, pos);
            while (!op.isDone) yield return null;
            // 새 모니터 해상도로 전체 화면을 다시 맞춘다 (창 모드면 크기가 새 모니터에 들어가는지 다시 고른다)
            yield return null;
            GameSettings.ReapplyScreen();
            onDone?.Invoke();
        }
    }
}
