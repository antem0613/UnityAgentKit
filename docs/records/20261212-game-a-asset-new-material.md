---
title: asset-new でマテリアルを作る・パッケージのアセットを複製する
game: game-a
kind: package          # skill | tool | package | hook | doc
targets:               # 変えた・足したファイル
  - Packages/com.unityagentkit.bridge/Editor/EditorBridge.Edit.cs
  - claude/skills/unity-edit-assets/SKILL.md
  - docs/commands.md
status: distilled          # trial | adopted | distilled | released | retired
created: 2026-12-12
---

# asset-new でマテリアルを作る・パッケージのアセットを複製する

## なぜ追加したか

ビルドで動くか確かめるため、実行時に `Shader.Find` で作っていたマテリアルをアセットにしようとした。`asset-new` は ScriptableObject を作るか `Assets/` のアセットを複製するだけで、マテリアルは作れなかった（パッケージの `Lit.mat` を複製しようとしても「unknown ScriptableObject type」）。エディターのスクリプトを書くか、ユーザーに頼むしかなかった。

## 何を追加・変えたか

- `asset-new <Assets/...mat> shader:<シェーダー名>`: そのシェーダーのマテリアルを作る（例 `shader:Universal Render Pipeline/Unlit`）。
- `asset-new` の複製の元に `Packages/` のアセットも使える。
- 色などは今までどおり `asset-set` で変える。

## 運用した結果

| 日付 | ゲーム | 起きたこと | 評価 |
|---|---|---|---|
| 2026-12-12 | game-a | URP の Lit・Unlit のマテリアルを 2 つ作り、シーンの参照に `set` でつないだ。パッケージの Lit.mat の複製も通った。ビルドで見た目が崩れないことを、ビルドを起動して撮った画面で確かめた | 効いた |

## 問題と対策

- 引数のシェーダー名に空白があるので、`shader:` のあとの引数はつなげて名前にする。
- まだ確かめていないこと: URP 以外のパイプライン、Shader Graph のシェーダー名。

## 汎用化（蒸留）

- 汎用の部分: `asset-new` の `shader:<名前>` と、`Packages/` からの複製。説明（unity-edit-assets の SKILL.md、docs/commands.md）。
- ゲーム固有で外した部分: なし（作ったマテリアルとその参照はゲームのプロジェクトにある）。
- 確かめたゲーム: game-a（Unity 6000.2・URP・Windows）。
- develop へのマージ: distill/asset-new-material の PR。
