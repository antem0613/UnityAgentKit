using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace UnityAgentKit
{
    /// <summary>
    /// 再生中の画面を撮る。シナリオからは <c>yield return Shot("名前")</c>（ScenarioSuite）。
    /// 動いているものを時刻を決めて撮るときは、時刻まで待ってから撮る（<c>yield return WaitUntil(() =&gt; t &gt;= 10, 30); yield return Shot("10s");</c>）。
    /// </summary>
    public static class AgentShot
    {
        /// <summary>シナリオの Shot の置き場所。既定は &lt;プロジェクト&gt;/Temp/AgentKit/shots（Unity を起動し直すと消える）。環境変数 AGENTKIT_SHOTS で変える。</summary>
        public static string Dir
        {
            get
            {
                var env = System.Environment.GetEnvironmentVariable("AGENTKIT_SHOTS");
                return !string.IsNullOrEmpty(env) ? env : Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", "Temp", "AgentKit", "shots");
            }
        }

        /// <summary>
        /// 再生中のゲームの画面を、有効なカメラを深さの順に描いて PNG にする（バッチモードの screenshot）。
        /// 画面に重ねる UI（Screen Space - Overlay）は、撮る間だけ一番手前のカメラの UI にして一緒に描く。
        /// バッチモードでも画面のエディターでも同じに撮れる（ScreenCapture はバッチモードでは何も書かない）。
        /// </summary>
        public static string Cameras(string file, int w, int h)
        {
            var cams = new List<Camera>();
            foreach (var c in Camera.allCameras) if (c.targetTexture == null) cams.Add(c);
            if (cams.Count == 0) return "ERROR: no enabled camera to render";
            cams.Sort((a, b) => a.depth.CompareTo(b.depth));
            var top = cams[cams.Count - 1];
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            var overlays = new List<Canvas>();
            var sorting = new List<(int layer, int order)>();
            foreach (var cv in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (cv.isRootCanvas && cv.renderMode == RenderMode.ScreenSpaceOverlay) overlays.Add(cv);
            try
            {
                // カメラの前に置き直した Canvas は、スプライトと同じ並べ方になる（2D では奥行きでなく Sorting Layer と Order）。
                // オーバーレイはいつも一番手前なので、いちばん後ろの Sorting Layer の一番大きい Order にして、手前に描く
                var lastLayer = SortingLayer.layers.Length > 0 ? SortingLayer.layers[SortingLayer.layers.Length - 1].id : 0;
                overlays.Sort((a, b) => a.sortingOrder.CompareTo(b.sortingOrder));   // オーバーレイどうしの前後は保つ
                for (int i = 0; i < overlays.Count; i++)
                {
                    var cv = overlays[i];
                    sorting.Add((cv.sortingLayerID, cv.sortingOrder));
                    cv.sortingLayerID = lastLayer;
                    cv.sortingOrder = short.MaxValue - (overlays.Count - 1 - i);
                    cv.renderMode = RenderMode.ScreenSpaceCamera;
                    cv.worldCamera = top;
                    cv.planeDistance = top.nearClipPlane + 0.01f;
                }
                foreach (var c in cams) c.targetTexture = rt;
                Canvas.ForceUpdateCanvases();
                foreach (var c in cams) c.Render();
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                var dir = Path.GetDirectoryName(Path.GetFullPath(file));
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllBytes(file, tex.EncodeToPNG());
                return $"wrote {file} ({w}x{h}, {cams.Count} camera(s), {overlays.Count} overlay canvas(es))";
            }
            finally
            {
                foreach (var c in cams) if (c != null) { c.targetTexture = null; c.ResetAspect(); }
                for (int i = 0; i < overlays.Count; i++)
                {
                    var cv = overlays[i];
                    if (cv == null) continue;
                    cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.worldCamera = null;
                    if (i < sorting.Count) { cv.sortingLayerID = sorting[i].layer; cv.sortingOrder = sorting[i].order; }
                }
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(tex);
            }
        }
    }
}
