---
title: フレームが数秒止まったあと、仮の入力機器が無効のままになるのを戻す
game: game-d
kind: package          # skill | tool | package | hook | doc
targets:               # 変えた・足したファイル
  - Packages/com.unityagentkit.bridge/Runtime/AgentInput.cs
status: distilled         # trial | adopted | distilled | released | retired
created: 2026-12-12
---

# フレームが数秒止まったあと、仮の入力機器が無効のままになるのを戻す

## なぜ追加したか

game-d の完成の範囲を画面のエディターで流すと、キーを使う 11 の確認が全部落ちた（マウスは通った）。同じシナリオがバッチモードと、別の回の画面のエディターでは通った。

順番を変えて流すと、落ちるのは same-as-dotnet（ボットで 11 波を流し、1 フレームで数秒かかる）のあとだけだった。調べるシナリオ（1 フレームを 6 秒止める）でログを取ると、止まったあと次のようになっていた:

- `Application.isFocused` が false。Windows が「応答なし」としてフォーカスを外した。
- 既定の backgroundBehavior（ResetAndDisableNonBackgroundDevices）で、仮のキーボード・マウス（AgentKit Keyboard / Mouse）まで無効になっていた。

AgentInput は入力を送る前に backgroundBehavior を IgnoreFocus に変えるが、もう無効になった機器は戻していなかった。

初めは「人が別の窓でキーを打つと Keyboard.current が本物に替わる」と疑い、本物のキーボードを止める変更を入れた。しかし、仮の機器を戻すだけで通ったので、その変更は外した。本物のキーボードに入力を流すシナリオも、仮の機器を戻したあとは通った。

## 何を追加・変えたか

- AgentInput: 入力を送る前に、送る先の仮の機器が無効なら `InputSystem.EnableDevice` で戻す。
- DevAutoShot（同じ日に別の記録 autoshot-errors で変えたもの）: `-autoshot` のときは `Application.runInBackground = true`。窓が後ろにあるとプレイヤーが止まり、撮らずに 10 分終わらなかったため。

## 運用した結果

| 日付 | ゲーム | 起きたこと | 評価 |
|---|---|---|---|
| 2026-12-12 | game-d | 1 フレームを 6 秒止めたあとにキー・クリックが効くシナリオ（keys-after-long-frame）と、same-as-dotnet → speed の順が、画面のエディターで通る（直す前は落ちた） | 効いた |

## 問題と対策

- 計算で数秒止まるシナリオ自体を避けるのもよい（フレームをまたいで少しずつ流す）。キット側では、止まっても入力が戻るようにした。

## 汎用化（蒸留）

- 汎用の部分: AgentInput が送る前に仮の機器を有効に戻す
- ゲーム固有で外した部分: 止まる時間を作るシナリオ（keys-after-long-frame）はゲームに置いた
- 確かめたゲーム: game-d（画面のエディター）、game-e（画面・バッチで 77 確認）
- develop へのマージ: distill/perf-shot の PR
