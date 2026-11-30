using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace AstralKin.TestSH.EditorTools
{
    /// <summary>
    /// TEMP: SH 4단계 테스트 씬만 넣은 Windows 빌드를 만든다 (두 창을 띄워 멀티로 한 층을 돌려 보는 용도).
    /// 메뉴 AstralKin > TEMP > SH 4단계 테스트 빌드, 또는 명령줄 -executeMethod AstralKin.TestSH.EditorTools.BuildStep4_TEMP.Build
    /// 결과: 프로젝트 폴더/Build/SHStep4/AstralKinSH4.exe (Build/는 Git에 올라가지 않는다). 메뉴·거점이 나오면 지운다.
    /// </summary>
    public static class BuildStep4_TEMP
    {
        const string Scene = "Assets/_Test/SH/Step4/RunTest_TEMP.unity";
        const string Output = "Build/SHStep4/AstralKinSH4.exe";

        [MenuItem("AstralKin/TEMP/SH 4단계 테스트 빌드")]
        public static void Build()
        {
            var options = new BuildPlayerOptions
            {
                scenes = new[] { Scene },
                locationPathName = Output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development
            };
            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"[BuildStep4_TEMP] {report.summary.result}, 오류 {report.summary.totalErrors}개, {Output}");
            if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
