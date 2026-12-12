---
title: 画面のエディターで後ろにあるとき、シナリオと入力の間は再生を絞らせない
game: game-c
kind: package            # skill | tool | package | hook | doc
targets:               # 変えた・足したファイル
  - Packages/com.unityagentkit.bridge/Runtime/ScenarioRunner.cs
  - Packages/com.unityagentkit.bridge/Runtime/AgentInput.cs
status: distilled          # trial | adopted | distilled | released | retired
created: 2026-12-12
---

# 画面のエディターで後ろにあるとき、シナリオと入力の間は再生を絞らせない

## なぜ追加したか

画面のエディターで同じシナリオを流すと、押し続けの確かめ（0.5 秒で 3 マス以上）が 2 マスで落ち、全体も 33 秒かかった（バッチでは 16 秒）。エディターが後ろにあると、再生が約 10 fps（1 フレーム 0.1 秒）に絞られていた（Application.runInBackground が false のため）。

## 何を追加・変えたか

シナリオを始めるとき・入力を流すとき、画面のエディターなら（バッチモードでなければ）再生中だけ `Application.runInBackground = true` にする。再生を止めると元に戻り、ProjectSettings には残らない。

## 運用した結果

| 日付 | ゲーム | 起きたこと | 評価 |
|---|---|---|---|
| 2026-12-12 | game-c | 画面のエディターで約 475 fps になり、37 確認が全部通って 16 秒（バッチと同じ） | 効いた |
| 2026-12-12 | game-c | 最初はバッチモードでも入れていて、バッチで仮のキーボードの入力がすべて届かなくなった（37 のうち 16 が落ちた）。バッチでは入れないようにして戻った | 悪化→直した |

## 問題と対策

- バッチモードで runInBackground を true にすると、Input System が仮のキーボードの入力を捨てた（理由は調べていない）。バッチでは要らない（絞られない）ので、画面のエディターのときだけにした。

## 汎用化（蒸留）

- 汎用の部分: 画面のエディターのときだけ再生中に runInBackground を入れる。
- ゲーム固有で外した部分: なし。
- 確かめたゲーム: game-c（Unity 6000.2、URP 3D。バッチモードと画面のエディターの両方で、同じシナリオ 37 確認）。
- develop へのマージ: distill/gui-editor の PR
