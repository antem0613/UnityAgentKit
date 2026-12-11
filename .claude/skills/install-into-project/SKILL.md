---
name: install-into-project
description: UnityAgentKit を Unity プロジェクトに導入する（既存・新規のどちらも）。プロジェクトを調べて既存か新規か・重なるもの・入れ方を判断し、install.py で入れ、Unity でつながるかとシナリオ 1 本まで確かめる。新規なら Unity のプロジェクトを作るところから。「<パス> に導入して」「キットを入れて」「新しいゲームを始めたい」と言われたときに使う。キットのリポジトリ（本体か worktree）で使う。
---

# プロジェクトにキットを導入する

判断はこのスキル、毎回同じ作業は `install.py` がする。キットの運用（ゲームのブランチ・記録）は [docs/operations.md](../../../docs/operations.md)。

```bash
K="python tools/kit.py"
```

## 0. どのキットから入れるか

- **キットを育てるゲーム**: そのゲームの worktree から入れる。`$K worktree <slug>` でパスを得て（新しいゲームなら、ブランチ `game/<slug>` と企画書のひな形 `docs/games/<slug>.md` もできる）、以降の `install.py` はその worktree のものを使う。`file:` の参照がその worktree を向くので、試しの変更がほかのゲームに漏れない。
- **ただ使うだけのプロジェクト**: 本体（`main` か `develop`）から入れる。`--game` は付けない。

企画書はそのゲームのブランチにだけ置く（計画は公開しない。push しない）。新しいゲームなら、企画の部分をユーザーと決めて書き、`game/<slug>` にコミットする。

## 1. 調べる（何も変えない）

| 見ること | どう見るか | 何を決めるのに使うか |
|---|---|---|
| フォルダがあるか、Unity のプロジェクトか | `Assets/` と `ProjectSettings/` | 新規か既存か |
| Unity の版 | `ProjectSettings/ProjectVersion.txt` | キットは 2022.3 以降 |
| git | `git -C <パス> rev-parse --show-toplevel`、`git remote -v` | リポジトリの根（`.claude/` と CLAUDE.md の置き場）、共有しているか |
| キットが入っているか | `Packages/manifest.json` の `com.unityagentkit.bridge`、`Packages/com.unityagentkit.bridge/` | 入れ直し（更新）か |
| 重なるもの | `grep -rl "class EditorBridge\|class ScenarioRunner\|request.txt" Assets/`、MCP 系のブリッジのパッケージ、`.claude/skills/` の同名スキル | 外すもの・移すもの |
| コードの置き場 | `find Assets -name "*.asmdef"`、Assembly-CSharp に入っている .cs の数 | シナリオをどこに置くか |
| static の数 | 入れたあと `python .claude/skills/unity-test/lint.py` | 戻す作業の量 |
| Unity が開いているか | `tasklist` に Unity.exe、`Temp/EditorBridge/heartbeat` | 確かめる段に進めるか |

## 2. 決めて、ユーザーに確かめる

調べた結果と、次の案をまとめて見せ、了解を得てから変える（既存のプロジェクトのファイルを外す・書き換えるものは必ず）。

- **入れ方**: 手元だけ、またはキットを直しながら使うなら `file:`（既定）。リポジトリを人と共有していて `manifest.json` をコミットするなら `--embed`（または `file:` の変更をコミットしない）。
- **シナリオの置き場**:
  - 新規 → `--scaffold <名前>`（ゲームのコード `Assets/Scripts/<名前>.asmdef`、シナリオ `Assets/Tests/Scenarios/<名前>.Scenarios.asmdef`）。
  - 既存で、ゲームのコードが Assembly-CSharp にある → シナリオも asmdef にせず Assembly-CSharp に置く（asmdef からは Assembly-CSharp を参照できない）。`--scaffold` は付けない。
  - 既存で、ゲームのコードが asmdef にある → その asmdef を参照するシナリオの asmdef を手で作る。
- **重なるもの**: 元のブリッジ・ScenarioRunner は外す。プロジェクトにしか無いフック・シナリオは `[BridgeHooks]` / `[Scenario]` の形に書き直してプロジェクトに残す。
- **`--game <slug>`**: キットを育てるゲームなら付ける（ゲームの CLAUDE.md に企画書と worktree の場所、介入を記録する決まりが入る）。

## 3. 新規なら Unity のプロジェクトを作る

