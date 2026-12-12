using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UnityAgentKit
{
    /// <summary>
    /// シナリオ（<see cref="ScenarioAttribute"/>）を順に流し、PASS / FAIL を数える。テスト用シーンに 1 つ置く。
    /// <list type="bullet">
    /// <item>ブリッジから: <c>hook Run 名前 [名前...]</c> で始め、<c>hook Scenario</c> で結果を読む（run.sh がやる）。</item>
    /// <item>"名前:キー" で、そのシナリオのうちキーを含む <see cref="ScenarioSuite.Section"/> だけを流す。</item>
    /// <item>"all" は <see cref="sceneScenarios"/>（このシーンの既定）。run.sh はシーン名を省いたとき、この一覧からシーンを選ぶ。</item>
    /// <item>ビルドしたプレイヤーでは <c>-agentScenario 名前,名前 [-agentQuitWhenDone]</c> で起動時に流せる（結果はログ）。</item>
    /// </list>
    /// シナリオ内の例外はそのシナリオの FAIL として記録し、次へ進む。
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class ScenarioRunner : MonoBehaviour
    {
        public static ScenarioRunner Instance { get; private set; }

        [Tooltip("このシーンで all のときに流すシナリオの名前（run.sh はシーンを省いたとき、この一覧からシーンを選ぶ）")]
        public string[] sceneScenarios = new string[0];

        [Tooltip("シナリオを始める前に、IsReady が true になるのを待つ最長の秒数")]
        public float readyTimeout = 10f;

        /// <summary>
        /// シナリオを始めてよいか（ゲームの準備ができたか）。プロジェクトで設定する。例:
        /// <c>ScenarioRunner.IsReady = () =&gt; GameManager.Instance != null &amp;&amp; GameManager.Instance.IsStarted;</c>
        /// （<c>RuntimeInitializeOnLoadMethod</c> で入れておくとよい）
        /// </summary>
        public static Func<bool> IsReady;

        /// <summary>各シナリオのあとに呼ぶ（入力を離すなど、共通の後片付け）。</summary>
        public static Action AfterEachScenario;

        public bool IsRunning { get; private set; }
        public string LastSummary { get; private set; } = "";

        int m_Pass, m_Fail;
        readonly List<string> m_Failures = new();
        string m_SectionFilter;
        readonly List<(string name, bool ran)> m_Sections = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetPlayStatics() { Instance = null; IsReady = null; AfterEachScenario = null; }

        void Awake()
        {
            // 走っているシナリオがシーンを読み込んだとき、新しいシーンの ScenarioRunner は使わない（結果は走っているほうが持つ）
            if (Instance != null && Instance != this && Instance.IsRunning) { Destroy(gameObject); return; }
            Instance = this;
        }
        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (!args[i].Equals("-agentScenario", StringComparison.OrdinalIgnoreCase)) continue;
                bool quit = args.Any(a => a.Equals("-agentQuitWhenDone", StringComparison.OrdinalIgnoreCase));
                var result = Run(args[i + 1]);
                Debug.Log($"[Scenario] auto-run: {result}");
                if (quit) StartCoroutine(QuitWhenDone());
                break;
            }
        }

        IEnumerator QuitWhenDone()
        {
            yield return null;
            while (IsRunning) yield return null;
            yield return new WaitForSeconds(1f);
            Application.Quit();
        }

        // ---------------- 登録 ----------------

        struct Entry { public Type suite; public MethodInfo method; public string about; }
        static Dictionary<string, Entry> s_Scenarios;

        /// <summary>読み込まれているアセンブリから、ScenarioSuite の [Scenario] メソッドを集める（初回だけ。型はドメインリロードまで変わらない）。</summary>
        static Dictionary<string, Entry> Scenarios
        {
            get
            {
                if (s_Scenarios != null) return s_Scenarios;
                s_Scenarios = new Dictionary<string, Entry>();
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    Type[] types;
                    try { types = asm.GetTypes(); } catch (ReflectionTypeLoadException e) { types = e.Types.Where(t => t != null).ToArray(); }
                    foreach (var t in types)
                    {
                        if (t.IsAbstract || !typeof(ScenarioSuite).IsAssignableFrom(t)) continue;
                        foreach (var m in t.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                        {
                            var a = m.GetCustomAttribute<ScenarioAttribute>();
                            if (a == null) continue;
                            if (m.ReturnType != typeof(IEnumerator) || m.GetParameters().Length != 0)
                            { Debug.LogError($"[Scenario] {t.Name}.{m.Name}: シナリオは引数なしの IEnumerator にする"); continue; }
                            if (s_Scenarios.ContainsKey(a.Name))
                            { Debug.LogError($"[Scenario] 名前が重なっている: {a.Name}（{t.Name}.{m.Name}）"); continue; }
                            s_Scenarios[a.Name] = new Entry { suite = t, method = m, about = a.About };
                        }
                    }
                }
                return s_Scenarios;
            }
        }

        public static IEnumerable<string> Names => Scenarios.Keys.OrderBy(n => n);
        public static string About(string name) => Scenarios.TryGetValue(BaseName(name), out var e) ? e.about : null;
        static string BaseName(string n) { int i = n.IndexOf(':'); return i < 0 ? n : n.Substring(0, i); }

        // ---------------- 実行 ----------------

        /// <summary>シナリオを始める。名前はカンマか空白で区切って複数。"all" はこのシーンの既定。返すのは "started: …" かエラー。</summary>
        public string Run(string names)
        {
            if (IsRunning) return "already running";
            var list = names == "all" ? sceneScenarios.ToList()
                : names.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries).ToList();
            if (list.Count == 0) return "no scenario given";
            foreach (var n in list)
                if (!Scenarios.ContainsKey(BaseName(n))) return $"unknown scenario: {n}. known: {string.Join(", ", Names)}";
            StartCoroutine(RunAll(list));
            return $"started: {string.Join(", ", list)}";
        }

        IEnumerator RunAll(List<string> names)
        {
            IsRunning = true;
            // シナリオがシーンを読み込んでも消えないように（消えると DONE が出ず、run.sh が時間切れまで待つ）
            bool kept = transform.parent == null;
            if (kept) DontDestroyOnLoad(gameObject);
#if UNITY_EDITOR
            // 画面のエディターが後ろにあると、再生は約 10 fps に絞られ、時間で確かめるシナリオが粗くなる・遅くなる。
            // 再生中だけ絞らせない（Application.runInBackground は再生を止めると元に戻り、設定には残らない）
            // バッチモードでは入れない（入れると Input System が仮のキーボードの入力を捨てた）
            if (!Application.isBatchMode) Application.runInBackground = true;
#endif
            m_Pass = m_Fail = 0;
            m_Failures.Clear();
            for (float t = 0; IsReady != null && !SafeReady() && t < readyTimeout; t += Time.deltaTime) yield return null;
            if (IsReady != null && !SafeReady()) Check(false, $"準備ができない（IsReady が {readyTimeout} 秒で true にならない）");
            else
            {
                foreach (var n in names)
                {
                    string key = BaseName(n);
                    var e = Scenarios[key];
                    m_SectionFilter = n.Length > key.Length ? n.Substring(key.Length + 1).ToLowerInvariant() : null;
                    m_Sections.Clear();
                    Debug.Log($"[Scenario] ---- {n}: {e.about} ----");
                    var suite = (ScenarioSuite)Activator.CreateInstance(e.suite);
                    suite.Runner = this;
                    IEnumerator routine = null;
                    try { routine = (IEnumerator)e.method.Invoke(suite, null); }
                    catch (TargetInvocationException ex) { Check(false, $"{n}: 例外 {ex.InnerException?.GetType().Name}: {ex.InnerException?.Message}"); }
                    if (routine != null) yield return RunSafe(n, routine);
                    try { suite.Cleanup(); } catch (Exception ex) { Debug.LogException(ex); }
                    try { AfterEachScenario?.Invoke(); } catch (Exception ex) { Debug.LogException(ex); }
#if AGENTKIT_INPUTSYSTEM
                    try { AgentInput.ReleaseAll(); } catch (Exception ex) { Debug.LogException(ex); }
#endif
                    if (m_SectionFilter != null && !m_Sections.Exists(x => x.ran))
                        Check(false, m_Sections.Count == 0
                            ? $"{key} はセクションで分けていない（{n} では選べない。名前だけで流す）"
                            : $"{n}: キーに合うセクションが無い。セクション: {string.Join(", ", m_Sections.Select(x => x.name))}");
                    m_SectionFilter = null;
                    yield return null;
                }
            }
            LastSummary = $"[Scenario] DONE pass={m_Pass} fail={m_Fail}" + (m_Fail > 0 ? " failures: " + string.Join(" | ", m_Failures) : "");
            Debug.Log(LastSummary);
            IsRunning = false;
            // 終わったら、そのとき開いているシーンに戻す（次の再生では、シーンにあるものがまた使われる）
            if (kept && this != null) SceneManager.MoveGameObjectToScene(gameObject, SceneManager.GetActiveScene());
        }

        bool SafeReady()
        {
            try { return IsReady(); } catch { return false; }
        }

        /// <summary>入れ子のコルーチンを自分で回し、どこで例外が出てもそのシナリオの FAIL にして続ける。</summary>
        IEnumerator RunSafe(string name, IEnumerator routine)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(routine);
            while (stack.Count > 0)
            {
                object current;
                try
                {
                    if (!stack.Peek().MoveNext()) { stack.Pop(); continue; }
                    current = stack.Peek().Current;
                }
                catch (Exception e)
                {
                    Check(false, $"{name}: 例外 {e.GetType().Name}: {e.Message}");
                    Debug.LogException(e);
                    yield break;
                }
                if (current is IEnumerator nested) stack.Push(nested);
                else yield return current;
            }
        }

        internal bool Section(string name)
        {
            bool run = m_SectionFilter == null || name.ToLowerInvariant().Contains(m_SectionFilter);
            m_Sections.Add((name, run));
            if (run && m_SectionFilter != null) Debug.Log($"[Scenario] -- section {name}");
            return run;
        }

        internal void Check(bool ok, string what)
        {
            if (ok) { m_Pass++; Debug.Log($"[Scenario] PASS {what}"); }
            else { m_Fail++; m_Failures.Add(what); Debug.LogWarning($"[Scenario] FAIL {what}"); }
        }
    }
}
