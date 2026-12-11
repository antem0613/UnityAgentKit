# 変更履歴

## 未リリース

- 記録・PR ではゲームの名前を伏せる: 企画書に `public_name`（`kit.py worktree` が `game-xxxx` を入れる）、`kit.py record` はその名前で記録を作る、`check-generic` が公開する場所すべてのゲームの名前（行とファイル名）を止める。
- 蒸留の目安からゲームの本数の条件（2 つ目のゲームで同じ困りごと）を外した。1 本のゲームで効いたものも、汎用に書ければ蒸留してよい。
- 運用の仕組み: docs/operations.md（ブランチ・蒸留・昇格・記録の決まり）、記録（docs/records/）とひな形（docs/templates/）、tools/kit.py、CLAUDE.md。
- 計画（目標・ロードマップ・ゲームの企画書）をリポジトリから外し、手元（game/<slug> と private/）に置くようにした。
- ライセンスを MIT にした（LICENSE、パッケージの LICENSE.md と package.json）。
- 共同開発: CONTRIBUTING.md、PR のひな形、`game/*` の push を止める `.githooks/pre-push`（`kit.py setup`）、develop 専用の蒸留スキル `.claude/skills/distill-game-branch`、`kit.py candidates` / `check-generic`。

## 0.1.0（2026-12-11）

Babel のデバッグ環境から、プロジェクトに依存しない部分を抜き出した最初の版。

- EditorBridge: ファイル経由のコマンド（状態・取り込み・シーンの開閉・再生・スクショ・ログ・メニュー・メモリ）、シーン / Prefab / ScriptableObject の編集、再生しないスクショ（shot / shot-prefab / where）、ディスクで変わったシーンの読み直し、再生時のドメインリロードの省略。
- ScenarioRunner: `[Scenario]` 属性で登録、`名前:キー` のセクション絞り込み、例外をそのシナリオの FAIL にする、`IsReady` / `AfterEachScenario`、プレイヤーの `-agentScenario`。
- 組み込みフック: Run / Scenario / Scenarios / Tree / Find / Bounds / Overview / UIClick / TimeScale。
- EditorGuards（ダイアログを出さない入口）、AgentKitSettings、テスト用シーンをビルドから外すフィルター。
- Claude Code: unity-test / unity-edit-assets スキル、bridge.sh（ダイアログ・応答なしの検出）、run.sh（シーンの自動選択・--changed・--reload）、candidates.py、lint.py、YAML 直接編集を止める hook。
- install.py、tools/check_compile.py。
