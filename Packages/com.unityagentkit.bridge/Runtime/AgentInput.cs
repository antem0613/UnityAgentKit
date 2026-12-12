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

        static void Prepare()
        {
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

        /// <summary>押しているものを全部離す（エディターの設定は、再生を止めたときに戻す）。</summary>
        public static void ReleaseAll()
        {
            if (held.Count > 0) { held.Clear(); SendKeyboard(); }
            if (buttons.Count > 0 || stick != Vector2.zero) { buttons.Clear(); stick = Vector2.zero; SendGamepad(); }
        }

        static void SendKeyboard()
        {
            var kb = Keyboard;
            Prepare();
            InputSystem.QueueStateEvent(kb, new KeyboardState(held.ToArray()));
        }

        static void SendGamepad()
        {
            var pad = Gamepad;
            Prepare();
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

        /// <summary>KeysRelease — 全部離す。</summary>
        public static string KeysRelease(string[] args) { ReleaseAll(); return "released"; }
    }
}
#endif
