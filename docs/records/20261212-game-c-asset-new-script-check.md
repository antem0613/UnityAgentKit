---
title: asset-new: クラスと同じ名前のファイルが無い ScriptableObject を作らない
game: game-c
kind: tool            # skill | tool | package | hook | doc
targets:               # 変えた・足したファイル
  - Packages/com.unityagentkit.bridge/Editor/EditorBridge.Edit.cs
status: distilled          # trial | adopted | distilled | released | retired
created: 2026-12-12
---

# asset-new: クラスと同じ名前のファイルが無い ScriptableObject を作らない

## なぜ追加したか

ScriptableObject のクラス 3 つを 1 つのファイルに書き、`asset-new` で 7 つのアセットを作った。返事は「created」だったが、アセットの `m_Script` が空で、あとの `set` で参照に入れようとして「has no <型>」で失敗した（原因に気づくまで YAML を読んだ）。Unity はクラスと同じ名前のファイルからしかスクリプトを引けない（ファイルにクラスが 1 つなら名前が違っても引けた）。

## 何を追加・変えたか

`asset-new` で作る前に `MonoScript.FromScriptableObject` を見て、引けなければ作らずに「X.cs に分ける」と返す。

## 運用した結果

| 日付 | ゲーム | 起きたこと | 評価 |
|---|---|---|---|
| 2026-12-12 | game-c | 1 つのファイルに ScriptableObject を 2 つ書いて asset-new → 作らずに「<クラス名>.cs に分ける」と返した。分けたあとの 7 つのアセットは m_Script が入り、参照に入れられた | 効いた |

## 問題と対策

- 1 回目の確かめでは、パッケージが再コンパイルされる前に送っていて、古い動き（作ってしまう）のままだった。refresh のあと status で compiling が終わってからもう一度送って確かめた。

## 汎用化（蒸留）

- 汎用の部分: `asset-new` の確かめ。
- ゲーム固有で外した部分: なし。
- 確かめたゲーム: game-c（Unity 6000.2、URP 3D、バッチモードのエディター）。lint は game-a・game-b でも指摘なしのまま。
- develop へのマージ: distill/edit-notes の PR
