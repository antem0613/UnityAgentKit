---
title: asset-set / asset-get で取り込みの設定（importer）を変える
game: game-b
kind: tool            # skill | tool | package | hook | doc
targets:               # 変えた・足したファイル
  - Packages/com.unityagentkit.bridge/Editor/EditorBridge.Edit.cs
status: distilled          # trial | adopted | distilled | released | retired
created: 2026-12-12
---

# asset-set / asset-get で取り込みの設定（importer）を変える

## なぜ追加したか

生成した PNG が 2D のプロジェクトでは Sprite（Multiple）で取り込まれ、`#名前` のスプライトが無くてタイルに入れられなかった。取り込みの設定（TextureImporter）を変える手段がブリッジに無く、.meta を直に書くしかなかった。

## 何を追加・変えたか

`asset-set <アセット> importer.<プロパティ> <値>` で取り込みの設定を変えて取り込み直す。`asset-get <アセット> importer` で一覧、`importer.<プロパティ>` で 1 つ。

## 運用した結果

| 日付 | ゲーム | 起きたこと | 評価 |
|---|---|---|---|
| 2026-12-12 | game-b | 3 枚の PNG を `importer.spriteMode 1`（Single）にして、スプライトをタイルに入れられた | 効いた |

## 問題と対策

- なし

## 汎用化（蒸留）

- 汎用の部分: `importer.` の読み書き（どの AssetImporter でも）。
- ゲーム固有で外した部分: なし。
- 確かめたゲーム: game-b（Unity 6000.2、2D テンプレート、バッチモードのエディター）。
- develop へのマージ: distill/edit-commands の PR
