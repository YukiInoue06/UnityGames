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
        // スマホで横持ちに固定するページ。Assets/WebGLTemplates/Landscape にある
        private const string Template = "PROJECT:Landscape";

        [MenuItem("ZombieGame/Webビルド")]
        public static void Build()
        {
            // iPhoneがそのまま読める圧縮形式にする (既定のDXTだと、読み込み時に展開されてメモリを4倍以上使う)
            EditorUserBuildSettings.webGLBuildSubtarget = WebGLTextureSubtarget.ASTC;

            // プロジェクトの設定は書き換えたままにせず、終わったら元に戻す
            string usualTemplate = PlayerSettings.WebGL.template;
            BuildReport report;
            try
            {
                PlayerSettings.WebGL.template = Template;
                report = BuildPipeline.BuildPlayer(
                    EditorBuildSettings.scenes, OutputPath, BuildTarget.WebGL, BuildOptions.None);
            }
            finally
            {
                PlayerSettings.WebGL.template = usualTemplate;
            }

            // 例外にしておくと、コマンドラインから実行したときも失敗だとわかる
            if (report.summary.result != BuildResult.Succeeded)
                throw new Exception($"Webビルドに失敗しました: {report.summary.result}");
        }
    }
}
