using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace UnityAgentKit.Editor
{
    /// <summary>
    /// 外部ツール（CLI のアシスタント等）からエディタを操作するための、ファイル経由のコマンド受付。
    ///
    /// <para>使い方: <c>Temp/EditorBridge/request.txt</c> に
    /// 1 行目 = リクエスト ID、2 行目 = コマンド、3 行目以降 = 引数 を書くと、
    /// エディタが実行して <c>Temp/EditorBridge/response-&lt;ID&gt;.txt</c> に結果を書く。</para>
    ///
    /// <para>実行できるのは下の <see cref="Execute"/> にあるコマンドと、設定（<see cref="AgentKitSettings"/>）の
    /// menuPrefixes で始まるメニューだけ。Temp フォルダは Git 管理外なので、リポジトリには何も残らない。</para>
    /// </summary>
    [InitializeOnLoad]
    public static partial class EditorBridge
    {
        const string k_EnabledPrefKey = "UnityAgentKit.EditorBridge.Enabled";
        const double k_PollInterval = 0.5;

        static readonly string s_Dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/EditorBridge"));
        static string RequestPath => Path.Combine(s_Dir, "request.txt");

        static double s_NextPoll;
        static readonly List<string> s_Logs = new();
        static readonly object s_LogLock = new();
        static readonly List<string> s_Notes = new();

        /// <summary>
        /// ブリッジのコマンドを実行している間は true。ビルダーはこれを見て、ダイアログ（保存の確認など）を出さずに
        /// 理由を <see cref="Note"/> に残して止める。ダイアログが出るとエディターが止まり、外からは何もできなくなるため。
        /// </summary>
        public static bool IsExecuting { get; private set; }

        /// <summary>今のコマンドの返事に添える一言（ダイアログの代わりに止めた理由など）。</summary>
        public static void Note(string message)
        {
            if (s_Notes.Count >= 50) s_Notes.RemoveAt(0);
            s_Notes.Add(message);
            Debug.LogWarning("[EditorBridge] " + message);
        }

        static string HeartbeatPath => Path.Combine(s_Dir, "heartbeat");

        public static bool Enabled
        {
            get => EditorPrefs.GetBool(k_EnabledPrefKey, true);
            set => EditorPrefs.SetBool(k_EnabledPrefKey, value);
        }

        static EditorBridge()
        {
            EditorApplication.update += Poll;
            Application.logMessageReceivedThreaded += OnLog;
            EditorApplication.playModeStateChanged += RestorePlayModeOptions;
            RestorePlayModeOptions(PlayModeStateChange.EnteredEditMode);
        }

        const string k_SavedPlayModeOptions = "EditorBridge.SavedEnterPlayModeOptions";

        /// <summary>
        /// 次の再生だけドメインリロードを省く。Unity はリロードのたびに文字表示のフォント（DontSave の FontAsset・Material・Atlas）を
        /// 作っては捨てずに溜めるので、開いたまま何百回もリロードすると 1 回が 1 分を超える（再起動で戻る）。
        /// ゲームの static は各クラスの ResetPlayStatics（RuntimeInitializeOnLoadMethod(SubsystemRegistration)）で再生のはじめに戻すこと。
        /// ユーザーがエディターで再生するときの設定は変えない（再生が終わったら元に戻す）。
        /// </summary>
        static void SkipDomainReloadOnce()
        {
            if (!SessionState.GetBool(k_SavedPlayModeOptions + ".set", false))
            {
                SessionState.SetBool(k_SavedPlayModeOptions + ".set", true);
                SessionState.SetBool(k_SavedPlayModeOptions + ".enabled", EditorSettings.enterPlayModeOptionsEnabled);
                SessionState.SetInt(k_SavedPlayModeOptions, (int)EditorSettings.enterPlayModeOptions);
            }
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = (EnterPlayModeOptions)SessionState.GetInt(k_SavedPlayModeOptions, 0) | EnterPlayModeOptions.DisableDomainReload;
        }

        static void RestorePlayModeOptions(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(k_SavedPlayModeOptions + ".set", false)) return;
            EditorSettings.enterPlayModeOptionsEnabled = SessionState.GetBool(k_SavedPlayModeOptions + ".enabled", false);
            EditorSettings.enterPlayModeOptions = (EnterPlayModeOptions)SessionState.GetInt(k_SavedPlayModeOptions, 0);
            SessionState.SetBool(k_SavedPlayModeOptions + ".set", false);
        }

        [MenuItem("Tools/Agent Kit/Editor Bridge/Enable", priority = 900)]
        static void Enable() { Enabled = true; Debug.Log("[EditorBridge] enabled"); }

        [MenuItem("Tools/Agent Kit/Editor Bridge/Disable", priority = 901)]
        static void Disable() { Enabled = false; Debug.Log("[EditorBridge] disabled"); }

        static void OnLog(string condition, string stackTrace, LogType type)
        {
            lock (s_LogLock)
            {
                var line = $"[{DateTime.Now:HH:mm:ss}] {type}: {condition}";
                if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert)
                    line += "\n" + stackTrace;
                s_Logs.Add(line);
                if (s_Logs.Count > 2000) s_Logs.RemoveRange(0, 500);
            }
        }

        // quit を受けたら、返事を書いたあとの次の見回りで閉じる。
        // delayCall は、画面のエディターが後ろにあると呼ばれないことがある（返事は「quitting」なのに閉じなかった）
        static bool s_QuitRequested;

        static void Poll()
        {
            if (s_QuitRequested) { s_QuitRequested = false; EditorApplication.Exit(0); return; }
            if (!Enabled || EditorApplication.timeSinceStartup < s_NextPoll) return;
            s_NextPoll = EditorApplication.timeSinceStartup + k_PollInterval;

            // 生きている合図。ダイアログ・コンパイル・ドメインリロードの間は update が止まるので、外からは古い時刻に見える
            try
            {
                Directory.CreateDirectory(s_Dir);
                File.WriteAllText(HeartbeatPath, $"{DateTime.UtcNow:O}\nplaying: {EditorApplication.isPlaying}");
            }
            catch (IOException) { }

            // 開いているシーンがディスクで書き換わっていたら、Unity が「changed on disk」を尋ねる前に読み直す
            WatchScenesOnDisk();

            if (!File.Exists(RequestPath)) return;

            string[] lines;
            try
            {
                lines = File.ReadAllLines(RequestPath);
                File.Delete(RequestPath); // 先に消す。ドメインリロードを起こすコマンドで無限ループしないように
            }
            catch (IOException)
            {
                return; // 書き込み途中。次のポーリングで読む
            }

            if (lines.Length < 2) return;
            var id = lines[0].Trim();
            var command = lines[1].Trim();
            var args = new List<string>();
            for (int i = 2; i < lines.Length; i++)
                if (!string.IsNullOrWhiteSpace(lines[i])) args.Add(lines[i].Trim());

            string result;
            IsExecuting = true;
            try
            {
                result = Execute(command, args);
            }
            catch (Exception e)
            {
                result = "ERROR\n" + (e is System.Reflection.TargetInvocationException t && t.InnerException != null ? t.InnerException : e);
            }
            finally
            {
                IsExecuting = false;
            }
            if (s_Notes.Count > 0) result += "\nnotes:\n- " + string.Join("\n- ", s_Notes);

            s_Notes.Clear();
            WriteResponse(id, command, result);
        }

        static void WriteResponse(string id, string command, string body)
        {
            Directory.CreateDirectory(s_Dir);
            var sb = new StringBuilder();
            sb.AppendLine($"id: {id}");
            sb.AppendLine($"command: {command}");
            sb.AppendLine($"time: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"playing: {EditorApplication.isPlaying}, compiling: {EditorApplication.isCompiling}, compileFailed: {EditorUtility.scriptCompilationFailed}");
            sb.AppendLine("---");
            sb.AppendLine(body);
            var path = Path.Combine(s_Dir, $"response-{id}.txt");
            File.WriteAllText(path + ".tmp", sb.ToString());
            if (File.Exists(path)) File.Delete(path);
            File.Move(path + ".tmp", path);
        }

        static string Execute(string command, List<string> args)
        {
            switch (command)
            {
                case "ping":
                    return "pong";

                case "batch":
                    return Batch(args);

                case "quit":
                    {
                        // エディターを閉じる（バッチモードで起動したものを止めるとき。画面のエディターでも効く）。
                        // 未保存のシーンがあれば止めて理由を返す（save / discard を先に）。返事を書いてから次のフレームで終わる。
                        if (EditorApplication.isPlaying) return "ERROR: stop play mode first";
                        var dirty = DirtyScenes();
                        if (dirty.Count > 0) return $"ERROR: unsaved scenes: {string.Join(", ", dirty)} (save or discard first)";
                        s_QuitRequested = true;
                        return Application.isBatchMode ? "quitting (batchmode)" : "quitting";
                    }

                case "refresh":
                    AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                    return "refreshed (compile may follow)";

                case "reimport":
                    // 中身が同じだと refresh では読み込み直されない（スクリプトの参照をつなぎ直したアセットなど）
                    if (args.Count == 0) return "ERROR: asset path required";
                    foreach (var path in args) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                    return $"reimported {args.Count}";

                case "menu":
                    {
                        if (args.Count == 0) return "ERROR: menu path required";
                        var path = args[0];
                        var prefixes = AgentKitSettings.Load().menuPrefixes;
                        if (!System.Array.Exists(prefixes, p => path.StartsWith(p)))
                            return $"ERROR: only menu items under {string.Join(", ", prefixes)} are allowed (ProjectSettings/AgentKitSettings.json: menuPrefixes)";
                        if (EditorApplication.isPlaying) return "ERROR: stop play mode first";
                        var ok = EditorApplication.ExecuteMenuItem(path);
                        return ok ? $"executed {path}" : $"ERROR: menu not found: {path}";
                    }

                case "open":
                    {
                        if (args.Count == 0) return "ERROR: scene path required";
                        if (EditorApplication.isPlaying) return "ERROR: stop play mode first";
                        var dirty = DirtyScenes();
                        if (dirty.Count > 0) return RefuseDirty(dirty);
                        EditorSceneManager.OpenScene(args[0], OpenSceneMode.Single);
                        return $"opened {args[0]}";
                    }

                case "reload":
                    {
                        // 同じシーンが開いていても、いったん空のシーンに切り替えてからディスクの内容で開き直す（未保存の変更は捨てる）
                        if (args.Count == 0) return "ERROR: scene path required";
                        if (EditorApplication.isPlaying) return "ERROR: stop play mode first";
                        var dirty = DirtyScenes();
                        foreach (var p in dirty) BackupScene(p);
                        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                        EditorSceneManager.OpenScene(args[0], OpenSceneMode.Single);
                        return $"reloaded {args[0]}" + (dirty.Count > 0 ? $" (dropped unsaved changes in {string.Join(", ", dirty)}; backup in Temp/EditorBridge/backup)" : "");
                    }

                case "play":
                    {
                        if (EditorApplication.isPlaying) return "already playing";
                        // play [scene] [reload]: reload を付けないときは、この再生だけドメインリロードを省く（終わったら設定を戻す）
                        bool reload = args.Remove("reload");
                        if (args.Count > 0)
                        {
                            var dirty = DirtyScenes();
                            if (dirty.Count > 0) return RefuseDirty(dirty);
                            EditorSceneManager.OpenScene(args[0], OpenSceneMode.Single);
                        }
                        // ビルド一覧に無いシーンを再生すると、Netcode などが「追加しますか」と尋ねるダイアログで止まる
                        if (AgentKitSettings.Load().addPlayedSceneToBuild) EnsureInBuildSettings(EditorSceneManager.GetActiveScene().path);
                        ClearLogs();
                        if (!reload) SkipDomainReloadOnce();
                        EditorApplication.isPlaying = true;
                        return reload ? "entering play mode" : "entering play mode (no domain reload)";
                    }

                case "stop":
                    EditorApplication.isPlaying = false;
                    return "exiting play mode";

                case "screenshot":
                    {
                        if (!EditorApplication.isPlaying) return "ERROR: screenshot needs play mode";
                        var file = args.Count > 0 ? args[0] : Path.Combine(s_Dir, "screenshot.png");
                        // バッチモードには Game ビューが無く、ScreenCapture は何も書かない。カメラを直に描く
                        if (Application.isBatchMode) return CaptureCameras(file, (int)F(args, 1, 1600), (int)F(args, 2, 900));
                        ScreenCapture.CaptureScreenshot(file);
                        return $"screenshot requested: {file} (written at end of next frame)";
                    }

                case "shot":
                    return Shot(args);

                case "shot-prefab":
                    return ShotPrefab(args);

                case "where":
                    return Where(args);

                case "hook":
                    {
                        // [BridgeHooks] を付けたクラスの public static string 名前(string[] args) を呼ぶ（再生中のみ）
                        if (!EditorApplication.isPlaying) return "ERROR: hook needs play mode";
                        if (args.Count == 0) return "ERROR: hook name required. " + HookList();
                        var method = FindHook(args[0]);
                        if (method == null) return $"ERROR: hook not found: {args[0]}. " + HookList();
                        var hookArgs = args.GetRange(1, args.Count - 1).ToArray();
                        return method.Invoke(null, new object[] { hookArgs })?.ToString() ?? "(null)";
                    }

                case "logs":
                    return DumpLogs(args.Count > 0 && args[0] == "keep");

                case "clear-logs":
                    ClearLogs();
                    return "cleared";

                case "status":
                    {
                        var sb = new StringBuilder();
                        sb.AppendLine($"batchmode: {Application.isBatchMode}");
                        for (int i = 0; i < EditorSceneManager.sceneCount; i++)
                        {
                            var s = EditorSceneManager.GetSceneAt(i);
                            sb.AppendLine($"scene: {s.path} dirty: {s.isDirty} loaded: {s.isLoaded}");
                        }
                        return sb.ToString();
                    }

                case "save":
                    {
                        if (EditorApplication.isPlaying) return "ERROR: stop play mode first";
                        var dirty = DirtyScenes();
                        if (dirty.Count == 0) return "nothing to save";
                        EditorSceneManager.SaveOpenScenes();
                        return "saved " + string.Join(", ", dirty);
                    }

                case "discard":
                    {
                        // 開いているシーンの未保存の変更を捨て、ディスクの内容で開き直す（変更は Temp/EditorBridge/backup に控える）
                        if (EditorApplication.isPlaying) return "ERROR: stop play mode first";
                        var path = EditorSceneManager.GetActiveScene().path;
                        if (string.IsNullOrEmpty(path)) return "ERROR: the active scene has no file";
                        var dirty = DirtyScenes();
                        foreach (var p in dirty) BackupScene(p);
                        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                        EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                        return dirty.Count == 0 ? $"reopened {path} (nothing was dirty)" : $"discarded changes in {string.Join(", ", dirty)} and reopened {path}";
                    }

                case "memory":
                    return args.Count > 0 && args[0] != "unload" ? MemoryNames(args[0]) : Memory(args.Count > 0);

                case "help":
                    return Help;

                default:
                    if (TryExecuteEdit(command, args, out var edited)) return edited;
                    return $"ERROR: unknown command '{command}'.\n{Help}";
            }
        }

        // batch に入れられないコマンド（ドメインリロード・再生の切り替え・終了を起こすもの）
        static readonly HashSet<string> k_NotInBatch = new HashSet<string> { "batch", "quit", "refresh", "reimport", "play", "stop", "menu" };

        /// <summary>
        /// 1 行に 1 つのコマンド（bridge.sh に渡すのと同じ書き方。空白で区切り、"…" か '…' でくくる）を順に実行する。
        /// 1 往復ごとの待ち（約 0.5 秒）を省くため。ERROR が出たらそこで止める。
        /// </summary>
        static string Batch(List<string> lines)
        {
            if (lines.Count == 0) return "ERROR: batch needs command lines";
            var sb = new StringBuilder();
            int done = 0;
            for (int i = 0; i < lines.Count; i++)
            {
                var tokens = Tokenize(lines[i]);
                if (tokens.Count == 0) continue;
                var cmd = tokens[0];
                tokens.RemoveAt(0);
                string r;
                int notesBefore = s_Notes.Count;
                if (k_NotInBatch.Contains(cmd)) r = $"ERROR: '{cmd}' cannot run in a batch (send it on its own)";
                else
                {
                    try { r = Execute(cmd, tokens); }
                    catch (Exception e) { r = "ERROR: " + (e is System.Reflection.TargetInvocationException t && t.InnerException != null ? t.InnerException.Message : e.Message); }
                }
                var first = r.Split('\n')[0];
                sb.AppendLine($"[{i + 1}] {first}");
                // その行で出た知らせは、その行の下に書く（どの行のものか分かるように）
                for (int n = notesBefore; n < s_Notes.Count; n++) sb.AppendLine($"    note: {s_Notes[n]}");
                if (s_Notes.Count > notesBefore) s_Notes.RemoveRange(notesBefore, s_Notes.Count - notesBefore);
                if (r.StartsWith("ERROR"))
                {
                    sb.AppendLine($"stopped at line {i + 1} of {lines.Count} ({done} done): {lines[i]}");
                    return "ERROR in batch\n" + sb.ToString().TrimEnd();
                }
                done++;
            }
            return $"batch: {done} command(s)\n" + sb.ToString().TrimEnd();
        }

        static List<string> Tokenize(string line)
        {
            var list = new List<string>();
            var cur = new StringBuilder();
            char quote = '\0';
            bool any = false;
            foreach (var c in line)
            {
                if (quote != '\0') { if (c == quote) quote = '\0'; else cur.Append(c); continue; }
                if (c == '"' || c == '\'') { quote = c; any = true; continue; }
                if (char.IsWhiteSpace(c)) { if (any || cur.Length > 0) { list.Add(cur.ToString()); cur.Clear(); any = false; } continue; }
                cur.Append(c);
            }
            if (any || cur.Length > 0) list.Add(cur.ToString());
            return list;
        }

        const string Help =
            "commands:\n" +
            "  ping | status | help | quit | refresh | reimport <asset...> | menu \"<allowed prefix>/...\"\n" +
            "  batch <line...>   (bridge.sh batch <file|->: one command per line, stops at the first ERROR; not play/stop/refresh/menu)\n" +
            "  open <scene> | reload <scene> | save | discard | play [scene] [reload] | stop   (play skips the domain reload unless 'reload')\n" +
            "  screenshot <png> [w h] (play; batchmode renders the cameras directly) | shot ... | shot-prefab ... | where <name> | logs [keep] | clear-logs\n" +
            "  hook <name> [args...] (play; public static string Name(string[] args) in a [BridgeHooks] class)\n" +
            "  scene-new <path> | add <target> <prefab|empty> [key=value...] | set <target> <path> <Component> <property> <value>\n" +
            "  remove <target> <path> | component <target> <path> <Type> [remove] | get <target> [path] [Component] [property]\n" +
            "  prefab-new <path> [source prefab] [variant=1]   (target = scene | Assets/...prefab)\n" +
            "  asset-new <path> <ScriptableObject type | source asset> | asset-set <asset> <property> <value> | asset-get <asset> [property]\n" +
            "  (append to an array: <property>[+] <value>)\n" +
            "  memory [unload | <Type>]   loaded object counts by type (unload: free unused assets and GC, report before/after; <Type>: names of that type)";

        /// <summary>ある型のオブジェクトを名前ごとに数える（何が溜まっているかの出どころを見る）。</summary>
        static string MemoryNames(string type)
        {
            var groups = Resources.FindObjectsOfTypeAll<UnityEngine.Object>()
                .Where(o => o != null && o.GetType().Name == type)
                .GroupBy(o => $"{o.name} [{o.hideFlags}]{(AssetDatabase.Contains(o) ? " " + AssetDatabase.GetAssetPath(o) : "")}")
                .OrderByDescending(g => g.Count()).Take(30);
            var sb = new System.Text.StringBuilder();
            foreach (var g in groups) sb.AppendLine($"  {g.Count(),7} {g.Key}");
            return sb.Length == 0 ? $"no {type}" : sb.ToString().TrimEnd();
        }

        /// <summary>
        /// 読み込まれているオブジェクトの数を型ごとに数える。ドメインリロードが遅くなったとき、何が溜まっているかを見る。
        /// unload なら使われていないアセットを解放し、GC してから数え直す。
        /// </summary>
        static string Memory(bool unload)
        {
            static Dictionary<string, int> Count()
            {
                var d = new Dictionary<string, int>();
                foreach (var o in Resources.FindObjectsOfTypeAll<UnityEngine.Object>())
                {
                    if (o == null) continue;
                    string key = o.GetType().Name + ((o.hideFlags & HideFlags.DontSave) != 0 ? " (DontSave)" : "");
                    d[key] = d.TryGetValue(key, out var n) ? n + 1 : 1;
                }
                return d;
            }
            var before = Count();
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"objects: {before.Values.Sum()}  managed heap: {System.GC.GetTotalMemory(false) / (1 << 20)} MB  unity allocated: {UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1 << 20)} MB");
            var after = before;
            if (unload)
            {
                EditorUtility.UnloadUnusedAssetsImmediate(true);
                System.GC.Collect();
                System.GC.WaitForPendingFinalizers();
                after = Count();
                sb.AppendLine($"after unload: {after.Values.Sum()}  managed heap: {System.GC.GetTotalMemory(false) / (1 << 20)} MB  unity allocated: {UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1 << 20)} MB");
            }
            foreach (var kv in after.OrderByDescending(kv => kv.Value).Take(25))
                sb.AppendLine($"  {kv.Value,7} {kv.Key}" + (unload && before.TryGetValue(kv.Key, out var b) && b != kv.Value ? $"  (was {b})" : ""));
            return sb.ToString().TrimEnd();
        }

        /// <summary>未保存の変更がある開いているシーンのパス。</summary>
        internal static List<string> DirtyScenes()
        {
            var list = new List<string>();
            for (int i = 0; i < EditorSceneManager.sceneCount; i++)
            {
                var s = EditorSceneManager.GetSceneAt(i);
                if (s.isDirty) list.Add(string.IsNullOrEmpty(s.path) ? "(untitled)" : s.path);
            }
            return list;
        }

        internal static string RefuseDirty(List<string> dirty) =>
            $"ERROR: unsaved changes in {string.Join(", ", dirty)}. send 'save' to keep them or 'discard' to drop them first";

        static void EnsureInBuildSettings(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            int i = scenes.FindIndex(s => s.path == path);
            if (i >= 0 && scenes[i].enabled) return;
            if (i >= 0) scenes[i] = new EditorBuildSettingsScene(path, true);
            else scenes.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            Note($"added {path} to the build settings (some packages, e.g. Netcode, ask otherwise)");
        }

        static System.Reflection.MethodInfo FindHook(string name)
        {
            foreach (var t in TypeCache.GetTypesWithAttribute<UnityAgentKit.BridgeHooksAttribute>())
            {
                var m = t.GetMethod(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.IgnoreCase,
                    null, new[] { typeof(string[]) }, null);
                if (m != null && m.ReturnType == typeof(string)) return m;
            }
            return null;
        }

        static string HookList()
        {
            var names = new List<string>();
            foreach (var t in TypeCache.GetTypesWithAttribute<UnityAgentKit.BridgeHooksAttribute>())
                foreach (var m in t.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static))
                {
                    var p = m.GetParameters();
                    if (m.ReturnType == typeof(string) && p.Length == 1 && p[0].ParameterType == typeof(string[])) names.Add(m.Name);
                }
            names.Sort();
            return "hooks: " + string.Join(", ", names);
        }

        /// <summary>フォルダを親から順に作る（Assets/... のパス）。</summary>
        internal static void EnsureFolder(string path)
        {
            path = path.Replace('\\', '/');
            if (string.IsNullOrEmpty(path) || AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        static string DumpLogs(bool keep)
        {
            lock (s_LogLock)
            {
                var text = s_Logs.Count == 0 ? "(no logs)" : string.Join("\n", s_Logs);
                if (!keep) s_Logs.Clear();
                return text;
            }
        }

        static void ClearLogs()
        {
            lock (s_LogLock) s_Logs.Clear();
        }
    }
}
