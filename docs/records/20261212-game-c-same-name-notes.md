---
title: 同じ名前のオブジェクトを足した・パスが複数に合ったときに知らせる
game: game-c
kind: tool            # skill | tool | package | hook | doc
targets:               # 変えた・足したファイル
  - Packages/com.unityagentkit.bridge/Editor/EditorBridge.Edit.cs
  - Packages/com.unityagentkit.bridge/Editor/EditorBridge.cs
status: distilled          # trial | adopted | distilled | released | retired
created: 2026-12-12
---

# 同じ名前のオブジェクトを足した・パスが複数に合ったときに知らせる

## なぜ追加したか

シーンを作る batch が途中で止まり（参照の書き方の間違い）、直して最初から流し直したら、`add scene empty:<名前>` が 2 回効いて同じ名前のオブジェクトが 2 つになった。続く `component scene <名前> …` は最初のものに入り、同じコンポーネントが 1 つのオブジェクトに 2 つ付いた（片方は設定なし）。どれも成功の返事で、再生して見た目がおかしいことから気づいた（数分の遠回り）。

## 何を追加・変えたか

`add` で同じ階層に同じ名前のものがすでにあれば、`notes:` で知らせる（`Name[1]` で指せる・やり直しなら消す）。パスが同じ名前の複数に合ったのに番号を付けていなければ、最初のものを使ったと知らせる。`batch` では、その行で出た知らせをその行の下に書く。

## 運用した結果

| 日付 | ゲーム | 起きたこと | 評価 |
|---|---|---|---|
| 2026-12-12 | game-c | `add scene empty:Tmp` を 2 回 → 2 回目の行の下に「2 つになった」と出た。`set scene Tmp …` で「最初のものを使った」と出た | 効いた |

## 問題と対策

- なし

## 汎用化（蒸留）

- 汎用の部分: `add` とパスの知らせ、batch の行ごとの知らせ。
- ゲーム固有で外した部分: なし。
- 確かめたゲーム: game-c（Unity 6000.2、URP 3D、バッチモードのエディター）。lint は game-a・game-b でも指摘なしのまま。
- develop へのマージ: distill/edit-notes の PR
