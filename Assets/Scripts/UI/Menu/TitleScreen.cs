using AstralKin.Net;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AstralKin.GameUI
{
    /// <summary>
    /// 타이틀 화면: 시작하기 / 참가하기 / 옵션 / 게임 종료.
    /// 시작하기 → 바로 마을(거점) 씬으로 가서 혼자 방을 연다 (동료는 나중에 들어올 수 있다).
    /// 참가하기 → 방을 연 스팀 친구를 누르거나, 방장 IP 주소를 적고 그 방의 마을로 들어간다 (SessionLaunch, SteamNet).
    /// Title 씬의 빈 오브젝트에 붙어 있고, 화면은 코드로 만든다. 그림은 MenuArt에서 읽는다.
    /// 12/8 SH: 메인메뉴는 'A 별자리 선' (왼쪽 별자리 목록, 고른 줄에 별이 켜진다), 참가·옵션 창은 'C 금빛 장식'.
    /// 마우스를 올리거나 W/S(↑/↓)로 고르고, Enter·Space로 누른다.
    /// TEMP (NK 12/2): 게임 이름은 가제다 (로고 그림 UI_Title_Logo_TEMP, 없으면 gameTitle 글자).
    /// </summary>
    public class TitleScreen : MonoBehaviour
    {
        [SerializeField] string gameTitle = "Astral Kin";

        MenuKit kit;
        CanvasScaler scaler;
        RectTransform root, mainMenu, startPanel;
        OptionsView options;
        Text message;
        InputField address;
        RectTransform friendList;
        float nextFriendRefresh;
        string friendKey = "";
        const int MaxFriendRows = 4;

        // ---- A 별자리 선 메인메뉴 ----
        const float MenuX = 40, MenuTop = 162, MenuStep = 24, ItemW = 190, ItemH = 22;

        static readonly string[] Items = { "시작하기", "참가하기", "옵션", "게임 종료" };
        static readonly string[] Descs =
        {
            "혼자 방을 열고 마을로 간다.\n친구는 나중에 들어올 수 있다.",
            "방을 연 스팀 친구나\n방장 IP 주소로 들어간다.",
            "화면·소리·게임·조작 키를 바꾼다.",
            "게임을 끝낸다.",
        };

        class Row
        {
            public Image glow, bar, dot, spark, core, trail;
            public Text label;
        }

        Row[] rows;
        Text desc;
        int selected;

        void Awake()
        {
            Time.timeScale = 1f;
            kit = new MenuKit();
            MenuKit.EnsureEventSystem();
            root = MenuKit.MakeCanvas(gameObject, 0, out scaler);
            var art = kit.Art;

            if (art.titleBackground != null) kit.Picture(root, "Background", Vector2.zero, art.titleBackground);
            else kit.Box(root, "Background", Vector2.zero, new Vector2(MenuKit.RefWidth, MenuKit.RefHeight), MenuKit.Back);

            // 왼쪽과 아래를 어둡게 해서 메뉴 글자가 배경 그림 위에서도 읽히게 한다.
            if (art.titleShadeLeft != null)
            {
                var left = kit.Picture(root, "ShadeLeft", Vector2.zero, art.titleShadeLeft);
                left.rectTransform.sizeDelta = new Vector2(420, MenuKit.RefHeight);
            }
            if (art.titleShadeBottom != null)
            {
                var bottom = kit.Picture(root, "ShadeBottom", Vector2.zero, art.titleShadeBottom);
                bottom.rectTransform.sizeDelta = new Vector2(MenuKit.RefWidth, 100);
            }

            BuildLogo();
            BuildMenu();

            kit.OutlinedLabel(root, "Hint", new Vector2(MenuKit.RefWidth - 218, 10), new Vector2(208, 12),
                "Enter 고르기 · Esc 뒤로", TextAnchor.MiddleRight, MenuKit.SmallSize, MenuKit.DimText);

            message = kit.OutlinedLabel(root, "Message", new Vector2(MenuX, 30), new Vector2(400, 12), "", TextAnchor.MiddleLeft, MenuKit.SmallSize, MenuKit.Gold);
            // 참가 거절·끊김으로 돌아왔으면 이유를 보여 준다.
            if (!string.IsNullOrEmpty(SessionLaunch.TitleMessage))
            {
                message.text = SessionLaunch.TitleMessage;
                SessionLaunch.TitleMessage = "";
            }
        }

        void BuildLogo()
        {
            var logo = kit.Art.titleLogo;
            const float logoTop = 286; // 로고 위쪽 끝 (아래 기준 y)
            float logoBottom;
            if (logo != null)
            {
                var img = kit.Picture(root, "Logo", new Vector2(MenuX, logoTop - logo.rect.height), logo);
                logoBottom = img.rectTransform.anchoredPosition.y;
            }
            else
            {
                kit.OutlinedLabel(root, "GameTitle", new Vector2(MenuX, logoTop - 24), new Vector2(300, 24), gameTitle, TextAnchor.MiddleLeft, MenuKit.FontSize, MenuKit.TextColor, true);
                logoBottom = logoTop - 24;
            }
            // 로고 밑줄: 남색 선 위에 하늘색 앞부분 + 작은 별
            float y = logoBottom - 7;
            kit.Box(root, "LogoLine", new Vector2(MenuX + 4, y), new Vector2(140, 1), MenuKit.LineDim);
            kit.Box(root, "LogoLineLit", new Vector2(MenuX + 4, y), new Vector2(40, 1), MenuKit.CyanDim);
            kit.Deco(root, "LogoSpark", new Vector2(MenuX + 46, y), kit.Art.sparkSmall, MenuKit.Cyan);
        }

        void BuildMenu()
        {
            mainMenu = kit.Stretch(root, "MainMenu");
            // 별자리 줄기: 첫 줄 마디에서 마지막 줄 마디까지 세로선
            float firstCy = MenuTop + ItemH / 2f;
            kit.Box(mainMenu, "Spine", new Vector2(MenuX + 9, firstCy - MenuStep * (Items.Length - 1)), new Vector2(1, MenuStep * (Items.Length - 1)), MenuKit.LineDim);

            rows = new Row[Items.Length];
            for (int i = 0; i < Items.Length; i++)
            {
                int index = i;
                float y = MenuTop - MenuStep * i;
                var hit = kit.Box(mainMenu, "Item" + i, new Vector2(MenuX, y), new Vector2(ItemW, ItemH), Color.clear, true);
                var r = new Row();
                var t = hit.transform;
                if (kit.Art.rowGlow != null)
                {
                    r.glow = kit.Picture(t, "Glow", new Vector2(0, 2), kit.Art.rowGlow);
                    r.glow.rectTransform.sizeDelta = new Vector2(ItemW, ItemH - 4);
                }
                r.bar = kit.Box(t, "Bar", new Vector2(0, 2), new Vector2(1, ItemH - 4), MenuKit.Cyan);
                float cy = Mathf.Floor(ItemH / 2f);
                r.dot = kit.Box(t, "Node", new Vector2(9, cy), Vector2.one, MenuKit.LineMid);
                r.spark = kit.Deco(t, "Spark", new Vector2(9, cy), kit.Art.spark, MenuKit.Cyan);
                r.core = kit.Box(t, "Core", new Vector2(9, cy), Vector2.one, MenuKit.TextColor);
                r.label = kit.OutlinedLabel(t, "Text", new Vector2(18, 0), new Vector2(ItemW - 18, ItemH), Items[i], TextAnchor.MiddleLeft, MenuKit.FontSize, MenuKit.LabelText);
                float tx = 18 + MenuKit.TextWidth(r.label) + 4;
                r.trail = kit.Tiled(t, "Trail", new Vector2(tx, cy), new Vector2(Mathf.Max(0, ItemW - 6 - tx), 1), kit.Art.dotTrail, Color.white);

                var b = hit.gameObject.AddComponent<Button>();
                b.transition = Selectable.Transition.None;
                b.navigation = new Navigation { mode = Navigation.Mode.None };
                b.onClick.AddListener(() => Activate(index));
                var trigger = hit.gameObject.AddComponent<EventTrigger>();
                var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
                enter.callback.AddListener(_ => Select(index));
                trigger.triggers.Add(enter);
                rows[i] = r;
            }

            desc = kit.OutlinedLabel(mainMenu, "Desc", new Vector2(MenuX + 18, MenuTop - MenuStep * (Items.Length - 1) - 32), new Vector2(300, 26), "",
                TextAnchor.UpperLeft, MenuKit.SmallSize, MenuKit.DimText);
            desc.lineSpacing = 1.15f;
            Select(0);
        }

        void Select(int index)
        {
            selected = Mathf.Clamp(index, 0, rows.Length - 1);
            for (int i = 0; i < rows.Length; i++)
            {
                var r = rows[i];
                bool on = i == selected;
                if (r.glow != null) r.glow.enabled = on;
                r.bar.enabled = on;
                r.spark.enabled = on;
                r.core.enabled = on;
                r.dot.enabled = !on;
                if (r.trail != null) r.trail.enabled = on;
                r.label.color = on ? MenuKit.TextColor : MenuKit.LabelText * new Color(0.82f, 0.82f, 0.9f, 1f);
            }
            desc.text = Descs[selected];
        }

        void Activate(int index)
        {
            Select(index);
            switch (index)
            {
                case 0: StartHost(); break;
                case 1: ShowJoin(); break;
                case 2: OpenOptions(); break;
                case 3: Quit(); break;
            }
        }

        void Update()
        {
            MenuKit.UpdateScale(scaler);
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.escapeKey.wasPressedThisFrame)
            {
                if (options != null && options.IsOpen) options.Close();
                else if (startPanel != null) HideStart();
            }
            if (friendList != null && Time.unscaledTime >= nextFriendRefresh) RefreshFriends();

            // 메인메뉴만 떠 있을 때 키보드로 고른다.
            bool menuActive = startPanel == null && (options == null || !options.IsOpen);
            if (!menuActive) return;
            if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) Select((selected + rows.Length - 1) % rows.Length);
            else if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) Select((selected + 1) % rows.Length);
            else if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) Activate(selected);
        }

        /// <summary>참가하기: 방을 연 스팀 친구를 누르거나 방장 IP 주소를 적고 참가한다.</summary>
        void ShowJoin()
        {
            if (startPanel != null) return;
            message.text = "";
            mainMenu.gameObject.SetActive(false);
            startPanel = kit.Stretch(root, "JoinPanel");
            var shade = kit.Box(startPanel, "Shade", Vector2.zero, Vector2.zero, new Color(0.004f, 0.016f, 0.13f, 0.45f), true);
            shade.rectTransform.anchorMin = Vector2.zero;
            shade.rectTransform.anchorMax = Vector2.one;
            const float w = 236, h = 226;
            var window = kit.Window(startPanel, "Window", Vector2.zero, new Vector2(w, h), "참가하기");
            MenuKit.Center(window, -6);
            // 위: 방을 연 스팀 친구 (누르면 바로 참가). 아래: IP 주소로 참가.
            kit.Label(window, "FriendLabel", new Vector2(20, h - 40), new Vector2(w - 40, 12), "스팀 친구 방", TextAnchor.MiddleLeft, MenuKit.SmallSize, MenuKit.DimText);
            friendList = kit.Rect(window, "Friends", new Vector2(20, 94), new Vector2(w - 40, MaxFriendRows * 23));
            friendKey = null;
            RefreshFriends();
            kit.DotLine(window, "Line", new Vector2(20, 88), w - 40);
            kit.Label(window, "JoinLabel", new Vector2(20, 72), new Vector2(w - 40, 12), "방장 IP 주소로 참가", TextAnchor.MiddleLeft, MenuKit.SmallSize, MenuKit.DimText);
            address = kit.Input(window, "Address", new Vector2(20, 50), new Vector2(w - 98, 18), SessionLaunch.Address);
            kit.Button(window, "Join", new Vector2(w - 72, 49), new Vector2(52, 20), "참가", Join);
            kit.Button(window, "Back", new Vector2((w - 84) / 2f, 14), new Vector2(84, 20), "뒤로", HideStart);
        }

        /// <summary>방을 연 스팀 친구 목록을 2초마다 다시 그린다 (바뀐 것이 있을 때만).</summary>
        void RefreshFriends()
        {
            nextFriendRefresh = Time.unscaledTime + 2f;
            if (friendList == null) return;
            var rooms = SteamNet.FriendRooms();
            string key = SteamNet.Available ? "s" : "x";
            foreach (var r in rooms) key += "|" + r.Lobby.Id.Value;
            if (key == friendKey) return;
            friendKey = key;
            for (int i = friendList.childCount - 1; i >= 0; i--) Destroy(friendList.GetChild(i).gameObject);

            float rowW = friendList.sizeDelta.x;
            float top = MaxFriendRows * 23;
            if (!SteamNet.Available || rooms.Count == 0)
            {
                string text = SteamNet.Available ? "방을 연 친구가 없다.\n친구가 '시작하기'를 누르면 여기에 보인다." : "스팀이 꺼져 있어 IP로만 참가할 수 있다.";
                var t = kit.Label(friendList, "Empty", new Vector2(0, top - 30), new Vector2(rowW, 28), text, TextAnchor.UpperLeft, MenuKit.SmallSize, MenuKit.LabelText);
                t.horizontalOverflow = HorizontalWrapMode.Wrap;
                t.lineSpacing = 1.15f;
                return;
            }
            for (int i = 0; i < rooms.Count && i < MaxFriendRows; i++)
            {
                var room = rooms[i];
                kit.Button(friendList, "Friend" + i, new Vector2(0, top - 23 * (i + 1)), new Vector2(rowW, 20), room.Name + " 의 방", () => JoinFriend(room));
            }
        }

        void JoinFriend(SteamNet.FriendRoom room)
        {
            if (!HubReady()) return;
            HideStart();
            message.text = room.Name + " 의 방에 들어가는 중…";
            SteamNet.Join(room.Lobby, room.Name);
        }

        void HideStart()
        {
            if (startPanel != null) Destroy(startPanel.gameObject);
            startPanel = null;
            friendList = null;
            mainMenu.gameObject.SetActive(true);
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
