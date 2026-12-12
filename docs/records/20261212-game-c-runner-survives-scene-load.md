---
title: ScenarioRunner: シナリオがシーンを読み込んでも、走っている間は消えない
game: game-c
kind: package            # skill | tool | package | hook | doc
targets:               # 変えた・足したファイル
  - Packages/com.unityagentkit.bridge/Runtime/ScenarioRunner.cs
status: distilled          # trial | adopted | distilled | released | retired
created: 2026-12-12
---

# ScenarioRunner: シナリオがシーンを読み込んでも、走っている間は消えない

## なぜ追加したか

セーブから続くことを確かめるシナリオで、シーンを読み直した（起動し直す代わり）。ScenarioRunner はテスト用のシーンにいるので一緒に消え、DONE が出ないまま run.sh が時間切れ（600 秒）まで待った。タイトル → ゲームのようにシーンを移るゲームなら、どれでも起きる。

## 何を追加・変えたか

走っている間は ScenarioRunner を DontDestroyOnLoad にし、終わったら開いているシーンに戻す。読み込んだシーンに別の ScenarioRunner があれば、走っている間は消す（結果は走っているほうが持つ）。

## 運用した結果

| 日付 | ゲーム | 起きたこと | 評価 |
|---|---|---|---|
| 2026-12-12 | game-c | シーンを読み直すシナリオが通り、新しいシーンで続きから始まったことを確かめられた。バッチ・画面のエディターのどちらでも、--reload でも通った | 効いた |

## 問題と対策

- なし

## 汎用化（蒸留）

- 汎用の部分: ScenarioRunner が走っている間 DontDestroyOnLoad、終わったら開いているシーンへ戻す。
- ゲーム固有で外した部分: なし。
- 確かめたゲーム: game-c（Unity 6000.2、URP 3D。バッチモードと画面のエディターの両方で、同じシナリオ 37 確認）。
- develop へのマージ: distill/gui-editor の PR
