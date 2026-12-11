---
title: Development ビルドを起動して画面を撮る（-autoshot）
game: game-b
kind: package            # skill | tool | package | hook | doc
targets:               # 変えた・足したファイル
  - Packages/com.unityagentkit.bridge/Runtime/DevAutoShot.cs
status: distilled          # trial | adopted | distilled | released | retired
created: 2026-12-12
---

# Development ビルドを起動して画面を撮る（-autoshot）

## なぜ追加したか

ビルドしたゲームの描画がエディターと同じかを確かめるのに、どのゲームでも「起動して数秒後に画面を書いて終わる」仕掛けを書いていた（2 本目）。

## 何を追加・変えたか

`Game.exe -autoshot <png> [-autodelay 秒]`（Development ビルドだけ）。撮る前にゲームの状態を作りたいときは `DevAutoShot.BeforeShot` に足す。

## 運用した結果

| 日付 | ゲーム | 起きたこと | 評価 |
|---|---|---|---|
| 2026-12-12 | game-b | Development ビルドを起動して 1.5 秒後の画面を書き、エディターの撮影と同じ見た目であることを確かめた | 効いた |

## 問題と対策

- なし

## 汎用化（蒸留）

- 汎用の部分: `-autoshot` / `-autodelay` と `BeforeShot`。Development ビルドだけに入る（`#if DEVELOPMENT_BUILD && !UNITY_EDITOR`）。
- ゲーム固有で外した部分: 先のゲームの「面を選んで撮る」引数（`-autolevel`）はキーに入れず、`BeforeShot` でゲームが足す形にした。
- 確かめたゲーム: game-b（Unity 6000.2、URP 2D、Windows の Development ビルド）。
- develop へのマージ: distill/screenshots の PR
