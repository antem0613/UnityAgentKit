---
title: lint: == と != の演算子の定義を static のフィールドと取り違えない
game: game-c
kind: skill            # skill | tool | package | hook | doc
targets:               # 変えた・足したファイル
  - claude/skills/unity-test/lint.py
status: distilled          # trial | adopted | distilled | released | retired
created: 2026-12-12
---

# lint: == と != の演算子の定義を static のフィールドと取り違えない

## なぜ追加したか

`public static bool operator ==(P a, P b) => …;` を、戻していない static のフィールド（名前 `operator`）と取り違えて指摘した。

## 何を追加・変えたか

フィールドの名前の位置に `operator` が来る行は飛ばす。

## 運用した結果

| 日付 | ゲーム | 起きたこと | 評価 |
|---|---|---|---|
| 2026-12-12 | game-c | このゲームで指摘が消え、ほかの 2 本のゲームでも指摘なしのまま | 効いた |

## 問題と対策

- なし

## 汎用化（蒸留）

- 汎用の部分: lint の正規表現。
- ゲーム固有で外した部分: なし。
- 確かめたゲーム: game-c（Unity 6000.2、URP 3D、バッチモードのエディター）。lint は game-a・game-b でも指摘なしのまま。
- develop へのマージ: distill/edit-notes の PR
