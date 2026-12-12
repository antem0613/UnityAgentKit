---
title: .gitignore: Unity が根に作る .csproj / .sln だけを外す
game: game-c
kind: tool            # skill | tool | package | hook | doc
targets:               # 変えた・足したファイル
  - claude/templates/gitignore.unity
status: distilled          # trial | adopted | distilled | released | retired
created: 2026-12-12
---

# .gitignore: Unity が根に作る .csproj / .sln だけを外す

## なぜ追加したか

ゲームのロジックを確かめる dotnet のプロジェクト（`Tools/CoreTests/CoreTests.csproj`）を作ってコミットしたら、`.csproj` は外され、ビルドの生成物（bin/obj の 21 ファイル）が入った。キットの .gitignore が `*.csproj` をどこでも外し、bin/obj を外していなかった。

## 何を追加・変えたか

Unity が根に作るものだけ外す（`/*.csproj` `/*.sln` `/*.slnx`）。dotnet の生成物 `[Bb]in/` `[Oo]bj/` を外す。

## 運用した結果

| 日付 | ゲーム | 起きたこと | 評価 |
|---|---|---|---|
| 2026-12-12 | game-c | ゲームの .gitignore を同じに直し、CoreTests.csproj が入って bin/obj が外れた | 効いた |

## 問題と対策

- すでに入れたプロジェクトの .gitignore は install.py が書き換えない（あれば触らない）。必要なら手で直す。

## 汎用化（蒸留）

- 汎用の部分: install.py が作る .gitignore のひな形。
- ゲーム固有で外した部分: なし。
- 確かめたゲーム: game-c（Unity 6000.2、URP 3D、バッチモードのエディター）。lint は game-a・game-b でも指摘なしのまま。
- develop へのマージ: distill/edit-notes の PR
