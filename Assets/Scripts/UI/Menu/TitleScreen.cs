using AstralKin.Net;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AstralKin.GameUI
{
    /// <summary>
    /// 타이틀 화면: 시작하기 / 옵션 / 게임 종료.
    /// 시작하기 → 혼자 하기·방 열기 또는 IP로 참가하기를 고르면 마을(거점) 씬으로 가서 접속을 시작한다 (SessionLaunch).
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
            kit.Button(mainButtons, "Start", new Vector2(x, 132), new Vector2(120, 22), "시작하기", ShowStart);
            kit.Button(mainButtons, "Options", new Vector2(x, 104), new Vector2(120, 22), "옵션", OpenOptions);
            kit.Button(mainButtons, "Quit", new Vector2(x, 76), new Vector2(120, 22), "게임 종료", Quit);

            message = kit.Label(root, "Message", new Vector2(0, 50), new Vector2(MenuKit.RefWidth, 12), "", TextAnchor.MiddleCenter, 8, MenuKit.Gold);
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

        void ShowStart()
        {
            if (startPanel != null) return;
            message.text = "";
            mainButtons.gameObject.SetActive(false);
            startPanel = kit.Stretch(root, "StartPanel");
            const float w = 200, h = 132;
            var window = kit.Rect(startPanel, "Window", new Vector2((MenuKit.RefWidth - w) / 2f, 64), new Vector2(w, h));
            kit.Skin(window, "Frame", Vector2.zero, new Vector2(w, h), kit.Art.window, MenuKit.Back, true);
            kit.Button(window, "Host", new Vector2(24, h - 44), new Vector2(w - 48, 20), "혼자 하기 · 방 열기", StartHost);
            kit.Label(window, "JoinLabel", new Vector2(24, h - 66), new Vector2(w - 48, 12), "방장 IP 주소로 참가", TextAnchor.MiddleLeft, 8, MenuKit.DimText);
            address = kit.Input(window, "Address", new Vector2(24, h - 86), new Vector2(w - 98, 16), SessionLaunch.Address);
            kit.Button(window, "Join", new Vector2(w - 70, h - 88), new Vector2(46, 20), "참가", Join);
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
