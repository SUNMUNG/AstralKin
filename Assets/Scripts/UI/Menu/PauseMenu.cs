using AstralKin.Net;
using AstralKin.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AstralKin.GameUI
{
    /// <summary>
    /// ESC 일시정지 메뉴: 계속하기 / 옵션 / 도감 / 마을로 돌아가기 / 타이틀로 / 게임 종료.
    /// 12/9 NK: '도감'은 도감 창(MetaAltarView)을 이 메뉴 위에 연다. 도감을 닫으면(ESC) 이 메뉴로 돌아온다.
    /// 12/10 NK: '디버그 모드: 켬/끔'으로 시험용 키(F1 치트, F4 소리 시험, F5 아이템)를 켜고 끈다 (DevMode). 에디터·개발 빌드에서만 보인다.
    /// 씬에 놓지 않는다. 게임이 켜질 때 스스로 하나 만들어 씬이 바뀌어도 남는다 (타이틀 씬에서는 열리지 않는다).
    /// - 다른 화면(인벤토리, 상점, 고르기 화면)이 열려 있어 플레이어 입력이 꺼져 있으면 ESC로 열지 않는다. 그 화면들이 먼저 ESC를 쓴다.
    /// - 혼자 할 때만 게임 시간을 멈춘다. 여러 명이 같이 할 때는 멈추지 않고 내 캐릭터만 서 있다.
    ///   TEMP (NK 12/2): 멀티에서 일시정지를 어떻게 할지 기획서에 없어서 정한 임시 규칙이다.
    /// </summary>
    [DefaultExecutionOrder(-200)] // 상점 같은 화면이 ESC로 닫히기 전에 입력 상태를 본다
    public class PauseMenu : MonoBehaviour
    {
        const float WinW = 196;

        public static PauseMenu Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance.panel != null;

        MenuKit kit;
        CanvasScaler scaler;
        RectTransform root;
        RectTransform panel;
        RectTransform confirm;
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
            // 옵션 창이 새 키를 기다리는 중이면 Esc는 그 취소에만 쓴다 (KeyBindings.Capturing)
            if (kb != null && kb.escapeKey.wasPressedThisFrame && !KeyBindings.Capturing)
            {
                if (AstralKin.Meta.MetaAltarView.IsOpen) { } // 도감 창이 먼저 ESC를 받아 닫힌다 (이 메뉴는 그대로)
                else if (options != null && options.IsOpen) options.Close();
                else if (confirm != null) CloseConfirm();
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
            bool devButton = AstralKin.DevTools.DevMode.Available;
            int buttons = 5 + (hubButton ? 1 : 0) + (devButton ? 1 : 0);
            const float step = 25;
            float h = 50 + buttons * step + (frozeTime ? 0 : 16);

            var window = kit.Window(panel, "Window", Vector2.zero, new Vector2(WinW, h), "일시 정지");
            MenuKit.Center(window, -4);

            float y = h - 46;
            Button Add(string text, System.Action onClick)
            {
                var b = kit.Button(window, text, new Vector2(20, y), new Vector2(WinW - 40, 21), text, onClick);
                y -= step;
                return b;
            }
            // 12/8 SH: 판이 날아가는 세 버튼은 한 번 더 묻는다 (확인 창). TEMP: 확인 창 문구는 기획서에 없어서 임시로 썼다.
            string runEnds = inHub ? "" : "지금 판을 끝내고 ";
            Add("계속하기", Close);
            Add("옵션", OpenOptions);
            Add("도감", () => AstralKin.Meta.MetaAltarView.Open(AstralKin.Meta.MetaAltarView.Page.Codex));
            if (devButton)
            {
                Text devText = null;
                var dev = Add("DevMode", () =>
                {
                    AstralKin.DevTools.DevMode.Toggle();
                    if (devText != null) devText.text = Loc.T(AstralKin.DevTools.DevMode.Label);
                });
                devText = dev.GetComponentInChildren<Text>();
                if (devText != null) devText.text = Loc.T(AstralKin.DevTools.DevMode.Label);
            }
            if (hubButton) Add("마을로 돌아가기", () => Confirm("마을로 돌아가기", "지금 판을 끝내고 마을로 돌아갈까요?", "돌아가기",
                () => SessionLaunch.LeaveTo(SessionLaunch.HubScene)));
            Add("타이틀로", () => Confirm("타이틀로", runEnds + "타이틀로 나갈까요?", "나가기", () => SessionLaunch.LeaveTo(SessionLaunch.TitleScene)));
            Add("게임 종료", () => Confirm("게임 종료", runEnds + "게임을 끝낼까요?", "끝내기", Quit));
            if (!frozeTime)
                kit.Label(window, "Note", new Vector2(0, 14), new Vector2(WinW, 12), "같이 하는 중이라 게임은 계속 흐른다", TextAnchor.MiddleCenter, MenuKit.SmallSize, MenuKit.DimText);
        }

        /// <summary>확인 창: 위에 한 겹 더 어둡게 + 작은 금빛 창. 기본으로 '취소'가 골라져 있다 (Esc = 닫기).</summary>
        void Confirm(string title, string message, string okText, System.Action ok)
        {
            if (confirm != null) return;
            confirm = kit.Stretch(panel, "Confirm");
            var shade = kit.Box(confirm, "Shade", Vector2.zero, Vector2.zero, new Color(MenuKit.Shade.r, MenuKit.Shade.g, MenuKit.Shade.b, 0.55f), true);
            shade.rectTransform.anchorMin = Vector2.zero;
            shade.rectTransform.anchorMax = Vector2.one;
            const float w = 260, h = 96;
            var win = kit.Window(confirm, "Window", Vector2.zero, new Vector2(w, h), title);
            MenuKit.Center(win, -10);
            kit.Label(win, "Message", new Vector2(0, h - 42), new Vector2(w, 12), message, TextAnchor.MiddleCenter, MenuKit.FontSize, MenuKit.TextColor);
            kit.Button(win, "Ok", new Vector2(24, 14), new Vector2(100, 21), okText, () => { CloseConfirm(); ok?.Invoke(); });
            var cancel = kit.Button(win, "Cancel", new Vector2(w - 124, 14), new Vector2(100, 21), "취소", CloseConfirm);
            var fx = cancel.GetComponent<MenuButtonFx>();
            if (fx != null) fx.Highlighted = true;
        }

        void CloseConfirm()
        {
            if (confirm != null) Destroy(confirm.gameObject);
            confirm = null;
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
            if (panel != null && AstralKin.Meta.MetaAltarView.IsOpen) AstralKin.Meta.MetaAltarView.Close(); // 이 메뉴에서 연 도감도 같이 닫는다 (씬이 바뀔 때)
            confirm = null;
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
