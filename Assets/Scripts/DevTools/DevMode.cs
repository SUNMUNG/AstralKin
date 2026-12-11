using System;
using UnityEngine;

namespace AstralKin.DevTools
{
    /// <summary>
    /// 디버그 모드 스위치 (12/10 NK 요청). 12/11부터 ESC 메뉴의 "디버그 모드" 버튼은 디버그 창(F1 창)을 열고, 켜고 끄기는 그 창 맨 위 줄에서 한다.
    /// 끄면 시험용 키가 모두 멈춘다: F1 치트 창, F4 음악·효과음 시험 창, F5 무작위 아이템.
    /// 끌 때 저장하지 않는 치트 상태(무적, 맵·승천 모두 열기, 보스 후보 고정, 곡 고정)도 되돌려 보통 게임으로 돌아간다.
    /// - 에디터와 개발 빌드에서만 있다. 출시 빌드에서는 버튼이 안 보이고 늘 꺼져 있다 (Available).
    /// - 처음 값은 켜짐이다 (이전처럼 F1이 바로 된다). 이 PC에 저장해서 다시 켜도 유지한다 (PlayerPrefs).
    /// </summary>
    public static class DevMode
    {
        const string PrefKey = "AstralKin.DevMode";

        static int state = -1; // -1 = 아직 안 읽음, 0 = 꺼짐, 1 = 켜짐

        /// <summary>디버그 모드를 쓸 수 있는 빌드인지 (에디터, 개발 빌드).</summary>
        public static bool Available => Application.isEditor || Debug.isDebugBuild;

        /// <summary>디버그 모드가 켜져 있는지. 출시 빌드에서는 늘 false.</summary>
        public static bool On
        {
            get
            {
                if (!Available) return false;
                if (state < 0) state = PlayerPrefs.GetInt(PrefKey, 1) == 1 ? 1 : 0;
                return state == 1;
            }
            set
            {
                if (!Available || On == value) return;
                state = value ? 1 : 0;
                PlayerPrefs.SetInt(PrefKey, state);
                PlayerPrefs.Save();
                if (!value) ResetCheatState();
                Changed?.Invoke(value);
            }
        }

        /// <summary>켜고 끌 때 (시험 창들이 듣고 닫힌다).</summary>
        public static event Action<bool> Changed;

        public static void Toggle() => On = !On;

        /// <summary>F4 음악·효과음 시험 창을 열고 닫는다. 그 창(테스트 폴더)이 생길 때 넣는다. 없으면 null.</summary>
        public static Action ToggleSoundPanel;

        /// <summary>메뉴 버튼 글.</summary>
        public static string Label => On ? "디버그 모드: 켬" : "디버그 모드: 끔";

        /// <summary>저장하지 않는 시험 상태를 되돌린다 (무적·외형 미리보기는 DevCheats가 Changed를 듣고 되돌린다).</summary>
        static void ResetCheatState()
        {
            AstralKin.Meta.MetaSave.AllMapsOpenForTest = false;
            if (AstralKin.Meta.MetaSave.AllAscensionOpenForTest) AstralKin.Meta.MetaSave.SetAllAscensionOpenForTest(false);
            AstralKin.Enemies.BossPool.ForcedIndex = -1;
            AstralKin.Sound.Music.Preview = null;
        }
    }
}