1. Unity の場所: Unity Hub の `%APPDATA%\UnityHub\secondaryInstallPath.json`（エディターの置き場）か `C:\Program Files\Unity\Hub\Editor\`。版は、ユーザーの指定 → ほかのゲームで使っていてキットで動いた版 → 入っている中の新しい LTS、の順に選ぶ。
2. 置き場: ユーザーのほかのプロジェクトと同じ場所（既存のプロジェクトがあるフォルダ）。決められなければ聞く。
3. テンプレート: `<Editor>/Data/Resources/PackageManager/ProjectTemplates/` の `.tgz`（3D なら `com.unity.template.3d-cross-platform-*`（URP）、2D なら `com.unity.template.2d-*`）。
4. 作る（数分。裏で流す）:
   ```bash
   "<Editor>/Unity.exe" -batchmode -quit -createProject "<パス>" -cloneFromTemplate "<テンプレート.tgz>" -logFile "<一時フォルダ>/create.log"
   ```
   終了コード 0 で `ProjectSettings/ProjectVersion.txt` があればよい。ログの `[Licensing::…] Error` は、プロジェクトができていれば気にしなくてよい。
5. `git init`（`.gitignore` / `.gitattributes` は次の install.py が作る）。

## 4. 入れる

```bash
python <キット>/install.py <パス> [--game <slug>] [--scaffold <名前>] [--embed]
```

出力の「注意:」を読み、対処するか報告に書く。入れ直しのときは、`--game` / `--scaffold` を省いても CLAUDE.md の節は前の中身を引き継ぐ。

## 5. Unity で確かめる

Unity が開いていなければ、そのプロジェクトの版のエディターで開く（ほかのプロジェクトを開いている Unity には触らない）:

```bash
"<Editor>/Unity.exe" -projectPath "<パス>" &      # 裏で起動。Temp/EditorBridge/heartbeat ができるまで待つ（初回は取り込みで数分）
```

ライセンス・サインインの画面が出て進まないときは、ユーザーに頼む。開いたら、以降はプロジェクトのフォルダで:

```bash
B=.claude/skills/unity-test/bridge.sh
bash $B status                                   # つながるか。compileFailed=False であること
```

- つながらない: `Tools/Agent Kit/Editor Bridge` が有効か、コンパイルエラーが無いか（`bash $B logs`）を見る。
- ダイアログで止まったら（`BLOCKED:`）、unity-test スキルの「ダイアログで止まったら」に従う。作ったばかりの URP のプロジェクトでは「URP Material upgrade」が出る（キットの既定で自動で押す）。
- テスト用シーンを作る（無ければ）:
  ```bash
  bash $B scene-new Assets/Scenes/Tests/T01_Smoke.unity
  bash $B add scene empty:ScenarioRunner
  bash $B component scene ScenarioRunner UnityAgentKit.ScenarioRunner
  bash $B save
  ```
- シナリオを 1 本流す: `bash .claude/skills/unity-test/run.sh T01 smoke`（`--scaffold` の見本。既存なら、そのプロジェクトで一番軽いシナリオを 1 本書いて流す）。
- `python .claude/skills/unity-test/lint.py` の結果（戻していない static の数）を控える。
- `ProjectSettings/AgentKitSettings.json` の `menuPrefixes` に、プロジェクトのメニューの頭を足す（あれば）。

## 6. 記録する

- キットを育てるゲームなら、企画書（worktree の `docs/games/<slug>.md`。そのゲームのブランチにだけある）の「進み具合」に「導入」を 1 行、導入でユーザーが手を出したこと（Unity を開いた・ダイアログを押した・決めてもらった）を「介入と困りごと」に書く。
- 導入の手順で困ったこと（このスキルや install.py の穴）は、このスキルの記録（`docs/records/*-install-into-project.md`）の「運用した結果」に足し、直せるならこの worktree で直す。
- ゲームのリポジトリで初めのコミットをする（ユーザーが望めば）。`.claude/`・CLAUDE.md・`.gitignore`・`.gitattributes`・`Packages/manifest.json`・`ProjectSettings/AgentKitSettings.json`・asmdef を含める。

## 報告

既存か新規か、入れ方（file: / embed）、作った・変えたファイル、確かめたこと（status・シナリオの PASS・lint の数）と確かめていないこと、ユーザーが手を出したことを短く伝える。
