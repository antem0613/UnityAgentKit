---
title: AgentInput に仮のマウス（動かす・押す・ワールドの点を押す）
game: game-d
kind: package          # skill | tool | package | hook | doc
targets:               # 変えた・足したファイル
  - Packages/com.unityagentkit.bridge/Runtime/AgentInput.cs
status: distilled      # trial | adopted | distilled | released | retired
created: 2026-12-12
---

# AgentInput に仮のマウス（動かす・押す・ワールドの点を押す）

## なぜ追加したか

マウスで遊ぶゲーム（マスを指して置く）を作り始めた。AgentInput はキーボードとゲームパッドしか流せず、マウスの操作（指す・押す）をシナリオで本物と同じ道に通せなかった。ゲームのメソッドを直接呼ぶと、画面の座標からマスを求める部分（カメラの ScreenPointToRay）と、UI の上を押したときに盤面へ通さない部分が確かめられない。

## 何を追加・変えたか

仮のマウスを足した。`AgentInput.MouseMove(画面の座標)`・`MouseDown/MouseUp(MouseButton)`・`yield return AgentInput.Click(画面の座標)`・`yield return AgentInput.ClickWorld(ワールドの点)`（Camera.main で画面に写す）。フック `MouseClick <x> <y> [right]`、`MouseClickWorld <x> <y> <z> [right]`。UI（InputSystemUIInputModule）もこのマウスで押せる。

## 運用した結果

| 日付 | ゲーム | 起きたこと | 評価 |
|---|---|---|---|
| 2026-12-12 | game-d | バッチモードのエディターで、ClickWorld で置く・岩は断られる・右クリックで売る、を確かめた（シナリオ 3 本）。UI のボタンは UIClick で押した。画面の座標はカメラから写したもので、バッチでも合った | 効いた |

## 問題と対策

<!-- 運用で出た問題と、どう直したか（直さなかったなら、なぜか）。 -->

## 汎用化（蒸留）

- 汎用の部分: AgentInput の仮のマウス（`MouseMove`・`MouseDown`/`MouseUp`・`Click`・`ClickWorld`）と、フック `MouseClick`・`MouseClickWorld`。どれもゲームの型を知らない（ワールドの点は Camera.main で写す）。
- ゲーム固有で外した部分: なし（盤のマスを押す処理はゲームのシナリオに置いた）。
- 確かめたゲーム: game-d（バッチモード、シナリオ 3 本）。コンパイルは tools/check_compile.py で 0 件。
- develop へのマージ: distill/agent-mouse の PR。
