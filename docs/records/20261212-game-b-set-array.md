---
title: set / asset-set で配列をまとめて入れる
game: game-b
kind: tool            # skill | tool | package | hook | doc
targets:               # 変えた・足したファイル
  - Packages/com.unityagentkit.bridge/Editor/EditorBridge.Edit.cs
status: distilled          # trial | adopted | distilled | released | retired
created: 2026-12-12
---

# set / asset-set で配列をまとめて入れる

## なぜ追加したか

ScenarioRunner の `sceneScenarios`（文字列の配列）に 11 個を入れるのに、`.Array.size` と `.Array.data[i]` で 12 回のコマンドがかかった。配列をまるごと渡す書き方が無かった。

## 何を追加・変えたか

`set` / `asset-set` で、配列・リストのプロパティに `a, b, c` を渡すと中身ごと入れ替える（要素が数・文字・参照など 1 つの値のとき）。`[]` で空にする。要素が構造体なら、要素のフィールドを指すよう案内する。

## 運用した結果

| 日付 | ゲーム | 起きたこと | 評価 |
|---|---|---|---|
| 2026-12-12 | game-b | 11 個の名前を 1 回で入れ、`[]` で空に戻せた | 効いた |

## 問題と対策

- 蒸留するとき、要素の値にカンマを含む型（ベクトル・色など）はまとめて渡せないので、要素ごとに入れるよう案内するようにした。

## 汎用化（蒸留）

- 汎用の部分: `set` / `asset-set` の配列の一括設定。
- ゲーム固有で外した部分: なし。
- 確かめたゲーム: game-b（Unity 6000.2、2D テンプレート、バッチモードのエディター）。
- develop へのマージ: distill/edit-commands の PR
