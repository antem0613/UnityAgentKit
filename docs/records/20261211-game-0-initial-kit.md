---
title: ゲーム開発のデバッグ環境からキット 0.1.0 を抜き出す
game: game-0
kind: package
targets:
  - Packages/com.unityagentkit.bridge/
  - claude/skills/unity-test/
  - claude/skills/unity-edit-assets/
  - claude/hooks/guard-unity-yaml.js
  - install.py
status: released
created: 2026-12-11
---

# ゲーム開発のデバッグ環境からキット 0.1.0 を抜き出す

運用を始める前に入っていたものの記録（あとから書いたもの）。細かい設計の理由は [../development.md](../development.md#構成の考え方)。

## なぜ追加したか

最初のゲーム（game-0）の開発で、エージェントが変更を確かめるたびに次のことが起きていた。

- 確かめたいことに関係の無いテストまで流して、待ちが長い。
- 「シーンを保存しますか」「ディスク上で変わりました」などのダイアログで止まり、ユーザーが押しに行く必要があった。
- コードで Prefab やシーンを組み立てる「ビルダー」が増え、作ったものがアセットに残らなかった。
- .unity / .prefab の YAML を直接書き換えて参照を壊した。
- 再生のたびのドメインリロードが遅い（長く開くほど遅くなる）。

## 何を追加・変えたか

- EditorBridge（ファイルでコマンドを受け取る。ダイアログを出さず止めて理由を返す。再生でドメインリロードを省く）。
- ScenarioRunner（`[Scenario]` で登録、名前・セクションで絞る）。
- unity-test スキル（確かめ方を安い順に選ぶ）、unity-edit-assets スキル（アセットをコマンドで作る）、YAML 直接編集を止める hook。
- install.py、tools/check_compile.py。

## 運用した結果

| 日付 | ゲーム | 起きたこと | 評価 |
|---|---|---|---|
| 〜2026-12 | game-0 | 抜き出す前の形で使ってきた。ダイアログ待ちと不要なテストが減った | 効いた |

## 問題と対策

- Unity がリロードのたびにフォントのアセットを溜め、リロードが遅くなる（Unity の不具合）。対策は Unity の再起動だけ。`run.sh` が 20 秒を超えたら警告する。
- ダイアログの検出は Windows だけ。

## 汎用化（蒸留）

- 汎用の部分: 上の「何を追加・変えたか」すべて。
- ゲーム固有で外した部分: そのゲームのフック・シナリオ・メニュー・lint で残す static。
- 確かめたゲーム: game-0（1 本だけで確認）。
- develop へのマージ: 最初のコミット（24b74f5）。
