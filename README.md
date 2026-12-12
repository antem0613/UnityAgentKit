# Unity Agent Kit

Claude Code などのコーディングエージェントと一緒に Unity でゲームを作るときの、**制作を補助する道具**のキット。エディターの操作・アセットの編集・動作の確認・ビルドの確認など、エージェントが Unity を扱うときに手間取りやすいところを肩代わりする道具をそろえる。

## 用意しているもの

- **導入**: 既存・新規のプロジェクトに入れる（`install.py`、スキル install-into-project）。新規なら Unity のプロジェクトを作るところから手伝う。
- **エディターの操作**: ファイルでコマンドを受け取るエディター拡張（EditorBridge）。コンパイル・再生・スクショ・ログ・メニューの実行などを、開いているエディターでも、エージェントが起動するバッチモード（画面なし）のエディター（`editor.sh`）でも、同じコマンドで行う。
- **アセットの編集**: シーン・Prefab・ScriptableObject・マテリアル・Tilemap・取り込みの設定を、コマンドで作る・直す（スキル unity-edit-assets）。
- **動作の確認**: テスト用シーンでシナリオ（確かめる手順）を流して PASS / FAIL を数える（ScenarioRunner）。操作を本物と同じ入力で流し込む（AgentInput）。再生しない・再生中のスクショ、シナリオの中で時刻を決めて撮る（`Shot`）。フレーム時間と GC を測る（AgentPerf）。Development ビルドを起動して画面を撮り、出た例外を数える（`-autoshot`）。どれを使うかの目安はスキル unity-test。
- **ダイアログへの対処**: ブリッジの操作ではダイアログを出さないようにし、出たときは内容を読んで知らせる。押しても失わないと決めたものは押して続ける。
- **キットを直す道具**: 足したスキル・ツールの記録、ゲームで試したものをキットに取り込む手順（スキル distill-game-branch、`tools/kit.py`）。

## 中身

```
Packages/com.unityagentkit.bridge/   Unity パッケージ（UPM）
  Runtime/   ScenarioRunner, ScenarioSuite, [Scenario], [BridgeHooks], BuiltinHooks, AgentInput（入力の流し込み）, DevAutoShot（ビルドの画面を撮る）
  Editor/    EditorBridge（コマンド・編集・Tilemap・スクショ・ディスクの監視）, EditorGuards, AgentKitSettings, TestScenesBuildFilter
claude/                              ゲームのプロジェクトに入れる Claude Code 用（install.py が .claude/ にコピーする）
  skills/unity-test/                 確かめる: SKILL.md, bridge.sh, run.sh, editor.sh, dialogs.py/.json, candidates.py, lint.py, project.sh/.py, unity-windows.ps1
  skills/unity-edit-assets/          作る: SKILL.md
  hooks/guard-unity-yaml.js          .unity / .prefab の直接編集を止める PreToolUse hook
  settings.hooks.json                hook の設定（install.py が settings.json に足す）
.claude/skills/                      このリポジトリで使うスキル: install-into-project（導入）, distill-game-branch（蒸留）
docs/                                運用（operations.md）・使うときの前提（usage.md）・コマンド（commands.md）・記録（records/）・ひな形（templates/）
install.py                           プロジェクトに入れる・更新する
tools/check_compile.py               Unity を使わずにキットの C# をコンパイルする（--game でゲームの C#）
tools/kit.py                         運用の補助（ブランチの状態・worktree・記録・ゲームの名前の確認）
```

## 必要なもの

- Unity 2022.3 以降（Unity 6000.2 で使ってきた）
- Git Bash などの bash、Python 3、Node.js（hook）
- Windows: ダイアログの検出に PowerShell（標準）。ほかの OS でも動くが、ダイアログで止まると時間切れまで分からない。
- 任意: .NET SDK（`dotnet build` で Unity を使わずにコンパイルを確かめる）

## 入れる

Claude Code を使うなら、キットのリポジトリで「<パス> に導入して」と頼むと、スキル [install-into-project](.claude/skills/install-into-project/SKILL.md) がプロジェクトを調べて（既存か新規か、重なるもの、入れ方）入れ、Unity でシナリオ 1 本まで確かめる。新規なら Unity のプロジェクトを作るところから。手で入れるなら:

```bash
python /path/to/UnityAgentKit/install.py <Unity プロジェクトのパス>           # file: で参照（キットを直すとすぐ効く）
python /path/to/UnityAgentKit/install.py <Unity プロジェクトのパス> --embed   # パッケージをプロジェクトにコピー
```

