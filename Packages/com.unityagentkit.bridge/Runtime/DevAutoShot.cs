#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System.Collections;
using UnityEngine;

namespace UnityAgentKit
{
    /// <summary>
    /// Development ビルドを起動して見た目を確かめる: <c>Game.exe -autoshot 出力.png [-autodelay 秒]</c>
    /// で、最初のシーンを読み込み、待ってから（既定 1 秒）画面を書いて終わる。ビルドで描画が変わっていないかを見るため。
    /// ゲームの状態を作ってから撮りたいときは、<see cref="BeforeShot"/> に足す（Development ビルドだけ）。
    /// 起動から撮るまでに出た例外・エラーを数え、ログに <c>[DevAutoShot] errors N</c> と書き、終了コードを N にして終わる
    /// （ビルドに成功しても、シェーダーが外れる・Resources に無いなどで起動すると落ちることがあるため）。
    /// </summary>
    public static class DevAutoShot
    {
        /// <summary>撮る前に呼ぶ（引数はコマンドライン）。ゲームが面を読む・場所を変えるなどに使う。</summary>
        public static event System.Action<string[]> BeforeShot;

        static int s_errors;
        static string s_first;

        // 最初のシーンの Awake で出る例外も数えたいので、シーンより先に聞き始める
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Listen()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-autoshot") < 0) return;
            s_errors = 0; s_first = null;
            Application.logMessageReceived += (msg, stack, type) =>
            {
                if (type != LogType.Exception && type != LogType.Error && type != LogType.Assert) return;
                s_errors++;
                if (s_first == null) s_first = msg;
            };
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, "-autoshot");
            if (i < 0 || i + 1 >= args.Length) return;
            int j = System.Array.IndexOf(args, "-autodelay");
            float delay = j >= 0 && j + 1 < args.Length ? float.Parse(args[j + 1], System.Globalization.CultureInfo.InvariantCulture) : 1f;
            // 窓が前に出ていないと（ほかの窓を使っている）プレイヤーは止まり、撮らずに終わらない
            Application.runInBackground = true;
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
            Debug.Log($"[DevAutoShot] errors {s_errors}" + (s_first != null ? $" (first: {s_first})" : ""));
            Application.Quit(Mathf.Min(s_errors, 100));
        }

        class Runner : MonoBehaviour { }
    }
}
#endif
