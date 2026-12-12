---
title: unity-test: ロジックを Unity から切り離し、dotnet で確かめる段
game: game-c
kind: skill            # skill | tool | package | hook | doc
targets:               # 変えた・足したファイル
  - claude/skills/unity-test/SKILL.md
status: distilled          # trial | adopted | distilled | released | retired
created: 2026-12-12
---

# unity-test: ロジックを Unity から切り離し、dotnet で確かめる段

## なぜ追加したか

ターン制のロジック（自動生成・敵の動き・アイテムの効果）を、毎回エディターで再生して確かめると、1 回に数十秒かかる。決定的なテスト（種と手順で同じ局面）も、Unity の乱数では .NET と比べられない。

## 何を追加・変えたか

unity-test の「確かめ方を安い順に選ぶ」に、Unity の型を使わないロジックを `noEngineReferences` の asmdef に分け、Assets の外のコンソールのプロジェクトでソースを取り込んで `dotnet run` で確かめる段を足した（パッケージなし・自前の擬似乱数・ボットで勝率）。

## 運用した結果

| 日付 | ゲーム | 起きたこと | 評価 |
|---|---|---|---|
| 2026-12-12 | game-c | 32 確認が約 2 秒（初回のビルド込みで約 10 秒）。最初に書いたロジックが 1 回で全部通り、Unity では見た目と入力だけを確かめればよくなった | 効いた |
| 2026-12-12 | game-c | 同じ種の局面のハッシュが .NET と Unity で一致した（シナリオ same-as-dotnet）。ボットを 300 回遊ばせて勝率 78%、倒れた階の分布を見て調整の目安にした | 効いた |

## 問題と対策

- なし

## 汎用化（蒸留）

- 汎用の部分: unity-test の手順（asmdef の分け方、コンソールのプロジェクトの書き方、決定的な乱数、ボット）。
- ゲーム固有で外した部分: ゲームのロジックとテストの中身（ゲームのプロジェクトに残した）。
- 確かめたゲーム: game-c（Unity 6000.2、URP 3D、バッチモードのエディター）。lint は game-a・game-b でも指摘なしのまま。
- develop へのマージ: distill/edit-notes の PR
