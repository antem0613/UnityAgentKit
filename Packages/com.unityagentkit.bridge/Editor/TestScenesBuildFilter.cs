using System.Linq;
using UnityEditor;
using UnityEngine;

namespace UnityAgentKit.Editor
{
    /// <summary>
    /// テスト用シーン（設定の testScenesDir）を通常のビルドから外す（設定の excludeTestScenesFromBuild がオンのとき）。
    /// ブリッジの play は再生したシーンをビルド設定に足すので、何もしないとテスト用シーンが製品ビルドに入る。
    /// スタンドアロンでテストしたいときはメニューで含めるように切り替える。
    /// </summary>
    [InitializeOnLoad]
    static class TestScenesBuildFilter
    {
        const string k_PrefKey = "UnityAgentKit.IncludeTestScenesInBuild";
        const string k_MenuPath = "Tools/Agent Kit/Include Test Scenes In Player Build";

        static TestScenesBuildFilter()
        {
            if (AgentKitSettings.Load().excludeTestScenesFromBuild) BuildPlayerWindow.RegisterBuildPlayerHandler(Build);
        }

        static bool Include
        {
            get => EditorPrefs.GetBool(k_PrefKey, false);
            set => EditorPrefs.SetBool(k_PrefKey, value);
        }

        [MenuItem(k_MenuPath, priority = 920)]
        static void Toggle() => Include = !Include;

        [MenuItem(k_MenuPath, true)]
        static bool ToggleValidate()
        {
            Menu.SetChecked(k_MenuPath, Include);
            return AgentKitSettings.Load().excludeTestScenesFromBuild;
        }

        static void Build(BuildPlayerOptions options)
        {
            var dir = AgentKitSettings.Load().testScenesDir.TrimEnd('/') + "/";
            if (!Include && options.scenes != null)
            {
                var filtered = options.scenes.Where(s => !s.Replace('\\', '/').StartsWith(dir)).ToArray();
                if (filtered.Length != options.scenes.Length)
                    Debug.Log($"[AgentKit] テスト用シーンを {options.scenes.Length - filtered.Length} 個ビルドから外しました（{k_MenuPath} で切り替え）");
                options.scenes = filtered;
            }
            BuildPlayerWindow.DefaultBuildMethods.BuildPlayer(options);
        }
    }
}
