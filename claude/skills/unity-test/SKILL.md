---
name: unity-test
description: 開いている Unity エディターで、コードや Prefab・アセットの変更を確かめる。コンパイル・読む・スクショ（再生しない）・テスト用シーンのシナリオ（UnityAgentKit の ScenarioRunner）のうち、その変更を確かめられる一番安い方法を選ぶ。変更のあとの動作確認、「テストして」「シナリオを回して」「動くか見て」と言われたときに使う。
---

# 変更を確かめる

動作の確認は、開いている Unity エディター（ユーザーの画面のエディターか、自分で起動したバッチモードのエディター）を EditorBridge（UnityAgentKit パッケージ）経由で操作して行う。コマンドを 1 回流して終わる `-batchmode -quit` の Unity は使わない（同じプロジェクトを 2 つの Unity で開けず、起動のたびに数十秒かかる）。

```bash
B=.claude/skills/unity-test/bridge.sh     # 1 コマンドずつ送る
R=.claude/skills/unity-test/run.sh        # シナリオを流す
E=.claude/skills/unity-test/editor.sh     # エディターを起動する・止める
```

## エディターが動いていないとき

`bash $B status` が `NO UNITY`（終了コード 4）なら、自分で起動する:

```bash
bash $E start          # バッチモード（画面なし）で起動し、ブリッジがつながるまで待つ。既定
bash $E start --gui    # 画面のあるエディター（ユーザーが見る・触るときだけ）
bash $E stop           # 閉じる（未保存のシーンがあれば止まる。save / discard を先に）
```

- バッチモードでも、ブリッジのコマンド・再生・シナリオ・スクショ（再生中の `screenshot` も、再生しない `shot` も）は同じに使える。ダイアログは出ない（Unity が既定のボタンを選ぶ）。
- Windows で Python などから `bridge.sh` を呼ぶときは、`bash` ではなく Git の bash をフルパスで呼ぶ（`subprocess.run(['bash', …])` は WSL の bash を拾い、何もせずに終わる）。
- 起動したばかりのバッチモードのエディターは、シーンを開いていない。`run.sh` は自分で開く。編集するなら先に `bash $B open <シーン>`。
- ユーザーが画面のエディターで同じプロジェクトを開いているなら、バッチモードは起動できない（同じプロジェクトを 2 つの Unity で開けない）。そのまま画面のエディターを使う。
- 画面のエディターが後ろにあると、再生は約 10 fps に絞られる。シナリオと `AgentInput` の間は、キットが再生中だけ `Application.runInBackground` を入れて絞らせない（設定には残らない）。シナリオの外で時間を測るときは、この絞りに気をつける。
- シナリオの中でシーンを読み込んでもよい（ScenarioRunner は走っている間は消えない）。
- バッチモードのログは `Logs/AgentKit-Editor.log`。

パスは Unity プロジェクトのあるリポジトリの根から。Unity プロジェクトがサブフォルダにあっても、スクリプトが自分で探す（見つからなければ `UNITY_PROJECT=<パス>` を付ける）。

## まず知っておくこと: 再生とリロードは高い

- コードを変えると、コンパイルのあとにドメインリロードが走る。ブリッジの `play` は再生のときのリロードを省く（その再生だけ。下の「static」）。
- Unity は、リロードのたびに文字表示のフォント（DontSave の FontAsset・Material・Atlas）を溜める（Unity の不具合）。開いたまま何百回もリロードすると、1 回が 1 分を超える。`run.sh` は直前のリロードが 20 秒を超えると警告を出す。そのときは、自分で起動したバッチモードのエディター（`bash $B status` の `batchmode: True`）なら `bash $E stop` と `bash $E start` で自分で再起動する。画面のエディター（ユーザーのもの）ならユーザーに再起動を勧める（溜まり具合は `bash $B memory FontAsset`）。
- だから一番効くのは**リロードと再生の回数を減らすこと**。
  - 「少し直す → 流す」を細かく繰り返さない。ひと続きの変更を終えてから、まとめて 1 回流す。
  - 同じシーンで流すシナリオは、1 回の `run.sh` に並べる（`run.sh <シーン> a b c`）。
  - 同じシナリオを、変更を挟まずに流し直さない（落ちたときの再現の確認だけは別）。

## 確かめ方を安い順に選ぶ

変更ごとに、上の段で足りるかを先に考え、足りないときだけ次の段へ進む。

