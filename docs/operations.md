# 運用ガイド: ゲームを作りながらキットを育てる

このキットは、実際にゲームを作りながら改良する。ゲームを作る中で困ったこと・うまくいったことを、そのゲームのブランチで直してみて、どのプロジェクトでも使える形に**蒸留**したものを `develop` に集め、十分に確かめたものを `main` に上げる。

## 計画は公開しない

どのゲームを作るか・目標・進み具合は、それぞれの人が手元で持つ（このリポジトリには入れない）。協力してくれる人も、作るゲームと進め方は自由。

- ゲームの企画書と記録: そのゲームのブランチ（`game/<slug>`。push しない）の `docs/games/<slug>.md`。ひな形は [templates/game.md](templates/game.md)。`python tools/kit.py worktree <slug>` が新しいゲームのブランチを作るときに置く。
- 目標・ロードマップなど全体の計画: リポジトリの根の `private/`（`.gitignore` で外してある）など、手元に置く。
- リポジトリに入るのは、ブランチ・記録・蒸留の決まりと、蒸留した記録（`docs/records/`）だけ。

## ブランチ

```
main ─────────────●──────────────────────●───────   安定版。develop で成果が出たものだけ（タグ vX.Y.Z）
                   \                    /
develop ────●───────●────●────●────●───●─────────   蒸留した汎用のスキル・ツール
             \          /    / \      \
distill/…     \   ●───●     /   \      \             蒸留の作業用（短命）
               \           /     \      \
game/babel      ●──●──●───●───────●──●───●──────    ゲームごとの試し（長命）
game/my-game          ●──●──●──────────●─────────
```

| ブランチ | 中身 | だれが・いつ | リモート |
|---|---|---|---|
| `main` | 安定版。他のプロジェクトに入れてよい版 | 昇格の条件（下）を満たしたら `develop` をマージ | 上げる |
| `develop` | 蒸留済みの汎用スキル・ツール・パッケージと、記録 | `distill/*`・`fix/*`・`docs/*` を PR でマージ | 上げる |
| `distill/<topic>` | `game/*` の変更を汎用にする作業 | `develop` から切り、PR（ひとりなら `--no-ff` でマージ）して消す | 上げる |
| `fix/<topic>`・`docs/<topic>` | 不具合の修正・文書だけの変更 | `develop` から切り、PR | 上げる |
| `game/<slug>` | そのゲームを作りながら直したキット（まだ汎用でないものを含む） | ゲームを作る作業の中で自由にコミット | **上げない** |

### ゲームのブランチはローカルだけ

`game/<slug>` はリモートに上げない。ゲーム固有のものや、まだ確かめていないものが混ざるため。ほかの人と共有できるのは、蒸留して `develop` に入れたものだけ。

- クローンしたら `python tools/kit.py setup` を一度流す。`core.hooksPath` が `.githooks` になり、`pre-push` が `game/*` の push を止める。
- 協力する人もそれぞれ手元に自分の `game/<slug>` を持つ。同じ名前でも中身は人ごとに違う。
- 手元にしか無いので、消えると試した変更と記録も消える。溜めずにこまめに蒸留する。
- ゲームのコミットはリモートに無いので、`cherry-pick -x` は使わない（参照が誰にも引けない）。出どころは記録に書く。

協力のしかた（PR の条件など）は [../CONTRIBUTING.md](../CONTRIBUTING.md)。

- ブランチ名の `<slug>` は、そのゲームの企画書 `docs/games/<slug>.md` の名前と同じ（英小文字とハイフン。例 `my-game`）。
- この文書の「master」は `main` のこと（リポジトリは `main` を使う）。

### ゲームのコードはキットに入れない

ゲームそのもの（Unity プロジェクト）は**別のリポジトリ**に置く。キットの `game/<slug>` ブランチに入るのは「キット側の変更」と「そのゲームでの記録」だけ。

ゲーム固有のフック・シナリオ・設定は、ゲームのプロジェクトに置く。キットに置くのは「別のゲームでも同じに使えるもの」か、それを目指して試しているもの。

## 作業場所（worktree）

ゲームごとに、キットの worktree を作り、ゲームのプロジェクトはその worktree のパッケージを `file:` で参照する。こうすると、ゲーム A のための試しの変更がゲーム B に漏れず、同時に進められる。

```powershell
python tools/kit.py worktree my-game          # ..\UnityAgentKit-worktrees\my-game に game/my-game を出す（無ければ作り、企画書のひな形を置く）
python ..\UnityAgentKit-worktrees\my-game\install.py F:\Games\MyGame --game my-game
```

- 本体のフォルダ（`F:\UnityAgentKit`）は `develop` / `main` / `distill/*` の作業に使う。
- worktree のキットを直すと、ゲームの Unity がそのまま取り込む（`claude/` の中身はコピーなので、直したら `install.py` を流し直す）。
- ゲームのプロジェクトの `.claude/` で直したスキルは、worktree の `claude/` に戻してからコミットする。

## 1 サイクル

```
① ゲームを作る ─▶ ② 困りごとを記録 ─▶ ③ game/<slug> で直す ─▶ ④ 運用して結果を追記
        ▲                                                          │
        └──── ⑦ develop を game/* に取り込む ◀── ⑥ develop へ ◀── ⑤ 蒸留
```

1. **ゲームを作る。** 作業はゲームのリポジトリで。エージェントはキットのスキル（unity-test など）を使う。
2. **困りごとを記録する。** 次のどれかが起きたら、その場でゲームの文書の「介入と困りごと」に 1 行書く。
   - ユーザーが手を出した（ダイアログを押した、Unity を再起動した、手で配置した、指示を言い直した）。
   - エージェントが同じ失敗を繰り返した、遠回りした、確認に時間がかかった。
   - スキルの手順が状況に合わなかった、無かった。
