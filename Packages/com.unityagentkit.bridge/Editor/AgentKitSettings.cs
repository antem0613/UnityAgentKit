using System;
using System.IO;
using UnityEngine;

namespace UnityAgentKit.Editor
{
    /// <summary>
    /// プロジェクトごとの設定（ProjectSettings/AgentKitSettings.json。無ければ既定値）。
    /// ファイルを直したら次のコマンドから効く（毎回読み直す。小さいので気にしない）。
    /// </summary>
    [Serializable]
    public class AgentKitSettings
    {
        const string k_Path = "ProjectSettings/AgentKitSettings.json";

        [Tooltip("ブリッジの menu コマンドで実行してよいメニューの頭")]
        public string[] menuPrefixes = { "Tools/" };

        [Tooltip("テスト用シーンのフォルダ。ここのシーンは通常のビルドから外す（excludeTestScenesFromBuild）")]
        public string testScenesDir = "Assets/Scenes/Tests";

        [Tooltip("テスト用シーンを通常のビルドから外す。ビルドボタンの処理を差し替えるので、ほかで差し替えているプロジェクトではオフのまま。Tools/Agent Kit/Include Test Scenes In Player Build で一時的に含められる")]
        public bool excludeTestScenesFromBuild = false;

        [Tooltip("play のとき、再生するシーンをビルド設定に足す（Netcode などが「追加しますか」と尋ねて止まるのを防ぐ）")]
        public bool addPlayedSceneToBuild = true;

        public static AgentKitSettings Load()
        {
            try
            {
                if (File.Exists(k_Path)) return JsonUtility.FromJson<AgentKitSettings>(File.ReadAllText(k_Path)) ?? new AgentKitSettings();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[AgentKit] {k_Path} を読めない（既定値を使う）: {e.Message}");
            }
            return new AgentKitSettings();
        }

        public void Save() => File.WriteAllText(k_Path, JsonUtility.ToJson(this, true));
    }
}
