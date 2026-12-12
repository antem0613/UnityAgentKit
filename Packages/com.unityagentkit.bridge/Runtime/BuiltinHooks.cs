using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace UnityAgentKit
{
    /// <summary>
    /// どのプロジェクトでも使える再生中のフック（<c>hook 名前 [引数...]</c>）。プロジェクトのフックは別のクラスに [BridgeHooks] を付けて足す。
    /// </summary>
    [BridgeHooks]
    public static class BuiltinHooks
    {
        /// <summary>run &lt;名前 [名前...]|all&gt; — シナリオを始める（run.sh が使う）。</summary>
        public static string Run(string[] args)
        {
            var r = ScenarioRunner.Instance;
            if (r == null) return "no ScenarioRunner in scene";
            return r.Run(args.Length > 0 ? string.Join(",", args) : "all");
        }

        /// <summary>scenario — 流している途中なら running、終わっていれば結果の 1 行（run.sh が使う）。</summary>
        public static string Scenario(string[] args)
        {
            var r = ScenarioRunner.Instance;
            if (r == null) return "no ScenarioRunner in scene";
            return r.IsRunning ? "running" : r.LastSummary;
        }

        /// <summary>scenarios — 登録されているシナリオの名前と説明。</summary>
        public static string Scenarios(string[] args)
        {
            var sb = new StringBuilder();
            foreach (var n in ScenarioRunner.Names) sb.AppendLine($"{n}: {ScenarioRunner.About(n)}");
            return sb.Length == 0 ? "(no scenarios)" : sb.ToString().TrimEnd();
        }

        /// <summary>tree &lt;ルートの名前&gt; [深さ] — 階層を、有効かどうか・主なコンポーネント・位置（UI は大きさ）・文字付きで出す。名前を省くと全部のルート。</summary>
        public static string Tree(string[] args)
        {
            string rootName = args.Length > 0 ? args[0] : null;
            int maxDepth = args.Length > 1 ? int.Parse(args[1]) : 6;
            var sb = new StringBuilder();
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.parent == null && (rootName == null || t.name == rootName)) Dump(t, 0);
            return sb.Length == 0 ? $"no root named '{rootName}'" : sb.ToString();

            void Dump(Transform t, int depth)
            {
                var comps = new List<string>();
                foreach (var c in t.GetComponents<Component>())
                {
                    if (c == null) { comps.Add("(missing script)"); continue; }
                    var n = c.GetType().Name;
                    if (n is "Transform" or "RectTransform" or "CanvasRenderer" or "LayoutElement") continue;
                    comps.Add(n);
                }
                var rt = t as RectTransform;
                var text = TextOf(t.gameObject, false);
                sb.AppendLine($"{new string(' ', depth * 2)}{t.name}{(t.gameObject.activeSelf ? "" : " (off)")} [{string.Join(",", comps)}]" +
                    (rt != null ? $" pos={rt.anchoredPosition} size={rt.sizeDelta}" : $" at={Fmt(t.position)} yaw={t.eulerAngles.y:0}") +
                    (text != null ? $" '{text.Replace("\n", " ")}'" : ""));
                if (depth >= maxDepth) return;
                foreach (Transform c in t) Dump(c, depth + 1);
            }
        }

        /// <summary>bounds &lt;パス&gt; — その下の見た目（Renderer）ごとに、メッシュの名前・頂点数・ワールドの外形を出す。見た目の形を数字で確かめる用。</summary>
        public static string Bounds(string[] args)
        {
            var go = args.Length > 0 ? GameObject.Find(args[0]) : null;
            if (go == null) return "not found";
            var sb = new StringBuilder();
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var mf = r.GetComponent<MeshFilter>();
                var m = mf != null ? mf.sharedMesh : null;
                sb.AppendLine($"{r.name}: {(m != null ? $"{m.name} v{m.vertexCount}" : "-")} {Fmt(r.bounds.min)}〜{Fmt(r.bounds.max)}");
            }
            return sb.ToString();
        }

        /// <summary>overview x y z tx ty tz | off — 確認用のカメラを置いて (tx,ty,tz) を見る（screenshot で撮る用）。</summary>
        public static string Overview(string[] args)
        {
            var existing = GameObject.Find("Agent Overview Camera");
            if (args.Length > 0 && args[0] == "off") { if (existing != null) Object.Destroy(existing); return "removed"; }
            if (args.Length < 6) return "usage: overview x y z tx ty tz | off";
            var go = existing != null ? existing : new GameObject("Agent Overview Camera");
            if (!go.TryGetComponent<Camera>(out var cam)) cam = go.AddComponent<Camera>();
            cam.depth = 100;
            cam.stereoTargetEye = StereoTargetEyeMask.None;
            go.transform.position = new Vector3(F(args[0]), F(args[1]), F(args[2]));
            go.transform.LookAt(new Vector3(F(args[3]), F(args[4]), F(args[5])));
            return $"overview at {Fmt(go.transform.position)}";
        }

        /// <summary>
        /// uiclick &lt;ボタンの文字&gt; — 表示中のボタン（UnityEngine.UI.Button）を文字で探して押す。
        /// 文字は TextMeshPro・Text のどちらでもよい（text プロパティを読む）。
        /// </summary>
        public static string UIClick(string[] args)
        {
            var text = string.Join(" ", args).Trim();
            var exact = new List<(MonoBehaviour b, string label)>();
            var partial = new List<(MonoBehaviour b, string label)>();
            foreach (var b in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                if (b.GetType().FullName != "UnityEngine.UI.Button" || !b.isActiveAndEnabled) continue;
                var label = TextOf(b.gameObject, true);
                if (label == null) continue;
                if (label.Trim() == text) exact.Add((b, label));
                else if (label.Contains(text)) partial.Add((b, label));
            }
            // 文字がぴったり合うものを先に。部分一致は 1 つに決まるときだけ押す（"1" で "10" を押したりしない）
            var pick = exact.Count > 0 ? exact : partial;
            if (pick.Count == 0) return $"no button '{text}'";
            if (pick.Count > 1)
                return $"ERROR: {pick.Count} buttons match '{text}' ({(exact.Count > 0 ? "exact" : "partial")}): " +
                       string.Join(", ", pick.Select(x => $"'{x.label}' at {PathOf(x.b.transform)}"));
            var hit = pick[0];
            var interactable = hit.b.GetType().GetProperty("interactable")?.GetValue(hit.b) as bool?;
            if (interactable == false) return $"ERROR: button '{hit.label}' is not interactable";
            var onClick = hit.b.GetType().GetProperty("onClick")?.GetValue(hit.b);
            onClick?.GetType().GetMethod("Invoke", System.Type.EmptyTypes)?.Invoke(onClick, null);
            return $"clicked '{hit.label}'";
        }

        /// <summary>find &lt;名前の一部&gt; — 名前に含むオブジェクトのパスと位置（無効なものも）。</summary>
        public static string Find(string[] args)
        {
            var key = args.Length > 0 ? args[0] : "";
            var sb = new StringBuilder();
            int n = 0;
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!t.name.Contains(key)) continue;
                if (++n > 50) { sb.AppendLine("…"); break; }
                sb.AppendLine($"{PathOf(t)}{(t.gameObject.activeInHierarchy ? "" : " (off)")} at={Fmt(t.position)}");
            }
            return n == 0 ? $"nothing named like '{key}'" : sb.ToString();
        }

        /// <summary>timescale [値] — 時間の進み（待つ確認を速く回す・ゆっくり見る）。省くと今の値。</summary>
        public static string TimeScale(string[] args)
        {
            if (args.Length > 0) Time.timeScale = F(args[0]);
            return $"timeScale={Time.timeScale}";
        }

        /// <summary>そのオブジェクト（include children なら子も）の文字（text プロパティを持つコンポーネント）を返す。</summary>
        public static string TextOf(GameObject go, bool includeChildren)
        {
            var comps = includeChildren ? go.GetComponentsInChildren<Component>() : go.GetComponents<Component>();
            foreach (var c in comps)
            {
                if (c == null || c is Transform) continue;
                var p = c.GetType().GetProperty("text", BindingFlags.Public | BindingFlags.Instance);
                if (p != null && p.PropertyType == typeof(string) && p.GetValue(c) is string s) return s;
            }
            return null;
        }

        public static string PathOf(Transform t)
        {
            var s = t.name;
            while (t.parent != null) { t = t.parent; s = t.name + "/" + s; }
            return s;
        }

        static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
        static string Fmt(Vector3 v) => $"({v.x:0.00},{v.y:0.00},{v.z:0.00})";
    }
}