1. **コンパイル**（数秒。Unity を使わない）
   ```bash
   python .claude/skills/unity-test/compile.py     # Unity が作った .csproj（Assembly-CSharp・asmdef ごと）を全部ビルドする
   ```
   エラーが 0 でなければ直してから先へ進む。新しいファイルは、Unity が一度取り込むまで .csproj に入っていない。そのときは「まだ知らない」と名前が出るので、`bash $B refresh` してからもう一度（バッチモードでは .csproj が作り直されず、名前が出たままのことがある。そのときは Unity のコンパイル結果 `bash $B status` の `compileFailed` を見る）。dotnet が無ければ `bash $B refresh` のあと `bash $B status` の `compileFailed` と `bash $B logs` を見る。

   **ロジックだけを Unity なしで流す**（数秒）: ターン制・ルール・自動生成のように、Unity の型を使わずに書けるロジックは、`"noEngineReferences": true` の asmdef（例 `Assets/Scripts/Core/`）に分けておくと、エディターを使わずに動かして確かめられる。
   - 確かめる側は、Assets の外（例 `Tools/CoreTests/`）に置いたコンソールのプロジェクト。`<Compile Include="../../Assets/Scripts/Core/**/*.cs" />` でソースをそのまま取り込み、`<LangVersion>9.0</LangVersion>`（Unity と同じ）にする。テストの枠組みのパッケージは使わず、`Main` で確認を数えて失敗があれば終了コード 1 にすると、ネットワークなしで動く。
   - `dotnet run -c Release --project Tools/CoreTests` で流す。乱数は種から決まるもの（自前の擬似乱数。`UnityEngine.Random` も `System.Random` も使わない）にすると、同じ種の局面のハッシュを .NET と Unity で突き合わせられる（シナリオに .NET で出した値を書く）。
   - 自動で遊ぶ手の選び方（ボット）を同じところに置くと、何百回も遊ばせて勝率・倒れた階を数で見られる（バランスの調整）。
   - 物理（Rigidbody・WheelCollider）の走りを流し直して確かめるときは、入力をフレームごとでなく物理の 1 歩（FixedUpdate）ごとに記録して、同じ 1 歩ごとに流す。PhysX は同じ入力・同じ置き方なら同じ結果になり、`Time.timeScale` を変えても変わらない（1 歩の大きさは fixedDeltaTime のまま）。フレームごとの入力（AgentInput のキー）は、フレームの長さで 1 歩あたりの入力が変わるので、毎回少しずれる。
   - float を使うロジックは、Unity（Mono）と .NET で途中の精度が違うことがある（Mono は float の掛け算・足し算の途中を double のまま持つことがある。ECMA が許している）。`Math.Round(報酬 * 0.7f)` が片方で 4、もう片方で 3 になる、のように境目でずれ、長く流すと結果が変わる。途中の結果を `(float)(a * b)` と明示して丸める（.NET の値は変わらない）。どこでずれるかは、波・ターンごとの局面のハッシュを両方で出して突き合わせ、ずれた刻みの中身（float はビットのまま）を比べる。局面のハッシュの計算（`(long)(x * 1000)`）も丸めないと、ハッシュだけがずれる。

2. **読む**（再生しない）
   調整値・データ・Prefab の構造の変更は、コードと Prefab / アセット（YAML）を読む、`bash $B where <名前>` で位置と外形を見る、`bash $B get <scene|Prefab>` / `asset-get` で中身を見る、で足りることが多い。

3. **見る**（再生しない）
   形・置き方・見た目の変更は、シナリオより先にスクショで確かめる（一時的なカメラで描く。シーンは変えない）。
   ```bash
   bash $B open Assets/Scenes/Tests/<シーン>.unity          # 必要なら
   bash $B where <名前>                                     # 位置と外形（カメラの向け先を決める）
   bash $B shot <png> x y z  tx ty tz [fov] [w] [h]         # (x,y,z) から (tx,ty,tz) を見る
   bash $B shot-prefab Assets/.../X.prefab <png> [yaw] [pitch]   # Prefab だけ。yaw 0 は -Z 側から
   ```
   何方向かから撮る（yaw を 35 / 145 / 215 / 325 などに変える）。png は Read で見る。png は一時フォルダ（スクラッチパッド）に置く。再生すると付く見た目（実行時のマテリアル・後処理）を確かめたいときだけ、再生して `screenshot` を使う。ビルドで見た目が変わらないかは、Development ビルドを `Game.exe -autoshot <png の絶対パス> [-autodelay 秒]` で起動して撮る（書いたら終わる。撮る前の状態は `DevAutoShot.BeforeShot` でゲームが作る）。終了コードは起動から撮るまでに出た例外・エラーの数（`-logFile` のログに `[DevAutoShot] errors N` と最初の 1 つ）。ビルドに成功しても、コードで探したシェーダー（`Shader.Find`）がビルドで外れて起動すると落ちることがあるので、ビルドしたら 1 回撮る。
   動いているもの（走る車・群れ）を時刻を決めて何枚か撮るときは、シナリオの中で時刻まで待ってから `yield return Shot("名前")` と撮る（`Temp/AgentKit/shots/名前.png`、ログに `[Scenario] shot <パス>`。バッチモードでも撮れる。ゲームの時刻で待つので、`Time.timeScale` を上げても同じ場面が撮れる）。
   重さを確かめるときは、シナリオで `yield return AgentPerf.Measure(3f, r => res = r)` と測り、`res.AvgMs`・`res.GcAvgBytes` を Check する（バッチモードは描画しないので、描画込みの時間は画面のエディターで）。

