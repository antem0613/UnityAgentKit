# Unity Agent Kit

CLI のコーディングエージェント（Claude Code など）が、**ユーザーが開いたままの Unity エディター**を操作して、変更を確かめるための道具一式。

- **EditorBridge**: ファイルでコマンドを受け取るエディター拡張。コンパイル・再生・シナリオ実行・再生しないスクショ・シーン / Prefab / アセットの編集を、ダイアログを出さずに行う。
- **ScenarioRunner**: テスト用シーンで「シナリオ」（確かめる手順）を流し、PASS / FAIL を数える。名前やセクションで絞って流せる。
- **Claude Code 用のスキルと hook**: 変更を確かめる一番安い方法を選ぶ手順（unity-test）、アセットをコマンドで作る手順（unity-edit-assets）、.unity / .prefab の YAML の直接編集を止める hook。

Babel（Unity 6 の VR/PC 協力ゲーム）で使ってきたデバッグ環境から、プロジェクトに依存しない部分を抜き出したもの。

## 狙い

1. **確かめたいことに関係の無いテストを流さない。** コンパイル → 読む → 再生しないスクショ → 関係するシナリオだけ → 広く、の順に、足りるところで止める。シナリオは名前・セクション（`名前:キー`）で絞れる。変更したファイルから候補も出せる（`run.sh --changed`）。
2. **ユーザーがダイアログを押さなくてよい。** 未保存のシーンがあれば止めて理由を返す（`save` / `discard` を選ばせる）。ディスクで変わったシーンは自分で読み直す。ビルド一覧への追加も先にしておく。それでもダイアログで止まったら、Windows ではウィンドウを調べ、押しても何も失わないと決めてあるもの（`dialogs.json`）は押して続ける。それ以外はタイトル・ボタン・本文を知らせて終わり（待ち続けない）、エージェントが内容を見て `dialog-press` で押すか、作業が消えうるものはユーザーに聞く。
3. **作ったものをアセットに残す。** シーン・Prefab・ScriptableObject をコマンドで直接作る・直す。コードで組み立てる「ビルダー」に頼らない。
4. **待ちを短くする。** ブリッジの再生はドメインリロードを省く（static は `ResetPlayStatics` で戻す決まり）。

## 中身

```
Packages/com.unityagentkit.bridge/   Unity パッケージ（UPM）
  Runtime/   ScenarioRunner, ScenarioSuite, [Scenario], [BridgeHooks], BuiltinHooks, DevAutoShot（ビルドの画面を撮る）
  Editor/    EditorBridge（コマンド・編集・スクショ・ディスクの監視）, EditorGuards, AgentKitSettings, TestScenesBuildFilter
claude/                              Claude Code 用（install.py がプロジェクトの .claude/ にコピーする）
  skills/unity-test/                 SKILL.md, bridge.sh, run.sh, candidates.py, lint.py, project.sh/.py, unity-windows.ps1
  skills/unity-edit-assets/          SKILL.md
  hooks/guard-unity-yaml.js          .unity / .prefab の直接編集を止める PreToolUse hook
  settings.hooks.json                hook の設定（install.py が settings.json に足す）
docs/                                設計・運用（operations.md）・記録（records/）・ひな形（templates/）
install.py                           プロジェクトに入れる・更新する
tools/check_compile.py               Unity を使わずにキットの C# をコンパイルする
tools/kit.py                         運用の補助（ブランチの状態・worktree・記録）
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
- `--game <slug>`: キットを育てるゲームとして入れる（CLAUDE.md に企画書と worktree の場所、介入を記録する決まりが入る）。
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

## 決まり（プロジェクト側）

- **static は再生のはじめに戻す。** ブリッジの再生はドメインリロードを省くので、static は前の再生の値のまま。static を持つクラスに:
  ```csharp
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
  static void ResetPlayStatics() { Instance = null; s_All.Clear(); Changed = null; }
  ```
  `lint.py` が戻していない static を挙げる。わざと残すものは `.claude/agentkit-lint-keep.txt` に書く。
- **ダイアログを出さない。** プロジェクトのメニュー・ビルダーは、シーンを切り替える前に `EditorGuards.ConfirmLeaveScenes()`、手で直したアセットを戻すときは `EditorGuards.ConfirmOverwrite("…")` を通す。ブリッジから実行してよいメニューは `menuPrefixes` に入れる。
- **シーン・Prefab の YAML を直接書き換えない**（hook が止める）。編集はブリッジのコマンドで。

## 設定（ProjectSettings/AgentKitSettings.json）

| 項目 | 既定 | 内容 |
|---|---|---|
| `menuPrefixes` | `["Tools/"]` | `menu` コマンドで実行してよいメニューの頭 |
| `testScenesDir` | `Assets/Scenes/Tests` | テスト用シーンのフォルダ（run.sh がシーンを探す） |
| `excludeTestScenesFromBuild` | `false` | テスト用シーンをプレイヤーのビルドから外す（ビルドの処理を差し替えるので、ほかで差し替えているならオフ） |
| `addPlayedSceneToBuild` | `true` | `play` のとき、そのシーンをビルド一覧に足す（Netcode などのダイアログを防ぐ） |

## コマンドの早見

`bash .claude/skills/unity-test/bridge.sh help` が正本。詳しくは [docs/commands.md](docs/commands.md)。

## 知っておくこと

- **Unity を開いている間、ドメインリロードが遅くなっていく。** Unity の文字表示が、リロードのたびに OS フォントの FontAsset・Material・Atlas（DontSave）を溜めて解放しない（Unity 6000.2 で確認。1 回で 14 個）。数百回で 1 回が 1 分を超える。`bridge.sh memory FontAsset` で溜まり具合が見える。`memory unload` でも消えない。直るのは Unity の再起動だけ。`run.sh` は直前のリロードが 20 秒を超えると警告を出す。
- 同じプロジェクトを 2 つの Unity で開けないので、このキットは開いているエディター 1 つを使う前提。画面のエディターが無ければ、`editor.sh start` でバッチモード（画面なし）のエディターを起動して同じに使える（ブリッジ・再生・シナリオ・スクショとも動く。Unity 6000.2 で確認）。
- コマンドは 0.5 秒ごとに読むので、1 往復に 1 秒近くかかる。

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
