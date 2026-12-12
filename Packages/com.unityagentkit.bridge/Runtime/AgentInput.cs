#if AGENTKIT_INPUTSYSTEM
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace UnityAgentKit
{
    /// <summary>
    /// シナリオ・フックから Input System に入力を流し込む（仮のキーボードとゲームパッドを足し、その状態を送る）。
    /// ゲームは本物の入力と同じに受け取る（InputAction でも Keyboard.current でも）。
    /// <code>
    /// yield return AgentInput.Hold(Key.D, 0.5f);   // 0.5 秒押し続ける
    /// yield return AgentInput.Tap(Key.Space);      // 1 回押して離す
    /// AgentInput.Down(Key.LeftShift); … AgentInput.Up(Key.LeftShift);
    /// AgentInput.Stick(new Vector2(1, 0));         // 左スティック
    /// yield return AgentInput.Click(new Vector2(400, 300));        // 画面の座標を左クリック（UI も押せる）
    /// yield return AgentInput.ClickWorld(cell.position);           // ワールドの点を Camera.main で画面に写してクリック
    /// AgentInput.ReleaseAll();                     // シナリオの後片付け（ScenarioRunner が毎回呼ぶ）
    /// </code>
    /// エディターでは、Game ビューにフォーカスが無くても（バッチモードでも）入力が届くよう、送るたびに設定を確かめ、
    /// 再生を止めたときに元に戻す（シナリオの合間に戻すと、待ちの「離した」がエディター側へ流れて、キーが押したままになる）。
    /// 状態は送るだけで、取り込みはゲームのフレームの Input System の更新に任せる（ここで InputSystem.Update() を呼ぶと、
    /// 押した瞬間がゲームのフレームの外で過ぎてしまい、WasPressedThisFrame が立たない）。
    /// </summary>
    [BridgeHooks]
    public static class AgentInput
    {
        static Keyboard keyboard;
        static Gamepad gamepad;
        static Mouse mouse;
        static Vector2 mousePos;
        static readonly HashSet<MouseButton> mouseButtons = new HashSet<MouseButton>();
        static readonly HashSet<Key> held = new HashSet<Key>();
        static Vector2 stick;
        static readonly HashSet<GamepadButton> buttons = new HashSet<GamepadButton>();
#if UNITY_EDITOR
        static InputSettings.EditorInputBehaviorInPlayMode? savedBehavior;
        static InputSettings.BackgroundBehavior? savedBackground;

        [UnityEditor.InitializeOnLoadMethod]
        static void HookPlayMode()
        {
            UnityEditor.EditorApplication.playModeStateChanged += s =>
            {
                if (s == UnityEditor.PlayModeStateChange.ExitingPlayMode) RestoreSettings();
            };
        }

        static void RestoreSettings()
        {
            if (savedBehavior != null) { InputSystem.settings.editorInputBehaviorInPlayMode = savedBehavior.Value; savedBehavior = null; }
            if (savedBackground != null) { InputSystem.settings.backgroundBehavior = savedBackground.Value; savedBackground = null; }
        }
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetPlayStatics()
        {
            keyboard = null; gamepad = null; held.Clear(); buttons.Clear(); stick = Vector2.zero;
            mouse = null; mousePos = Vector2.zero; mouseButtons.Clear();
        }

        /// <summary>仮のキーボード（初めて使うときに足して、current にする）。</summary>
        public static Keyboard Keyboard
        {
            get
            {
                if (keyboard == null || !keyboard.added)
                {
                    keyboard = Fresh<Keyboard>("AgentKit Keyboard");
                }
                keyboard.MakeCurrent();
                return keyboard;
            }
        }

        /// <summary>仮のゲームパッド。</summary>
        public static Gamepad Gamepad
        {
            get
            {
                if (gamepad == null || !gamepad.added)
                {
                    gamepad = Fresh<Gamepad>("AgentKit Gamepad");
                }
                gamepad.MakeCurrent();
                return gamepad;
            }
        }

        /// <summary>仮のマウス（初めて使うときに足して、current にする）。</summary>
        public static Mouse Mouse
        {
            get
            {
                if (mouse == null || !mouse.added) mouse = Fresh<Mouse>("AgentKit Mouse");
                mouse.MakeCurrent();
                return mouse;
            }
        }

        /// <summary>
        /// 前の再生（やドメインの読み直し）で残った仮の機器を外してから、新しく足す。残った機器にキーが押したまま
        /// 残っていると、同じアクションの「押した瞬間」が立たない。読み直しで戻された機器には、状態を送っても届かない。
        /// </summary>
        static T Fresh<T>(string name) where T : InputDevice
        {
            foreach (var d in InputSystem.devices.ToList())
                if (d is T && d.name.StartsWith(name)) InputSystem.RemoveDevice(d);
            return InputSystem.AddDevice<T>(name);
        }

        static void Prepare(InputDevice own)
        {
            // フレームが数秒止まると（重い計算・コンパイル）、Windows が「応答なし」としてフォーカスを外し、
            // 既定の backgroundBehavior（ResetAndDisableNonBackgroundDevices）が仮の機器まで無効にする。無効なら戻す
            if (!own.enabled) InputSystem.EnableDevice(own);
#if UNITY_EDITOR
            // 画面のエディターが後ろにあると、再生は約 10 fps に絞られ、押す長さが粗くなる。再生中だけ絞らせない（設定には残らない）
            // バッチモードでは入れない（入れると Input System が仮のキーボードの入力を捨てた）
            if (!Application.isBatchMode) Application.runInBackground = true;
            if (savedBehavior == null)
            {
                savedBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
                InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            }
#endif
            if (InputSystem.settings.backgroundBehavior != InputSettings.BackgroundBehavior.IgnoreFocus)
            {
#if UNITY_EDITOR
                savedBackground ??= InputSystem.settings.backgroundBehavior;
#endif
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            }
        }

        public static bool IsHeld(Key key) => held.Contains(key);

        public static void Down(params Key[] keys) { foreach (var k in keys) held.Add(k); SendKeyboard(); }
        public static void Up(params Key[] keys) { foreach (var k in keys) held.Remove(k); SendKeyboard(); }

        /// <summary>押して、frames フレーム後に離す（wasPressedThisFrame が 1 回立つ）。</summary>
        public static IEnumerator Tap(Key key, int frames = 1)
        {
            Down(key);
            for (int i = 0; i < frames; i++) yield return null;
            Up(key);
            yield return null;
        }

        /// <summary>seconds 秒押し続けて離す。</summary>
        public static IEnumerator Hold(Key key, float seconds)
        {
            Down(key);
            for (float t = 0; t < seconds; t += Time.deltaTime) yield return null;
            Up(key);
        }

        public static void Stick(Vector2 value) { stick = Vector2.ClampMagnitude(value, 1f); SendGamepad(); }
        public static void Press(GamepadButton b) { buttons.Add(b); SendGamepad(); }
        public static void Release(GamepadButton b) { buttons.Remove(b); SendGamepad(); }

        /// <summary>マウスを画面の座標（左下が 0,0。Screen と同じ）へ動かす。</summary>
        public static void MouseMove(Vector2 screen) { mousePos = screen; SendMouse(); }
        public static void MouseDown(MouseButton b = MouseButton.Left) { mouseButtons.Add(b); SendMouse(); }
        public static void MouseUp(MouseButton b = MouseButton.Left) { mouseButtons.Remove(b); SendMouse(); }
        public static Vector2 MousePosition => mousePos;

        /// <summary>動かして 1 フレーム待ち、押して 1 フレーム、離して 1 フレーム（wasPressedThisFrame と UI のクリックが 1 回立つ）。</summary>
        public static IEnumerator Click(Vector2 screen, MouseButton b = MouseButton.Left)
        {
            MouseMove(screen);
            yield return null;
            MouseDown(b);
            yield return null;
            MouseUp(b);
            yield return null;
        }

        /// <summary>ワールドの点を、カメラ（省略時は Camera.main）で画面の座標に写してクリックする。</summary>
        public static IEnumerator ClickWorld(Vector3 world, MouseButton b = MouseButton.Left, Camera cam = null)
        {
            cam = cam != null ? cam : Camera.main;
            if (cam == null) throw new System.InvalidOperationException("ClickWorld: no camera (Camera.main is null)");
            return Click(cam.WorldToScreenPoint(world), b);
        }

        /// <summary>押しているものを全部離す（エディターの設定は、再生を止めたときに戻す）。</summary>
        public static void ReleaseAll()
        {
            if (held.Count > 0) { held.Clear(); SendKeyboard(); }
            if (buttons.Count > 0 || stick != Vector2.zero) { buttons.Clear(); stick = Vector2.zero; SendGamepad(); }
            if (mouseButtons.Count > 0) { mouseButtons.Clear(); SendMouse(); }
        }

        static void SendKeyboard()
        {
            var kb = Keyboard;
            Prepare(kb);
            InputSystem.QueueStateEvent(kb, new KeyboardState(held.ToArray()));
        }

        static void SendMouse()
        {
            var m = Mouse;
            Prepare(m);
            var state = new MouseState { position = mousePos };
            foreach (var b in mouseButtons) state = state.WithButton(b);
            InputSystem.QueueStateEvent(m, state);
        }

        static void SendGamepad()
        {
            var pad = Gamepad;
            Prepare(pad);
            var state = new GamepadState { leftStick = stick };
            foreach (var b in buttons) state = state.WithButton(b);
            InputSystem.QueueStateEvent(pad, state);
        }

        // ---- フック（bridge.sh hook …）----

        static Key ParseKey(string s) => System.Enum.TryParse<Key>(s, true, out var k) ? k : throw new System.ArgumentException($"unknown key: {s} (names of UnityEngine.InputSystem.Key, e.g. Space, A, LeftArrow)");

        /// <summary>KeyDown &lt;キー...&gt; — 押したままにする（KeyUp か KeysRelease まで）。</summary>
        public static string KeyDown(string[] args) { Down(args.Select(ParseKey).ToArray()); return $"down: {string.Join(" ", held)}"; }

        /// <summary>KeyUp &lt;キー...&gt; — 離す。</summary>
        public static string KeyUp(string[] args) { Up(args.Select(ParseKey).ToArray()); return $"down: {string.Join(" ", held)}"; }

        /// <summary>フックから、フレームをまたぐ操作（クリック）を流すための隠れた入れ物。</summary>
        sealed class Host : MonoBehaviour
        {
            static Host instance;
            public static void Run(IEnumerator routine)
            {
                if (instance == null)
                {
                    var go = new GameObject("AgentKit Input Host") { hideFlags = HideFlags.HideAndDontSave };
                    Object.DontDestroyOnLoad(go);
                    instance = go.AddComponent<Host>();
                }
                instance.StartCoroutine(routine);
            }
        }

        static float F(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>MouseClick &lt;x&gt; &lt;y&gt; [right] — 画面の座標をクリックする（押して次のフレームで離す）。</summary>
        public static string MouseClick(string[] args)
        {
            var pos = new Vector2(F(args[0]), F(args[1]));
            var b = args.Length > 2 && args[2] == "right" ? MouseButton.Right : MouseButton.Left;
            Host.Run(Click(pos, b));
            return $"click {b} at {pos}";
        }

        /// <summary>MouseClickWorld &lt;x&gt; &lt;y&gt; &lt;z&gt; [right] — ワールドの点を Camera.main で写してクリックする。</summary>
        public static string MouseClickWorld(string[] args)
        {
            var w = new Vector3(F(args[0]), F(args[1]), F(args[2]));
            var b = args.Length > 3 && args[3] == "right" ? MouseButton.Right : MouseButton.Left;
            var cam = Camera.main;
            if (cam == null) return "ERROR: no Camera.main";
            var pos = (Vector2)cam.WorldToScreenPoint(w);
            Host.Run(Click(pos, b));
            return $"click {b} at {pos} (world {w})";
        }

        /// <summary>KeysRelease — 全部離す。</summary>
        public static string KeysRelease(string[] args) { ReleaseAll(); return "released"; }
    }
}
#endif
