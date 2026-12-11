---
name: distill-game-branch
description: UnityAgentKit リポジトリで、ゲームのブランチ（game/<slug>）で試したスキル・ツール・パッケージの変更を、どのプロジェクトでも使える形にして develop に入れる（蒸留）。develop ブランチにいるときだけ使う。「蒸留して」「game/… の変更を develop に持ってきて」「汎用にして」と言われたとき、`kit.py status` で未蒸留が溜まっているときに使う。
---

# ゲームのブランチから蒸留する

ゲームのブランチ（`game/<slug>`）はローカルだけにあり、リモートに上げない。ほかの人と共有できるのは、ここで蒸留して `develop` に入れたものだけ。決まりの正本は [docs/operations.md](../../../docs/operations.md) と [CONTRIBUTING.md](../../../CONTRIBUTING.md)。

```bash
K="python tools/kit.py"
```

## 0. 始める前に（満たさなければ止まって理由を言う）

1. **今のブランチが `develop` であること。** `git branch --show-current` が `develop` でなければ、何も変えずに止める（`game/*` の worktree の中や `main` で頼まれたら、「本体のフォルダで develop に切り替えてから」と伝える）。
2. 作業ツリーがきれいなこと（`git status --short` が空）。
3. リモートがあれば `develop` を最新にする: `git pull --ff-only`。失敗したら止めてユーザーに知らせる。
4. hook が有効なこと: `git config core.hooksPath` が `.githooks`。違えば `$K setup`。

## 1. 候補を選ぶ

```bash
$K status                 # どのゲームのブランチに未蒸留が溜まっているか
$K candidates <slug>      # develop に無いコミット（とファイル）と、trial / adopted の記録
```

候補ごとに、記録（`git show game/<slug>:docs/records/<file>`）とコミットの中身（`git show <sha>`）を読み、次で分ける。

| 判断 | 目安 | すること |
|---|---|---|
| 蒸留する | 使った結果が記録にあり効いた / ゲームの名前・型・シーン名を知らずに書ける / 既定の動きを変えても設定で戻せる（ゲームの本数は問わない。1 本でよい） | 下へ進む |
| まだ | 試し始めたばかりで、結果が記録に無い | 残す（記録の status は触らない） |
| 蒸留しない | そのゲームでしか意味がない | ユーザーに「ゲームのプロジェクトへ移すのがよい」と伝える |

選んだ候補と判断をユーザーに見せて、どれを蒸留するか確かめる（1 回の蒸留は 1 つのまとまり = 1 つの `distill/<topic>`）。

## 2. distill ブランチを切って入れる

```bash
git switch -c distill/<topic> develop
```

- そのまま使える変更: `git cherry-pick --no-commit <sha>`（`-x` は付けない。ゲームのコミットはリモートに無いので、参照が誰にも引けない。出どころは記録に書く）。
- ゲーム固有の部分があるもの: 手で書き直す。ゲームの名前・型・シーン名・パスを、引数・設定（`AgentKitSettings`）・`[BridgeHooks]` の差し替えに置き換える。
- ゲームの企画書（`docs/games/<slug>.md`）は持ってこない（計画は公開しない。手元の記録）。記録（`docs/records/`）に、ゲームの未公開の仕様や計画が書いてあれば、持ってくるときに消す。

## 3. 記録を持ってくる

```bash
git show game/<slug>:docs/records/<file> > docs/records/<公開する名前のファイル>
```

- **ゲームの名前を伏せる。** ファイル名と `game:` 欄、本文のゲームの名前（slug・タイトル）を、企画書の `public_name`（無ければユーザーと決めて企画書に書く）に置き換える。コミットのメッセージと PR の本文にも本当の名前を書かない（「ゲームのブランチ」と書く）。
- `status: distilled` にする。
- 「汎用化（蒸留）」を埋める: 汎用の部分 / 外したゲーム固有の部分 / 確かめたゲーム/ develop へのマージ（PR かコミット）。
- 「運用した結果」はそのまま残す（なぜ足したかの根拠）。

## 4. 文書をそろえる

- `CHANGELOG.md` の「未リリース」に 1 行。
- コマンド・フックを足したなら `docs/commands.md`、スキルの手順が変わったなら `claude/skills/*/SKILL.md`、使い方が変わったなら `README.md`。

## 5. 確かめる

```bash
$K check-generic                                  # 公開する場所にゲームの名前（public_name 以外）・計画のファイルが無いか（0 でないなら直す）
python tools/check_compile.py <Unity プロジェクト>   # C# を変えたとき。プロジェクトは docs/games/<slug>.md の project か、ユーザーに聞く
```

`Packages/` にファイルを足したら、その `.meta` もあること。シェルスクリプト・Python は、ゲームのプロジェクトに `install.py` で入れ直して 1 回動かせるなら動かす（できなければ、確かめていないと報告に書く）。

## 6. コミットして develop へ

```bash
git add -A
git commit -m "[distill] <何を汎用にしたか>"     # 本文に、出どころのゲームと記録のファイル名
```

- **リモートがある（共同開発）**: `git push -u origin distill/<topic>` して develop 向けの PR を作る（本文は .github/pull_request_template.md に沿う）。push と PR は外に出る操作なので、**先にユーザーに確かめる**。マージは PR の上で。
- **リモートが無い（ひとり）**: `git switch develop && git merge --no-ff distill/<topic> && git branch -d distill/<topic>`。

どちらでも、最後は `develop` に戻っておく。

## 7. ゲームのブランチに戻す

develop に入ったら（PR ならマージされて `git pull` したら）、蒸留したゲームのブランチに取り込む。worktree があればその中で:

```bash
git -C <worktree> merge develop    # パスは $K status の worktree 列
```

試していた版と蒸留した版がぶつかったら、蒸留した版を残す（ゲーム固有の残りは、ゲームのプロジェクト側へ）。ほかの動いているゲームのブランチにも取り込むかはユーザーに聞く。

## 報告

蒸留したもの・見送ったもの（理由）・確かめたこと / 確かめていないこと・PR の URL かマージしたコミットを短く伝える。
