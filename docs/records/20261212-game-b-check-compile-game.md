---
title: check_compile でゲームの C# も確かめる
game: game-b
kind: tool             # skill | tool | package | hook | doc
targets:               # 変えた・足したファイル
  - claude/skills/unity-test/compile.py
  - claude/skills/unity-test/SKILL.md
  - tools/check_compile.py
status: distilled          # trial | adopted | distilled | released | retired
created: 2026-12-12
---

# check_compile でゲームの C# も確かめる

## なぜ追加したか

ゲームの C# を書き換えるたびに `check_compile.py <プロジェクト>` を流して「エラー 0 件」を見ていたが、これはキットの Runtime・Editor だけをコンパイルしていた。シナリオのクラスで、基底クラスのプロパティと同じ名前（`Runner`）の静的クラスを呼んでいて、Unity では CS1501 になった。バッチで起動したエディターはコンパイルの失敗で止まり、起動し直しになった（1 回）。ゲームの C# を Unity なしで確かめる手段が無かった。

## 何を追加・変えたか

ゲームに入るスキルに `compile.py` を足した（`python .claude/skills/unity-test/compile.py`）。キットのリポジトリからは `python tools/check_compile.py <プロジェクト> --game` で同じものを流す。Unity が作ったゲームの .csproj（Assembly-CSharp と asmdef ごと。キットのものは除く）を dotnet build する。unity-test のスキルにはもともと「dotnet build Assembly-CSharp.csproj」とあったが、asmdef だけのプロジェクトにはその .csproj が無く、自分は読み飛ばしてキットの check_compile を流していた。スキルの手順をこのスクリプト 1 行にした。Unity がまだ知らない .cs（どの .csproj にも無い）は名前を出して知らせる（エディターで refresh すると入る）。

## 運用した結果

| 日付 | ゲーム | 起きたこと | 評価 |
|---|---|---|---|
| 2026-12-12 | game-b | 前のバグ（Bot.Run → Runner.Run）を戻すと、Unity と同じ CS1501 を出した。新しい空のファイルは「まだ知らない」と出た。3 個の .csproj で数秒 | 効いた |
| 2026-12-12 | game-d | 写しを作っても、Assembly-CSharp-Editor.csproj が元の Assembly-CSharp.csproj を参照していて、古い方がビルドされた（CS2001）。写しを参照する .csproj も、参照先を写しに替えた写しにした。バッチモードのエディターは refresh しても .csproj を作り直さなかった（知らせの文を直した） | 効いた |
| 2026-12-12 | game-c | 消したファイル（テンプレートの Readme.cs）がまだ .csproj に残っていて CS2001 になった。無いファイルは名前を出し、外した写しでビルドするようにした（無いファイルがあるとほかのエラーまで出なくなるため）。新しいデータの型・シナリオを足すたびに流し、エラー 0 で Unity でも 55 確認が 1 回で通った | 効いた |

## 問題と対策

<!-- 運用で出た問題と、どう直したか（直さなかったなら、なぜか）。 -->

## 汎用化（蒸留）

- 汎用の部分: ゲームに入る unity-test スキルの compile.py（Unity が作った .csproj を全部ビルド。まだ取り込まれていない .cs と、もう無いファイルを名前で出す）と、キットの check_compile.py --game。
- ゲーム固有で外した部分: なし（ゲームの .csproj の名前は見つけたものを使う）。
- 確かめたゲーム: game-b（asmdef だけのプロジェクト、.csproj 3 個）、game-c（Assembly-CSharp と asmdef、古い .csproj）
- develop へのマージ: distill/tiles-compile の PR