4. **動かす**（再生する）
   動き・判定は、その変更を確かめるシナリオだけを流す（下の「シナリオを選ぶ」）。

5. **広く流す**
   `all` や複数のシーンは、変更の範囲が広いとき（共通の処理・ネットワークの土台など）、または絞って流したものが落ちて原因を広く探すときだけ。

## シナリオを選ぶ

### 変更から候補を出す

```bash
bash $R --changed          # 作業中の変更（HEAD との差）
bash $R --changed HEAD~1   # 直前のコミット
```

変更した C# のクラス名や Prefab・アセットの名前を、本体（と、そこから呼ぶメソッド）で使っているシナリオを、既定の一覧に持つシーンと一緒に挙げる（流さない）。名前の一致だけで選ぶので、ここから**変更を確かめられるものだけ**を選ぶ。広く使われる型が当たっているだけのシナリオは、たいてい外してよい。何も出なければ、コンパイル・読む・スクショで足りるか、小さいシナリオを作るかを考える。

### 一覧はソースから引く

```bash
grep -rn '\[Scenario("' Assets --include=*.cs                         # 名前と説明（説明の末尾に流すシーン）
grep -A1 'sceneScenarios.Array.data' Assets/Scenes/Tests/<シーン>.unity | grep value   # シーンの既定（all で流れるもの）
```

再生中なら `bash $B hook Scenarios` でも一覧が出る。

### 束になっているシナリオ

いくつもの対象を順に確かめるシナリオは、1 つだけを変えたときに束ごと流すと、関係の無い確認を待つことになる。

- **セクションで分けてある束は、`名前:キー` でその対象だけを流せる**（`run.sh door-puzzles:red`）。キーはセクション名の一部でよい。合わないと、セクションの一覧つきで FAIL になる。
- 分けていない束を 1 つの対象だけで何度も流すことになったら、その束を `Section` で分ける。対象ごとの部分を `if (Section("red")) { … }` で囲む。セクションの中でそこでしか使わない変数を宣言し、前のセクションの結果に頼らない。
- 束を丸ごと流すのは、変更をひと通り終えたあとの 1 回にする。

### 合うシナリオが無いとき

その変更だけを確かめるシナリオを作る（`all` や大きいシナリオで代わりにしない）。

```csharp
using System.Collections;
using UnityAgentKit;
using UnityEngine;

public class DoorScenarios : ScenarioSuite
{
    [Scenario("door-open", "ボタンを押すと扉が開く（T02）")]
    IEnumerator DoorOpen()
    {
        var door = GameObject.Find("Door");
        float y = door.transform.position.y;
        Object.FindFirstObjectByType<DoorButton>().Press();
        yield return Expect(() => door.transform.position.y > y + 2f, 3f, "ボタンを押すと扉が 2 m 以上上がる");
    }
}
```

- 1 つのシナリオで確かめるのは、1 つの対象・1 つの機能だけ。既存の束に足さない。
- 説明の末尾に流すシーンを `（T02）` のように書く。
- 決まった状態から始め、前のシナリオが残した状態に頼らない。後片付けは `Cleanup()` か `ScenarioRunner.AfterEachScenario`。シナリオは同じ再生の中で続けて流れるので、ゲームに「最初からやり直す」（シーンを読み直さないもの）を作って、シナリオの頭で呼ぶとよい。
- 操作は、ゲームのメソッドを呼ぶより、入力を流し込むほうが本物に近い（Input System のとき）: `AgentInput.Down(Key.D)` / `Up` / `yield return AgentInput.Hold(Key.Space, 0.3f)` / `Tap(Key.E)` / `Stick(v)` / `Press(GamepadButton.South)`。マウスは `yield return AgentInput.Click(画面の座標)` / `ClickWorld(ワールドの点)`（Camera.main で写す。右は `MouseButton.Right`）/ `MouseMove`・`MouseDown`・`MouseUp`。UI のボタンもこのマウスで押せるが、文字で押すなら `BuiltinHooks.UIClick`。シナリオのあとは ScenarioRunner が全部離す。バッチモードではフレームがとても速いので、長さが効く操作（ジャンプの高さなど）はフレーム数でなく `Hold(キー, 秒)` で書く。
- 決め打ちの `WaitForSeconds` より、`WaitUntil(条件, タイムアウト)` / `Expect(…)` で待つ。`Check` の文には数値を入れる（落ちたときに読める）。
- テスト用のコード（シナリオ・フック）は、テスト用の asmdef か `#if UNITY_EDITOR || DEVELOPMENT_BUILD` に入れ、製品に入れない。
- シーンの既定（`sceneScenarios`）には、ユーザーに頼まれない限り入れない（名前を指定すれば流れる）。

