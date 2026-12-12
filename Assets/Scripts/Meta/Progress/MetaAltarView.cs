using System.Collections.Generic;
using AstralKin.GameUI;
using AstralKin.Inventory;
using AstralKin.Map;
using AstralKin.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AstralKin.Meta
{
    /// <summary>
    /// 별빛 제단의 '맵' 창, '승천' 창, '도감' 창 (테스트 기획 9장, Q28~Q31). 예전 IMGUI 임시 화면(MetaView)을 픽셀 UI로 바꿨다 (NK 12/8).
    /// 12/9 NK: 별빛 나무·맵·승천·도감은 탭으로 묶지 않고 따로 된 창이다. 한 번에 한 창만 보인다.
    /// 메뉴와 같은 MenuKit 금빛 창(12/8 SH 'C 금빛 장식')에 640×360 기준으로 그린다. 글자는 Galmuri(UiFont).
    /// - 맵: 왼쪽은 맵 길(1~5맵, 블랙홀 메달)과 다음 맵 열기, 오른쪽은 마을 하늘 밝기.
    /// - 승천 (12/9 NK: 출발 포털 옆 오브젝트에서 연다. 승천 단계는 엔딩 뒤에 열린다): 왼쪽은 단계 고르기와 그 단계의 암흑성, 오른쪽은 규칙 20개.
    /// - 도감 (12/10 NK: 탭으로 나눈다): 맨 위에 탭(아이템 / 몹 / 보스 / 히든 진화), 그 아래 기록 숫자.
    ///   아이템 탭은 창을 다 쓰는 아이템 칸(얻어 본 것만 그림이 보인다). 마우스를 칸에 올리면 설명 창이 뜬다 (12/10 NK: 아래 설명 칸은 없앴다).
    ///   몹 탭 (12/12 NK): 1~5맵 줄마다 몹 7칸. 안 잡은 몹은 어두운 실루엣.
    ///   보스 탭 (12/12 NK: 아이템처럼 칸으로, 칸은 더 크게): 맵마다 후보 3칸(블랙홀 1칸). 안 잡은 보스는 스포일러가 되지 않게 '?'로 완전히 가린다.
    /// - 사는 것(맵 열기)과 승천 바꾸기는 판 밖에서만 된다. 판 중에는 보기만 한다.
    /// - 여는 곳: 맵은 마을 게시판(F), 승천은 출발 포털 옆 승천 오브젝트(F, HubAscensionAltar), 도감은 ESC 메뉴의 '도감' 버튼.
    /// - ESC나 F2로 닫는다 (F2는 MetaView가 받는다). ESC 메뉴에서 연 도감을 닫으면 ESC 메뉴로 돌아간다.
    /// TEMP: 그림은 픽셀랩 임시 그림이다 (Art/UI/Meta/Resources/MetaUI_TEMP). 같은 이름의 그림으로 바꾸면 그대로 들어간다.
    ///       그림이 없으면 색 상자로 대신 그린다. 위치·색은 느낌 보기용 임시값이다. 최종 UI 그림은 SH가 정한다.
    /// </summary>
    public class MetaAltarView : MonoBehaviour
    {
        public enum Page { Maps, Codex, Ascension }

        static MetaAltarView instance;

        const string ArtFolder = "MetaUI_TEMP/";
        const int Body = UiFont.Body, Small = UiFont.Small;
        const float SlotStep = 34f;
        const int CodexColumns = 17; // 12/10 NK: 아이템 칸을 창 폭만큼 넓힌다 (예전 한 줄 10칸)
        const float GridH = 204f; // 칸 6줄 (예전 4줄. 12/10 NK: 아래 설명 칸을 빼고 그만큼 늘린다)
        static readonly string[] CodexTabNames = { "아이템", "몹", "보스", "히든 진화" };
        const int TabItems = 0, TabMobs = 1, TabBosses = 2, TabHidden = 3;
        const float MobCell = 46f, MobStep = 48f, BossCell = 60f, BossGap = 6f;

        static readonly Color Good = MenuKit.Hex(0x92E8FA);
        static readonly Color Warn = MenuKit.Hex(0xED967D);
        static readonly Color Locked = new Color(0.22f, 0.22f, 0.36f, 1f);
        static readonly Color Unseen = new Color(0.1f, 0.1f, 0.24f, 1f);
        static readonly Color LineOn = MenuKit.Hex(0xF0BE55);
        static readonly Color LineOff = MenuKit.Hex(0x2A2760);
        static readonly int[] GradeColors = { 0xC0C1DB, 0x6FA0E3, 0xF0BE55, 0xC683ED };
        static readonly string[] GradeNames = { "일반", "희귀", "전설", "신화" };

        MenuKit kit;
        CanvasScaler scaler;
        GameObject canvasGo;
        RectTransform root, mapsPage, codexPage, ascPage;
        Text starlightLabel, noteLabel, ascNoteLabel;
        bool open;
        Page page;
        PlayerMotor lockedMotor;
        readonly Dictionary<string, Sprite> art = new Dictionary<string, Sprite>();

        // 맵과 승천
        class MapWidget { public int Map; public Image Icon, Lock, Boss; public Text Name, State; }
        readonly List<MapWidget> maps = new List<MapWidget>();
        readonly List<Image> mapLines = new List<Image>();
        Text nextMapLabel;
        Button nextMapButton;
        Text nextMapButtonText;
        readonly List<Image> skyStars = new List<Image>();
        Text skyLabel, ascLevel, ascRange;
        Image ascCrest, ascLock;
        Button ascMinus, ascPlus;
        readonly List<Text> ruleRows = new List<Text>();
        // 승천 창의 암흑성 (12/9 NK)
        readonly List<Image> darkIcons = new List<Image>();
        Text darkSummary, darkText;

        // 도감
        class SlotWidget { public ItemData Item; public Image Frame, Icon; }
        readonly List<SlotWidget> slots = new List<SlotWidget>();
        // 몹·보스 칸 (12/12 NK)
        class CreatureCell { public string Key; public bool Boss; public Image Frame, Icon; public Text Mark; }
        readonly List<CreatureCell> mobCells = new List<CreatureCell>();
        readonly List<CreatureCell> bossCells = new List<CreatureCell>();
        readonly List<Text> mobRowLabels = new List<Text>();
        readonly List<Text> bossGroupLabels = new List<Text>();
        readonly Button[] codexTabs = new Button[CodexTabNames.Length];
        readonly RectTransform[] codexTabPages = new RectTransform[CodexTabNames.Length];
        int codexTab;
        Text hiddenSub;
        Text statRuns, statItems, statMobs, statBosses, statForms;
        RectTransform hiddenList;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            var go = new GameObject("MetaAltarView (맵·승천·도감)");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<MetaAltarView>();
        }

        public static bool IsOpen => instance != null && instance.open;

        public static void Open(Page page)
        {
            if (instance == null) return;
            instance.page = page;
            if (page == Page.Codex) instance.codexTab = 0; // 도감은 늘 아이템 탭부터 연다
            instance.SetOpen(true);
            instance.ShowPage();
        }

        public static void Close()
        {
            if (instance != null) instance.SetOpen(false);
        }

        void OnEnable()
        {
            MetaSave.Changed += Refresh;
            HiddenUnlocks.Changed += Refresh;
        }

        void OnDisable()
        {
            MetaSave.Changed -= Refresh;
            HiddenUnlocks.Changed -= Refresh;
        }

        static bool InRun
        {
            get
            {
                var run = RunDirector.Instance;
                return run != null && run.CurrentPhase != RunDirector.Phase.Idle;
            }
        }

        void SetOpen(bool value)
        {
            if (open == value) return;
            open = value;
            if (open)
            {
                if (canvasGo == null) Build();
                MenuKit.EnsureEventSystem();
                canvasGo.SetActive(true);
                // 화면이 열려 있는 동안은 캐릭터가 움직이거나 공격하지 않는다
                var motor = PlayerMotor.Local;
                if (motor != null && motor.InputEnabled)
                {
                    motor.InputEnabled = false;
                    lockedMotor = motor;
                }
            }
            else
            {
                if (canvasGo != null) canvasGo.SetActive(false);
                if (lockedMotor != null && !lockedMotor.IsDowned) lockedMotor.InputEnabled = true;
                lockedMotor = null;
            }
        }

        void Update()
        {
            if (!open) return;
            MenuKit.UpdateScale(scaler);
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) SetOpen(false);
        }

        // ---------- 그림 ----------

        /// <summary>Resources/MetaUI_TEMP의 그림. 없으면 null (색 상자로 대신 그린다).</summary>
        Sprite Art(string name)
        {
            if (art.TryGetValue(name, out var s)) return s;
            s = Resources.Load<Sprite>(ArtFolder + "UI_Meta_" + name + "_TEMP");
            art[name] = s;
            return s;
        }

        Sprite MapArt(int map) => Art("Map" + Mathf.Clamp(map, 1, MetaRules.LastMap));

        // ---------- 만들기 ----------

        Text Label(Transform parent, string name, Vector2 pos, Vector2 size, string text, TextAnchor anchor = TextAnchor.MiddleLeft, int fontSize = Small, Color? color = null, bool bold = false) =>
            kit.Label(parent, name, pos, size, text, anchor, fontSize, color, bold);

        /// <summary>테두리 그림 칸 (9-slice). 그림이 없으면 테두리 있는 색 상자.</summary>
        Image Panel(Transform parent, string name, Vector2 pos, Vector2 size) =>
            kit.Skin(parent, name, pos, size, Art("Panel"), MenuKit.Back);

        Image Icon(Transform parent, string name, Vector2 pos, Sprite sprite, Color fallback)
        {
            var img = kit.Picture(parent, name, pos, sprite);
            img.rectTransform.sizeDelta = new Vector2(32, 32);
            if (sprite == null) img.color = fallback;
            return img;
        }

        void Build()
        {
            kit = new MenuKit();
            canvasGo = new GameObject("AltarCanvas");
            canvasGo.transform.SetParent(transform, false);
            root = MenuKit.MakeCanvas(canvasGo, 500, out scaler); // HUD·인벤토리보다 위 (별빛 나무와 같은 층)

            var shade = kit.Box(root, "Shade", Vector2.zero, Vector2.zero, MenuKit.Shade, true);
            shade.rectTransform.anchorMin = new Vector2(-2f, -2f);
            shade.rectTransform.anchorMax = new Vector2(3f, 3f);
            // 12/9 NK: 맵·승천·도감은 탭으로 묶지 않고 따로 된 창이다 (별빛 나무도 따로).
            // 금빛 창 + 리본 제목. 창 안 좌표는 창의 왼쪽 아래 기준 (창 632×344, 테두리 14).
            mapsPage = kit.Window(root, "MapsWindow", new Vector2(4, 4), new Vector2(632, 344), "맵");
            starlightLabel = Label(mapsPage, "Starlight", new Vector2(16, 300), new Vector2(140, 14), "", TextAnchor.MiddleLeft, Body, MenuKit.Cyan);
            HoverTip.Add(kit, starlightLabel, root, MetaRules.CurrencyTipTitle, MetaRules.CurrencyTip); // 12/9 NK: 마우스를 올리면 별빛 설명
            noteLabel = Label(mapsPage, "Note", new Vector2(300, 300), new Vector2(222, 14), "", TextAnchor.MiddleRight, Small, Warn);
            kit.Button(mapsPage, "Close", new Vector2(530, 297), new Vector2(86, 20), "닫기 (ESC)", () => SetOpen(false));
            kit.DotLine(mapsPage, "HeadLine", new Vector2(16, 292), 600);
            BuildMaps(mapsPage);

            codexPage = kit.Window(root, "CodexWindow", new Vector2(4, 4), new Vector2(632, 344), "도감");
            kit.Button(codexPage, "Close", new Vector2(530, 297), new Vector2(86, 20), "닫기 (ESC)", () => SetOpen(false));
            kit.DotLine(codexPage, "HeadLine", new Vector2(16, 292), 600);
            BuildCodex(codexPage);

            // 승천 창 (12/9 NK: 출발 포털 옆 오브젝트에서 연다)
            ascPage = kit.Window(root, "AscensionWindow", new Vector2(4, 4), new Vector2(632, 344), "승천");
            ascNoteLabel = Label(ascPage, "Note", new Vector2(300, 300), new Vector2(222, 14), "", TextAnchor.MiddleRight, Small, Warn);
            kit.Button(ascPage, "Close", new Vector2(530, 297), new Vector2(86, 20), "닫기 (ESC)", () => SetOpen(false));
            kit.DotLine(ascPage, "HeadLine", new Vector2(16, 292), 600);
            BuildAscension(ascPage);

            canvasGo.SetActive(false);
        }

        // ---- 맵과 승천 ----

        /// <summary>맵 메달 자리 (왼쪽 칸 안, 메달 왼쪽 아래). 뱀 모양: 위 줄 1·2·3맵, 아래 줄 블랙홀·5·4맵.</summary>
        static Vector2 MapSlot(int map)
        {
            int i = map - 1;
            bool top = i < 3;
            int col = top ? i : 5 - i;
            return new Vector2(38 + col * 96, top ? 170 : 74);
        }

        void BuildMaps(RectTransform pageRoot)
        {
            // 왼쪽: 맵 길
            var left = Panel(pageRoot, "MapPanel", new Vector2(12, 16), new Vector2(300, 270)).transform;
            Label(left, "Head", new Vector2(14, 244), new Vector2(272, 14), "맵 길", TextAnchor.MiddleLeft, Body, MenuKit.Gold, true);
            Label(left, "Sub", new Vector2(14, 230), new Vector2(272, 12), "한 판은 열린 마지막 맵까지 이어진다", TextAnchor.MiddleLeft, Small, MenuKit.DimText);

            // 메달 사이 별자리 선 (1→2→3, 3→4 아래로, 4→5→블랙홀)
            for (int m = 1; m < MetaRules.LastMap; m++)
            {
                Vector2 a = MapSlot(m) + new Vector2(16, 16), b = MapSlot(m + 1) + new Vector2(16, 16);
                var min = Vector2.Min(a, b);
                var size = new Vector2(Mathf.Max(2f, Mathf.Abs(b.x - a.x)), Mathf.Max(2f, Mathf.Abs(b.y - a.y)));
                mapLines.Add(kit.Box(left, "Line" + m, min - new Vector2(size.x <= 2f ? 1f : 0f, size.y <= 2f ? 1f : 0f), size, LineOff));
            }
            for (int m = 1; m <= MetaRules.LastMap; m++)
            {
                var p = MapSlot(m);
                var w = new MapWidget { Map = m };
                w.Icon = Icon(left, "Map" + m, p, MapArt(m), MenuKit.Back);
                w.Lock = Icon(w.Icon.transform, "Lock", new Vector2(8, 8), Art("Lock"), Locked);
                w.Lock.rectTransform.sizeDelta = new Vector2(16, 16); // TEMP: 작은 자물쇠 (32px 그림을 반으로 줄여 놓는다)
                w.Boss = Icon(w.Icon.transform, "Boss", new Vector2(20, 20), Art("Boss"), Warn);
                w.Boss.rectTransform.sizeDelta = new Vector2(16, 16);
                w.Name = Label(left, "Name" + m, p + new Vector2(-32, -15), new Vector2(96, 12), MetaRules.MapName(m), TextAnchor.MiddleCenter, Body, MenuKit.TextColor, true);
                w.State = Label(left, "State" + m, p + new Vector2(-32, -28), new Vector2(96, 12), ThemeName(m), TextAnchor.MiddleCenter, Small, MenuKit.DimText);
                maps.Add(w);
            }

            // 다음 맵 열기
            nextMapLabel = Label(left, "NextMap", new Vector2(14, 12), new Vector2(186, 26), "", TextAnchor.MiddleLeft, Small, MenuKit.TextColor);
            nextMapLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
            nextMapButton = kit.Button(left, "OpenMap", new Vector2(204, 14), new Vector2(82, 22), "", () => { if (!InRun) MetaSave.TryOpenNextMap(); });
            nextMapButtonText = nextMapButton.GetComponentInChildren<Text>();

            // 오른쪽: 마을 하늘 밝기 (승천은 12/9 NK부터 따로 된 창: 출발 포털 옆 승천 오브젝트에서 연다)
            var right = Panel(pageRoot, "SkyPanel", new Vector2(320, 16), new Vector2(300, 270)).transform;
            Label(right, "Head", new Vector2(14, 244), new Vector2(272, 14), "마을 하늘", TextAnchor.MiddleLeft, Body, MenuKit.Gold, true);
            skyLabel = Label(right, "Sky", new Vector2(14, 230), new Vector2(272, 12), "", TextAnchor.MiddleLeft, Small, MenuKit.DimText);
            for (int i = 0; i < MetaRules.TrueEndingAscension; i++)
                skyStars.Add(Icon(right, "SkyStar" + i, new Vector2(14 + i * 28, 198), Art("StarOff"), LineOff)); // 글자 아래 줄에 둔다 (옆에 두면 "첫 엔딩" 글자와 겹쳤다)
            skyStars.ForEach(s => s.rectTransform.sizeDelta = new Vector2(24, 24)); // TEMP: 작게 (그림 32px)
            foreach (var s in skyStars) s.rectTransform.anchoredPosition += new Vector2(0, 4);
            kit.DotLine(right, "SkyLine", new Vector2(14, 192), 272);
            var skyNote = Label(right, "SkyNote", new Vector2(14, 114), new Vector2(272, 72),
                "블랙홀을 깰 때마다 마을 하늘이 밝아진다.\n\n승천은 출발 포털 옆 암흑성에서 고른다. 블랙홀을 처음 깨면 열린다.",
                TextAnchor.UpperLeft, Small, MenuKit.DimText);
            skyNote.horizontalOverflow = HorizontalWrapMode.Wrap;
        }

        // ---- 승천 (12/9 NK: 따로 된 창) ----

        /// <summary>승천 창의 암흑성 그림 자리: 암흑성 3개, 중력 암흑성, 블랙홀 핵.</summary>
        static readonly DarkStarKind[] DarkIconKinds = { DarkStarKind.Base, DarkStarKind.Base, DarkStarKind.Base, DarkStarKind.Gravity, DarkStarKind.Core };

        void BuildAscension(RectTransform pageRoot)
        {
            // 왼쪽: 단계 고르기 + 그 단계의 암흑성
            var left = Panel(pageRoot, "LevelPanel", new Vector2(12, 16), new Vector2(300, 270)).transform;
            Label(left, "Head", new Vector2(14, 244), new Vector2(272, 14), "승천 단계", TextAnchor.MiddleLeft, Body, MenuKit.Gold, true);
            Label(left, "Sub", new Vector2(14, 230), new Vector2(272, 12), "고른 단계로 깨면 다음 단계가 열린다", TextAnchor.MiddleLeft, Small, MenuKit.DimText);

            ascCrest = Icon(left, "Crest", new Vector2(14, 186), Art("Ascension"), MenuKit.Gold);
            ascLock = Icon(ascCrest.transform, "Lock", new Vector2(8, 8), Art("Lock"), Locked);
            ascLock.rectTransform.sizeDelta = new Vector2(16, 16);
            ascLevel = Label(left, "Level", new Vector2(54, 204), new Vector2(150, 16), "", TextAnchor.MiddleLeft, Body, MenuKit.Gold, true);
            ascRange = Label(left, "Range", new Vector2(54, 186), new Vector2(232, 12), "", TextAnchor.MiddleLeft, Small, MenuKit.DimText);
            ascMinus = kit.Button(left, "Minus", new Vector2(222, 202), new Vector2(30, 20), "-", () => { if (!InRun) MetaSave.SelectAscension(MetaSave.RunAscension - 1); });
            ascPlus = kit.Button(left, "Plus", new Vector2(256, 202), new Vector2(30, 20), "+", () => { if (!InRun) MetaSave.SelectAscension(MetaSave.RunAscension + 1); });

            // 암흑성: 고른 단계에서 궤도에 박히는 것 (그림은 코드로 찍은 임시 도트)
            kit.DotLine(left, "DarkLine", new Vector2(14, 178), 272);
            Label(left, "DarkHead", new Vector2(14, 160), new Vector2(120, 14), "암흑성", TextAnchor.MiddleLeft, Body, DarkStarArt_TEMP.Tint, true);
            darkSummary = Label(left, "DarkSummary", new Vector2(14, 146), new Vector2(272, 12), "", TextAnchor.MiddleLeft, Small, MenuKit.TextColor);
            for (int i = 0; i < DarkIconKinds.Length; i++)
            {
                var img = kit.Picture(left, "DarkIcon" + i, new Vector2(14 + i * 38, 108), DarkStarArt_TEMP.Icon(DarkIconKinds[i]));
                img.rectTransform.sizeDelta = new Vector2(32, 32); // 16px 그림을 2배로 (정수배)
                darkIcons.Add(img);
            }
            darkText = Label(left, "DarkText", new Vector2(14, 14), new Vector2(272, 88), "", TextAnchor.UpperLeft, Small, MenuKit.DimText);
            darkText.horizontalOverflow = HorizontalWrapMode.Wrap;

            // 오른쪽: 규칙 목록 (휠·끌기로 굴린다)
            var right = Panel(pageRoot, "RulePanel", new Vector2(320, 16), new Vector2(300, 270)).transform;
            Label(right, "Head", new Vector2(14, 244), new Vector2(272, 14), "규칙", TextAnchor.MiddleLeft, Body, MenuKit.Gold, true);
            Label(right, "Sub", new Vector2(14, 230), new Vector2(272, 12), "단계 N이면 규칙 1~N이 모두 켜진다", TextAnchor.MiddleLeft, Small, MenuKit.DimText);
            kit.DotLine(right, "RuleLine", new Vector2(14, 224), 272);
            var list = ScrollList(right, "Rules", new Vector2(10, 12), new Vector2(280, 208));
            for (int rule = 1; rule <= MetaRules.MaxAscension; rule++)
            {
                var t = ListRow(list, "Rule" + rule);
                ruleRows.Add(t);
            }
        }

        static string ThemeName(int map)
        {
            var theme = AstralKin.Rooms.DungeonThemeSet.Get(map - 1);
            if (theme == null || string.IsNullOrEmpty(theme.displayName)) return "";
            string n = theme.displayName;
            int dot = n.IndexOf('·');
            n = dot > 0 ? n.Substring(0, dot).Trim() : n; // "블랙홀 · 사건의 지평선" → "블랙홀"
            return n == MetaRules.MapName(map) ? "" : n;   // 맵 이름과 같으면 두 번 쓰지 않는다
        }

        /// <summary>위아래로 굴리는 목록. 줄은 VerticalLayout으로 쌓고 글이 길면 줄을 바꾼다.</summary>
        RectTransform ScrollList(Transform parent, string name, Vector2 pos, Vector2 size)
        {
            var viewport = kit.Rect(parent, name, pos, size);
            viewport.gameObject.AddComponent<RectMask2D>();
            var catcher = viewport.gameObject.AddComponent<Image>(); // 빈 곳에서도 휠·끌기를 받는다
            catcher.color = Color.clear;
            var content = kit.Rect(viewport, "Content", Vector2.zero, new Vector2(size.x, 0));
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0, 1);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(0, 0);
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            layout.spacing = 2f;
            layout.padding = new RectOffset(4, 6, 2, 2);
            var fit = content.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.inertia = false;
            scroll.scrollSensitivity = 24f;
            return content;
        }

        Text ListRow(RectTransform list, string name)
        {
            var t = Label(list, name, Vector2.zero, new Vector2(10, 12), "", TextAnchor.UpperLeft, Small);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            return t;
        }

        // ---- 도감 ----

        void BuildCodex(RectTransform pageRoot)
        {
            // 맨 위: 탭 (12/10 NK: 보스·히든 진화를 아이템 옆에서 빼서 따로 된 탭으로 옮긴다. 12/12 NK: 몹 탭 추가)
            const float tabW = 100f, tabGap = 4f;
            for (int i = 0; i < codexTabs.Length; i++)
            {
                int index = i;
                codexTabs[i] = kit.Tab(pageRoot, "Tab" + i, new Vector2(16 + i * (tabW + tabGap), 298), new Vector2(tabW, 18), CodexTabNames[i], () => ShowCodexTab(index));
            }

            // 탭 아래: 기록 숫자 (어느 탭에서나 보인다)
            var book = Icon(pageRoot, "Book", new Vector2(16, 268), Art("Codex"), MenuKit.Gold);
            book.rectTransform.sizeDelta = new Vector2(16, 16); // TEMP: 32px 그림을 반으로
            statRuns = Label(pageRoot, "Runs", new Vector2(38, 269), new Vector2(80, 14), "", TextAnchor.MiddleLeft, Body);
            statItems = Label(pageRoot, "Items", new Vector2(120, 269), new Vector2(122, 14), "", TextAnchor.MiddleLeft, Body);
            statMobs = Label(pageRoot, "Mobs", new Vector2(245, 269), new Vector2(102, 14), "", TextAnchor.MiddleLeft, Body);
            statBosses = Label(pageRoot, "Bosses", new Vector2(350, 269), new Vector2(102, 14), "", TextAnchor.MiddleLeft, Body);
            statForms = Label(pageRoot, "Forms", new Vector2(455, 269), new Vector2(161, 14), "", TextAnchor.MiddleLeft, Body);

            for (int i = 0; i < codexTabPages.Length; i++) codexTabPages[i] = kit.Stretch(pageRoot, "TabPage" + i);
            BuildCodexItems(codexTabPages[TabItems]);
            BuildCodexMobs(codexTabPages[TabMobs]);
            BuildCodexBosses(codexTabPages[TabBosses]);
            BuildCodexHidden(codexTabPages[TabHidden]);
        }

        void BuildCodexItems(RectTransform tabRoot)
        {
            // 아이템 칸: 창 폭을 다 쓴다 (제목은 탭이 대신한다)
            // 12/10 NK: 아래 설명 칸을 없애고 그 자리까지 아이템 칸으로 쓴다. 설명은 마우스를 올리면 뜬다.
            const float panelH = 246f;
            var panel = Panel(tabRoot, "ItemPanel", new Vector2(12, 16), new Vector2(608, panelH)).transform;
            var items = CodexItems();
            int rows = Mathf.CeilToInt(items.Count / (float)CodexColumns);
            float gridW = CodexColumns * SlotStep;
            var viewport = kit.Rect(panel, "Grid", new Vector2(Mathf.Floor((608 - gridW) / 2f), Mathf.Floor((panelH - GridH) / 2f)), new Vector2(gridW, GridH));
            viewport.gameObject.AddComponent<RectMask2D>();
            var catcher = viewport.gameObject.AddComponent<Image>();
            catcher.color = Color.clear;
            float contentH = Mathf.Max(GridH, rows * SlotStep);
            var grid = kit.Rect(viewport, "Content", new Vector2(0, GridH - contentH), new Vector2(gridW, contentH));
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = grid;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.inertia = false;
            scroll.scrollSensitivity = SlotStep;
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                var pos = new Vector2((i % CodexColumns) * SlotStep, contentH - (i / CodexColumns + 1) * SlotStep);
                var w = new SlotWidget { Item = it };
                w.Frame = kit.Skin(grid, "Slot_" + it.Id, pos, new Vector2(32, 32), Art("Slot"), MenuKit.Back, true);
                w.Icon = kit.Picture(w.Frame.transform, "Icon", Vector2.zero, it.icon);
                w.Icon.rectTransform.sizeDelta = new Vector2(32, 32);
                HoverTip.Add(kit, w.Frame, root, () => TipTitle(it), () => TipColor(it), () => TipBody(it));
                slots.Add(w);
            }
        }

        static bool Seen(ItemData it) => MetaSave.Data.seenItems.Contains(it.Id);

        static string TipTitle(ItemData it) =>
            Seen(it) ? $"{it.displayName}  [{GradeNames[Mathf.Clamp((int)it.grade, 0, 3)]}]" : "???";

        static Color TipColor(ItemData it) =>
            Seen(it) ? MenuKit.Hex(GradeColors[Mathf.Clamp((int)it.grade, 0, 3)]) : MenuKit.DimText;

        static string TipBody(ItemData it) =>
            Seen(it) ? (it.SummaryText ?? "").Trim().Replace("\r", "") : "아직 얻지 못했다.";

        void BuildCodexMobs(RectTransform tabRoot)
        {
            // 몹 (12/12 NK): 1~5맵 한 줄씩, 줄마다 몹 6종 + 엘리트 (CodexMobs 순서). 블랙홀 몹은 1~5맵 몹의 색만 바꾼 것이라 뺀다.
            const float panelH = 246f;
            var panel = Panel(tabRoot, "MobPanel", new Vector2(12, 16), new Vector2(608, panelH)).transform;
            var book = CodexMobs.Load();
            if (book == null) return;
            const int rows = 5, cols = 7;
            const float labelW = 64f;
            float gridW = labelW + cols * MobStep;
            float x0 = Mathf.Floor((608 - gridW) / 2f);
            float y0 = Mathf.Floor((panelH - rows * MobStep) / 2f);
            var colInRow = new int[rows + 1];
            for (int r = 0; r < rows; r++)
            {
                float y = y0 + (rows - 1 - r) * MobStep + 1;
                mobRowLabels.Add(Label(panel, "Row" + (r + 1), new Vector2(x0, y + 16), new Vector2(labelW - 4, 14), "", TextAnchor.MiddleLeft, Body, MenuKit.Gold));
            }
            foreach (var m in book.mobs)
            {
                if (m == null || m.floor < 1 || m.floor > rows || colInRow[m.floor] >= cols) continue;
                int c = colInRow[m.floor]++;
                var pos = new Vector2(x0 + labelW + c * MobStep, y0 + (rows - m.floor) * MobStep + 1);
                var entry = m;
                var cell = Cell(panel, "Mob_" + m.Key, pos, MobCell, m.sprite);
                cell.Key = m.Key;
                HoverTip.Add(kit, cell.Frame, root,
                    () => Codex.KilledMob(entry.Key) ? entry.displayName : "???",
                    () => Codex.KilledMob(entry.Key) ? MenuKit.TextColor : MenuKit.DimText,
                    () => $"{MetaRules.MapName(entry.floor)} {Codex.RoleName(entry.role)}" + (Codex.KilledMob(entry.Key) ? "" : "\n아직 잡지 못했다."));
                mobCells.Add(cell);
            }
        }

        void BuildCodexBosses(RectTransform tabRoot)
        {
            // 보스 (12/12 NK: 아이템처럼 칸으로, 수가 적으니 칸은 더 크게): 맵마다 후보 3칸, 블랙홀 1칸. 위 줄 1·2·3맵, 아래 줄 4·5맵·블랙홀.
            var panel = Panel(tabRoot, "BossPanel", new Vector2(12, 16), new Vector2(608, 246)).transform;
            var list = Codex.Bosses();
            const float groupW = 200f;
            for (int m = 1; m <= MetaRules.LastMap; m++)
            {
                int i = m - 1;
                float gx = 4 + (i % 3) * groupW;
                float cellY = i < 3 ? 152f : 46f;
                bossGroupLabels.Add(Label(panel, "Map" + m, new Vector2(gx, cellY + BossCell + 6), new Vector2(groupW, 14), "", TextAnchor.MiddleCenter, Body, MenuKit.Gold));
                var group = list.FindAll(e => e.Map == m);
                float rowW = group.Count * BossCell + Mathf.Max(0, group.Count - 1) * BossGap;
                float cx = gx + Mathf.Floor((groupW - rowW) / 2f);
                for (int k = 0; k < group.Count; k++)
                {
                    var b = group[k];
                    var cell = Cell(panel, "Boss_" + b.Key, new Vector2(cx + k * (BossCell + BossGap), cellY), BossCell, b.Prefab.Visual != null ? b.Prefab.Visual.sprite : null);
                    cell.Key = b.Key;
                    cell.Boss = true;
                    HoverTip.Add(kit, cell.Frame, root,
                        () => Codex.KilledBoss(b.Key) ? b.Prefab.DisplayName : "???",
                        () => Codex.KilledBoss(b.Key) ? MenuKit.Gold : MenuKit.DimText,
                        () => $"{MetaRules.MapName(b.Map)} 보스" + (Codex.KilledBoss(b.Key) ? "" : "\n아직 잡지 못했다."));
                    bossCells.Add(cell);
                }
            }
        }

        /// <summary>몹·보스 칸 하나: 테두리 칸 + 가운데 그림 + 가렸을 때의 '?'.</summary>
        CreatureCell Cell(Transform parent, string name, Vector2 pos, float size, Sprite sprite)
        {
            var c = new CreatureCell();
            c.Frame = kit.Skin(parent, name, pos, new Vector2(size, size), Art("Slot"), MenuKit.Back, true);
            c.Icon = kit.Picture(c.Frame.transform, "Icon", Vector2.zero, sprite);
            c.Icon.enabled = sprite != null;
            FitPicture(c.Icon, size, 2f);
            c.Mark = Label(c.Frame.transform, "Mark", Vector2.zero, new Vector2(size, size), "?", TextAnchor.MiddleCenter, Body, MenuKit.DimText, true);
            c.Mark.gameObject.SetActive(false);
            return c;
        }

        /// <summary>그림을 칸 가운데에 맞춘다. 작으면 정수배로 키우고, 크면 1/2·1/3…로 줄인다 (도트가 덜 뭉개지게).</summary>
        static void FitPicture(Image img, float cell, float pad)
        {
            if (img.sprite == null) return;
            var size = img.sprite.rect.size;
            float box = cell - pad * 2f;
            float longest = Mathf.Max(size.x, size.y);
            float k = longest <= box ? Mathf.Max(1f, Mathf.Floor(box / longest)) : 1f / Mathf.Ceil(longest / box);
            var drawn = new Vector2(Mathf.Round(size.x * k), Mathf.Round(size.y * k));
            img.rectTransform.sizeDelta = drawn;
            img.rectTransform.anchoredPosition = new Vector2(Mathf.Floor((cell - drawn.x) / 2f), Mathf.Floor((cell - drawn.y) / 2f));
        }

        void BuildCodexHidden(RectTransform tabRoot)
        {
            // 히든 진화: 지금 캐릭터의 히든 형태와 여는 법 (모르는 것은 ???)
            var panel = Panel(tabRoot, "HiddenPanel", new Vector2(12, 16), new Vector2(608, 246)).transform;
            Label(panel, "Head", new Vector2(14, 220), new Vector2(300, 14), "히든 진화", TextAnchor.MiddleLeft, Body, MenuKit.Gold, true);
            Icon(panel, "HiddenIcon", new Vector2(578, 219), Art("Hidden"), Locked).rectTransform.sizeDelta = new Vector2(16, 16);
            hiddenSub = Label(panel, "Sub", new Vector2(14, 206), new Vector2(580, 12), "", TextAnchor.MiddleLeft, Small, MenuKit.DimText);
            kit.DotLine(panel, "Line", new Vector2(14, 198), 580);
            hiddenList = ScrollList(panel, "Hidden", new Vector2(10, 10), new Vector2(588, 184));
        }

        void ShowCodexTab(int index)
        {
            codexTab = Mathf.Clamp(index, 0, codexTabPages.Length - 1);
            for (int i = 0; i < codexTabPages.Length; i++)
            {
                codexTabPages[i].gameObject.SetActive(i == codexTab);
                kit.SetTab(codexTabs[i], i == codexTab); // 고른 탭은 금색 판
            }
        }

        /// <summary>도감에 올릴 아이템: 데이터베이스 순서대로, 같은 아이템은 한 번만.</summary>
        static List<ItemData> CodexItems()
        {
            var list = new List<ItemData>();
            var db = ItemDrops.Database;
            if (db == null) db = Resources.Load<ItemDatabase>("ItemDatabase");
            if (db == null) return list;
            var seen = new HashSet<string>();
            foreach (var it in db.items)
                if (it != null && seen.Add(it.Id)) list.Add(it);
            return list;
        }

        // ---------- 다시 그리기 ----------

        void ShowPage()
        {
            if (canvasGo == null) return;
            mapsPage.gameObject.SetActive(page == Page.Maps);
            codexPage.gameObject.SetActive(page == Page.Codex);
            ascPage.gameObject.SetActive(page == Page.Ascension);
            Refresh();
        }

        void Refresh()
        {
            if (canvasGo == null || !open) return;
            starlightLabel.text = $"{MetaRules.Currency} {MetaSave.Starlight}";
            noteLabel.text = InRun ? "판 중에는 보기만 한다" : ""; // 사는 것과 승천 바꾸기는 판 밖에서
            ascNoteLabel.text = noteLabel.text;
            if (page == Page.Maps) RefreshMaps();
            else if (page == Page.Ascension) RefreshAscension();
            else RefreshCodex();
        }

        void RefreshMaps()
        {
            var data = MetaSave.Data;
            int openMaps = MetaSave.OpenMaps;
            foreach (var w in maps)
            {
                bool isOpen = w.Map <= openMaps;
                bool isNext = w.Map == openMaps + 1;
                w.Icon.color = isOpen ? Color.white : isNext ? new Color(0.62f, 0.62f, 0.75f) : new Color(0.3f, 0.3f, 0.42f);
                w.Lock.gameObject.SetActive(!isOpen);
                w.Boss.gameObject.SetActive(MetaSave.BossKilledOnce(w.Map));
                w.Name.color = isOpen ? MenuKit.TextColor : isNext ? MenuKit.Cyan : MenuKit.DimText;
                w.State.color = isOpen ? MenuKit.DimText : Locked * 1.6f;
            }
            for (int i = 0; i < mapLines.Count; i++) mapLines[i].color = i + 2 <= openMaps ? LineOn : LineOff;

            if (openMaps >= MetaRules.LastMap)
            {
                nextMapLabel.text = MetaSave.AllMapsOpenForTest ? "시험용으로 모든 맵이 열려 있다 (저장되지 않는다)." : "모든 맵이 열렸다.";
                nextMapLabel.color = MetaSave.AllMapsOpenForTest ? Warn : Good;
                nextMapButton.gameObject.SetActive(false);
            }
            else
            {
                int next = openMaps + 1;
                bool can = MetaSave.CanOpenNextMap(out string reason);
                // 값은 버튼에 쓰여 있으니 여기서는 조건만 짧게 쓴다
                nextMapLabel.text = $"{MetaRules.MapName(next)} 열기: {MetaRules.MapName(next - 1)} 보스 한 번 잡기" +
                                    (can ? "" : $"\n({reason})");
                nextMapLabel.color = can ? MenuKit.TextColor : MenuKit.DimText;
                nextMapButton.gameObject.SetActive(true);
                nextMapButton.interactable = can && !InRun;
                nextMapButtonText.text = $"열기 ({MetaRules.MapCost(next)})";
            }

            int sky = Mathf.Min(MetaRules.TrueEndingAscension, data.clears);
            skyLabel.text = $"마을 하늘 밝기 {sky}/{MetaRules.TrueEndingAscension}" + (data.sawTrueEnding ? " · 진짜 엔딩" : data.sawEnding ? " · 첫 엔딩" : "");
            var on = Art("StarOn");
            var off = Art("StarOff");
            for (int i = 0; i < skyStars.Count; i++)
            {
                bool lit = i < sky;
                if (on != null && off != null) skyStars[i].sprite = lit ? on : off;
                else skyStars[i].color = lit ? LineOn : LineOff;
            }
        }

        void RefreshAscension()
        {
            // 시험용 '승천 모두 열기'(F1)가 켜져 있으면 세이브 대신 시험값을 보여 준다
            int openLevel = MetaSave.OpenAscension;
            int selected = Mathf.Min(MetaSave.RunAscension, openLevel);
            bool opened = openLevel > 0;
            ascCrest.color = opened ? Color.white : new Color(0.3f, 0.3f, 0.42f);
            ascLock.gameObject.SetActive(!opened);
            ascLevel.text = opened ? $"다음 판 {selected}단계" : "닫혀 있다";
            ascLevel.color = opened ? MenuKit.Gold : MenuKit.DimText;
            ascRange.text = opened ? (MetaSave.AllAscensionOpenForTest ? $"시험: 0~{openLevel} 모두 열림 (저장 안 됨)" : $"열린 단계 0~{openLevel} · 내가 방을 열 때 쓰인다") : $"블랙홀을 처음 깨면 열린다 (최대 {MetaRules.MaxAscension})";
            ascMinus.gameObject.SetActive(opened);
            ascPlus.gameObject.SetActive(opened);
            ascMinus.interactable = !InRun && selected > 0;
            ascPlus.interactable = !InRun && selected < openLevel;

            // 암흑성: 고른 단계에서 궤도에 박히는 것
            int level = opened ? selected : 0;
            int count = Ascension.DarkStarCount(level);
            for (int i = 0; i < darkIcons.Count; i++)
            {
                bool on = i < 3 ? i < count : i == 3 ? Ascension.DarkStarGravity(level) : Ascension.DarkStarCore(level);
                darkIcons[i].color = on ? Color.white : new Color(0.3f, 0.3f, 0.42f, 0.5f);
            }
            darkSummary.text = count > 0 ? Ascension.DarkStarSummary(level) : "0단계에는 암흑성이 없다";
            var sb = new System.Text.StringBuilder();
            sb.Append("판을 시작하면 블랙홀이 궤도 칸에 암흑성을 박는다. 칸은 판마다 무작위다.");
            sb.Append("\n암흑성 칸에는 아이템을 넣을 수 없고, 그 줄기의 일반 시너지가 한 단계 낮아진다.");
            sb.Append("\n뺄 수 없고 판이 끝날 때까지 남는다.");
            if (Ascension.DarkStarDrift(level)) sb.Append("\n맵이 바뀔 때마다 시계 방향으로 한 칸씩 옮겨 간다.");
            if (Ascension.DarkStarSpread(level)) sb.Append($"\n맵을 깰 때마다 옆 빈 칸 하나로 번진다 (최대 {Ascension.DarkStarSpreadMax}개).");
            darkText.text = sb.ToString();

            for (int i = 0; i < ruleRows.Count; i++)
            {
                int rule = i + 1;
                bool active = rule <= selected;
                bool ruleOpen = rule <= openLevel;
                string text = $"{(active ? "●" : ruleOpen ? "○" : "·")} {rule}. {MetaRules.AscensionRules[i]}" +
                              (MetaRules.AscensionRuleReady(rule) ? "" : " (준비 중)");
                string darkRule = Ascension.DarkStarRule(rule); // 암흑성이 세지는 단계 (1·5·9·13·17)
                if (darkRule != null) text += "\n    + " + darkRule;
                ruleRows[i].text = text;
                ruleRows[i].color = active ? Good : ruleOpen ? MenuKit.TextColor : MenuKit.DimText;
            }
        }

        void RefreshCodex()
        {
            var data = MetaSave.Data;
            int seenCount = 0;
            foreach (var w in slots) if (data.seenItems.Contains(w.Item.Id)) seenCount++;
            int mobCount = 0, bossCount = 0;
            foreach (var c in mobCells) if (Codex.KilledMob(c.Key)) mobCount++;
            foreach (var c in bossCells) if (Codex.KilledBoss(c.Key)) bossCount++;
            statRuns.text = $"판 {data.runs}번";
            statItems.text = $"아이템 {seenCount}/{slots.Count}종";
            statMobs.text = $"몹 {mobCount}/{mobCells.Count}종";
            statBosses.text = $"보스 {bossCount}/{bossCells.Count}";
            statForms.text = $"해 본 형태 {data.seenForms.Count}종";

            ShowCodexTab(codexTab);
            RefreshSlots();
            RefreshCreatures();
            RefreshHidden();
        }

        void RefreshCreatures()
        {
            foreach (var c in mobCells)
            {
                bool killed = Codex.KilledMob(c.Key);
                // 안 잡은 몹은 아이템처럼 어두운 실루엣 (판에서 이미 보는 몹이라 스포일러가 적다)
                c.Icon.color = killed ? Color.white : Unseen;
                c.Frame.color = killed ? Color.white : new Color(0.65f, 0.65f, 0.78f);
            }
            var book = CodexMobs.Load();
            for (int r = 0; r < mobRowLabels.Count; r++)
            {
                int floor = r + 1, total = 0, got = 0;
                if (book != null)
                    foreach (var m in book.mobs)
                        if (m != null && m.floor == floor) { total++; if (Codex.KilledMob(m.Key)) got++; }
                mobRowLabels[r].text = $"{MetaRules.MapName(floor)} {got}/{total}";
                mobRowLabels[r].color = total > 0 && got == total ? MenuKit.Gold : MenuKit.TextColor;
            }

            foreach (var c in bossCells)
            {
                bool killed = Codex.KilledBoss(c.Key);
                // 안 잡은 보스는 그림을 완전히 가린다 (실루엣도 스포일러가 될 수 있어서. 12/12 NK가 맡김)
                c.Icon.gameObject.SetActive(killed);
                c.Mark.gameObject.SetActive(!killed);
                c.Frame.color = killed ? Color.white : new Color(0.5f, 0.5f, 0.64f);
            }
            var list = Codex.Bosses();
            for (int i = 0; i < bossGroupLabels.Count; i++)
            {
                int map = i + 1, total = 0, got = 0;
                foreach (var b in list)
                    if (b.Map == map) { total++; if (Codex.KilledBoss(b.Key)) got++; }
                bossGroupLabels[i].text = $"{MetaRules.MapName(map)} {got}/{total}";
                bossGroupLabels[i].color = total > 0 && got == total ? MenuKit.Gold : MenuKit.TextColor;
            }
        }

        void RefreshSlots()
        {
            var data = MetaSave.Data;
            foreach (var w in slots)
            {
                bool seen = data.seenItems.Contains(w.Item.Id);
                // 얻어 보지 않은 아이템은 어두운 실루엣만 보인다 (TEMP: 실루엣까지 숨길지는 미정)
                w.Icon.enabled = w.Item.icon != null;
                w.Icon.color = seen ? Color.white : Unseen;
                w.Frame.color = seen ? Color.white : new Color(0.65f, 0.65f, 0.78f);
            }
        }

        void RefreshHidden()
        {
            for (int i = hiddenList.childCount - 1; i >= 0; i--) Destroy(hiddenList.GetChild(i).gameObject);
            var data = MetaSave.Data;
            var me = PlayerNetwork.LocalPlayer;
            var character = me != null && me.Form != null ? me.Form.Character : null;
            hiddenSub.text = character != null
                ? $"{character.displayName}의 히든 형태 · ●는 열림, ○는 아직 (모르는 형태는 ???)"
                : ""; // 캐릭터가 없으면 아래 목록 줄이 안내한다
            if (character == null)
            {
                var t = ListRow(hiddenList, "None");
                t.text = "캐릭터가 있어야 형태 목록이 보인다.";
                t.color = MenuKit.DimText;
                return;
            }
            int count = 0;
            foreach (var parent in character.forms)
            {
                if (parent == null || parent.next == null) continue;
                foreach (var next in parent.next)
                {
                    if (next == null || !next.isHidden) continue;
                    bool unlocked = HiddenUnlocks.IsUnlocked(next);
                    bool tried = data.seenForms.Contains(next.name);
                    // 힌트(Q27): 히든 4단은 그 3단 형태로 3맵 보스, 히든 5단은 그 4단 형태로 4맵 보스
                    string hint = $"{parent.displayName}(으)로 {(next.tier >= 5 ? 4 : 3)}맵 보스";
                    var t = ListRow(hiddenList, "Hidden_" + next.name);
                    t.text = $"{(unlocked ? "●" : "○")} {next.tier}단 {(unlocked || tried ? next.displayName : "???")} · {hint}" + (tried ? " (해 봄)" : unlocked ? " (열림)" : "");
                    t.color = unlocked ? Good : MenuKit.DimText;
                    count++;
                }
            }
            if (count == 0)
            {
                var t = ListRow(hiddenList, "None");
                t.text = "이 캐릭터의 히든 형태는 아직 없다.";
                t.color = MenuKit.DimText;
            }
        }
    }
}
