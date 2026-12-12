---
title: Unity をバッチモードで起動して、ブリッジで作る・確かめる
game: game-a
kind: tool             # skill | tool | package | hook | doc
targets:               # 変えた・足したファイル
  - claude/skills/unity-test/editor.sh
  - Packages/com.unityagentkit.bridge/Editor/EditorBridge.cs
  - claude/skills/unity-test/SKILL.md
  - .claude/skills/install-into-project/SKILL.md
  - Packages/com.unityagentkit.bridge/Editor/EditorBridge.Shots.cs
  - docs/commands.md
  - README.md
status: distilled          # trial | adopted | distilled | released | retired
created: 2026-12-12
---

# Unity をバッチモードで起動して、ブリッジで作る・確かめる

## なぜ追加したか

ユーザーから「次はバッチモードで進めてみて」と頼まれた（Unity の `-batchmode`）。キットはこれまで「ユーザーが開いている画面のエディター」が前提で、エディターが無いとき・止まったとき・リロードが遅くなって再起動が要るときは、ユーザーを呼ぶしかなかった。

- エディターの起動・再起動はユーザーの役目にしていて、介入になっていた（導入のときはエージェントが `Unity.exe -projectPath` で開けたが、手順は手で打っていた）。
- `-batchmode -quit` で 1 回ずつ流す方式は、起動に数十秒かかり、開いているエディターとも両立しないので、キットの「開いているエディターをブリッジで操作する」作りに合わない。
- `-quit` を付けないバッチモードのエディターは開いたまま動き続けるので、ブリッジがそのまま使えるかもしれない。

## 何を追加・変えたか

- `claude/skills/unity-test/editor.sh start [--gui] | stop | status`: エージェントがエディターを起動・停止する。既定はバッチモード（`-quit` なし。画面なしで動き続ける）。版はプロジェクトに合わせ、場所は `UNITY_EDITOR` → Unity Hub の置き場 → 既定の置き場から探す。ブリッジがつながるまで待つ。
- ブリッジに `quit`（未保存のシーンがあれば止める）、`status` に `batchmode: True/False`。
- 再生中の `screenshot`: バッチモードでは Game ビューが無く `ScreenCapture` が何も書かないので、有効なカメラを深さの順に直に描く。画面に重ねる UI（Overlay）は撮る間だけカメラの UI にして一緒に描く。
- unity-test の SKILL.md: エディターが無ければ自分で起動する。リロードが遅くなったら、自分で起動したバッチモードのエディターなら自分で再起動する。

## 運用した結果

| 日付 | ゲーム | 起きたこと | 評価 |
|---|---|---|---|
| 2026-12-12 | game-a | ゲームの MVP（データアセット・HUD・シナリオ 6 本）を、最初から最後までバッチモードのエディターだけで作った。ユーザーの介入 0。コンパイル・アセット作成（100 コマンド 50 秒）・シーン作成・シナリオ（91 確認、約 15 秒）・再生中のスクショ（直したあと、HUD 付き）・エディターの再起動（ビルド設定を書き換えるため。14 秒）がすべてエージェントだけで回った | 効いた |
| 2026-12-12 | game-a | Unity 6000.2・URP・Windows。バッチモード（`-quit` なし）で起動 → ブリッジは 11 秒でつながり、キットを変えずに status・open・add・shot（描画される）・run.sh（再生してシナリオ PASS、約 15 秒）・refresh（C# の再コンパイル）がすべて動いた。`editor.sh` で stop 2 秒、start 12 秒、二重起動しない | 効いた |
| 2026-12-12 | game-a | 完成版（部品の追加・盤面 20 面の追加・タイトルと面選択・効果音）もバッチモードだけで作った。介入 0。ビルドは、プロジェクトのメニュー（`menu "Tools/…/Build"`）で開いているバッチモードのエディターから作れた（初回 66 秒、2 回目 9 秒）。ビルド設定を直すときはエディターを止めて書き、また起動した（14 秒） | 効いた |

## 問題と対策

- 起動したばかりのバッチモードのエディターはシーンを開いていない（`scene:` が空）。`run.sh` は自分で開くので困らない。編集の前は `open` が要る、とスキルに書いた。
- ログに `[Licensing::…] Error` が出るが、動きには関係なかった。`editor.sh` は起動に失敗したときだけ、これを除いたエラーを見せる。
- 再生中の `screenshot` がバッチモードで何も書かなかった（返事は「requested」なのにファイルが無い）。Game ビューが無いため。カメラを直に描くようにして直した。
- Python から `subprocess.run(['bash', 'bridge.sh', …])` で呼ぶと、Windows では WSL の bash が起動し、出力なしで終わった（100 コマンドが 9 秒で「成功」し、アセットは 1 つもできていなかった）。Git の bash をフルパスで渡して直した。スキルに注意を書いた。
- 1 コマンドに約 0.5 秒かかる（ブリッジはファイルを見に行く間隔で待つ）。データを 100 個まとめて作ると 50 秒。今は困らないが、数百を超えるなら、まとめて送るコマンドがあるとよい。
- 開いているエディターがビルド設定をメモリに持っていて、止めたときに書き戻す。止める前にファイルを直すと消える・重なる（Main が 2 つ入った）。止めてから直す。unity-test の SKILL.md に書いた。
- ビルドを起動して見た目を確かめるのに、ゲーム側に「起動引数で面を読み、撮って終わる」仕組み（Development ビルドだけ）を作った。2 本目のゲームでも要ったので、キットの `DevAutoShot`（`-autoshot`）にした（20261212-game-b-dev-autoshot.md）。面を選ぶところは `BeforeShot` でゲームが足す。
- まだ確かめていないこと: 長く使ったときのリロードの遅さ（フォントが溜まる問題がバッチモードでも出るか）、Windows 以外、画面のエディターをユーザーが開いているときの振る舞い（起動に失敗するはず）。

## 汎用化（蒸留）

- 汎用の部分: `editor.sh`（版は ProjectVersion.txt、場所は環境変数・Unity Hub の置き場から探す）、ブリッジの `quit` と `status` の `batchmode`、バッチモードの `screenshot`、スキル・README・commands.md の説明。すべてそのまま使える。
- ゲーム固有で外した部分: なし（ゲームの見た目確認用のフックやシナリオは、ゲームのプロジェクトに置いた）。
- 確かめたゲーム: game-a（Unity 6000.2・URP・Windows）。
- develop へのマージ: distill/batchmode-editor の PR。
