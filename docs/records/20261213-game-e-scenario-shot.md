---
title: シナリオから時刻を決めて画面を撮る（ScenarioSuite.Shot・AgentShot）
game: game-e
kind: package          # skill | tool | package | hook | doc
targets:               # 変えた・足したファイル
  - Packages/com.unityagentkit.bridge/Runtime/AgentShot.cs
  - Packages/com.unityagentkit.bridge/Runtime/ScenarioSuite.cs
  - Packages/com.unityagentkit.bridge/Editor/EditorBridge.Shots.cs
  - claude/skills/unity-test/SKILL.md
status: distilled         # trial | adopted | distilled | released | retired
created: 2026-12-13
---

# シナリオから時刻を決めて画面を撮る（ScenarioSuite.Shot・AgentShot）

## なぜ追加したか

game-e（レース）の課題の 1 つが「動いているもののスクショを、時刻を決めて複数枚撮る」。bridge の `screenshot` は外から 1 枚ずつ撮る。外から撮ると、撮るまでの間に車が進むので、どの場面が撮れるかが決まらなかった（時間を速めると、なおさら）。シナリオの中で、ゲームの時刻を待ってから撮れるようにしたかった。

## 何を追加・変えたか

- Runtime に AgentShot。バッチモードの `screenshot` が使っていた「有効なカメラを深さの順に描き、画面に重ねる UI も一緒に描く」処理を、Editor から移した。Editor の `screenshot` はこれを呼ぶ。
- ScenarioSuite に `Shot(名前, 幅, 高さ)`。`Temp/AgentKit/shots/名前.png` に書き、ログに `[Scenario] shot <パス>` を出す。置き場所は環境変数 AGENTKIT_SHOTS で変えられる。
- unity-test の SKILL に使い方を書いた。

## 運用した結果

| 日付 | ゲーム | 起きたこと | 評価 |
|---|---|---|---|
| 2026-12-13 | game-e | 走りの 2・6・10 秒で 3 枚、バッチモードで撮れた（時速・路面・区間が HUD に出ている）。初めはフレームの終わり（WaitForEndOfFrame）を待っていたため、バッチモードではシナリオが止まった（バッチモードでは来ない）。バッチモードでは待たないように直した | 効いた |

## 問題と対策

- バッチモードでは WaitForEndOfFrame が来ない。シナリオが止まったまま、run.sh の時間切れまで待った。シナリオ 1 本ごとの時間切れは、まだキットに無い。

## 汎用化（蒸留）

- 汎用の部分: AgentShot（カメラを直に描く）を Runtime に移し、ScenarioSuite.Shot を足した
- ゲーム固有で外した部分: なし
- 確かめたゲーム: game-e（バッチ・画面）
- develop へのマージ: distill/perf-shot の PR
