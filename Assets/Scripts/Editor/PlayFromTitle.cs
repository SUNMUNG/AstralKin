using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace AstralKin.EditorTools
{
    /// <summary>
    /// 에디터 플레이 버튼을 누르면 지금 열린 씬이 아니라 타이틀 씬(Assets/Scenes/Title.unity)부터 시작한다 (12/4 NK).
    /// 실제 게임처럼 타이틀 → 마을 → 던전 순서로 들어가서 확인하려고 쓴다. 플레이를 끝내면 열려 있던 씬으로 돌아온다.
    /// - 테스트 씬(Assets/_Test/ 아래)이 열려 있으면 그 씬을 그대로 연다 (각자 시험 씬을 바로 돌릴 수 있게).
    /// - 메뉴 AstralKin > 플레이 버튼으로 타이틀부터 시작 으로 끄고 켠다. 켜고 끈 값은 이 PC에만 남는다 (EditorPrefs).
    /// </summary>
    [InitializeOnLoad]
    public static class PlayFromTitle
    {
        const string TitleScenePath = "Assets/Scenes/Title.unity";
        const string TestFolder = "Assets/_Test/";
        const string PrefKey = "AstralKin.PlayFromTitle";
        const string MenuPath = "AstralKin/플레이 버튼으로 타이틀부터 시작";

        static PlayFromTitle()
        {
            EditorSceneManager.activeSceneChangedInEditMode += (_, _) => Apply();
            EditorSceneManager.sceneOpened += (_, _) => Apply();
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

        /// <summary>지금 열린 씬과 설정을 보고 플레이 시작 씬을 정한다. 플레이 중에는 바꾸지 않는다.</summary>
        static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            string active = SceneManager.GetActiveScene().path ?? "";
            bool testScene = active.StartsWith(TestFolder);
            var title = AssetDatabase.LoadAssetAtPath<SceneAsset>(TitleScenePath);
            EditorSceneManager.playModeStartScene = Enabled && !testScene ? title : null;
        }
    }
}
