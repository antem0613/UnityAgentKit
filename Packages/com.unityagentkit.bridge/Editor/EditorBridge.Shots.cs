using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UnityAgentKit.Editor
{
    /// <summary>
    /// 再生しないで撮るスクリーンショット（見た目の確認用）。一時的なカメラで描いて PNG に書き、カメラはすぐ消す（シーンは変えない）。
    /// <list type="bullet">
    /// <item><c>shot &lt;file&gt; x y z tx ty tz [fov] [w] [h]</c>: 開いているシーンを (x,y,z) から (tx,ty,tz) を見て撮る。</item>
    /// <item><c>shot-prefab &lt;prefab&gt; &lt;file&gt; [yaw] [pitch] [w] [h]</c>: Prefab だけを置いた空の場所で、外形に合わせた距離から撮る（yaw 0 は入口側 -Z から）。</item>
    /// <item><c>where &lt;name&gt;</c>: 開いているシーンでその名前の物の位置と、見た目の外形を返す（カメラの向け先を決めるため）。</item>
    /// </list>
    /// </summary>
    public static partial class EditorBridge
    {
        static float F(List<string> a, int i, float d) => a.Count > i ? float.Parse(a[i], CultureInfo.InvariantCulture) : d;

        static string Shot(List<string> args)
        {
            if (args.Count < 7) return "ERROR: shot <file> x y z tx ty tz [fov] [w] [h]";
            var pos = new Vector3(F(args, 1, 0), F(args, 2, 0), F(args, 3, 0));
            var target = new Vector3(F(args, 4, 0), F(args, 5, 0), F(args, 6, 0));
            return Render(args[0], pos, target, F(args, 7, 60f), (int)F(args, 8, 1600), (int)F(args, 9, 900), default, false);
        }

        static string ShotPrefab(List<string> args)
        {
            if (args.Count < 2) return "ERROR: shot-prefab <prefab> <file> [yaw] [pitch] [w] [h]";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(args[0]);
            if (prefab == null) return $"ERROR: prefab not found: {args[0]}";
            float yaw = F(args, 2, 35f), pitch = F(args, 3, 25f);
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                var light = new GameObject("Light", typeof(Light));
                SceneManager.MoveGameObjectToScene(light, scene);
                var l = light.GetComponent<Light>();
                l.type = LightType.Directional;
                l.intensity = 1.3f;
                l.shadows = LightShadows.Soft;
                light.transform.rotation = Quaternion.Euler(50f, yaw - 30f, 0f);

                var b = new Bounds(go.transform.position, Vector3.zero);
                bool any = false;
                foreach (var r in go.GetComponentsInChildren<Renderer>())
                {
                    if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
                }
                const float fov = 40f;
                float dist = b.extents.magnitude / Mathf.Sin(fov * 0.5f * Mathf.Deg2Rad) * 1.05f;
                var dir = Quaternion.Euler(pitch, yaw, 0f) * Vector3.back;
                return Render(args[1], b.center + dir * dist, b.center, fov, (int)F(args, 4, 1600), (int)F(args, 5, 900), scene, true);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        static string Render(string file, Vector3 pos, Vector3 target, float fov, int w, int h, Scene scene, bool preview)
        {
            var camGo = new GameObject("Bridge Shot Camera") { hideFlags = HideFlags.HideAndDontSave };
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            try
            {
                if (preview) SceneManager.MoveGameObjectToScene(camGo, scene);
                var cam = camGo.AddComponent<Camera>();
                cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(target - pos));
                cam.fieldOfView = fov;
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = 2000f;
                cam.targetTexture = rt;
                if (preview)
                {
                    cam.scene = scene;
                    cam.clearFlags = CameraClearFlags.SolidColor;
                    cam.backgroundColor = new Color(0.32f, 0.36f, 0.4f);
                }
                cam.Render();
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                cam.targetTexture = null;
                var dir = Path.GetDirectoryName(Path.GetFullPath(file));
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllBytes(file, tex.EncodeToPNG());
                return $"wrote {file} ({w}x{h}) from {pos} to {target}";
            }
            finally
            {
                Object.DestroyImmediate(camGo);
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(tex);
            }
        }

        /// <summary>
        /// 再生中のゲームの画面を、有効なカメラを深さの順に描いて PNG にする（バッチモードの screenshot）。
        /// 画面に重ねる UI（Screen Space - Overlay）は、撮る間だけ一番手前のカメラの UI にして一緒に描く。
        /// </summary>
        static string CaptureCameras(string file, int w, int h)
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

        static string Where(List<string> args)
        {
            if (args.Count == 0) return "ERROR: where <name>";
            var sb = new StringBuilder();
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t.name != args[0]) continue;
                var b = new Bounds(t.position, Vector3.zero);
                bool any = false;
                foreach (var r in t.GetComponentsInChildren<Renderer>())
                {
                    if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
                }
                string path = t.name;
                for (var p = t.parent; p != null; p = p.parent) path = p.name + "/" + path;
                sb.AppendLine($"{path} at={t.position} yaw={t.eulerAngles.y:0} bounds={b.min}〜{b.max}");
            }
            return sb.Length > 0 ? sb.ToString() : $"not found: {args[0]}";
        }
    }
}
