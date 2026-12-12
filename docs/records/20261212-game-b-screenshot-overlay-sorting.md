---
title: バッチモードの撮影で、UI を 2D のスプライトより手前に描く
game: game-b
kind: tool            # skill | tool | package | hook | doc
targets:               # 変えた・足したファイル
  - Packages/com.unityagentkit.bridge/Editor/EditorBridge.Shots.cs
status: distilled          # trial | adopted | distilled | released | retired
created: 2026-12-12
---

# バッチモードの撮影で、UI を 2D のスプライトより手前に描く

## なぜ追加したか

バッチモードの `screenshot` で、結果の表示（UI）の上にキャラクターのスプライトが描かれ、ボタンの文字が隠れて見えた。撮るあいだ画面に重ねる UI をカメラの前に置き直していて、2D ではそれがスプライトと同じ並べ方（Sorting Layer と Order）になり、Order の大きいスプライトが手前に来ていた。ゲームの不具合と見分けにくい。

## 何を追加・変えたか

撮るあいだだけ、重ねる UI をいちばん後ろの Sorting Layer の一番大きい Order にして（UI どうしの前後は保つ）、撮ったあと戻す。

## 運用した結果

| 日付 | ゲーム | 起きたこと | 評価 |
|---|---|---|---|
| 2026-12-12 | game-b | 結果の表示とボタンの文字が、ビルドの画面と同じに手前に描かれた | 効いた |

## 問題と対策

- なし

## 汎用化（蒸留）

- 汎用の部分: 撮影のあいだの Sorting Layer / Order の付け替えと戻し。3D では奥行きで並ぶので見た目は変わらない。
- ゲーム固有で外した部分: なし。
- 確かめたゲーム: game-b（Unity 6000.2、URP 2D、Windows の Development ビルド）。
- develop へのマージ: distill/screenshots の PR
