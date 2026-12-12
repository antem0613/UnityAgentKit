# 変更履歴

## 未リリース

- シナリオから画面を撮る `Shot("名前")`（ScenarioSuite）。中身は Runtime の AgentShot（バッチモードの `screenshot` と同じくカメラを直に描く）。
- AgentPerf（シナリオの `AgentPerf.Measure`、フック `PerfStart` / `PerfStop`）: フレーム時間と GC を測る。
- DevAutoShot: `-autoshot` で起動したとき、撮るまでに出た例外・エラーを数えて終了コードにする。窓が後ろにあっても止まらない。
- AgentInput: フレームが数秒止まってフォーカスが外れ、仮の入力機器が無効になったら、送る前に戻す（キーが効かなくなっていた）。
- AgentInput に仮のマウス: `Click(画面の座標)`・`ClickWorld(ワールドの点)`・`MouseMove`/`MouseDown`/`MouseUp`。フック `MouseClick`・`MouseClickWorld`。
- `compile.py`: 古い .csproj の写しを参照するほかの .csproj も写しに替える（Assembly-CSharp-Editor が古い Assembly-CSharp を引いて CS2001 が出ていた）。
- `tile-set`・`tile-rows` のあと、当たり判定（TilemapCollider2D・CompositeCollider2D）の形を作り直す。バッチモードでは古い形のまま保存されていた。
- unity-test に `compile.py`: ゲームの C# を Unity なしでコンパイルする（まだ取り込まれていない・もう無いファイルも名前で出す）。キットからは `tools/check_compile.py <プロジェクト> --game`。
- ScenarioRunner: シナリオがシーンを読み込んでも、走っている間は消えない（DONE が出ずに時間切れまで待っていた）。
- 画面のエディターが後ろにあるとき、シナリオと入力の間は再生を絞らせない（約 10 fps になっていた）。
- `quit`: 画面のエディターが後ろにあっても閉じる。
- `asset-new`: クラスと同じ名前のファイルに無い ScriptableObject は作らない（作ると m_Script が空になる）。
- `add` で同じ名前のものが並んだとき・パスが同じ名前の複数に合ったときに `notes:` で知らせる。`batch` では知らせをその行の下に書く。
- lint: `operator ==` の定義を static のフィールドと取り違えない。
- 作る .gitignore: `.csproj` / `.sln` は根のものだけ外し、`bin/` `obj/` を外す。
- unity-test: Unity の型を使わないロジックを、asmdef に分けて `dotnet run` で確かめる段。
- ブリッジの `batch`（`bridge.sh batch <ファイル|->`）: 多くのコマンドを 1 回で送る（1 つずつの約 10 倍速い）。
- `UIClick`: 文字がぴったり合うボタンを先に選び、部分一致が複数なら押さずに候補を返す。押せないボタンは押さない。
- ビルドのあと、プロジェクトの設定をディスクに書き戻す（ビルド中に Input System が足した preloadedAssets が、開いたままのエディターでディスクに残らないように）。
- 入力を流し込む `AgentInput`（Input System があるとき）: 仮のキーボード・ゲームパッドで押す・離す・押し続ける。フック `KeyDown` / `KeyUp` / `KeysRelease`。バッチモードのエディターでも Game ビューのフォーカスなしで届く。シナリオのあとは ScenarioRunner が全部離す。
- `asset-new`: `shader:<シェーダー名>` でマテリアルを作る。複製の元に `Packages/` のアセットも使える。
- Tilemap のコマンド: `tile-set`（1 マス・矩形）、`tile-rows`（文字の地図で塗る）、`tile-get`（文字の地図で見る）。
- `asset-set` / `asset-get` の `importer.<プロパティ>`: 取り込みの設定（TextureImporter など）を見る・変えて取り込み直す。
- `set` / `asset-set` で配列に `a, b, c` を渡すと中身ごと入れ替える（`[]` で空に。要素がベクトル・色のときは要素ごとに）。
- バッチモードのエディター: `editor.sh start | stop | status` でエージェントが Unity を起動・停止する（既定は画面なし）。ブリッジに `quit`、`status` に `batchmode`。バッチモードでも再生中の `screenshot` が撮れる（カメラを直に描く）。
- Development ビルドの `-autoshot <png> [-autodelay 秒]`: 起動して画面を書いて終わる（`DevAutoShot.BeforeShot` で撮る前の状態を作る）。
- バッチモードの `screenshot`: 画面に重ねる UI を、2D のスプライトより手前に描く。
- 記録・PR ではゲームの名前を伏せる: 企画書に `public_name`（`kit.py worktree` が `game-xxxx` を入れる）、`kit.py record` はその名前で記録を作る、`check-generic` が公開する場所すべてのゲームの名前（行とファイル名）を止める。
- 導入スキル `.claude/skills/install-into-project`（既存・新規を問わず、調べる→決める→install.py→Unity で確かめる）。install.py に `--game`（ゲームの CLAUDE.md に企画書・worktree・介入の記録の決まり）、`--scaffold`（ゲームとシナリオの asmdef と見本シナリオ）、Unity 用の `.gitignore` / `.gitattributes`（行末は LF）、CLAUDE.md の agentkit の節。
- unity-test: Unity のダイアログを内容に応じて押す。本文も読む（`bridge.sh dialog`）、エージェントが押す（`dialog-press`。作業が消えうるボタンは `--confirmed` が要る）、決まり（`dialogs.json`・`ProjectSettings/AgentKitDialogs.json`）に合うものは自動で押す。押したものは `Temp/EditorBridge/dialogs.log` に残る。
- 蒸留の目安からゲームの本数の条件（2 つ目のゲームで同じ困りごと）を外した。1 本のゲームで効いたものも、汎用に書ければ蒸留してよい。
- 運用の仕組み: docs/operations.md（ブランチ・蒸留・昇格・記録の決まり）、記録（docs/records/）とひな形（docs/templates/）、tools/kit.py、CLAUDE.md。
- 計画（目標・ロードマップ・ゲームの企画書）をリポジトリから外し、手元（game/<slug> と private/）に置くようにした。
- ライセンスを MIT にした（LICENSE、パッケージの LICENSE.md と package.json）。
- 共同開発: CONTRIBUTING.md、PR のひな形、`game/*` の push を止める `.githooks/pre-push`（`kit.py setup`）、develop 専用の蒸留スキル `.claude/skills/distill-game-branch`、`kit.py candidates` / `check-generic`。

## 0.1.0（2026-12-11）

ゲーム開発で使ってきたデバッグ環境から、プロジェクトに依存しない部分を抜き出した最初の版。

- EditorBridge: ファイル経由のコマンド（状態・取り込み・シーンの開閉・再生・スクショ・ログ・メニュー・メモリ）、シーン / Prefab / ScriptableObject の編集、再生しないスクショ（shot / shot-prefab / where）、ディスクで変わったシーンの読み直し、再生時のドメインリロードの省略。
- ScenarioRunner: `[Scenario]` 属性で登録、`名前:キー` のセクション絞り込み、例外をそのシナリオの FAIL にする、`IsReady` / `AfterEachScenario`、プレイヤーの `-agentScenario`。
- 組み込みフック: Run / Scenario / Scenarios / Tree / Find / Bounds / Overview / UIClick / TimeScale。
- EditorGuards（ダイアログを出さない入口）、AgentKitSettings、テスト用シーンをビルドから外すフィルター。
- Claude Code: unity-test / unity-edit-assets スキル、bridge.sh（ダイアログ・応答なしの検出）、run.sh（シーンの自動選択・--changed・--reload）、candidates.py、lint.py、YAML 直接編集を止める hook。
- install.py、tools/check_compile.py。