3. **`game/<slug>` で直す。** スキル・ツール・パッケージを直す（足す）。同時に**記録**（[records/](records/)）を作る:
   ```powershell
   python tools/kit.py record my-game ui-click-by-label --title "UI をラベルで押すフック"
   ```
   記録には「なぜ足したか」を、変更を入れる前に書く。コミットは記録と一緒にする。
4. **運用して結果を追記する。** 使ってみてどうだったか（効いた・効かなかった・副作用）を、記録の「運用した結果」に日付付きで足す。問題が出たら「問題と対策」に書き、直す。
5. **蒸留する。** 別のゲームでも役に立つと分かったら（目安は下）、本体のフォルダで `develop` に切り替え、Claude Code に「game/<slug> を蒸留して」と頼む（スキル [distill-game-branch](../.claude/skills/distill-game-branch/SKILL.md)。`develop` でだけ使う）。手でするなら:
   ```powershell
   python tools/kit.py candidates my-game           # develop に無いコミットと、蒸留していない記録
   git switch -c distill/ui-click-by-label develop
   git cherry-pick --no-commit <game/my-game のコミット>   # そのまま使えるとき。ゲーム固有なら書き直す
   git show game/my-game:docs/records/<記録> > docs/records/<記録>
   ```
   記録の `status` を `distilled` にし、「汎用化」に何を外したか書く。`CHANGELOG.md` の「未リリース」に 1 行足す。
6. **`develop` へ入れる。** `python tools/kit.py check-generic`（ゲームの名前が残っていないか）と、C# を変えたなら `python tools/check_compile.py <Unity プロジェクト>` を通す。リモートがあれば push して `develop` 向けの PR、ひとりなら `git switch develop; git merge --no-ff distill/<topic>`。`distill/<topic>` は消す。
7. **`develop` を `game/*` に取り込む。** 動いているゲームのブランチで `git merge develop`。試していた版と蒸留した版がぶつかったら、蒸留した版を残す。

`python tools/kit.py status` で、各ゲームのブランチに蒸留していない変更がどれだけあるか、記録の状態ごとの数が見える。

### 蒸留の目安

ゲームの本数は問わない。1 本のゲームで効いたものでも、次を満たせば蒸留してよい。

- 使った結果が記録の「運用した結果」にある（効いた、と書ける）。
- ゲームの名前・型・シーン名を知らずに書ける。
- 既定の動きを変えるなら、`AgentKitSettings` で戻せる。
- 記録の「確かめたゲーム」に、どのゲームで確かめたかを書く（ほかのゲームで使ったら、蒸留したあとでも結果を足す）。

### `main` へ上げる条件

次をすべて満たしたら、`develop` を `main` にマージしてタグを打つ（`vX.Y.Z`。パッケージの `package.json` の `version` と `CHANGELOG.md` をそろえる）。

- `develop` に入った蒸留のそれぞれが、**入れたあと 1 本以上のゲームで実際に使われ**、記録に結果が書いてある。
- `tools/check_compile.py` が通り、実際の Unity で `bridge.sh status` と、シナリオ 1 本が通る。
- README・docs/commands.md・スキルの SKILL.md が中身と合っている。
- 目安の区切り: AI 駆動のゲームが 1 本終わるごと、またはユーザーと作るゲームの節目ごと。

## 介入を数える

ゲームを作っていて、ユーザーが手を出したこと（ダイアログを押した・Unity を再起動した・手で直した・指示を言い直した）は「介入」として、そのゲームの企画書の「介入と困りごと」に書く。介入はキットの穴の候補で、蒸留の根拠になる。AI だけで作るゲームなら、介入の数を減らすことがキット改良のいちばん分かりやすい成果になる。

## 記録の書き方

- 1 つのスキル・ツール・変更のまとまりに 1 ファイル。`docs/records/<YYYYMMDD>-<game>-<topic>.md`（ゲームのブランチで別々に作っても名前がぶつからない）。
- `<game>` と `game:` 欄には、企画書の `public_name`（公開するときの名前。`kit.py worktree` が `game-xxxx` を入れる）を使う。ゲームの本当の名前は、記録・コミットのメッセージ・PR に書かない（`kit.py check-generic` が止める）。
- ひな形は [templates/record.md](templates/record.md)。`tools/kit.py record` が作る。
- 状態（`status`）:

  | 値 | 意味 |
  |---|---|
  | `trial` | ゲームのブランチで試している |
  | `adopted` | そのゲームでは定着した（まだ汎用でない） |
  | `distilled` | 汎用にして `develop` に入れた |
  | `released` | `main` に入った |
  | `retired` | やめた（理由を書いて残す。消さない） |

- うまくいかなかったもの・やめたものも残す。同じ試みを繰り返さないため。
- ゲームの企画書（`docs/games/<slug>.md`）は、そのゲームのブランチにだけ置く（手元に残る。蒸留では持ってこない。`kit.py check-generic` が止める）。

## コミット

- 先頭に場所を付ける: `[<slug>] run.sh: …`、`[distill] …`、`[docs] …`。
- 記録とその変更は同じコミットにする。
- 文末の決まり（Co-Authored-By など）はエージェントの設定に従う。

## 振り返り

ゲームの節目（MVP・完成）ごとに [templates/retro.md](templates/retro.md) で振り返りを書き、`docs/games/<slug>.md` の末尾に足す。数える項目: 介入回数、リロード回数とその合計時間、シナリオの数と FAIL の原因、足した・やめたスキル。
