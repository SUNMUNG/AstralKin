using System.Collections.Generic;
using AstralKin.Sound;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AstralKin.TestNK
{
    /// <summary>
    /// TEMP: 효과음을 하나씩 눌러서 들어 보는 시험 창 (F4). 에디터와 개발 빌드에서만 생긴다.
    /// Sfx 표에 있는 소리를 모두 보여 주고, 누르면 게임에서 나는 크기 그대로 튼다. 파일이 없는 소리는 "(파일 없음)"으로 보인다.
    /// 소리가 마음에 드는지 확인하려고 만들었다 (12/9 NK). 최종 소리가 정해지면 지운다.
    /// 맨 위에는 배경 음악 곡 버튼이 있다: 누르면 그 곡만 계속 틀고, "자동"을 누르면 다시 있는 곳에 맞춰 고른다 (Music.Preview).
    /// </summary>
    public class SfxTestPanel_TEMP : MonoBehaviour
    {
        static SfxTestPanel_TEMP instance;

        bool open;
        Vector2 scroll;
        List<string> names, songs;
        GUIStyle label;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null || !(Application.isEditor || Debug.isDebugBuild)) return;
            var go = new GameObject("SfxTestPanel_TEMP (F4)");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<SfxTestPanel_TEMP>();
            // 12/11 NK: 디버그 창(ESC 메뉴 → 디버그 모드)에서도 이 창을 연다
            AstralKin.DevTools.DevMode.ToggleSoundPanel = () => { if (instance != null) instance.open = !instance.open; };
        }

        void Update()
        {
            // 12/10 NK: ESC 메뉴의 디버그 모드가 꺼져 있으면 열리지 않는다
            if (!AstralKin.DevTools.DevMode.On) { open = false; return; }
            var kb = Keyboard.current;
            if (kb != null && kb.f4Key.wasPressedThisFrame) open = !open;
        }

        void OnGUI()
        {
            if (!open || !AstralKin.DevTools.DevMode.On) return;
            names ??= new List<string>(Sfx.Names);
            songs ??= new List<string>(Music.Names);
            label ??= new GUIStyle(GUI.skin.label) { fontSize = 13, normal = { textColor = Color.white } };
            const float w = 330f;
            var area = new Rect(10f, 60f, w, Mathf.Min(670f, Screen.height - 70f));
            GUI.Box(area, "음악·효과음 듣기 (F4로 닫기)");
            GUILayout.BeginArea(new Rect(area.x + 8f, area.y + 24f, area.width - 16f, area.height - 30f));
            GUILayout.Label($"소리 {names.Count}개. 누르면 게임에서 나는 크기로 들린다.", label);
            scroll = GUILayout.BeginScrollView(scroll);
            GUILayout.Label($"배경 음악: 지금 {(string.IsNullOrEmpty(Music.Playing) ? "없음" : Music.Playing)}{(Music.Preview != null ? " (고정)" : "")}", label);
            if (GUILayout.Button(Music.Preview == null ? "▶ 자동 (있는 곳에 맞춰 고름)" : "자동으로 되돌리기")) Music.Preview = null;
            foreach (var song in songs)
            {
                bool has = Music.Has(song);
                GUI.enabled = has;
                if (GUILayout.Button($"{(Music.Preview == song ? "▶ " : "")}{Music.LabelOf(song)}  [{song}]{(has ? "" : "  (파일 없음)")}")) Music.Preview = song;
                GUI.enabled = true;
            }
            GUILayout.Space(8f);
            GUILayout.Label("효과음", label);
            foreach (var name in names)
            {
                bool has = Sfx.Has(name);
                string text = $"{Sfx.LabelOf(name)}  [{name}]{(has ? "" : "  (파일 없음)")}";
                GUI.enabled = has;
                if (GUILayout.Button(text)) Sfx.Play(name);
                GUI.enabled = true;
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }
    }
}