## 実行

```bash
bash $R T02 door-open door-close
bash $R T04                      # シナリオを省くと all（そのシーンの既定）
bash $R door-puzzles:red         # シーンを省くと、シナリオを既定の一覧に持つシーンを選ぶ
bash $R --reload T02 door-open   # 再生のときにドメインリロードをする（static の持ち越しを疑うとき）
```

- シーンは `testScenesDir`（`ProjectSettings/AgentKitSettings.json`、既定 `Assets/Scenes/Tests`）のファイル名の頭でよい。シーンを省けるのは、シナリオがどれかのシーンの既定の一覧に入っているときだけ。
- 再生中なら止め、`refresh` で変更を取り込み、コンパイルを待ち、シーンをディスクから読み直してから再生し、シナリオを流して結果を出し、再生を止めるところまでスクリプトがやる。
- 再生のあとシーンが未保存（dirty）のまま残っていたら、警告を出して捨てる（中身は `Temp/EditorBridge/backup`）。テストの再生でシーンを保存することはない。
- Bash の `timeout` は 600000 にし、長くなりそうなら `run_in_background` で流す。
- 終了コード: 0 = すべて PASS、1 = FAIL あり（失敗した確認を 1 行ずつ表示）、2 = 実行できなかった（応答なし・コンパイルエラー・名前違いなど）。

### static（再生のときにリロードしないため）

- ブリッジの `play` はリロードを省くので、static の値は前の再生から残る。**static を足したら、同じクラスで再生のはじめに戻す**:
  ```csharp
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
  static void ResetPlayStatics() { Instance = null; s_Cache.Clear(); SomethingChanged = null; }
  ```
  対象は、消えたオブジェクトの参照（`Instance` など）、イベント、前の再生の状態。中身を作り直すだけのキャッシュは残してよい。
- 2 回目以降だけ落ちるときは `--reload` で流して比べる。リロードありで通るなら、リセットが足りない。
- ユーザーがエディターで手で再生するときの設定は変えない（再生が終わったら戻す）。

## 決まりの確認（lint）

```bash
python .claude/skills/unity-test/lint.py
```

再生のはじめに戻していない static と、変更したエディターのコードでアセットを組み立てている所を挙げる。コードを変えたら、シナリオを流す前に 1 回流す（数秒）。わざと残す static は `.claude/agentkit-lint-keep.txt` に `ファイル名.cs: 名前, 名前  # 理由` で書く（`skipDirs: /Vendor/` で見ないフォルダも足せる）。

## FAIL のとき

- 落ちたシナリオだけを流し直し、毎回落ちるのか、たまにだけ落ちるのかを確かめる。流し直すのは 2 回までにする。
- 毎回落ちるなら原因を直す。たまにだけ落ちて今回の変更と関係ないなら、直さずに報告する。
- 詳しいログ: `bash $B logs`（`keep` で消さずに読む）、または Editor.log。

## 報告

どの方法（読んだ・撮った・流した）で何を確かめたかを書く。シナリオを流したなら、何を何件流して何件 PASS したかを書く。たまにだけ落ちたものも隠さずに書く。

## ブリッジを直接使う

`bash $B <コマンド> [引数...]`。返事の先頭 5 行は見出し（id・コマンド・時刻・`playing/compiling/compileFailed`・`---`）。1 回の往復に 1 秒近くかかる。続けて多く送るときは、1 行に 1 コマンドを書いて `bash $B batch <ファイル>`（`-` なら標準入力）で 1 回で送る（ERROR の行で止まる。`play` `stop` `refresh` `reimport` `menu` は入れられない）。全コマンドは `bash $B help`。

