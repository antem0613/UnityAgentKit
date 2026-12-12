using System;
using System.Collections;
using UnityEngine;

namespace UnityAgentKit
{
    /// <summary>
    /// シナリオを書くクラスの基底。<see cref="ScenarioAttribute"/> を付けた IEnumerator メソッドがシナリオになる。
    /// シナリオを流すたびに新しく作られるので、フィールドに前の実行の値は残らない。
    /// <code>
    /// public class PlayerScenarios : ScenarioSuite
    /// {
    ///     [Scenario("player-jump", "ジャンプで 1 m 以上上がる（T01）")]
    ///     IEnumerator Jump()
    ///     {
    ///         var p = Object.FindFirstObjectByType&lt;Player&gt;();
    ///         float y = p.transform.position.y;
    ///         p.Jump();
    ///         yield return WaitUntil(() =&gt; p.transform.position.y &gt; y + 1f, 2f);
    ///         Check(p.transform.position.y &gt; y + 1f, "ジャンプで 1 m 以上上がる");
    ///     }
    /// }
    /// </code>
    /// </summary>
    public abstract class ScenarioSuite
    {
        /// <summary>流しているランナー（コルーチンを始めるときなど）。</summary>
        public ScenarioRunner Runner { get; internal set; }

        /// <summary>確認を 1 つ記録する。false なら FAIL として理由（what）が結果に並ぶ。数値は what に入れておくと、落ちたときに読める。</summary>
        protected void Check(bool ok, string what) => Runner.Check(ok, what);

        /// <summary>
        /// シナリオの中の一区切り（対象 1 つ分など）。"名前:キー" で流したとき、キーを name に含むセクションだけ true。
        /// いくつもの対象を順に確かめるシナリオは、対象ごとに <c>if (Section("door")) { … }</c> で囲むと 1 つだけを確かめられる。
        /// </summary>
        protected bool Section(string name) => Runner.Section(name);

        /// <summary>条件を満たすまで待つ（決め打ちの WaitForSeconds より速く、遅い環境でも落ちにくい）。</summary>
        protected IEnumerator WaitUntil(Func<bool> condition, float timeout)
        {
            for (float t = 0; t < timeout && !condition(); t += Time.deltaTime) yield return null;
        }

        /// <summary>条件を満たすまで待ち、満たさなければ FAIL を記録する。</summary>
        protected IEnumerator Expect(Func<bool> condition, float timeout, string what)
        {
            yield return WaitUntil(condition, timeout);
            Check(condition(), what);
        }

        /// <summary>
        /// 今の画面を PNG に撮る（フレームの終わりまで待つ）。置き場所は <see cref="AgentShot.Dir"/>/&lt;name&gt;.png、名前に拡張子があればそのまま。
        /// ログに <c>[Scenario] shot &lt;パス&gt;</c> と出る（Read で見る）。バッチモードでも撮れる（後処理の効果は付かない）。
        /// </summary>
        protected IEnumerator Shot(string name, int width = 1280, int height = 720)
        {
            // バッチモードでは WaitForEndOfFrame が来ない（シナリオが止まる）。カメラを直に描くので、フレームの途中でもよい
            if (Application.isBatchMode) yield return null; else yield return new WaitForEndOfFrame();
            var file = System.IO.Path.IsPathRooted(name) ? name : System.IO.Path.Combine(AgentShot.Dir, name.EndsWith(".png") ? name : name + ".png");
            var r = AgentShot.Cameras(file, width, height);
            Debug.Log($"[Scenario] shot {file} — {r}");
        }

        /// <summary>シナリオが終わったとき（失敗・例外のときも）に呼ばれる。入力を離す・状態を戻すなど。</summary>
        public virtual void Cleanup() { }
    }
}
