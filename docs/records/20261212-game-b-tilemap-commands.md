---
title: ブリッジで Tilemap を塗る・読む
game: game-b
kind: tool            # skill | tool | package | hook | doc
targets:               # 変えた・足したファイル
  - Packages/com.unityagentkit.bridge/Editor/EditorBridge.Tiles.cs
  - Packages/com.unityagentkit.bridge/Editor/EditorBridge.Edit.cs
  - Packages/com.unityagentkit.bridge/Editor/UnityAgentKit.Editor.asmdef
status: distilled          # trial | adopted | distilled | released | retired
created: 2026-12-12
---

# ブリッジで Tilemap を塗る・読む

## なぜ追加したか

2D のステージを Tilemap で作るのに、ブリッジにはタイルを置くコマンドが無く、シーンの YAML を直に書くしかなかった（hook が止める）。ステージは文字の地図で設計して Python で跳べる距離を確かめたかったので、その地図をそのまま塗れるとよい。

## 何を追加・変えたか

`tile-set <target> <Tilemap のパス> <タイル|null> <x,y> [x2,y2]`（1 マスか矩形）、`tile-rows <target> <パス> <左上 x,y> <凡例 c=タイル;...> <行...>`（行は上から。`.` は消す、`_` はそのまま）、`tile-get <target> <パス> [凡例]`（文字の地図で見る）。Tilemap モジュールがあるときだけ（`AGENTKIT_TILEMAP`）。

## 運用した結果

| 日付 | ゲーム | 起きたこと | 評価 |
|---|---|---|---|
| 2026-12-12 | game-b | 96x16 のステージ（Tilemap 3 層）を、文字の地図を出す Python から `tile-rows` 3 回で塗った。直すたびに消して塗り直すのも数秒 | 効いた |
| 2026-12-12 | game-b | `tile-get` の文字の地図で、置いた位置を確かめられた（位置ずれを 1 回見つけた） | 効いた |

## 問題と対策

- 最初は「空白はそのまま」にしていたが、ブリッジは引数の頭と末尾の空白を落とすので、行の左が詰まって 1 マスずれた。そのままにする文字を `_` にした。

## 汎用化（蒸留）

- 汎用の部分: 3 つのコマンド全体。Tilemap モジュールが無いプロジェクトではコンパイルされない（versionDefines）。
- ゲーム固有で外した部分: なし（文字の地図を作る Python はゲームのプロジェクトに残した）。
- 確かめたゲーム: game-b（Unity 6000.2、2D テンプレート、バッチモードのエディター）。
- develop へのマージ: distill/edit-commands の PR
