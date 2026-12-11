---
title: Unity のダイアログを内容に応じて押す
game: game-a
kind: tool             # skill | tool | package | hook | doc
targets:               # 変えた・足したファイル
  - claude/skills/unity-test/unity-windows.ps1
  - claude/skills/unity-test/bridge.sh
  - claude/skills/unity-test/dialogs.py
  - claude/skills/unity-test/dialogs.json
  - claude/skills/unity-test/SKILL.md
status: distilled         # trial | adopted | distilled | released | retired
created: 2026-12-12
---

# Unity のダイアログを内容に応じて押す

## なぜ追加したか

game-a の導入で、作ったばかりの URP テンプレートのプロジェクトに、テスト用シーンを作った直後「URP Material upgrade」（ボタンは OK だけ）が出て、ブリッジが止まった。0.1.0 の決まり（「ダイアログは押さず、タイトルとボタンを伝えてユーザーに押してもらう」）どおりに止まり、ユーザーが押すまで作業が進まなかった。

- エージェントだけで進める場面では、こうした「押しても何も失わない」ダイアログで毎回ユーザーを呼ぶのが、いちばん多い介入になりそう。
- ユーザーから「ダイアログを検出して内容に合わせて押す機能が欲しい」と頼まれた。
- 0.1.0 で押さないことにしたのは、保存・破棄のように押し間違えると作業が消えるダイアログがあるため。その心配は、押してよいものとそうでないものを分ければ残せる。
- 今の検出はタイトルとボタンだけで、本文が分からないので、エージェントが内容で判断できない。

## 何を追加・変えたか

- `unity-windows.ps1`: ダイアログの本文も返す（`| text: …`）。`-Press <ボタン> [-Title <タイトル>]` で、そのボタンを押す（BM_CLICK。キー入力やマウスは使わない）。
- `bridge.sh dialog`（今出ているダイアログの一覧。エディターが止まっていても使える）、`bridge.sh dialog-press <ボタン> [タイトル]`（エージェントが内容を読んで押す）。
- 自動で押す決まり: キットの既定 `claude/skills/unity-test/dialogs.json` と、プロジェクトの `ProjectSettings/AgentKitDialogs.json`。コマンドの返事を待っている間にダイアログが出て、決まりに合えば押して待ち続ける（1 回のコマンドで 5 回まで）。
- 押すと作業が消えうるボタン（Don't Save・Discard・Delete・Revert・Replace など）は、自動の決まりでは押さない。手で押すときも `--confirmed`（ユーザーの了解を得た）が要る。
- 押したものはすべて `Temp/EditorBridge/dialogs.log` に残す（自動・エージェント・ユーザーの了解つき）。

## 運用した結果

| 日付 | ゲーム | 起きたこと | 評価 |
|---|---|---|---|
| 2026-12-12 | game-a | 確かめ用のメニューで DisplayDialog を出して試した。決まりに無い → `BLOCKED:` で本文つきで止まる → `dialog-press OK` で押せた（Unity 側で OK が返った）。プロジェクトの決まりに書く → `AUTO-PRESSED:` で押してコマンドが最後まで通った。Discard（破壊的）は決まりに書いても自動で押さず、`dialog-press Discard` も `--confirmed` 無しでは拒否。ログに残った | 効いた（実際の「URP Material upgrade」で自動で押すのはまだ試していない） |

## 問題と対策

- Unity の DisplayDialog の本文は `Edit` のコントロールにあり、ほかのプロセスからは GetWindowText で取れなかった → WM_GETTEXT（SendMessageTimeout、200ms）で取る。
- PowerShell 5.1 の出力が ANSI（cp932）で、bash・python に渡すと日本語の本文がログで化けた（タイトルの照合も日本語なら外れる）→ スクリプトの先頭で出力を UTF-8 にした。BOM 無しの UTF-8 の .ps1 は PowerShell 5.1 が ANSI として読み、日本語の文字列で構文エラーになった → .ps1 を BOM 付きにした。
- ボタンは BM_CLICK ではなく、ダイアログに WM_COMMAND（BN_CLICKED）を送って押す（前面にしなくても押せる）。
- 破壊的なボタンの判定は名前の正規表現（英語と日本語）。Unity のほかの言語の表示や、名前で分からないもの（「Yes」で破棄など）は見落とす。本文で判断するのはエージェントの役目にし、自動の決まりは「タイトルとボタンを両方指定」に限った。

## 汎用化（蒸留）

- 汎用の部分: すべて（ダイアログの本文の取得、`dialog` / `dialog-press`、自動で押す決まり、破壊的なボタンの拒否、ログ）。キットの既定の決まりは、Unity の URP で出る「URP Material upgrade」の OK だけ。
- ゲーム固有で外した部分: なし（確かめに使ったメニューとプロジェクトの決まりは、確かめたあと消した）。
- 確かめたゲーム: game-a（Windows、Unity 6000.2）。
- develop へのマージ: distill/dialog-press の PR。
