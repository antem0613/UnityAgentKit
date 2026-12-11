using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace UnityAgentKit.Editor
{
    /// <summary>
    /// 開いているシーンのファイルがディスクで書き換わったら（外のツールが書いた・git で切り替えたなど）、
    /// Unity が「The following open scene(s) have been changed on disk. Do you want to reload?」と尋ねる前に読み直す。
    /// そのダイアログが出るとエディターが止まり、ブリッジからは何もできなくなるため。
    /// 未保存の変更があったときは、捨てる前に Temp/EditorBridge/backup へ控える。
    /// </summary>
    public static partial class EditorBridge
    {
        static readonly Dictionary<string, DateTime> s_SceneFileTimes = new();
        static string BackupDir => Path.Combine(s_Dir, "backup");

        [InitializeOnLoadMethod]
        static void InitSceneWatch()
        {
            // 自分で開いた・保存したときの時刻を覚える（それ以外の書き換えが「外から」）
            EditorSceneManager.sceneOpened += (scene, _) => Remember(scene.path);
            EditorSceneManager.sceneSaved += scene => Remember(scene.path);
        }

        static void Remember(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
            s_SceneFileTimes[path] = File.GetLastWriteTimeUtc(path);
        }

        static void WatchScenesOnDisk()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            List<string> changed = null;
            for (int i = 0; i < EditorSceneManager.sceneCount; i++)
            {
                var path = EditorSceneManager.GetSceneAt(i).path;
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) continue;
                var time = File.GetLastWriteTimeUtc(path);
                if (!s_SceneFileTimes.TryGetValue(path, out var known)) { s_SceneFileTimes[path] = time; continue; }
                if (time == known) continue;
                (changed ??= new List<string>()).Add(path);
            }
            if (changed == null) return;

            var active = EditorSceneManager.GetActiveScene().path;
            var open = new List<string>();
            for (int i = 0; i < EditorSceneManager.sceneCount; i++) open.Add(EditorSceneManager.GetSceneAt(i).path);
            foreach (var path in changed)
                if (EditorSceneManager.GetSceneByPath(path).isDirty) BackupScene(path);

            // 開いているシーンをすべてディスクの内容で開き直す（追加で開いていたものも同じ順に）
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            bool first = true;
            foreach (var path in open)
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) continue;
                EditorSceneManager.OpenScene(path, first ? OpenSceneMode.Single : OpenSceneMode.Additive);
                first = false;
            }
            if (!string.IsNullOrEmpty(active))
            {
                var a = EditorSceneManager.GetSceneByPath(active);
                if (a.IsValid()) EditorSceneManager.SetActiveScene(a);
            }
            // 次の返事に添える（ポーリングの合間に起きることが多いので、今のコマンドが無くても残しておく）
            Note($"reloaded from disk (changed outside the editor): {string.Join(", ", changed)}");
        }

        /// <summary>未保存の変更があるシーンを、捨てる前に Temp へ控える（Assets の外なので取り込まれない）。</summary>
        static void BackupScene(string path)
        {
            var scene = EditorSceneManager.GetSceneByPath(path);
            if (!scene.IsValid() || !scene.isDirty) return;
            try
            {
                Directory.CreateDirectory(BackupDir);
                var file = Path.Combine(BackupDir, $"{Path.GetFileNameWithoutExtension(path)}-{DateTime.Now:yyyyMMdd-HHmmss}.unity");
                var relative = "Temp/EditorBridge/backup/" + Path.GetFileName(file);
                if (EditorSceneManager.SaveScene(scene, relative, true))
                    Debug.LogWarning($"[EditorBridge] unsaved changes in {path} were backed up to {relative}");
                else
                    Debug.LogWarning($"[EditorBridge] could not back up unsaved changes in {path}");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[EditorBridge] could not back up unsaved changes in {path}: {e.Message}");
            }
        }
    }
}
