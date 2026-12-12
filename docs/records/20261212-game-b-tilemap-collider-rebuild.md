---
title: タイルを塗ったら当たり判定の形も作り直す
game: game-b
kind: package          # skill | tool | package | hook | doc
targets:               # 変えた・足したファイル
  - Packages/com.unityagentkit.bridge/Editor/EditorBridge.Tiles.cs
status: distilled          # trial | adopted | distilled | released | retired
created: 2026-12-12
---

# タイルを塗ったら当たり判定の形も作り直す

## なぜ追加したか

ステージのシーンを複製し、`tile-rows` で広い地図（幅 96 → 120）に塗り替えた。バッチモードでは、地面の Tilemap は塗り変わったのに、CompositeCollider2D がシーンに残している当たり判定の形（m_CompositePaths）は元の幅のままで保存された。再生すると x 96 より右の地面をすり抜けて落ちた（シナリオ 6 件の失敗）。画面のエディターなら、次のフレームで TilemapCollider2D が変更を拾って作り直すが、バッチのコマンドはそのフレームを待たずに保存する。

## 何を追加・変えたか

`tile-set`・`tile-rows` で塗ったあと、同じ物の TilemapCollider2D に変更を反映させ（ProcessTilemapChanges）、CompositeCollider2D の形を作り直す（GenerateGeometry）。TilemapCollider2D は一度切って入れ直す（塗っても変わらないマスしかないと、変更を拾うだけでは古い形が残るため）。物理の部品が無いプロジェクトでも動くよう、型は名前で探す。返事に「colliders rebuilt: …」と、作り直した部品が出る。

## 運用した結果

| 日付 | ゲーム | 起きたこと | 評価 |
|---|---|---|---|
| 2026-12-12 | game-b | 最初は ProcessTilemapChanges と GenerateGeometry だけにした。すでに塗ってあるシーンを同じ地図で塗り直すと、変わるマスが無く、形は古いままだった。別の地図を塗ってから戻すと幅 120 の形になり、再生で x 110・118 に地面がある（シナリオで確かめた）。切って入れ直すようにした | 効いた |

## 問題と対策

<!-- 運用で出た問題と、どう直したか（直さなかったなら、なぜか）。 -->

## 汎用化（蒸留）

- 汎用の部分: tile-set・tile-rows のあと、塗った Tilemap に付いている TilemapCollider2D（入れ直して全部から作る）と CompositeCollider2D（GenerateGeometry）の形を作り直す。型は名前で探すので、物理の部品が無いプロジェクトでも動く。
- ゲーム固有で外した部分: ステージの地図・シーン名。
- 確かめたゲーム: game-b（バッチモード。幅 96 → 120 の地図に塗り替えて、再生で右端の地面に立てる）
- develop へのマージ: distill/tiles-compile の PR
