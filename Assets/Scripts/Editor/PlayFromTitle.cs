using UnityEditor;
using UnityEditor.SceneManagement;

namespace AstralKin.EditorTools
{
    /// <summary>
    /// 에디터 플레이 버튼을 누르면 지금 열린 씬과 상관없이 항상 타이틀 씬(Assets/Scenes/Title.unity)부터 시작한다 (12/4 NK).
    /// 실제 게임(빌드 첫 씬도 Title)처럼 타이틀 → 마을 → 던전 순서로 들어간다. 플레이를 끝내면 열려 있던 씬으로 돌아온다.
    /// - 시험 씬(Assets/_Test/ 아래 등)을 바로 돌리고 싶으면 메뉴 AstralKin > 플레이 버튼으로 타이틀부터 시작 으로 끈다.
    ///   켜고 끈 값은 이 PC에만 남는다 (EditorPrefs, 기본: 켜짐).
    /// - 처음 버전은 시험 씬이 열려 있으면 타이틀을 건너뛰었는데, NK가 "게임 시작 시 타이틀이 나오게" 해 달라고 해서 항상 타이틀로 바꿨다.
    /// </summary>
    [InitializeOnLoad]
    public static class PlayFromTitle
    {
        const string TitleScenePath = "Assets/Scenes/Title.unity";
        const string PrefKey = "AstralKin.PlayFromTitle";
        const string MenuPath = "AstralKin/플레이 버튼으로 타이틀부터 시작";

        static PlayFromTitle()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode) Apply();
            };
            EditorApplication.delayCall += Apply;
        }

        /// <summary>켜져 있으면 플레이 버튼이 타이틀부터 시작한다 (기본: 켜짐).</summary>
        public static bool Enabled
        {
            get => EditorPrefs.GetBool(PrefKey, true);
            set => EditorPrefs.SetBool(PrefKey, value);
        }

        [MenuItem(MenuPath, false, 100)]
        static void Toggle()
        {
            Enabled = !Enabled;
            Apply();
        }

        [MenuItem(MenuPath, true)]
        static bool ToggleValidate()
        {
            Menu.SetChecked(MenuPath, Enabled);
            return true;
        }

        /// <summary>설정을 보고 플레이 시작 씬을 정한다. 플레이 중에는 바꾸지 않는다.</summary>
        static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            EditorSceneManager.playModeStartScene = Enabled ? AssetDatabase.LoadAssetAtPath<SceneAsset>(TitleScenePath) : null;
        }
    }
}
