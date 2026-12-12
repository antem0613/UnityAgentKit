---
title: batch: 多くのブリッジのコマンドを 1 回で送る
game: game-a
kind: tool            # skill | tool | package | hook | doc
targets:               # 変えた・足したファイル
  - Packages/com.unityagentkit.bridge/Editor/EditorBridge.cs
  - claude/skills/unity-test/bridge.sh
status: distilled          # trial | adopted | distilled | released | retired
created: 2026-12-12
---

# batch: 多くのブリッジのコマンドを 1 回で送る

## なぜ追加したか

ブリッジはリクエストのファイルを約 0.5 秒ごとに見に行くので、1 コマンドに約 0.5 秒かかる。盤面のデータ・マテリアルなどをまとめて作ると、221 コマンドに 111 秒かかった。

## 何を追加・変えたか

ブリッジの `batch`: 引数の 1 行を 1 コマンドとして順に実行し、ERROR で止まってどこまでできたかを返す。ドメインリロード・再生の切り替え・終了を起こすコマンドは入れられない。`bridge.sh batch <ファイル|->` はファイルの行（`#` と空の行は飛ばす）を送る。

## 運用した結果

| 日付 | ゲーム | 起きたこと | 評価 |
|---|---|---|---|
| 2026-12-12 | game-a | マテリアルを 1 つずつ 20 個作るのに 10.3 秒、batch で 20 個作って 20 個に値を入れる 40 行が 1.6 秒（1 コマンドあたり約 0.5 秒 → 約 0.04 秒） | 効いた |
| 2026-12-12 | game-a | batch の途中の ERROR（存在しないプロパティ）で止まり、何行目か・何行できたかが返った。`play` を入れると実行せずに止まった | 効いた |

## 問題と対策

- なし

## 汎用化（蒸留）

- 汎用の部分: ブリッジの `batch` と `bridge.sh batch`。
- ゲーム固有で外した部分: なし。
- 確かめたゲーム: game-a（Unity 6000.2、URP、バッチモードのエディター）。
- develop へのマージ: distill/bridge-batch-uiclick の PR
