---
title: ビルドの起動で出た例外を DevAutoShot が数えて終了コードにする
game: game-d
kind: package          # skill | tool | package | hook | doc
targets:               # 変えた・足したファイル
  - Packages/com.unityagentkit.bridge/Runtime/DevAutoShot.cs
  - claude/skills/unity-test/SKILL.md
status: distilled         # trial | adopted | distilled | released | retired
created: 2026-12-12
---

# ビルドの起動で出た例外を DevAutoShot が数えて終了コードにする

## なぜ追加したか

game-d の完成の範囲で、Development ビルドは成功した（エラー 0）が、起動すると `Shader.Find("Universal Render Pipeline/Unlit")` が null を返して、Start で ArgumentNullException が出た（コードで探したシェーダーはビルドに入らない）。エディターのシナリオは全部通っていたので、起動して player のログを読むまで気付かなかった。`-autoshot` は画面を撮るだけで、例外が出ても気付けない。

## 何を追加・変えたか

- DevAutoShot が、`-autoshot` のときシーンより先に（BeforeSceneLoad）ログを聞き始め、例外・エラー・Assert を数える。撮ったあと `[DevAutoShot] errors N (first: …)` を書き、終了コードを N（上限 100）にして終わる。
- unity-test の SKILL に、ビルドしたら 1 回 `-autoshot` で起動して終了コードを見る、と書いた。

## 運用した結果

| 日付 | ゲーム | 起きたこと | 評価 |
|---|---|---|---|
| 2026-12-12 | game-d | マテリアルをアセットで持たせて直したビルドは exit 0・errors 0。わざとマテリアルを外したビルドは exit 1・最初の例外（ArgumentNullException）がログに出た | 効いた |

## 問題と対策

- 終了コードを見るには、exe を前で（待って）起動する。`-logFile` を付けると、最初の例外がそのファイルに出る。

## 汎用化（蒸留）

- 汎用の部分: DevAutoShot が例外・エラーを数えて終了コードにする。後ろの窓でも止まらない（runInBackground）
- ゲーム固有で外した部分: なし
- 確かめたゲーム: game-d（壊したビルドで exit 1、直したビルドで exit 0）、game-e（exit 0）
- develop へのマージ: distill/perf-shot の PR
