using AstralKin.Net;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AstralKin.GameUI
{
    /// <summary>
    /// 타이틀 화면: 시작하기 / 참가하기 / 옵션 / 게임 종료.
    /// 시작하기 → 바로 마을(거점) 씬으로 가서 혼자 방을 연다 (동료는 나중에 들어올 수 있다).
    /// 참가하기 → 방장 IP 주소를 적고 그 방의 마을로 들어간다 (SessionLaunch).
    /// Title 씬의 빈 오브젝트에 붙어 있고, 화면은 코드로 만든다. 그림은 MenuArt에서 읽는다.
    /// TEMP (NK 12/2): 게임 이름 글자는 가제다. 스팀 초대가 생기면 참가 칸을 바꾼다.
    /// </summary>
    public class TitleScreen : MonoBehaviour
    {
        [SerializeField] string gameTitle = "Astral Kin";

        MenuKit kit;
        CanvasScaler scaler;
        RectTransform root, mainButtons, startPanel;
        OptionsView options;
        Text message;
        InputField address;

        void Awake()
        {
            Time.timeScale = 1f;
            kit = new MenuKit();
            MenuKit.EnsureEventSystem();
            root = MenuKit.MakeCanvas(gameObject, 0, out scaler);

            if (kit.Art.titleBackground != null) kit.Picture(root, "Background", Vector2.zero, kit.Art.titleBackground);
            else kit.Box(root, "Background", Vector2.zero, new Vector2(MenuKit.RefWidth, MenuKit.RefHeight), MenuKit.Back);

            // 이름판 + 게임 이름
            var banner = kit.Art.titleBanner;
            var bannerSize = banner != null ? banner.rect.size : new Vector2(256, 64);
            var bannerPos = new Vector2((MenuKit.RefWidth - bannerSize.x) / 2f, 246);
            if (banner != null) kit.Picture(root, "Banner", bannerPos, banner);
            kit.Label(root, "GameTitle", bannerPos + new Vector2(0, 1), bannerSize, gameTitle, TextAnchor.MiddleCenter, 16, MenuKit.Gold);

            mainButtons = kit.Stretch(root, "MainButtons");
            float x = (MenuKit.RefWidth - 120) / 2f;
            kit.Button(mainButtons, "Start", new Vector2(x, 140), new Vector2(120, 22), "시작하기", StartHost);
            kit.Button(mainButtons, "Join", new Vector2(x, 114), new Vector2(120, 22), "참가하기", ShowJoin);
            kit.Button(mainButtons, "Options", new Vector2(x, 88), new Vector2(120, 22), "옵션", OpenOptions);
            kit.Button(mainButtons, "Quit", new Vector2(x, 62), new Vector2(120, 22), "게임 종료", Quit);

            message = kit.Label(root, "Message", new Vector2(0, 50), new Vector2(MenuKit.RefWidth, 12), "", TextAnchor.MiddleCenter, 8, MenuKit.Gold);
            // 참가 거절·끊김으로 돌아왔으면 이유를 보여 준다.
            if (!string.IsNullOrEmpty(SessionLaunch.TitleMessage))
            {
                message.text = SessionLaunch.TitleMessage;
                SessionLaunch.TitleMessage = "";
            }
        }

        void Update()
        {
            MenuKit.UpdateScale(scaler);
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                if (options != null && options.IsOpen) options.Close();
                else if (startPanel != null) HideStart();
            }
        }

        /// <summary>참가하기: 방장 IP 주소를 적고 참가한다.</summary>
        void ShowJoin()
        {
            if (startPanel != null) return;
            message.text = "";
            mainButtons.gameObject.SetActive(false);
            startPanel = kit.Stretch(root, "JoinPanel");
            const float w = 200, h = 108;
            var window = kit.Rect(startPanel, "Window", new Vector2((MenuKit.RefWidth - w) / 2f, 70), new Vector2(w, h));
            kit.Skin(window, "Frame", Vector2.zero, new Vector2(w, h), kit.Art.window, MenuKit.Back, true);
            kit.Label(window, "JoinLabel", new Vector2(24, h - 40), new Vector2(w - 48, 12), "방장 IP 주소로 참가", TextAnchor.MiddleLeft, 8, MenuKit.DimText);
            address = kit.Input(window, "Address", new Vector2(24, h - 60), new Vector2(w - 98, 16), SessionLaunch.Address);
            kit.Button(window, "Join", new Vector2(w - 70, h - 62), new Vector2(46, 20), "참가", Join);
            kit.Button(window, "Back", new Vector2((w - 64) / 2f, 14), new Vector2(64, 18), "뒤로", HideStart);
        }

        void HideStart()
        {
            if (startPanel != null) Destroy(startPanel.gameObject);
            startPanel = null;
            mainButtons.gameObject.SetActive(true);
        }

        void StartHost()
        {
            if (!HubReady()) return;
            SessionLaunch.RequestHost();
            SceneManager.LoadScene(SessionLaunch.HubScene);
        }

        void Join()
        {
            if (!HubReady()) return;
            SessionLaunch.RequestJoin(address != null ? address.text : "");
            SceneManager.LoadScene(SessionLaunch.HubScene);
        }

        bool HubReady()
        {
            if (SessionLaunch.HasScene(SessionLaunch.HubScene)) return true;
            message.text = "마을 씬이 아직 빌드 설정에 없다.";
            return false;
        }

        void OpenOptions()
        {
            if (options != null && options.IsOpen) return;
            options = OptionsView.Open(kit, root, () => options = null);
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
