using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace UnityAgentKit.Editor
{
    /// <summary>
    /// ビルドのあと、プロジェクトの設定をディスクに書き戻す。ビルドの前処理（Input System など）が設定に一時的に足したもの
    /// （preloadedAssets）はディスクに書かれるが、後処理で外したものはメモリにしか無く、エディターを閉じるまでディスクに残る。
    /// そのままだと、開いたままのエディターで作業してコミットすると、一時的な状態が入る。
    /// </summary>
    class BuildSettingsFlush : IPostprocessBuildWithReport
    {
        public int callbackOrder => int.MaxValue;

        public void OnPostprocessBuild(BuildReport report)
        {
            // 後処理がすべて終わってから書く
            EditorApplication.delayCall += AssetDatabase.SaveAssets;
        }
    }
}
