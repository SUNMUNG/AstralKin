using AstralKin.Net;
using AstralKin.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AstralKin.GameUI
{
    /// <summary>
    /// ESC 일시정지 메뉴: 계속하기 / 옵션 / 마을로 돌아가기 / 타이틀로 / 게임 종료.
    /// 씬에 놓지 않는다. 게임이 켜질 때 스스로 하나 만들어 씬이 바뀌어도 남는다 (타이틀 씬에서는 열리지 않는다).
    /// - 다른 화면(인벤토리, 상점, 고르기 화면)이 열려 있어 플레이어 입력이 꺼져 있으면 ESC로 열지 않는다. 그 화면들이 먼저 ESC를 쓴다.
    /// - 혼자 할 때만 게임 시간을 멈춘다. 여러 명이 같이 할 때는 멈추지 않고 내 캐릭터만 서 있다.
    ///   TEMP (NK 12/2): 멀티에서 일시정지를 어떻게 할지 기획서에 없어서 정한 임시 규칙이다.
    /// </summary>
    [DefaultExecutionOrder(-200)] // 상점 같은 화면이 ESC로 닫히기 전에 입력 상태를 본다
    public class PauseMenu : MonoBehaviour
    {
        const float WinW = 168;

        public static PauseMenu Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance.panel != null;

        MenuKit kit;
        CanvasScaler scaler;
        RectTransform root;
        RectTransform panel;
        OptionsView options;
        PlayerMotor lockedMotor;
        bool frozeTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (Instance != null) return;
            var go = new GameObject("[PauseMenu]");
            DontDestroyOnLoad(go);
            go.AddComponent<PauseMenu>();
        }

        void Awake()
        {
            Instance = this;
            kit = new MenuKit();
            root = MenuKit.MakeCanvas(gameObject, 300, out scaler);
            SceneManager.activeSceneChanged += (_, __) => Close();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (frozeTime) Time.timeScale = 1f;
        }

        static bool InTitle => SceneManager.GetActiveScene().name == SessionLaunch.TitleScene;

        void Update()
        {
            MenuKit.UpdateScale(scaler);
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                if (options != null && options.IsOpen) options.Close();
                else if (panel != null) Close();
                else if (CanOpen()) Open();
            }
            // 히트스톱이 끝나면서 시간을 다시 흐르게 할 수 있어서 열려 있는 동안 계속 멈춰 둔다.
            if (frozeTime && Time.timeScale != 0f) Time.timeScale = 0f;
        }

        static bool CanOpen()
        {
            if (InTitle) return false;
            var motor = PlayerMotor.Local;
            return motor == null || motor.InputEnabled || motor.IsDowned;
        }

        static bool Solo
        {
            get
            {
                var s = NetSession.Instance;
                return s == null || !s.IsRunning || s.PlayerCount <= 1;
            }
        }

        public void Open()
        {
            if (panel != null) return;
            MenuKit.EnsureEventSystem();

            var motor = PlayerMotor.Local;
            if (motor != null && motor.InputEnabled)
            {
                motor.InputEnabled = false;
                lockedMotor = motor;
            }
            frozeTime = Solo;
            if (frozeTime) Time.timeScale = 0f;

            panel = kit.Stretch(root, "Pause");
            var shade = kit.Box(panel, "Shade", Vector2.zero, Vector2.zero, MenuKit.Shade, true);
            shade.rectTransform.anchorMin = Vector2.zero;
            shade.rectTransform.anchorMax = Vector2.one;

            bool inHub = SceneManager.GetActiveScene().name == SessionLaunch.HubScene;
            bool hubButton = !inHub && SessionLaunch.HasScene(SessionLaunch.HubScene);
            int buttons = hubButton ? 5 : 4;
            float h = 64 + buttons * 24 + (frozeTime ? 0 : 12);

            var window = kit.Rect(panel, "Window", Vector2.zero, new Vector2(WinW, h));
            window.anchorMin = window.anchorMax = new Vector2(0.5f, 0.5f);
            window.pivot = new Vector2(0.5f, 0.5f);
            kit.Skin(window, "Frame", Vector2.zero, new Vector2(WinW, h), kit.Art.window, MenuKit.Back, true);
            kit.Label(window, "Title", new Vector2(0, h - 30), new Vector2(WinW, 16), "일시 정지", TextAnchor.MiddleCenter, 8, MenuKit.Gold);

            float y = h - 56;
            void Add(string text, System.Action onClick)
            {
                kit.Button(window, text, new Vector2((WinW - 112) / 2, y), new Vector2(112, 20), text, onClick);
                y -= 24;
            }
            Add("계속하기", Close);
            Add("옵션", OpenOptions);
            if (hubButton) Add("마을로 돌아가기", () => SessionLaunch.LeaveTo(SessionLaunch.HubScene));
            Add("타이틀로", () => SessionLaunch.LeaveTo(SessionLaunch.TitleScene));
            Add("게임 종료", Quit);
            if (!frozeTime)
                kit.Label(window, "Note", new Vector2(0, 18), new Vector2(WinW, 12), "같이 하는 중이라 게임은 계속 흐른다", TextAnchor.MiddleCenter, 8, MenuKit.DimText);
        }

        void OpenOptions()
        {
            if (options != null && options.IsOpen) return;
            options = OptionsView.Open(kit, root, () => options = null);
        }

        public void Close()
        {
            if (options != null && options.IsOpen) options.Close();
            options = null;
            if (panel != null) Destroy(panel.gameObject);
            panel = null;
            if (frozeTime) Time.timeScale = 1f;
            frozeTime = false;
            if (lockedMotor != null && !lockedMotor.IsDowned) lockedMotor.InputEnabled = true;
            lockedMotor = null;
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
