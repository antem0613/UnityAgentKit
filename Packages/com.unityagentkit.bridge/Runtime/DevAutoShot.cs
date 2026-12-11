#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System.Collections;
using UnityEngine;

namespace UnityAgentKit
{
    /// <summary>
    /// Development ビルドを起動して見た目を確かめる: <c>Game.exe -autoshot 出力.png [-autodelay 秒]</c>
    /// で、最初のシーンを読み込み、待ってから（既定 1 秒）画面を書いて終わる。ビルドで描画が変わっていないかを見るため。
    /// ゲームの状態を作ってから撮りたいときは、<see cref="BeforeShot"/> に足す（Development ビルドだけ）。
    /// </summary>
    public static class DevAutoShot
    {
        /// <summary>撮る前に呼ぶ（引数はコマンドライン）。ゲームが面を読む・場所を変えるなどに使う。</summary>
        public static event System.Action<string[]> BeforeShot;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, "-autoshot");
            if (i < 0 || i + 1 >= args.Length) return;
            int j = System.Array.IndexOf(args, "-autodelay");
            float delay = j >= 0 && j + 1 < args.Length ? float.Parse(args[j + 1], System.Globalization.CultureInfo.InvariantCulture) : 1f;
            var go = new GameObject("DevAutoShot");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<Runner>().StartCoroutine(Go(args, args[i + 1], delay));
        }

        static IEnumerator Go(string[] args, string file, float delay)
        {
            yield return null;
            BeforeShot?.Invoke(args);
            yield return new WaitForSecondsRealtime(delay);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(file);
            Debug.Log($"[DevAutoShot] wrote {file}");
            yield return new WaitForSecondsRealtime(1f);
            Application.Quit();
        }

        class Runner : MonoBehaviour { }
    }
}
#endif
