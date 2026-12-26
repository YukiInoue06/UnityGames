using System;
using UnityEditor;
using UnityEditor.Build.Reporting;

namespace ZombieGame.EditorTools
{
    /// <summary>
    /// ブラウザ用のビルド。メニューの「ZombieGame > Webビルド」か、コマンドラインの
    /// -executeMethod ZombieGame.EditorTools.WebBuild.Build で実行する。
    /// </summary>
    public static class WebBuild
    {
        // Buildsフォルダは.gitignoreで除外している
        private const string OutputPath = "Builds/Web";

        [MenuItem("ZombieGame/Webビルド")]
        public static void Build()
        {
            BuildReport report = BuildPipeline.BuildPlayer(
                EditorBuildSettings.scenes, OutputPath, BuildTarget.WebGL, BuildOptions.None);

            // 例外にしておくと、コマンドラインから実行したときも失敗だとわかる
            if (report.summary.result != BuildResult.Succeeded)
                throw new Exception($"Webビルドに失敗しました: {report.summary.result}");
        }
    }
}
