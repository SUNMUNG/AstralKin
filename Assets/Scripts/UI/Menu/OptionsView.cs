using System;
using System.Collections.Generic;
using AstralKin.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AstralKin.GameUI
{
    /// <summary>
    /// 옵션 창: 화면 / 효과 / 소리 / 게임 / 접근성 / 조작 키 여섯 칸. 바꾸면 바로 적용되고 저장된다 (GameSettings, 조작 키는 KeyBindings).
    /// 타이틀과 일시정지 메뉴가 같은 창을 띄운다. ESC나 [닫기]로 닫는다.
    /// 12/9 SH "옵션을 제대로": 다른 게임 옵션을 보고 칸과 항목을 늘렸다. 줄에 마우스를 올리면 아래에 설명이 나온다.
    /// 칸마다 [기본값으로] 버튼이 그 칸만 처음 값으로 되돌린다 (조작 키 칸은 NK의 자체 버튼).
    /// </summary>
    public class OptionsView
    {
        const float WinW = 400, WinH = 300; // 12/9: 여섯 칸 탭 + 한 칸 9줄 + 설명 줄 + 버튼
        const float RowStep = 20;
        const int PageCount = 6;
        const int KeysPage = 5;

        readonly MenuKit kit;
        readonly Action onClosed;
        readonly RectTransform root;
        readonly RectTransform[] pages = new RectTransform[PageCount];
        readonly Button[] tabs = new Button[PageCount];
        readonly Action<Transform>[] builders;
        readonly Action[] resetters;
        Button resetButton;
        Text desc;
        int currentPage;

        static readonly string[] TabNames = { "화면", "효과", "소리", "게임", "접근성", "조작 키" };
        const string DescDefault = "줄에 마우스를 올리면 설명이 나온다.";

        public bool IsOpen => root != null;

        OptionsView(MenuKit kit, Transform parent, Action onClosed)
        {
            this.kit = kit;
            this.onClosed = onClosed;
            root = kit.Stretch(parent, "Options");
            // 뒤를 어둡게 덮고 클릭을 막는다.
            var shade = kit.Box(root, "Shade", Vector2.zero, Vector2.zero, MenuKit.Shade, true);
            shade.rectTransform.anchorMin = Vector2.zero;
            shade.rectTransform.anchorMax = Vector2.one;
            shade.rectTransform.sizeDelta = Vector2.zero;

            var window = kit.Window(root, "Window", Vector2.zero, new Vector2(WinW, WinH), "옵션");
            MenuKit.Center(window, -4);

            builders = new Action<Transform>[] { BuildScreen, BuildEffects, BuildSound, BuildGame, BuildAccess, BuildKeys };
            resetters = new Action[] { GameSettings.ResetScreen, GameSettings.ResetEffects, GameSettings.ResetSound, GameSettings.ResetGame, GameSettings.ResetAccessibility, null };

            const float tabGap = 4, tabX = 20;
            float tabW = Mathf.Floor((WinW - tabX * 2 - tabGap * (PageCount - 1)) / PageCount);
            for (int i = 0; i < PageCount; i++)
            {
                int index = i;
                tabs[i] = kit.Tab(window, "Tab" + i, new Vector2(tabX + i * (tabW + tabGap), WinH - 46), new Vector2(tabW, 18), TabNames[i], () => ShowPage(index));
                pages[i] = kit.Stretch(window, "Page" + i);
            }
            kit.DotLine(window, "TabLine", new Vector2(tabX, WinH - 52), WinW - tabX * 2);

            // 설명 줄 (버튼 바로 위)
            desc = kit.Label(window, "Desc", new Vector2(RowX, 37), new Vector2(WinW - RowX * 2, 12), DescDefault, TextAnchor.MiddleCenter, MenuKit.SmallSize, MenuKit.DimText);

            for (int i = 0; i < PageCount; i++) builders[i](pages[i]);

            kit.Button(window, "Close", new Vector2((WinW - 88) / 2, 12), new Vector2(88, 20), "닫기", Close);
            resetButton = kit.Button(window, "ResetPage", new Vector2(RowX - 6, 12), new Vector2(88, 20), "기본값으로", ResetPage);
            ShowPage(0);
        }

        public static OptionsView Open(MenuKit kit, Transform parent, Action onClosed) => new OptionsView(kit, parent, onClosed);

        public void Close()
        {
            if (root == null) return;
            UnityEngine.Object.Destroy(root.gameObject);
            onClosed?.Invoke();
        }

        void ShowPage(int index)
        {
            currentPage = index;
            for (int i = 0; i < pages.Length; i++)
            {
                pages[i].gameObject.SetActive(i == index);
                kit.SetTab(tabs[i], i == index); // 고른 탭은 금색 판
            }
            // 조작 키 칸은 자기 [기본값으로] 버튼과 안내 줄이 있다
            bool keys = index == KeysPage;
            resetButton.gameObject.SetActive(!keys);
            desc.gameObject.SetActive(!keys);
            SetDesc(null);
        }

        /// <summary>지금 칸만 처음 값으로 되돌리고 칸을 다시 그린다.</summary>
        void ResetPage()
        {
            var reset = resetters[currentPage];
            if (reset == null) return;
            reset();
            var page = pages[currentPage];
            for (int i = page.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(page.GetChild(i).gameObject);
            builders[currentPage](page);
            SetDesc(Loc.T("이 칸을 처음 값으로 되돌렸다."));
        }

        void SetDesc(string text)
        {
            if (desc == null) return;
            desc.text = string.IsNullOrEmpty(text) ? Loc.T(DescDefault) : text;
            desc.color = string.IsNullOrEmpty(text) ? MenuKit.DimText : MenuKit.LabelText;
        }

        // ---- 줄 만들기 ----
        // 줄 하나 = 높이 RowStep인 투명 판. 마우스를 올리면 아래 설명 줄에 그 줄의 설명을 띄운다 (RowHover).
        // 이름은 왼쪽, 값은 오른쪽 끝에 맞춘다. 줄 안 좌표는 y = 2 (높이 16 칸).

        const float RowX = 26, ValueRight = WinW - 26;
        const float RowInnerY = 2;

        static float RowY(int row) => WinH - 80 - row * RowStep;

        RectTransform Row(Transform page, int row, string text, string description)
        {
            var r = kit.Rect(page, "Row" + row, new Vector2(0, RowY(row) - RowInnerY), new Vector2(WinW, RowStep));
            var hit = r.gameObject.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0);
            hit.raycastTarget = true;
            if (!string.IsNullOrEmpty(description)) r.gameObject.AddComponent<OptionRowHover>().Setup(() => SetDesc(Loc.T(description)), () => SetDesc(null));
            kit.Label(r, "Label", new Vector2(RowX, RowInnerY), new Vector2(200, 16), text);
            return r;
        }

        Toggle ToggleRow(Transform page, int row, string text, string description, bool value, Action<bool> set)
        {
            var r = Row(page, row, text, description);
            return kit.Toggle(r, "Toggle", new Vector2(ValueRight - 16, RowInnerY + 1), value, set);
        }

        Slider SliderRow(Transform page, int row, string text, string description, float value, Action<float> set, Func<float, string> format = null)
        {
            format ??= Percent;
            var r = Row(page, row, text, description);
            var shown = kit.Label(r, "Value", new Vector2(ValueRight - 40, RowInnerY), new Vector2(40, 16), format(value), TextAnchor.MiddleRight, MenuKit.SmallSize, MenuKit.Yellow);
            return kit.Slider(r, "Slider", new Vector2(ValueRight - 176, RowInnerY), 128, value, v =>
            {
                set(v);
                shown.text = format(v);
            });
        }

        static string Percent(float v) => $"{Mathf.RoundToInt(v * 100)}%";

        /// <summary>좌우 화살표로 고르는 줄. names 중 get()번째를 보여 주고, 화살표로 돌린다 (끝에서 처음으로).</summary>
        class Choice
        {
            public Text label;
            public Button prev, next;
            public string[] names;
            public Func<int> get;
            public Action<int> set;

            public void Step(int step)
            {
                int n = names.Length;
                set(((get() + step) % n + n) % n);
                Refresh();
            }

            public void Refresh() => label.text = Loc.T(names[Mathf.Clamp(get(), 0, names.Length - 1)]);

            public void SetInteractable(bool on)
            {
                prev.interactable = on;
                next.interactable = on;
                label.color = on ? MenuKit.TextColor : MenuKit.LineMid;
            }
        }

        Choice ChoiceRow(Transform page, int row, string text, string description, string[] names, Func<int> get, Action<int> set)
        {
            var r = Row(page, row, text, description);
            var c = new Choice { names = names, get = get, set = set };
            const float width = 156;
            float left = ValueRight - width;
            c.prev = kit.Arrow(r, "Prev", new Vector2(left, RowInnerY + 1), false, () => c.Step(-1));
            c.label = kit.Label(r, "Choice", new Vector2(left + 15, RowInnerY), new Vector2(width - 30, 16), "", TextAnchor.MiddleCenter, MenuKit.FontSize, MenuKit.TextColor);
            c.next = kit.Arrow(r, "Next", new Vector2(ValueRight - 15, RowInnerY + 1), true, () => c.Step(1));
            kit.DotLine(r, "ChoiceLine", new Vector2(left + 20, RowInnerY - 1), width - 40);
            c.Refresh();
            return c;
        }

        Button ButtonRow(Transform page, int row, string text, string description, string buttonText, Action onClick)
        {
            var r = Row(page, row, text, description);
            return kit.Button(r, "Button", new Vector2(ValueRight - 96, RowInnerY - 1), new Vector2(96, 18), buttonText, onClick);
        }

        void Note(Transform page, int row, string text) =>
            kit.Label(page, "Note" + row, new Vector2(RowX, RowY(row)), new Vector2(WinW - RowX * 2, 16), text, TextAnchor.MiddleLeft, MenuKit.SmallSize, MenuKit.DimText);

        // ---- 화면 ----

        static readonly string[] ModeNames = { "전체 화면", "전체 화면 (독점)", "창 모드" };

        Choice windowSize, monitor, frameCap;

        void BuildScreen(Transform p)
        {
            ChoiceRow(p, 0, "화면 모드", "전체 화면 = 테두리 없는 창(창 전환이 빠름). 독점 = 윈도우에서 입력이 조금 빠를 수 있음.",
                ModeNames, () => (int)GameSettings.Mode, i => { GameSettings.SetDisplayMode((GameSettings.DisplayMode)i); RefreshScreen(); });

            var sizes = GameSettings.WindowSizes();
            var sizeNames = new string[sizes.Count];
            for (int i = 0; i < sizes.Count; i++) sizeNames[i] = $"{sizes[i].x}×{sizes[i].y}";
            windowSize = ChoiceRow(p, 1, "창 크기", "창 모드일 때 크기. 픽셀이 고르게 보이도록 640×360의 배수만 고른다.",
                sizeNames, () => Mathf.Max(0, sizes.IndexOf(GameSettings.WindowSize)), i => GameSettings.SetWindowSize(sizes[i]));

            var displays = SettingsRuntime.Displays();
            var displayNames = new string[Mathf.Max(1, displays.Count)];
            for (int i = 0; i < displayNames.Length; i++) displayNames[i] = string.Format(Loc.T("{0}번 모니터"), i + 1);
            int shownDisplay = SettingsRuntime.CurrentDisplayIndex();
            monitor = ChoiceRow(p, 2, "모니터", "게임 창을 띄울 모니터.",
                displayNames, () => shownDisplay, i => { shownDisplay = i; SettingsRuntime.MoveToDisplay(i, RefreshScreen); });

            ToggleRow(p, 3, "수직 동기화", "모니터 주사율에 맞춰 화면 찢어짐을 막는다. 끄면 최대 프레임을 고를 수 있다.",
                GameSettings.VSync, on => { GameSettings.SetVSync(on); RefreshScreen(); });

            var capNames = new string[GameSettings.FrameCaps.Length];
            for (int i = 0; i < capNames.Length; i++) capNames[i] = GameSettings.FrameCaps[i] <= 0 ? "제한 없음" : GameSettings.FrameCaps[i].ToString();
            frameCap = ChoiceRow(p, 4, "최대 프레임", "수직 동기화를 끈 경우에만. 낮추면 노트북 발열·전기가 줄어든다.",
                capNames, () => Mathf.Max(0, Array.IndexOf(GameSettings.FrameCaps, GameSettings.FrameCap)), i => GameSettings.SetFrameCap(GameSettings.FrameCaps[i]));

            ToggleRow(p, 5, "FPS 표시", "화면 왼쪽 아래에 초당 프레임 수를 띄운다.", GameSettings.ShowFps, GameSettings.SetShowFps);

            SliderRow(p, 6, "밝기", "화면 전체 밝기. 가운데(0)가 원래 밝기.", GameSettings.Brightness, GameSettings.SetBrightness, BrightnessText);

            if (Application.isEditor) Note(p, 8, "에디터에서는 화면 모드·창 크기·모니터가 바뀌지 않는다.");
            RefreshScreen();
        }

        static string BrightnessText(float v)
        {
            int step = Mathf.RoundToInt((v - 0.5f) * 20f);
            return step > 0 ? "+" + step : step.ToString();
        }

        void RefreshScreen()
        {
            if (windowSize == null || windowSize.label == null) return;
            bool windowed = !GameSettings.FullScreen;
            windowSize.Refresh();
            windowSize.SetInteractable(windowed);
            if (!windowed) windowSize.label.text = "-";
            monitor.SetInteractable(!Application.isEditor && SettingsRuntime.Displays().Count > 1);
            frameCap.Refresh();
            frameCap.SetInteractable(!GameSettings.VSync);
            if (GameSettings.VSync) frameCap.label.text = Loc.T("모니터에 맞춤");
        }

        // ---- 효과 ----

        static readonly string[] AmountNames = { "전부", "줄임", "끔" };

        void BuildEffects(Transform p)
        {
            SliderRow(p, 0, "후처리 효과", "빛 번짐·가장자리 어둡게·색감·캐릭터 주변광 전체 세기. 0%면 예전 밋밋한 화면.", GameSettings.PostFxStrength, GameSettings.SetPostFx);
            SliderRow(p, 1, "빛 번짐 (블룸)", "등불·이펙트의 빛나는 부분이 번지는 정도.", GameSettings.Bloom, GameSettings.SetBloom);
            ToggleRow(p, 2, "화면 가장자리 어둡게", "화면 네 귀퉁이를 살짝 어둡게 한다 (비네트).", GameSettings.Vignette, GameSettings.SetVignette);
            ToggleRow(p, 3, "타격 빛", "적을 때린 자리 바닥이 잠깐 밝아진다.", GameSettings.HitLight, GameSettings.SetHitLight);
            ChoiceRow(p, 4, "픽셀 입자", "타격 불꽃과 달릴 때 발먼지. 줄이면 느린 컴퓨터에서 부드러워진다.",
                AmountNames, () => (int)GameSettings.Particles, i => GameSettings.SetParticles((GameSettings.ParticleLevel)i));
            ChoiceRow(p, 5, "다른 사람 이펙트", "같이 하는 사람의 공격·스킬 이펙트만 옅게 하거나 끈다.",
                AmountNames, () => (int)Combat.OtherPlayerFx.Current, i => GameSettings.SetOtherPlayerFx((Combat.OtherPlayerFx.Level)i));
        }

        // ---- 소리 ----

        void BuildSound(Transform p)
        {
            SliderRow(p, 0, "전체 소리", "모든 소리 크기.", GameSettings.MasterVolume, GameSettings.SetMasterVolume);
            SliderRow(p, 1, "배경음", "음악 크기.", GameSettings.MusicVolume, GameSettings.SetMusicVolume);
            SliderRow(p, 2, "효과음", "공격·타격·스킬 소리 크기.", GameSettings.SfxVolume, GameSettings.SetSfxVolume);
            SliderRow(p, 3, "UI 소리", "메뉴·버튼·알림 소리 크기.", GameSettings.UiVolume, GameSettings.SetUiVolume);
            ToggleRow(p, 4, "다른 창을 볼 때 소리 끄기", "게임 창이 뒤로 가면 소리를 끄고, 돌아오면 다시 켠다.", GameSettings.MuteInBackground, GameSettings.SetMuteInBackground);
            Note(p, 6, "소리가 아직 없어서 크기 값만 저장한다.");
        }

        // ---- 게임 ----

        // '내 것만' = 내가 때린 숫자와 내가 맞은 숫자만. 동료 숫자는 '전부'일 때 옅게 보인다.
        static readonly string[] DamageNumbersNames = { "전부", "내 것만", "끔" };
        static readonly string[] LanguageNames = { "한국어", "English" };

        void BuildGame(Transform p)
        {
            SliderRow(p, 0, "화면 흔들림", "강공격·맞음·유성·보스 처치 때 화면이 흔들리는 세기. 0%면 끔.", Combat.CameraShake.Strength, GameSettings.SetScreenShake);
            ToggleRow(p, 1, "히트스톱", "세게 때릴 때 아주 잠깐 멈추는 연출.", Combat.HitStop.Enabled, GameSettings.SetHitStop);
            ToggleRow(p, 2, "피격 점멸", "맞은 캐릭터·적이 깜빡이거나 하얗게 번쩍인다.", Combat.HitFlash.Enabled, GameSettings.SetHitFlash);
            ChoiceRow(p, 3, "피해 숫자", "'내 것만' = 내가 때리고 내가 맞은 숫자만. 동료 숫자는 '전부'일 때 옅게.",
                DamageNumbersNames, () => (int)Combat.DamageNumbers.Current, i => GameSettings.SetDamageNumbers((Combat.DamageNumbers.Mode)i));
            // 12/8 SH ⑪: 언어. 바꾸면 다음에 여는 화면부터 바뀐다 (타이틀은 바로 다시 그린다)
            ChoiceRow(p, 4, "언어", "화면 글 언어. 이 창은 다시 열면 바뀐다.",
                LanguageNames, () => (int)GameSettings.Language, i =>
                {
                    GameSettings.SetLanguage((GameSettings.GameLanguage)i);
                    LanguageChanged?.Invoke();
                });
            ButtonRow(p, 5, "키 안내 다시 보기", "처음 할 때 마을에 뜨던 키 안내판을 다시 띄운다.", "다시 보기", () =>
            {
                TutorialGuide.ShowAgain();
                SetDesc(Loc.T("마을에서 키 안내판이 다시 뜬다."));
            });
        }

        /// <summary>옵션에서 언어를 바꿨을 때 (타이틀이 듣고 화면을 다시 그린다).</summary>
        public static event Action LanguageChanged;

        // ---- 접근성 ----

        static readonly string[] FilterNames = { "끔", "적색약", "녹색약", "청색약" };

        void BuildAccess(Transform p)
        {
            ToggleRow(p, 0, "번쩍임 줄이기", "하얀 피격 번쩍임과 타격 빛을 끄고 빛 번짐을 절반으로 줄인다.", Vfx.ScreenJuice.ReduceFlashing, GameSettings.SetReduceFlashing);
            ChoiceRow(p, 1, "색약 보정", "구분하기 어려운 색을 다른 색 쪽으로 옮겨 구분되게 한다.",
                FilterNames, () => (int)Vfx.PostFx.ColorFilterOption, i => GameSettings.SetColorFilter((Vfx.PostFx.ColorFilter)i));
            SliderRow(p, 2, "HUD 진하기", "체력·스킬 칸 같은 전투 HUD를 옅게 한다 (가장 옅게 해도 30%).", GameSettings.HudOpacityOption, GameSettings.SetHudOpacity,
                v => Percent(Mathf.Lerp(GameSettings.MinHudOpacity, 1f, v)));
            ToggleRow(p, 3, "캐릭터 윤곽 빛 (림라이트)", "캐릭터 테두리에 밝은 선을 그린다 (어두운 맵에서는 늘 켜진다).", PlayerVisibility.RimLightOption, GameSettings.SetRimLight);
            ToggleRow(p, 4, "가려질 때 실루엣", "벽·소품 뒤에 가려진 캐릭터를 실루엣으로 보여 준다.", PlayerVisibility.SilhouetteEnabled, GameSettings.SetSilhouette);
            ToggleRow(p, 5, "발밑 고리", "캐릭터 발밑에 자기 색 고리를 그린다 (여럿이 할 때 내 캐릭터 찾기).", PlayerVisibility.FootRingEnabled, GameSettings.SetFootRing);
        }

        // ---- 조작 키 (12/9 NK: 바꿀 수 있게) ----
        // 두 칸 x 10줄 = 20개 조작. 키 칸을 누르면 '키 입력…'이 되고, 다음에 누른 키나 마우스 버튼으로 바뀐다.
        // Esc = 취소. 다른 조작이 쓰던 키면 두 조작의 키를 맞바꾸고 아래에 알려 준다.

        const float KeyTop = WinH - 80, KeyStep = 16, KeyColW = 168, KeyNameW = 82, KeyButtonW = 74, KeyButtonH = 15;
        const int KeyRows = 10;
        const string KeyNoteDefault = "키 칸을 누른 뒤 새 키를 누른다. Esc는 취소.";

        readonly Dictionary<KeyBindings.GameAction, Button> keyButtons = new Dictionary<KeyBindings.GameAction, Button>();
        Text keyNote;
        RectTransform keyBlocker;
        KeyBindings.GameAction? capturingAction;
        int captureStartFrame;

        void BuildKeys(Transform p)
        {
            var actions = KeyBindings.All;
            for (int i = 0; i < actions.Length; i++)
            {
                var action = actions[i];
                int col = i / KeyRows, row = i % KeyRows;
                float x = RowX + col * KeyColW, y = KeyTop - row * KeyStep;
                kit.Label(p, "Action" + i, new Vector2(x, y), new Vector2(KeyNameW, KeyButtonH), KeyBindings.ActionName(action), TextAnchor.MiddleLeft, MenuKit.SmallSize, MenuKit.LabelText);
                var button = kit.Button(p, "Key" + i, new Vector2(x + KeyNameW + 2, y), new Vector2(KeyButtonW, KeyButtonH), "", () => BeginCapture(action));
                // 작은 칸이라 보석을 빼고 작은 글꼴로 쓴다
                foreach (var gem in new[] { "GemL", "GemR" })
                {
                    var g = button.transform.Find(gem);
                    if (g != null) g.gameObject.SetActive(false);
                }
                var label = KeyButtonText(button);
                if (label != null)
                {
                    label.font = UiFont.For(MenuKit.SmallSize, false);
                    label.fontSize = MenuKit.SmallSize;
                }
                keyButtons[action] = button;
            }
            // 마지막 줄: 고정 키 안내 + 기본값 버튼
            float lastY = KeyTop - KeyRows * KeyStep - 2;
            kit.Label(p, "Fixed", new Vector2(RowX, lastY), new Vector2(KeyColW - 4, KeyButtonH), "조준: 마우스  ·  메뉴: Esc (고정)", TextAnchor.MiddleLeft, MenuKit.SmallSize, MenuKit.DimText);
            kit.Button(p, "ResetKeys", new Vector2(RowX + KeyColW + KeyNameW + 2 - 20, lastY), new Vector2(KeyButtonW + 20, 18), "기본값으로", ResetKeys);
            keyNote = kit.Label(p, "KeyNote", new Vector2(RowX, lastY - 17), new Vector2(WinW - RowX * 2, 12), KeyNoteDefault, TextAnchor.MiddleCenter, MenuKit.SmallSize, MenuKit.DimText);

            // 키를 기다리는 동안 창 위를 덮어서 클릭이 다른 버튼에 닿지 않게 한다 (마우스 버튼도 키로 받기 때문)
            keyBlocker = kit.Stretch(root, "KeyCaptureBlocker");
            var blockImg = keyBlocker.gameObject.AddComponent<Image>();
            blockImg.color = new Color(0, 0, 0, 0);
            blockImg.raycastTarget = true;
            keyBlocker.gameObject.SetActive(false);

            root.gameObject.AddComponent<KeyCaptureDriver>().Setup(TickCapture);
            RefreshKeys();
        }

        static Text KeyButtonText(Button b) => b != null ? b.transform.Find("Text")?.GetComponent<Text>() : null;

        void RefreshKeys()
        {
            foreach (var pair in keyButtons)
            {
                var t = KeyButtonText(pair.Value);
                if (t != null) t.text = capturingAction == pair.Key ? Loc.T("키 입력…") : KeyBindings.Name(pair.Key);
            }
        }

        void BeginCapture(KeyBindings.GameAction action)
        {
            capturingAction = action;
            captureStartFrame = Time.frameCount;
            KeyBindings.BeginCapture();
            // Space·Enter가 방금 누른 버튼을 다시 누르지 않게 고른 버튼을 비운다
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            keyBlocker.gameObject.SetActive(true);
            keyBlocker.SetAsLastSibling();
            keyNote.text = Loc.T("새 키나 마우스 버튼을 누른다. Esc는 취소.");
            keyNote.color = MenuKit.Yellow;
            RefreshKeys();
        }

        void EndCapture(string note, bool highlight)
        {
            capturingAction = null;
            KeyBindings.EndCapture();
            keyNote.text = note;
            keyNote.color = highlight ? MenuKit.Yellow : MenuKit.DimText;
            RefreshKeys();
        }

        void TickCapture()
        {
            if (capturingAction == null)
            {
                // 마우스 버튼으로 키를 정했으면 뗄 때까지 덮개를 둔다
                if (keyBlocker != null && keyBlocker.gameObject.activeSelf && !KeyBindings.AnyMouseHeld()) keyBlocker.gameObject.SetActive(false);
                return;
            }
            if (Time.frameCount == captureStartFrame) return; // 칸을 누른 그 프레임은 건너뛴다
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                EndCapture(Loc.T(KeyNoteDefault), false);
                return;
            }
            if (!KeyBindings.TryReadAnyPress(out var binding)) return;
            var action = capturingAction.Value;
            bool swapped = KeyBindings.Set(action, binding, out var other);
            EndCapture(swapped
                ? string.Format(Loc.T("'{0}'와(과) 키를 맞바꿨다."), Loc.T(KeyBindings.ActionName(other)))
                : Loc.T(KeyNoteDefault), swapped);
        }

        void ResetKeys()
        {
            KeyBindings.ResetAll();
            EndCapture(Loc.T("모든 키를 처음 값으로 되돌렸다."), true);
        }
    }
}
