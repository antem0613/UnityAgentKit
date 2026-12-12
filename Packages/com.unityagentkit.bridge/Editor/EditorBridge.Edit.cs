using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace UnityAgentKit.Editor
{
    /// <summary>
    /// シーンと Prefab を、エディターの API で直接作る・直すコマンド。変えたらその場で保存する。
    /// YAML を外から書き換える（ダイアログの元）ことも、ビルダーのコードを書いて流す（コードが正本になる）ことも要らなくする。
    ///
    /// <para>target は <c>scene</c>（今のアクティブなシーン）か <c>Assets/...prefab</c>。
    /// path は階層のパス（<c>Course/LowTunnel/Visual</c>）。Prefab ではルートからの相対（ルート自身は <c>.</c>）。
    /// 同じ名前が並ぶときは <c>Name[1]</c> のように何番目か（0 から）を付ける。</para>
    /// <list type="bullet">
    /// <item><c>scene-new &lt;path&gt;</c>: 空のシーンを作って保存し、開く。</item>
    /// <item><c>prefab-new &lt;path&gt; [元の Prefab] [variant=1]</c>: Prefab を作る（元があれば複製、variant=1 ならバリアント）。</item>
    /// <item><c>add &lt;target&gt; &lt;Prefab|empty[:名前]|primitive:Cube&gt; [parent=パス] [name=名前] [pos=x,y,z] [rot=x,y,z] [scale=x,y,z|s] [world=1]</c></item>
    /// <item><c>set &lt;target&gt; &lt;path&gt; &lt;Component&gt; &lt;property&gt; &lt;value&gt;</c>: SerializedProperty の名前（m_Foo / フィールド名）か、
    /// Transform の position / euler / scale、GameObject の active / name / layer / tag。値は数値・true/false・列挙の名前・x,y,z・#RRGGBB・
    /// Assets/... のアセット（Assets/a.fbx#サブアセット名）・path:階層のパス（同じ target の中の物）・null。</item>
    /// <item><c>remove &lt;target&gt; &lt;path&gt;</c>、<c>component &lt;target&gt; &lt;path&gt; &lt;Type&gt; [remove]</c></item>
    /// <item><c>get &lt;target&gt; [path] [Component] [property]</c>: 階層・コンポーネント・値を読む（保存しない）。</item>
    /// </list>
    /// シーンを変えるコマンドは、そのシーンに未保存の変更があると断る（誰の変更か分からないものを一緒に保存しないため）。
    /// </summary>
    public static partial class EditorBridge
    {
        static readonly string[] k_EditCommands = { "scene-new", "prefab-new", "add", "set", "remove", "component", "get", "asset-new", "asset-set", "asset-get", "tile-set", "tile-rows", "tile-get" };

        static bool TryExecuteEdit(string command, List<string> args, out string result)
        {
            result = null;
            if (Array.IndexOf(k_EditCommands, command) < 0) return false;
            if (EditorApplication.isPlaying) { result = "ERROR: stop play mode first (edits in play mode are not saved)"; return true; }
            try
            {
                result = command switch
                {
                    "scene-new" => SceneNew(args),
                    "prefab-new" => PrefabNew(args),
                    "add" => WithTarget(args, 2, "add <target> <prefab|empty[:name]|primitive:Type> [key=value...]", true, Add),
                    "set" => WithTarget(args, 5, "set <target> <path> <Component> <property> <value>", true, Set),
                    "remove" => WithTarget(args, 2, "remove <target> <path>", true, Remove),
                    "component" => WithTarget(args, 3, "component <target> <path> <Type> [remove]", true, ComponentCmd),
                    "get" => WithTarget(args, 1, "get <target> [path] [Component] [property]", false, Get),
                    "asset-new" => AssetNew(args),
                    "tile-set" or "tile-rows" or "tile-get" => TileCommand(command, args),
                    "asset-set" => AssetSet(args),
                    "asset-get" => AssetGet(args),
                    _ => null,
                };
            }
            catch (EditException e)
            {
                result = "ERROR: " + e.Message;
            }
            return true;
        }

        class EditException : Exception { public EditException(string m) : base(m) { } }

        // ---------------- target ----------------

        sealed class EditTarget : IDisposable
        {
            public Scene scene;
            public GameObject prefabRoot;
            public string prefabPath;
            public bool IsPrefab => prefabRoot != null;
            public string Label => IsPrefab ? prefabPath : scene.path;

            public static EditTarget Open(string spec, bool forWrite)
            {
                if (spec == "scene")
                {
                    var scene = EditorSceneManager.GetActiveScene();
                    if (string.IsNullOrEmpty(scene.path)) throw new EditException("the active scene has no file (open or create one first)");
                    if (forWrite && scene.isDirty) throw new EditException(RefuseDirty(new List<string> { scene.path }).Substring("ERROR: ".Length));
                    return new EditTarget { scene = scene };
                }
                if (!spec.EndsWith(".prefab")) throw new EditException($"target must be 'scene' or a .prefab path: {spec}");
                if (AssetDatabase.LoadAssetAtPath<GameObject>(spec) == null) throw new EditException($"prefab not found: {spec}");
                var stage = PrefabStageUtility.GetCurrentPrefabStage();
                if (forWrite && stage != null && stage.assetPath == spec)
                    throw new EditException($"{spec} is open in prefab mode; close it in the editor first");
                return new EditTarget { prefabPath = spec, prefabRoot = PrefabUtility.LoadPrefabContents(spec) };
            }

            public void Save()
            {
                if (IsPrefab)
                {
                    PrefabUtility.SaveAsPrefabAsset(prefabRoot, prefabPath, out bool ok);
                    if (!ok) throw new EditException($"could not save {prefabPath}");
                }
                else
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!EditorSceneManager.SaveScene(scene)) throw new EditException($"could not save {scene.path}");
                }
            }

            public void Dispose()
            {
                if (IsPrefab) PrefabUtility.UnloadPrefabContents(prefabRoot);
            }

            public IEnumerable<GameObject> Roots => IsPrefab ? new[] { prefabRoot } : scene.GetRootGameObjects();

            public GameObject Find(string path, bool required = true)
            {
                GameObject found = null;
                if (IsPrefab && (string.IsNullOrEmpty(path) || path == "." || path == "/" || path == prefabRoot.name))
                    found = prefabRoot;
                else
                {
                    var parts = path.Trim('/').Split('/');
                    IEnumerable<Transform> level = IsPrefab
                        ? prefabRoot.transform.Cast<Transform>()
                        : scene.GetRootGameObjects().Select(g => g.transform);
                    int start = 0;
                    if (IsPrefab && parts.Length > 1 && parts[0] == prefabRoot.name && prefabRoot.transform.Find(parts[0]) == null) start = 1;
                    Transform current = null;
                    for (int i = start; i < parts.Length; i++)
                    {
                        var (name, index) = SplitIndex(parts[i]);
                        var matches = level.Where(t => t.name == name).ToList();
                        current = matches.Skip(index).FirstOrDefault();
                        if (current == null) break;
                        // 同じ名前が複数あるのに番号を付けていなければ、どれを使ったかを知らせる（取り違えに気づけるように）
                        if (matches.Count > 1 && !parts[i].EndsWith("]"))
                            EditorBridge.Note($"{matches.Count} objects are named '{name}' here; used the first. Write {name}[1] and so on for the others");
                        level = current.Cast<Transform>();
                    }
                    found = current != null ? current.gameObject : null;
                }
                if (found == null && required) throw new EditException($"not found in {Label}: {path}");
                return found;
            }

            public string PathOf(Transform t)
            {
                if (IsPrefab && t == prefabRoot.transform) return ".";
                var s = t.name;
                for (var p = t.parent; p != null && !(IsPrefab && p == prefabRoot.transform); p = p.parent) s = p.name + "/" + s;
                return s;
            }
        }

        static (string name, int index) SplitIndex(string part)
        {
            int open = part.LastIndexOf('[');
            if (open > 0 && part.EndsWith("]") && int.TryParse(part.Substring(open + 1, part.Length - open - 2), out int i))
                return (part.Substring(0, open), i);
            return (part, 0);
        }

        static string WithTarget(List<string> args, int min, string usage, bool write, Func<EditTarget, List<string>, string> body)
        {
            if (args.Count < min) throw new EditException("usage: " + usage);
            using var target = EditTarget.Open(args[0], write);
            var result = body(target, args);
            if (write) target.Save();
            return result;
        }

        // ---------------- commands ----------------

        static string SceneNew(List<string> args)
        {
            if (args.Count < 1 || !args[0].EndsWith(".unity")) throw new EditException("usage: scene-new <Assets/...unity>");
            if (File.Exists(args[0])) throw new EditException($"already exists: {args[0]} (open it instead)");
            var dirty = DirtyScenes();
            if (dirty.Count > 0) throw new EditException(RefuseDirty(dirty).Substring("ERROR: ".Length));
            EnsureFolder(Path.GetDirectoryName(args[0]));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (!EditorSceneManager.SaveScene(scene, args[0])) throw new EditException($"could not save {args[0]}");
            return $"created and opened {args[0]}";
        }

        static string PrefabNew(List<string> args)
        {
            if (args.Count < 1 || !args[0].EndsWith(".prefab")) throw new EditException("usage: prefab-new <Assets/...prefab> [source prefab] [variant=1]");
            var path = args[0];
            if (File.Exists(path)) throw new EditException($"already exists: {path}");
            EnsureFolder(Path.GetDirectoryName(path));
            var source = args.Count > 1 && !args[1].Contains("=") ? args[1] : null;
            var opts = Options(args, source != null ? 2 : 1);
            if (source == null)
            {
                var go = new GameObject(Path.GetFileNameWithoutExtension(path));
                try { PrefabUtility.SaveAsPrefabAsset(go, path); }
                finally { Object.DestroyImmediate(go); }
                return $"created empty prefab {path}";
            }
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(source);
            if (src == null) throw new EditException($"prefab not found: {source}");
            if (opts.TryGetValue("variant", out var v) && v == "1")
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(src);
                try { PrefabUtility.SaveAsPrefabAsset(instance, path); }
                finally { Object.DestroyImmediate(instance); }
                return $"created variant {path} of {source}";
            }
            if (!AssetDatabase.CopyAsset(source, path)) throw new EditException($"could not copy {source}");
            return $"copied {source} to {path}";
        }

        static string Add(EditTarget target, List<string> args)
        {
            var source = args[1];
            var opts = Options(args, 2);
            Transform parent = opts.TryGetValue("parent", out var parentPath) ? target.Find(parentPath).transform
                : target.IsPrefab ? target.prefabRoot.transform : null;

            GameObject go;
            if (source.StartsWith("empty"))
            {
                go = new GameObject(source.Length > 6 ? source.Substring(6) : "GameObject");
                if (!target.IsPrefab) SceneManager.MoveGameObjectToScene(go, target.scene);
            }
            else if (source.StartsWith("primitive:"))
            {
                if (!Enum.TryParse<PrimitiveType>(source.Substring(10), true, out var type)) throw new EditException($"unknown primitive: {source}");
                go = GameObject.CreatePrimitive(type);
                if (!target.IsPrefab) SceneManager.MoveGameObjectToScene(go, target.scene);
            }
            else
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(source);
                if (prefab == null) throw new EditException($"prefab not found: {source}");
                go = target.IsPrefab
                    ? (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent)
                    : (GameObject)PrefabUtility.InstantiatePrefab(prefab, target.scene);
            }

            if (parent != null && go.transform.parent != parent) go.transform.SetParent(parent, false);
            if (opts.TryGetValue("name", out var name)) go.name = name;
            bool world = opts.TryGetValue("world", out var w) && w == "1";
            if (opts.TryGetValue("pos", out var pos))
            {
                if (world) go.transform.position = ParseVector3(pos);
                else go.transform.localPosition = ParseVector3(pos);
            }
            if (opts.TryGetValue("rot", out var rot))
            {
                if (world) go.transform.eulerAngles = ParseVector3(rot);
                else go.transform.localEulerAngles = ParseVector3(rot);
            }
            if (opts.TryGetValue("scale", out var scale))
                go.transform.localScale = scale.Contains(",") ? ParseVector3(scale) : Vector3.one * ParseFloat(scale);
            var siblings = go.transform.parent != null ? go.transform.parent.Cast<Transform>()
                : target.IsPrefab ? Enumerable.Empty<Transform>() : target.scene.GetRootGameObjects().Select(g => g.transform);
            int same = siblings.Count(t => t.name == go.name);
            if (same > 1)
                EditorBridge.Note($"there are now {same} objects named '{go.name}' at this level (paths pick the first; write {go.name}[{same - 1}] for this one). If this was a retry, remove the extra");
            return $"added {target.PathOf(go.transform)} to {target.Label}";
        }

        static string Set(EditTarget target, List<string> args)
        {
            var go = target.Find(args[1]);
            var compName = args[2];
            var prop = args[3];
            var value = string.Join(" ", args.Skip(4));

            // よく使うものは名前で直接
            if (compName.Equals("Transform", StringComparison.OrdinalIgnoreCase))
            {
                var t = go.transform;
                switch (prop.ToLowerInvariant())
                {
                    case "position": t.localPosition = ParseVector3(value); return Done();
                    case "euler": case "rotation": t.localEulerAngles = ParseVector3(value); return Done();
                    case "scale": t.localScale = value.Contains(",") ? ParseVector3(value) : Vector3.one * ParseFloat(value); return Done();
                    case "worldposition": t.position = ParseVector3(value); return Done();
                    case "worldeuler": t.eulerAngles = ParseVector3(value); return Done();
                    case "parent":
                        t.SetParent(value == "null" ? null : target.Find(value).transform, true);
                        return Done();
                    case "sibling": t.SetSiblingIndex(int.Parse(value)); return Done();
                }
            }
            if (compName.Equals("GameObject", StringComparison.OrdinalIgnoreCase))
            {
                switch (prop.ToLowerInvariant())
                {
                    case "active": go.SetActive(ParseBool(value)); return Done();
                    case "name": go.name = value; return Done();
                    case "tag": go.tag = value; return Done();
                    case "layer":
                        int layer = int.TryParse(value, out var l) ? l : LayerMask.NameToLayer(value);
                        if (layer < 0) throw new EditException($"unknown layer: {value}");
                        go.layer = layer;
                        return Done();
                }
            }

            var obj = ResolveComponent(go, compName);
            var so = new SerializedObject(obj);
            var sp = PropertyForWrite(so, prop);
            SetValue(sp, value, target);
            so.ApplyModifiedPropertiesWithoutUndo();
            return Done();

            string Done()
            {
                if (!target.IsPrefab)
                {
                    PrefabUtility.RecordPrefabInstancePropertyModifications(go);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
                }
                return $"set {target.PathOf(go.transform)} {compName}.{prop} = {value}";
            }
        }

        static string Remove(EditTarget target, List<string> args)
        {
            var go = target.Find(args[1]);
            if (target.IsPrefab && go == target.prefabRoot) throw new EditException("cannot remove the prefab root");
            if (PrefabUtility.IsPartOfPrefabInstance(go) && !PrefabUtility.IsOutermostPrefabInstanceRoot(go)
                && PrefabUtility.GetOutermostPrefabInstanceRoot(go) != (target.IsPrefab ? target.prefabRoot : null))
                throw new EditException($"{args[1]} is inside a prefab instance; deactivate it instead (set {args[0]} {args[1]} GameObject active false)");
            var path = target.PathOf(go.transform);
            Object.DestroyImmediate(go);
            return $"removed {path} from {target.Label}";
        }

        static string ComponentCmd(EditTarget target, List<string> args)
        {
            var go = target.Find(args[1]);
            bool remove = args.Count > 3 && args[3] == "remove";
            if (remove)
            {
                var c = (Component)ResolveComponent(go, args[2]);
                Object.DestroyImmediate(c);
                return $"removed {args[2]} from {target.PathOf(go.transform)}";
            }
            var type = FindComponentType(args[2]);
            if (go.GetComponent(type) != null && Attribute.IsDefined(type, typeof(DisallowMultipleComponent)))
                throw new EditException($"{type.Name} already exists on {args[1]}");
            if (go.AddComponent(type) == null) throw new EditException($"could not add {type.Name}");
            return $"added {type.Name} to {target.PathOf(go.transform)}";
        }

        static string Get(EditTarget target, List<string> args)
        {
            var sb = new StringBuilder();
            if (args.Count < 2)
            {
                foreach (var root in target.Roots) Tree(target, root.transform, 0, 3, sb);
                return sb.ToString();
            }
            var go = target.Find(args[1]);
            if (args.Count < 3)
            {
                var t = go.transform;
                sb.AppendLine($"{target.PathOf(t)} active={go.activeSelf} layer={LayerMask.LayerToName(go.layer)} tag={go.tag}");
                sb.AppendLine($"  position={Fmt3(t.localPosition)} euler={Fmt3(t.localEulerAngles)} scale={Fmt3(t.localScale)} world={Fmt3(t.position)}");
                var src = PrefabUtility.GetCorrespondingObjectFromSource(go);
                if (src != null) sb.AppendLine($"  prefab={AssetDatabase.GetAssetPath(src)}");
                foreach (var c in go.GetComponents<Component>()) sb.AppendLine("  " + (c == null ? "(missing script)" : c.GetType().Name));
                foreach (Transform child in t) sb.AppendLine("  child: " + child.name);
                return sb.ToString();
            }
            var obj = ResolveComponent(go, args[2]);
            var so = new SerializedObject(obj);
            if (args.Count > 3) return $"{args[3]} = {ValueString(FindProperty(so, args[3]))}";
            return Dump(so);
        }

        static string Dump(SerializedObject so)
        {
            var sb = new StringBuilder();
            var it = so.GetIterator();
            int lines = 0;
            for (bool enter = true; it.NextVisible(enter) && lines < 200; enter = it.propertyType == SerializedPropertyType.Generic && it.depth < 2)
            {
                if (it.propertyPath == "m_Script") continue;
                sb.AppendLine($"{new string(' ', it.depth * 2)}{it.propertyPath} ({it.propertyType}) = {ValueString(it)}");
                lines++;
            }
            return sb.ToString();
        }

        // ---------------- assets (ScriptableObject, Material, ...) ----------------

        /// <summary>asset-new &lt;Assets/...asset&gt; &lt;ScriptableObject の型 | 複製する元のアセット（Assets/ か Packages/）| shader:&lt;シェーダー名&gt;（マテリアル）&gt;</summary>
        static string AssetNew(List<string> args)
        {
            if (args.Count < 2) throw new EditException("usage: asset-new <Assets/...asset> <ScriptableObject type | source asset to copy (Assets/ or Packages/) | shader:<name> for a material>");
            var path = args[0];
            if (!path.StartsWith("Assets/")) throw new EditException($"path must start with Assets/: {path}");
            if (File.Exists(path)) throw new EditException($"already exists: {path}");
            EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
            if (args[1].StartsWith("shader:"))
            {
                var name = string.Join(" ", args.Skip(1)).Substring("shader:".Length);
                var shader = Shader.Find(name);
                if (shader == null) throw new EditException($"shader not found: {name}");
                AssetDatabase.CreateAsset(new Material(shader), path);
                AssetDatabase.SaveAssets();
                return $"created Material {path} ({shader.name})";
            }
            if (args[1].StartsWith("Assets/") || args[1].StartsWith("Packages/"))
            {
                if (AssetDatabase.LoadMainAssetAtPath(args[1]) == null) throw new EditException($"asset not found: {args[1]}");
                if (!AssetDatabase.CopyAsset(args[1], path)) throw new EditException($"could not copy {args[1]} to {path}");
                return $"copied {args[1]} to {path}";
            }
            var types = TypeCache.GetTypesDerivedFrom<ScriptableObject>()
                .Where(t => !t.IsAbstract && !t.IsGenericType && (t.Name.Equals(args[1], StringComparison.OrdinalIgnoreCase) || t.FullName == args[1])).ToList();
            if (types.Count == 0) throw new EditException($"unknown ScriptableObject type: {args[1]}");
            if (types.Count > 1) throw new EditException($"ambiguous type {args[1]}: {string.Join(", ", types.Select(t => t.FullName))} (use the full name)");
            var so = ScriptableObject.CreateInstance(types[0]);
            // Unity はクラスと同じ名前のファイル（X.cs）からしかスクリプトを引けない。引けないまま作ると m_Script が空のアセットになり、
            // 読み込めず、参照にも入れられない（作ったときは成功に見える）
            if (MonoScript.FromScriptableObject(so) == null)
            {
                Object.DestroyImmediate(so);
                throw new EditException($"{types[0].FullName} is not in a file named {types[0].Name}.cs, so Unity cannot link an asset to its script. Move the class to its own {types[0].Name}.cs (one ScriptableObject per file) and refresh");
            }
            AssetDatabase.CreateAsset(so, path);
            AssetDatabase.SaveAssets();
            return $"created {types[0].Name} {path}";
        }

        static Object LoadAssetForEdit(string spec)
        {
            var hash = spec.IndexOf('#');
            var path = hash >= 0 ? spec.Substring(0, hash) : spec;
            if (path.EndsWith(".unity") || path.EndsWith(".prefab"))
                throw new EditException($"{path}: use set/get with a scene or prefab target instead");
            var obj = hash >= 0
                ? AssetDatabase.LoadAllAssetsAtPath(path).FirstOrDefault(o => o != null && o.name == spec.Substring(hash + 1))
                : AssetDatabase.LoadMainAssetAtPath(path);
            if (obj == null) throw new EditException($"asset not found: {spec}");
            return obj;
        }

        /// <summary>asset-set &lt;asset&gt; &lt;property&gt; &lt;value&gt;（配列に足すときは items[+]）</summary>
        static string AssetSet(List<string> args)
        {
            if (args.Count < 3) throw new EditException("usage: asset-set <Assets/...> <property | importer.<property>> <value>");
            if (args[1].StartsWith("importer."))
            {
                // 取り込みの設定（TextureImporter など）を変えて、取り込み直す
                var importer = ImporterFor(args[0]);
                var iso = new SerializedObject(importer);
                var ivalue = string.Join(" ", args.Skip(2));
                SetValue(PropertyForWrite(iso, args[1].Substring("importer.".Length)), ivalue, null);
                iso.ApplyModifiedPropertiesWithoutUndo();
                importer.SaveAndReimport();
                return $"set {args[0]} {args[1]} = {ivalue} (reimported)";
            }
            var obj = LoadAssetForEdit(args[0]);
            var so = new SerializedObject(obj);
            var value = string.Join(" ", args.Skip(2));
            SetValue(PropertyForWrite(so, args[1]), value, null);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(obj);
            AssetDatabase.SaveAssetIfDirty(obj);
            return $"set {args[0]} {args[1]} = {value}";
        }

        static string AssetGet(List<string> args)
        {
            if (args.Count < 1) throw new EditException("usage: asset-get <Assets/...> [property | importer | importer.<property>]");
            if (args.Count > 1 && (args[1] == "importer" || args[1].StartsWith("importer.")))
            {
                var importer = ImporterFor(args[0]);
                var iso = new SerializedObject(importer);
                if (args[1] == "importer") return $"{importer.GetType().Name} {args[0]}\n" + Dump(iso);
                return $"{args[1]} = {ValueString(FindProperty(iso, args[1].Substring("importer.".Length)))}";
            }
            var obj = LoadAssetForEdit(args[0]);
            var so = new SerializedObject(obj);
            if (args.Count > 1) return $"{args[1]} = {ValueString(FindProperty(so, args[1]))}";
            return $"{obj.GetType().Name} {obj.name}\n" + Dump(so);
        }

        static AssetImporter ImporterFor(string path)
        {
            var importer = AssetImporter.GetAtPath(path);
            if (importer == null) throw new EditException($"no importer for {path}");
            return importer;
        }

        static void Tree(EditTarget target, Transform t, int depth, int max, StringBuilder sb)
        {
            var comps = string.Join(",", t.GetComponents<Component>().Where(c => c != null && !(c is Transform)).Select(c => c.GetType().Name));
            sb.AppendLine($"{new string(' ', depth * 2)}{t.name}{(t.gameObject.activeSelf ? "" : " (off)")}{(comps.Length > 0 ? " [" + comps + "]" : "")}");
            if (depth + 1 >= max)
            {
                if (t.childCount > 0) sb.AppendLine($"{new string(' ', (depth + 1) * 2)}… {t.childCount} children (get {(target.IsPrefab ? target.prefabPath : "scene")} {target.PathOf(t)})");
                return;
            }
            foreach (Transform c in t) Tree(target, c, depth + 1, max, sb);
        }

        // ---------------- helpers ----------------

        static Dictionary<string, string> Options(List<string> args, int from)
        {
            var d = new Dictionary<string, string>();
            for (int i = from; i < args.Count; i++)
            {
                int eq = args[i].IndexOf('=');
                if (eq <= 0) throw new EditException($"expected key=value: {args[i]}");
                d[args[i].Substring(0, eq).ToLowerInvariant()] = args[i].Substring(eq + 1);
            }
            return d;
        }

        static Object ResolveComponent(GameObject go, string name)
        {
            if (name.Equals("GameObject", StringComparison.OrdinalIgnoreCase)) return go;
            var (typeName, index) = SplitIndex(name);
            var matches = go.GetComponents<Component>()
                .Where(c => c != null && (c.GetType().Name.Equals(typeName, StringComparison.OrdinalIgnoreCase) || c.GetType().FullName == typeName))
                .ToList();
            if (index < matches.Count) return matches[index];
            var have = string.Join(", ", go.GetComponents<Component>().Where(c => c != null).Select(c => c.GetType().Name));
            throw new EditException($"{go.name} has no {name} (has: {have})");
        }

        static Type FindComponentType(string name)
        {
            var types = TypeCache.GetTypesDerivedFrom<Component>()
                .Where(t => !t.IsAbstract && (t.Name.Equals(name, StringComparison.OrdinalIgnoreCase) || t.FullName == name)).ToList();
            if (types.Count == 0) throw new EditException($"unknown component type: {name}");
            if (types.Count > 1) throw new EditException($"ambiguous type {name}: {string.Join(", ", types.Select(t => t.FullName))} (use the full name)");
            return types[0];
        }

        /// <summary>書き込む先のプロパティ。<c>items[+]</c> は配列 items の末尾に 1 つ足して、その要素を返す。</summary>
        static SerializedProperty PropertyForWrite(SerializedObject so, string name)
        {
            if (!name.EndsWith("[+]")) return FindProperty(so, name);
            var array = FindProperty(so, name.Substring(0, name.Length - 3));
            if (!array.isArray || array.propertyType == SerializedPropertyType.String) throw new EditException($"{array.propertyPath} is not an array");
            array.arraySize++;
            return array.GetArrayElementAtIndex(array.arraySize - 1);
        }

        static SerializedProperty FindProperty(SerializedObject so, string name)
        {
            var p = so.FindProperty(name);
            if (p == null && name.Length > 0 && !name.StartsWith("m_"))
                p = so.FindProperty("m_" + char.ToUpperInvariant(name[0]) + name.Substring(1));
            if (p != null) return p;
            var names = new List<string>();
            var it = so.GetIterator();
            for (bool enter = true; it.NextVisible(enter); enter = false) if (it.propertyPath != "m_Script") names.Add(it.propertyPath);
            throw new EditException($"{so.targetObject.GetType().Name} has no property {name} (has: {string.Join(", ", names)})");
        }

        static void SetValue(SerializedProperty p, string v, EditTarget target)
        {
            // 配列・リストは「a,b,c」で中身ごと入れ替える（要素が数・文字・参照などの 1 つの値のとき）。空の [] で空にする
            if (p.isArray && p.propertyType != SerializedPropertyType.String)
            {
                var items = v.Trim() == "[]" ? new string[0] : v.Split(',').Select(x => x.Trim()).ToArray();
                if (items.Length > 0)
                {
                    // 値にカンマを含む型（ベクトル・色など）は、まとめて渡せない
                    if (p.arraySize == 0) p.arraySize = 1;
                    var t0 = p.GetArrayElementAtIndex(0).propertyType;
                    if (t0 is SerializedPropertyType.Vector2 or SerializedPropertyType.Vector3 or SerializedPropertyType.Vector4
                        or SerializedPropertyType.Vector2Int or SerializedPropertyType.Vector3Int or SerializedPropertyType.Color
                        or SerializedPropertyType.Quaternion or SerializedPropertyType.Rect or SerializedPropertyType.Bounds)
                        throw new EditException($"{p.propertyPath}: elements are {t0}; set {p.propertyPath}.Array.size and then each {p.propertyPath}.Array.data[i]");
                }
                p.arraySize = items.Length;
                for (int i = 0; i < items.Length; i++)
                {
                    var e = p.GetArrayElementAtIndex(i);
                    if (e.propertyType == SerializedPropertyType.Generic)
                        throw new EditException($"{p.propertyPath}: elements are {e.type}; set their fields ({p.propertyPath}.Array.data[{i}].<field>)");
                    SetValue(e, items[i], target);
                }
                return;
            }
            switch (p.propertyType)
            {
                case SerializedPropertyType.Integer:
                    if (p.type == "long" || p.type == "ulong") p.longValue = long.Parse(v, CultureInfo.InvariantCulture);
                    else p.intValue = int.Parse(v, CultureInfo.InvariantCulture);
                    break;
                case SerializedPropertyType.Boolean: p.boolValue = ParseBool(v); break;
                case SerializedPropertyType.Float:
                    if (p.type == "double") p.doubleValue = double.Parse(v, CultureInfo.InvariantCulture);
                    else p.floatValue = ParseFloat(v);
                    break;
                case SerializedPropertyType.String: p.stringValue = v; break;
                case SerializedPropertyType.Enum:
                    {
                        int i = Array.FindIndex(p.enumNames, n => n.Equals(v, StringComparison.OrdinalIgnoreCase));
                        if (i < 0) i = Array.FindIndex(p.enumDisplayNames, n => n.Equals(v, StringComparison.OrdinalIgnoreCase));
                        if (i < 0 && !int.TryParse(v, out i)) throw new EditException($"{p.propertyPath}: unknown value {v} (one of: {string.Join(", ", p.enumNames)})");
                        p.enumValueIndex = i;
                        break;
                    }
                case SerializedPropertyType.LayerMask:
                    p.intValue = int.TryParse(v, out var mask) ? mask : LayerMask.GetMask(v.Split(',').Select(s => s.Trim()).ToArray());
                    break;
                case SerializedPropertyType.Color: p.colorValue = ParseColor(v); break;
                case SerializedPropertyType.Vector2: { var f = Floats(v, 2); p.vector2Value = new Vector2(f[0], f[1]); break; }
                case SerializedPropertyType.Vector3: p.vector3Value = ParseVector3(v); break;
                case SerializedPropertyType.Vector4: { var f = Floats(v, 4); p.vector4Value = new Vector4(f[0], f[1], f[2], f[3]); break; }
                case SerializedPropertyType.Vector2Int: { var f = Floats(v, 2); p.vector2IntValue = new Vector2Int((int)f[0], (int)f[1]); break; }
                case SerializedPropertyType.Vector3Int: { var f = Floats(v, 3); p.vector3IntValue = new Vector3Int((int)f[0], (int)f[1], (int)f[2]); break; }
                case SerializedPropertyType.Quaternion: p.quaternionValue = Quaternion.Euler(ParseVector3(v)); break;
                case SerializedPropertyType.Rect: { var f = Floats(v, 4); p.rectValue = new Rect(f[0], f[1], f[2], f[3]); break; }
                case SerializedPropertyType.Bounds: { var f = Floats(v, 6); p.boundsValue = new Bounds(new Vector3(f[0], f[1], f[2]), new Vector3(f[3], f[4], f[5])); break; }
                case SerializedPropertyType.ArraySize: p.intValue = int.Parse(v); break;
                case SerializedPropertyType.ObjectReference: p.objectReferenceValue = ResolveReference(p, v, target); break;
                default:
                    if (p.isArray && int.TryParse(v, out var size)) { p.arraySize = size; break; }
                    throw new EditException($"{p.propertyPath} is {p.propertyType}; set its fields instead (e.g. {p.propertyPath}.x or {p.propertyPath}.Array.data[0])");
            }
        }

        static Object ResolveReference(SerializedProperty p, string v, EditTarget target)
        {
            if (v == "null" || v == "none") return null;
            // PPtr<$Material> → Material
            var want = p.type.StartsWith("PPtr<") ? p.type.Substring(5, p.type.Length - 6).TrimStart('$') : "Object";
            bool Fits(Object o)
            {
                if (o == null) return false;
                for (var t = o.GetType(); t != null; t = t.BaseType) if (t.Name == want) return true;
                return want == "Object";
            }
            if (v.StartsWith("path:"))
            {
                if (target == null) throw new EditException("path: references only work inside a scene or prefab target");
                var go = target.Find(v.Substring(5));
                if (Fits(go)) return go;
                var c = go.GetComponents<Component>().FirstOrDefault(Fits);
                if (c != null) return c;
                throw new EditException($"{v} has no {want}");
            }
            var hash = v.IndexOf('#');
            var assetPath = hash >= 0 ? v.Substring(0, hash) : v;
            var sub = hash >= 0 ? v.Substring(hash + 1) : null;
            var all = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            if (all.Length == 0) throw new EditException($"asset not found: {assetPath}");
            var main = AssetDatabase.LoadMainAssetAtPath(assetPath);
            var candidates = sub != null ? all.Where(o => o != null && o.name == sub) : new[] { main }.Concat(all);
            var hit = candidates.FirstOrDefault(Fits);
            if (hit == null && main is GameObject mg) hit = mg.GetComponents<Component>().FirstOrDefault(Fits);
            if (hit == null) throw new EditException($"{v} has no {want}" + (sub == null ? $" (sub-assets: {string.Join(", ", all.Where(o => o != null).Select(o => o.name + ":" + o.GetType().Name))})" : ""));
            return hit;
        }

        static string ValueString(SerializedProperty p)
        {
            switch (p.propertyType)
            {
                case SerializedPropertyType.Integer: return p.longValue.ToString(CultureInfo.InvariantCulture);
                case SerializedPropertyType.Boolean: return p.boolValue ? "true" : "false";
                case SerializedPropertyType.Float: return p.doubleValue.ToString("0.####", CultureInfo.InvariantCulture);
                case SerializedPropertyType.String: return p.stringValue;
                case SerializedPropertyType.Enum: return p.enumValueIndex >= 0 && p.enumValueIndex < p.enumNames.Length ? p.enumNames[p.enumValueIndex] : p.intValue.ToString();
                case SerializedPropertyType.LayerMask: return p.intValue.ToString();
                case SerializedPropertyType.Color: return "#" + ColorUtility.ToHtmlStringRGBA(p.colorValue);
                case SerializedPropertyType.Vector2: return $"{F(p.vector2Value.x)},{F(p.vector2Value.y)}";
                case SerializedPropertyType.Vector3: return Fmt3(p.vector3Value);
                case SerializedPropertyType.Vector4: return $"{F(p.vector4Value.x)},{F(p.vector4Value.y)},{F(p.vector4Value.z)},{F(p.vector4Value.w)}";
                case SerializedPropertyType.Quaternion: return Fmt3(p.quaternionValue.eulerAngles) + " (euler)";
                case SerializedPropertyType.ArraySize: return p.intValue.ToString();
                case SerializedPropertyType.ObjectReference:
                    {
                        var o = p.objectReferenceValue;
                        if (o == null) return "null";
                        var path = AssetDatabase.GetAssetPath(o);
                        return string.IsNullOrEmpty(path) ? $"{o.name} ({o.GetType().Name}, in scene)" : $"{path}" + (AssetDatabase.IsMainAsset(o) ? "" : "#" + o.name);
                    }
                default: return p.isArray ? $"[{p.arraySize}]" : $"({p.type})";
            }
        }

        static string F(float f) => f.ToString("0.###", CultureInfo.InvariantCulture);
        static string Fmt3(Vector3 v) => $"{F(v.x)},{F(v.y)},{F(v.z)}";
        static float ParseFloat(string s) => float.Parse(s.Trim(), CultureInfo.InvariantCulture);
        static bool ParseBool(string s) => s == "1" || s.Equals("true", StringComparison.OrdinalIgnoreCase) || s.Equals("on", StringComparison.OrdinalIgnoreCase);

        static float[] Floats(string s, int n)
        {
            var parts = s.Split(',');
            if (parts.Length != n) throw new EditException($"expected {n} comma-separated numbers: {s}");
            return parts.Select(ParseFloat).ToArray();
        }

        static Vector3 ParseVector3(string s) { var f = Floats(s, 3); return new Vector3(f[0], f[1], f[2]); }

        static Color ParseColor(string s)
        {
            if (s.StartsWith("#") && ColorUtility.TryParseHtmlString(s, out var c)) return c;
            var parts = s.Split(',').Select(ParseFloat).ToArray();
            if (parts.Length == 3) return new Color(parts[0], parts[1], parts[2]);
            if (parts.Length == 4) return new Color(parts[0], parts[1], parts[2], parts[3]);
            throw new EditException($"color must be #RRGGBB[AA] or r,g,b[,a] (0..1): {s}");
        }
    }
}