- `Packages/manifest.json` にパッケージを足す（`--embed` なら `Packages/` にコピー）。
- `ProjectSettings/AgentKitSettings.json` が無ければ作る。
- リポジトリの根の `.claude/` に、スキル・hook をコピーし、`settings.json` に hook を足す（既にあれば足さない）。
- リポジトリの根に `.gitignore` / `.gitattributes`（無いときだけ、Unity 用）と、CLAUDE.md にキットの使い方の節を足す。
- `--scaffold <名前>`: ゲームのコード（`Assets/Scripts/<名前>.asmdef`）とシナリオ（`Assets/Tests/Scenarios/<名前>.Scenarios.asmdef`、見本の `smoke`）の asmdef を作る（新しいプロジェクト向け）。
- `--game <slug>`: キットを直しながら作るゲームとして入れる（CLAUDE.md に企画書と worktree の場所、介入を記録する決まりが入る）。
- 入れ直すと更新になる（スキルは上書き。設定はそのまま）。

`file:` の参照はこのマシンのパスなので、チームで共有するなら `--embed` か、キットを git に置いて `"com.unityagentkit.bridge": "https://…/UnityAgentKit.git?path=Packages/com.unityagentkit.bridge"` にする。

## 使い始める

1. Unity に戻ると取り込まれる。メニュー `Tools/Agent Kit/Editor Bridge` で有効か確かめる（既定で有効。エディターごとの設定）。
2. 動くか確かめる: `bash .claude/skills/unity-test/bridge.sh status`
3. テスト用シーン（既定 `Assets/Scenes/Tests/`）を作り、`ScenarioRunner` を置く:
   ```bash
   B=.claude/skills/unity-test/bridge.sh
   bash $B scene-new Assets/Scenes/Tests/T01_Sandbox.unity
   bash $B add scene empty:ScenarioRunner
   bash $B component scene ScenarioRunner UnityAgentKit.ScenarioRunner
   ```
4. シナリオを書く（テスト用の asmdef に入れると製品に入らない）:
   ```csharp
   using System.Collections;
   using UnityAgentKit;
   using UnityEngine;

   public class SandboxScenarios : ScenarioSuite
   {
       [Scenario("cube-falls", "置いた箱が床まで落ちる（T01）")]
       IEnumerator CubeFalls()
       {
           var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
           cube.AddComponent<Rigidbody>();
           cube.transform.position = Vector3.up * 5;
           yield return Expect(() => cube.transform.position.y < 1f, 3f, "5 m から 3 秒以内に 1 m より下へ落ちる");
           Object.Destroy(cube);
       }
   }
   ```
5. 流す: `bash .claude/skills/unity-test/run.sh T01 cube-falls`
6. ゲームの準備を待つなら、`ScenarioRunner.IsReady = () => …;` を `RuntimeInitializeOnLoadMethod` で入れておく。

## 詳しく

- [docs/usage.md](docs/usage.md): 道具が前提にしていること・設定・注意
- [docs/commands.md](docs/commands.md): ブリッジのコマンドとフック（`bash .claude/skills/unity-test/bridge.sh help` が正本）
- スキル: [unity-test](claude/skills/unity-test/SKILL.md)（確かめる）、[unity-edit-assets](claude/skills/unity-edit-assets/SKILL.md)（作る・直す）

## キットを改良する

ゲームを作りながら改良する。ブランチ（`main` / `develop` / `game/<slug>` / `distill/<topic>`）、記録の書き方、蒸留と昇格の手順は [docs/operations.md](docs/operations.md)。コードの構成とコンパイルの確かめ方は [docs/development.md](docs/development.md)。

```powershell
python tools/kit.py status                 # 各ゲームのブランチの状態
python tools/kit.py worktree <slug>   # ゲーム用の作業場所を作る（無ければブランチと企画書のひな形も）
python tools/kit.py record <slug> <topic> --title "…"   # 記録を作る
```

協力してくれる人は [CONTRIBUTING.md](CONTRIBUTING.md) を見る（ゲームのブランチ `game/*` はリモートに上げず、蒸留したものを `develop` への PR で出す）。

## ライセンス

[MIT](LICENSE)。パッケージにも同じ文（`Packages/com.unityagentkit.bridge/LICENSE.md`）を入れている。