- 再生しなくてよい: `status` / `refresh` / `reimport <asset>` / `open <シーン>` / `reload <シーン>` / `save` / `discard` / `where <名前>` / `shot …` / `shot-prefab …` / `logs [keep]` / `clear-logs` / `menu "<許したメニュー>"` / `memory [unload | <型名>]`
- シーン・Prefab・データアセットの編集: unity-edit-assets スキル。
- 再生中だけ: `screenshot <png>`、`hook <名前> [引数...]`。組み込みのフック: `Run` `Scenario`（run.sh が使う）、`Scenarios`、`Tree [ルート] [深さ]`、`Find <名前の一部>`、`Bounds <パス>`、`Overview x y z tx ty tz | off`、`UIClick <ボタンの文字>`（文字がぴったり合うボタンを先に、部分一致は 1 つに決まるときだけ押す）、`TimeScale [値]`。プロジェクトのフックは `[BridgeHooks]` を付けたクラスの `public static string 名前(string[] args)`。
- タイミングが大事な確認は、フックを順に呼ぶのではなくシナリオに書く。
- 返事の末尾に `notes:` があれば読む（ディスクから読み直した、ビルド一覧に足した、未保存の変更を捨ててバックアップした、メニューを止めた、など）。

### 終了コードと、止まったとき

| コード | 意味 | すること |
|---|---|---|
| 0 | 返事あり | 返事を読む（`ERROR:` で始まれば失敗） |
| 3 | `BLOCKED:` Unity がダイアログで止まっている（Windows だけ分かる） | 下の「ダイアログで止まったら」に従う |
| 4 | Unity が無い、または 1 分以上「応答なし」 | ユーザーに状況を伝える。応答なしが続くなら再起動を勧める |
| 5 | 時間切れ（`BRIDGE_TIMEOUT` 秒、既定 300） | 表示されたウィンドウの一覧を添えてユーザーに伝える（Windows 以外では、ダイアログで止まっていてもここになる） |

コンパイル・リロード中の進捗表示（「Hold on」「Running managed callbacks」）は `busy:` として待ち続ける。

### ダイアログで止まったら

返事を待つ間に出たダイアログのうち、自動で押してよいと決めてあるもの（キットの `dialogs.json` と `ProjectSettings/AgentKitDialogs.json`）は、bridge.sh が押して待ち続ける（出力に `AUTO-PRESSED:`）。それ以外は `BLOCKED:` で止まり、タイトル・ボタン・本文（`text:`）を返す。

1. 本文を読み、押すと何が起きるかを判断する。
2. **押しても何も失わない**（知らせるだけの OK、閉じるだけ、取り込み・変換を進める）なら、自分で押して同じコマンドをやり直す:
   ```bash
   bash $B dialog-press "<ボタン>" "<タイトル>"
   ```
3. **作業や変更が消えうる選択**（保存しない・破棄・削除・元に戻す・上書き）、**どれを選ぶべきか判断がつかない**、**プロジェクトの設定を大きく変える**（API の更新・パッケージの変更・Safe Mode）ものは、内容をそのままユーザーに伝えて決めてもらう。了解を得たら `--confirmed` を付けて押す（付けないと、消えうるボタンは押さない）。
4. 同じダイアログが繰り返し出るなら（毎回押しても困らないと分かったら）、`ProjectSettings/AgentKitDialogs.json` に決まりを足す（`title`・`button`・`why`）。どのプロジェクトでも同じなら、キットの `dialogs.json` に足す候補として記録に書く。

- 今出ているダイアログを見るだけなら `bash $B dialog`（エディターが止まっていても使える）。
- キー入力やマウスでは押さない（`dialog-press` はダイアログにだけ届く）。
- 押したものは `Temp/EditorBridge/dialogs.log` に残る（自動・agent・user-confirmed）。キットを育てるゲームなら、自分で押したものも「介入と困りごと」に書く（ユーザーを呼ばずに済んだ数も成果）。

### ダイアログを出さないための決まり

- .unity / .prefab を、テキストとして直接書き換えない（hook で止まる）。編集は unity-edit-assets スキルのコマンドで行う。
- ディスク上で変わったシーンは、エディターが自分で読み直す（未保存の変更があればバックアップしてから）。
- `open` / `play <別のシーン>` / `EditorGuards.ConfirmLeaveScenes` を使うメニューは、未保存のシーンがあると止まって理由を返す。残すなら `save`、捨てるなら `discard`。どちらにするか分からないときは、ユーザーに聞く。
- `play` は、開いているシーンをビルド一覧に足してから再生する（Netcode などの「ビルド一覧に足すか」ダイアログを出さないため。設定の `addPlayedSceneToBuild`）。
