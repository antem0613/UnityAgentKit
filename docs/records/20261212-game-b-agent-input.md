---
title: シナリオとフックから Input System に入力を流し込む
game: game-b
kind: package            # skill | tool | package | hook | doc
targets:               # 変えた・足したファイル
  - Packages/com.unityagentkit.bridge/Runtime/AgentInput.cs
  - Packages/com.unityagentkit.bridge/Runtime/UnityAgentKit.asmdef
  - Packages/com.unityagentkit.bridge/Runtime/ScenarioRunner.cs
status: distilled          # trial | adopted | distilled | released | retired
created: 2026-12-12
---

# シナリオとフックから Input System に入力を流し込む

## なぜ追加したか

2D のアクションゲーム（走る・跳ぶ・道具を切り替える）を、本物の操作と同じ道で確かめたかった。これまでのシナリオはゲームのメソッドを直に呼んでいて、入力の割り当て・「押した瞬間」の判定・押し続けたときの違い（短いジャンプ）は確かめられなかった。バッチモードのエディターは Game ビューにフォーカスが無いので、本物のキーも届かない。

## 何を追加・変えたか

`AgentInput`（Input System があるときだけ。asmdef の versionDefines で `AGENTKIT_INPUTSYSTEM`）。仮のキーボードとゲームパッドを足し、状態を送る: `Down/Up/Tap/Hold(Key)`、`Stick`、`Press/Release(GamepadButton)`、`ReleaseAll`。フック `KeyDown` / `KeyUp` / `KeysRelease`。エディターでは送るたびに `editorInputBehaviorInPlayMode` を AllDeviceInputAlwaysGoesToGameView、`backgroundBehavior` を IgnoreFocus にして、再生を止めたときに戻す。ScenarioRunner がシナリオのあとに `ReleaseAll` を呼ぶ。

## 運用した結果

| 日付 | ゲーム | 起きたこと | 評価 |
|---|---|---|---|
| 2026-12-12 | game-b | 走る・跳ぶ・短いジャンプ・道具の切り替え・足場を渡るシナリオを、キー入力だけで書けた。跳んだ高さを調整値と数で比べられた | 効いた |
| 2026-12-12 | game-b | キー入力だけで開始からゴールまで進む走り手（足場の端か壁の手前で跳ぶ）で、ステージがクリアできることを確かめた（14.6 秒・倒れて 0 回）。段の下をくぐれてしまう・チェックポイントを空中で飛び越すなど、レベルの作りの問題を 3 つ見つけた | 効いた |
| 2026-12-12 | game-b | 12 本・44 確認が、ドメインリロードあり（--reload）でもなしでも通った | 効いた |

## 問題と対策

- 押した直後に `InputSystem.Update()` を呼んでいたら、押した瞬間がゲームのフレームの外で過ぎ、`WasPressedThisFrame` が立たなかった。送るだけにして、取り込みはゲームのフレームの更新に任せた。
- 再生のたびに仮の機器が増え、前の機器に押したままのキーが残ると、同じアクションの押した瞬間が立たなかった。足す前に前の仮の機器を外すようにした（ドメインの読み直しで戻された機器には状態が届かなかった）。
- シナリオの合間に `ReleaseAll` でエディターの設定を戻していたため、2 本目から入力がエディター側へ流れ、押した瞬間が届かなかった（押し続けは届くので気づきにくい）。設定は送るたびに確かめ、再生を止めたときに戻すようにした。
- バッチモードではフレームがとても速く、`Tap(key, 8)` の 8 フレームが一瞬になって低いジャンプになった。長さが効く操作は `Hold(key, 秒)` で書く（SKILL.md に書く）。

## 汎用化（蒸留）

- 汎用の部分: AgentInput 全体（仮の機器・送る・エディターの設定の切り替えと戻し・フック）、ScenarioRunner の後片付け。Input System が無いプロジェクトではコンパイルされない（versionDefines）。
- ゲーム固有で外した部分: なし（ゲームのシナリオ・走り手・調整値はゲームのプロジェクトに残した）。
- 確かめたゲーム: game-b（Unity 6000.2、Input System 1.16、バッチモードのエディター）。
- develop へのマージ: distill/agent-input の PR
