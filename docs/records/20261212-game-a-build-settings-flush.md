---
title: ビルドのあと、プロジェクトの設定をディスクに書き戻す
game: game-a
kind: package            # skill | tool | package | hook | doc
targets:               # 変えた・足したファイル
  - Packages/com.unityagentkit.bridge/Editor/BuildSettingsFlush.cs
status: distilled          # trial | adopted | distilled | released | retired
created: 2026-12-12
---

# ビルドのあと、プロジェクトの設定をディスクに書き戻す

## なぜ追加したか

開いたままのエディターでビルドすると、`ProjectSettings/ProjectSettings.asset` の `preloadedAssets` に Input System のアクションのアセットが入った状態でディスクに残った。ビルドの前処理が足してディスクに書き、後処理はメモリで外すだけで、ディスクはエディターを閉じるまで戻らない。その間にコミットすると一時的な状態が入る（実際に入っていて、閉じたあとの差分で気づいた。戻す向きを取り違えて、入った状態に戻してしまった）。

## 何を追加・変えたか

ビルドの後処理の最後に、プロジェクトの設定をディスクに書き戻す（`IPostprocessBuildWithReport`、`AssetDatabase.SaveAssets` を次のフレームで）。

## 運用した結果

| 日付 | ゲーム | 起きたこと | 評価 |
|---|---|---|---|
| 2026-12-12 | game-a | 直す前: 空の状態からビルド → ディスクに入った状態、閉じる → 空に戻る（再現した）。直したあと: ビルドの直後からディスクは空のまま | 効いた |

## 問題と対策

- なし

## 汎用化（蒸留）

- 汎用の部分: ビルドの後処理で設定を書き戻すこと。Input System 以外の前処理が足すものにも効く。
- ゲーム固有で外した部分: なし。
- 確かめたゲーム: game-a（Unity 6000.2、URP、バッチモードのエディター）。
- develop へのマージ: distill/bridge-batch-uiclick の PR
