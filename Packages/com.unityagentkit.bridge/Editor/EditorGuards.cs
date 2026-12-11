using UnityEditor;
using UnityEditor.SceneManagement;

namespace UnityAgentKit.Editor
{
    /// <summary>
    /// プロジェクトのエディタースクリプト（ビルダー・メニュー）の入口で使う。ブリッジから呼ばれたときにダイアログを出さない。
    /// ダイアログが出るとエディターが止まり、外からは閉じられない（ユーザーが押すまで何もできない）。
    /// </summary>
    public static class EditorGuards
    {
        /// <summary>
        /// シーンを切り替える前に呼ぶ。手で実行したときは保存を尋ね、ブリッジからのときは未保存の変更があれば止めて理由を返事に添える
        /// （そのときは bridge の save / discard で決めてから流し直す）。
        /// </summary>
        public static bool ConfirmLeaveScenes()
        {
            if (!EditorBridge.IsExecuting) return EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
            var dirty = EditorBridge.DirtyScenes();
            if (dirty.Count == 0) return true;
            EditorBridge.Note($"stopped without running: unsaved changes in {string.Join(", ", dirty)}. send 'save' or 'discard', then run it again");
            return false;
        }

        /// <summary>
        /// 手で直したシーン・Prefab・メッシュを初期の形に戻すメニューの入口で呼ぶ。
        /// ブリッジからは実行しない（直した値が消えると戻せないので、ユーザーがメニューから実行する）。手で実行したときは確かめる。
        /// </summary>
        public static bool ConfirmOverwrite(string what)
        {
            if (EditorBridge.IsExecuting)
            {
                EditorBridge.Note($"stopped without running: this menu overwrites {what} (hand edits are lost). ask the user to run it from the Unity menu if it is really needed");
                return false;
            }
            return EditorUtility.DisplayDialog("上書きの確認", $"{what} を作り直します。エディターで直した値や形は初期の状態に戻ります。続けますか？", "作り直す", "やめる");
        }

        /// <summary>ブリッジのコマンドの返事に一言添える（止めた理由など）。</summary>
        public static void Note(string message) => EditorBridge.Note(message);

        /// <summary>今ブリッジのコマンドを実行中か。</summary>
        public static bool FromBridge => EditorBridge.IsExecuting;
    }
}
