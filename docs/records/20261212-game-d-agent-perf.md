---
title: フレーム時間と GC を測る（AgentPerf・フック PerfStart / PerfStop）
game: game-d
kind: package          # skill | tool | package | hook | doc
targets:               # 変えた・足したファイル
  - Packages/com.unityagentkit.bridge/Runtime/AgentPerf.cs
status: distilled         # trial | adopted | distilled | released | retired
created: 2026-12-12
---

# フレーム時間と GC を測る（AgentPerf・フック PerfStart / PerfStop）

## なぜ追加したか

game-d（タワーディフェンス）の完成の範囲で、敵が数百体出る。重くならないか・毎フレームのゴミ（GC の確保）が増えていないかを、シナリオで数として確かめたかった。キットには、フレームの時間も GC も返す仕組みが無く、Profiler の窓を人が見るしかなかった。

## 何を追加・変えたか

- `AgentPerf.Measure(秒, r => …)`: シナリオから `yield return` で使う。秒のあいだ毎フレーム、`Time.unscaledDeltaTime` と ProfilerRecorder の「GC Allocated In Frame」を取り、フレーム数・平均・95%・最大の時間、1 フレームの GC の平均と最大、GC が走った回数を返す（最初のフレームは外す）。
- フック `PerfStart` / `PerfStop`: 再生中に外から測る（`hook PerfStart` → 待つ → `hook PerfStop`）。

## 運用した結果

| 日付 | ゲーム | 起きたこと | 評価 |
|---|---|---|---|
| 2026-12-12 | game-d | 敵 400 体・砲台 30 のシナリオ（3 秒）で、画面のエディター: 平均 2.84ms・95% 3.68ms・1 フレームの GC 平均 15.2KB。バッチモード: 平均 0.24ms・GC 6.2KB。どちらも 16.7ms 以内・64KB 以内で通る。測る前に、敵の見た目を毎回作る・HashSet を毎フレーム作る・LINQ を使っていたのを、使い回しに直した | 効いた |

## 問題と対策

- バッチモードでは描画をしないので、フレーム時間はロジックの時間だけになる（0.24ms と 2.84ms で 10 倍違う）。描画を含めて測りたいときは画面のエディターで流す。シナリオの条件（16.7ms 以内）はどちらでも同じにした。スキルに書く。
- エディターの中の GC には、エディター自身の確保も入る。ゲームだけの数字が要るなら Development ビルドで測る（まだしていない）。

## 汎用化（蒸留）

- 汎用の部分: AgentPerf（Measure・PerfStart/PerfStop）。どのゲームでもそのまま使える
- ゲーム固有で外した部分: なし（測ったシナリオの条件 16.7ms・64KB はゲームのシナリオに置いた）
- 確かめたゲーム: game-d（バッチ・画面の両方）
- develop へのマージ: distill/perf-shot の PR
