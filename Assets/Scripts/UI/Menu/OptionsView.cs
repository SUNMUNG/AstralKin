using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace AstralKin.GameUI
{
    /// <summary>
    /// 옵션 창: 화면 / 소리 / 게임 / 조작 키 네 칸. 바꾸면 바로 적용되고 저장된다 (GameSettings).
    /// 타이틀과 일시정지 메뉴가 같은 창을 띄운다. ESC나 [닫기]로 닫는다.
    /// </summary>
    public class OptionsView
    {
        const float WinW = 380, WinH = 292; // 갈무리 12px 글자가 들어가게 넓혔다 (12/8). 게임 페이지 8줄(0~7, 7 = 언어) + 닫기 버튼
        const float RowStep = 22;

        readonly MenuKit kit;
        readonly Action onClosed;
        readonly RectTransform root;
        readonly RectTransform[] pages = new RectTransform[4];
        readonly Button[] tabs = new Button[4];

        Text windowSizeText;
        Button windowPrev, windowNext;

        static readonly string[] TabNames = { "화면", "소리", "게임", "조작 키" };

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

            const float tabGap = 4, tabX = 20;
            float tabW = Mathf.Floor((WinW - tabX * 2 - tabGap * 3) / 4);
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                tabs[i] = kit.Tab(window, "Tab" + i, new Vector2(tabX + i * (tabW + tabGap), WinH - 46), new Vector2(tabW, 18), TabNames[i], () => ShowPage(index));
                pages[i] = kit.Stretch(window, "Page" + i);
            }
            kit.DotLine(window, "TabLine", new Vector2(tabX, WinH - 52), WinW - tabX * 2);
            BuildScreen(pages[0]);
            BuildSound(pages[1]);
            BuildGame(pages[2]);
            BuildKeys(pages[3]);

            kit.Button(window, "Close", new Vector2((WinW - 88) / 2, 12), new Vector2(88, 20), "닫기", Close);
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
            for (int i = 0; i < pages.Length; i++)
            {
                pages[i].gameObject.SetActive(i == index);
                kit.SetTab(tabs[i], i == index); // 고른 탭은 금색 판
            }
        }

        // ---- 줄 만들기 ----

        // 줄 하나 = 높이 16. 이름은 왼쪽, 값은 오른쪽 끝에 맞춘다.
        const float RowX = 26, ValueRight = WinW - 26;

        static float RowY(int row) => WinH - 80 - row * RowStep;

        Text RowLabel(Transform page, int row, string text) =>
            kit.Label(page, "Label" + row, new Vector2(RowX, RowY(row)), new Vector2(200, 16), text);

        void ToggleRow(Transform page, int row, string text, bool value, Action<bool> set)
        {
            RowLabel(page, row, text);
            kit.Toggle(page, "Toggle" + row, new Vector2(ValueRight - 16, RowY(row) + 1), value, set);
        }

        void SliderRow(Transform page, int row, string text, float value, Action<float> set)
        {
            RowLabel(page, row, text);
            var percent = kit.Label(page, "Value" + row, new Vector2(ValueRight - 40, RowY(row)), new Vector2(40, 16), Percent(value), TextAnchor.MiddleRight, MenuKit.SmallSize, MenuKit.Yellow);
            kit.Slider(page, "Slider" + row, new Vector2(ValueRight - 176, RowY(row)), 128, value, v =>
            {
                set(v);
                percent.text = Percent(v);
            });
        }

        static string Percent(float v) => $"{Mathf.RoundToInt(v * 100)}%";

        Text ChoiceRow(Transform page, int row, string text, string value, Action prev, Action next, out Button prevButton, out Button nextButton)
        {
            RowLabel(page, row, text);
            float left = ValueRight - 136;
            prevButton = kit.Arrow(page, "Prev" + row, new Vector2(left, RowY(row) + 1), false, prev);
            var label = kit.Label(page, "Choice" + row, new Vector2(left + 15, RowY(row)), new Vector2(106, 16), value, TextAnchor.MiddleCenter, MenuKit.FontSize, MenuKit.TextColor);
            nextButton = kit.Arrow(page, "Next" + row, new Vector2(ValueRight - 15, RowY(row) + 1), true, next);
            kit.DotLine(page, "ChoiceLine" + row, new Vector2(left + 20, RowY(row) - 1), 96);
            return label;
        }

        void Note(Transform page, int row, string text) =>
            kit.Label(page, "Note" + row, new Vector2(RowX, RowY(row)), new Vector2(WinW - RowX * 2, 16), text, TextAnchor.MiddleLeft, MenuKit.SmallSize, MenuKit.DimText);

        // ---- 칸별 내용 ----

        void BuildScreen(Transform p)
        {
            Text modeText = null;
            modeText = ChoiceRow(p, 0, "화면 모드", ModeName(), () => FlipMode(modeText), () => FlipMode(modeText), out _, out _);
            windowSizeText = ChoiceRow(p, 1, "창 크기", SizeName(GameSettings.WindowSize), () => StepSize(-1), () => StepSize(1), out windowPrev, out windowNext);
            ToggleRow(p, 2, "수직 동기화", GameSettings.VSync, GameSettings.SetVSync);
            SliderRow(p, 3, "화면 흔들림", Combat.CameraShake.Strength, GameSettings.SetScreenShake);
            if (Application.isEditor) Note(p, 4, "에디터에서는 화면 모드·창 크기가 바뀌지 않는다.");
            RefreshWindowSize();
        }

        static string ModeName() => GameSettings.FullScreen ? "전체 화면" : "창 모드";

        void FlipMode(Text label)
        {
            GameSettings.SetFullScreen(!GameSettings.FullScreen);
            label.text = Loc.T(ModeName());
            RefreshWindowSize();
        }

        void StepSize(int step)
        {
            var sizes = GameSettings.WindowSizes();
            int i = sizes.IndexOf(GameSettings.WindowSize);
            if (i < 0) i = 0;
            i = Mathf.Clamp(i + step, 0, sizes.Count - 1);
            GameSettings.SetWindowSize(sizes[i]);
            RefreshWindowSize();
        }

        void RefreshWindowSize()
        {
            if (windowSizeText == null) return;
            bool windowed = !GameSettings.FullScreen;
            windowSizeText.text = windowed ? SizeName(GameSettings.WindowSize) : "-";
            windowSizeText.color = windowed ? MenuKit.TextColor : MenuKit.LineMid;
            windowPrev.interactable = windowed;
            windowNext.interactable = windowed;
        }

        static string SizeName(Vector2Int s) => $"{s.x}×{s.y}";

        void BuildSound(Transform p)
        {
            SliderRow(p, 0, "전체 소리", GameSettings.MasterVolume, GameSettings.SetMasterVolume);
            SliderRow(p, 1, "배경음", GameSettings.MusicVolume, GameSettings.SetMusicVolume);
            SliderRow(p, 2, "효과음", GameSettings.SfxVolume, GameSettings.SetSfxVolume);
            Note(p, 4, "소리가 아직 없어서 크기 값만 저장한다.");
        }

        void BuildGame(Transform p)
        {
            ToggleRow(p, 0, "피격 점멸", Combat.HitFlash.Enabled, GameSettings.SetHitFlash);
            ToggleRow(p, 1, "히트스톱", Combat.HitStop.Enabled, GameSettings.SetHitStop);
            ToggleRow(p, 2, "캐릭터 윤곽 빛 (림라이트)", Player.PlayerVisibility.RimLightOption, GameSettings.SetRimLight);
            ToggleRow(p, 3, "가려질 때 실루엣", Player.PlayerVisibility.SilhouetteEnabled, GameSettings.SetSilhouette);
            Text fxText = null;
            fxText = ChoiceRow(p, 4, "다른 사람 이펙트", OtherFxName(), () => StepOtherFx(fxText, -1), () => StepOtherFx(fxText, 1), out _, out _);
            Note(p, 5, "같이 하는 사람의 공격·스킬 이펙트만 옅게 하거나 끈다.");
            Text dmgText = null;
            dmgText = ChoiceRow(p, 6, "피해 숫자", DamageNumbersName(), () => StepDamageNumbers(dmgText, -1), () => StepDamageNumbers(dmgText, 1), out _, out _);
            // 12/8 SH ⑪: 언어. 바꾸면 다음에 여는 화면부터 바뀐다 (타이틀은 바로 다시 그린다)
            Text langText = null;
            langText = ChoiceRow(p, 7, "언어", LanguageName(), () => FlipLanguage(langText), () => FlipLanguage(langText), out _, out _);
        }

        static string LanguageName() => GameSettings.Language == GameSettings.GameLanguage.English ? "English" : "한국어";

        static void FlipLanguage(Text label)
        {
            GameSettings.SetLanguage(GameSettings.Language == GameSettings.GameLanguage.English ? GameSettings.GameLanguage.Korean : GameSettings.GameLanguage.English);
            label.text = LanguageName();
            LanguageChanged?.Invoke();
        }

        /// <summary>옵션에서 언어를 바꿨을 때 (타이틀이 듣고 화면을 다시 그린다).</summary>
        public static event Action LanguageChanged;

        static readonly string[] OtherFxNames = { "전부", "줄임", "끔" };

        static string OtherFxName() => OtherFxNames[Mathf.Clamp((int)Combat.OtherPlayerFx.Current, 0, OtherFxNames.Length - 1)];

        static void StepOtherFx(Text label, int step)
        {
            int i = ((int)Combat.OtherPlayerFx.Current + step + OtherFxNames.Length) % OtherFxNames.Length;
            GameSettings.SetOtherPlayerFx((Combat.OtherPlayerFx.Level)i);
            label.text = Loc.T(OtherFxName());
        }

        // '내 것만' = 내가 때린 숫자와 내가 맞은 숫자만. 동료 숫자는 '전부'일 때 옅게 보인다.
        static readonly string[] DamageNumbersNames = { "전부", "내 것만", "끔" };

        static string DamageNumbersName() => DamageNumbersNames[Mathf.Clamp((int)Combat.DamageNumbers.Current, 0, DamageNumbersNames.Length - 1)];

        static void StepDamageNumbers(Text label, int step)
        {
            int i = ((int)Combat.DamageNumbers.Current + step + DamageNumbersNames.Length) % DamageNumbersNames.Length;
            GameSettings.SetDamageNumbers((Combat.DamageNumbers.Mode)i);
            label.text = Loc.T(DamageNumbersName());
        }

        static readonly (string action, string key)[] Keys =
        {
            ("이동", "W A S D"),
            ("조준", "마우스"),
            ("기본 공격", "왼쪽 클릭 (누르면 연사)"),
            ("강공격", "오른쪽 클릭 (모으기)"),
            ("대시", "Space"),
            ("스킬", "Q / E"),
            ("궁극기", "R"),
            ("소모품", "1 2 3 4"),
            ("동료 일으키기", "F (길게)"),
            ("인벤토리", "Tab"),
            ("큰 지도", "M"),
            ("메뉴", "Esc"),
        };

        void BuildKeys(Transform p)
        {
            // 한 칸에 12줄 (작은 글꼴 10px, 줄 간격 14). 긴 설명이 옆 칸과 겹치지 않게 한 칸으로 둔다.
            const float top = WinH - 80;
            const float step = 14;
            for (int i = 0; i < Keys.Length; i++)
            {
                float y = top - i * step;
                kit.Label(p, "Action" + i, new Vector2(RowX + 10, y), new Vector2(100, 14), Keys[i].action, TextAnchor.MiddleLeft, MenuKit.SmallSize, MenuKit.DimText);
                kit.Label(p, "Key" + i, new Vector2(RowX + 120, y), new Vector2(WinW - RowX * 2 - 130, 14), Keys[i].key, TextAnchor.MiddleLeft, MenuKit.SmallSize, MenuKit.TextColor);
            }
        }
    }
}
