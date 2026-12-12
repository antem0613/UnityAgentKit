---
title: quit: 画面のエディターが後ろにあっても閉じる
game: game-c
kind: tool            # skill | tool | package | hook | doc
targets:               # 変えた・足したファイル
  - Packages/com.unityagentkit.bridge/Editor/EditorBridge.cs
status: distilled          # trial | adopted | distilled | released | retired
created: 2026-12-12
---

# quit: 画面のエディターが後ろにあっても閉じる

## なぜ追加したか

画面のエディターに `editor.sh stop` を送ると「quitting」と返るのに閉じず、120 秒で諦めた。続けた `editor.sh start` は閉じかけのエディターを使い、バッチで流すつもりのシナリオが画面のエディターで走って止まった。エディターが後ろにあると、閉じる処理を任せていた `delayCall` が呼ばれていなかった（ログに閉じる跡が無く、5 分以上残った）。

## 何を追加・変えたか

quit を受けたら印を立て、ブリッジの見回り（後ろにあっても動いている）で `EditorApplication.Exit(0)` を呼ぶ。

## 運用した結果

| 日付 | ゲーム | 起きたこと | 評価 |
|---|---|---|---|
| 2026-12-12 | game-c | 画面のエディターが 3 秒で閉じた（直す前は 5 分以上閉じなかった）。バッチモードでも 2 秒で閉じる | 効いた |

## 問題と対策

- 閉じなかったときに `editor.sh start` が閉じかけのエディターをそのまま使うのは、まだ直していない（今は閉じるので起きない）。

## 汎用化（蒸留）

- 汎用の部分: quit をブリッジの見回りで実行する。
- ゲーム固有で外した部分: なし。
- 確かめたゲーム: game-c（Unity 6000.2、URP 3D。バッチモードと画面のエディターの両方で、同じシナリオ 37 確認）。
- develop へのマージ: distill/gui-editor の PR
