# 協力のしかた

UnityAgentKit は、ゲームを作りながら育てるキット。自分のゲームでキットを使い、そこで直したものを `develop` に持ち寄る形で協力してもらう。運用の全体は [docs/operations.md](docs/operations.md)。

## はじめに

```powershell
git clone <このリポジトリ>
cd UnityAgentKit
git switch develop
python tools/kit.py setup     # game/* を push させない hook を有効にする（クローンごとに一度）
```

## リモートにあるブランチ

| ブランチ | 中身 | 入れ方 |
|---|---|---|
| `main` | 安定版 | メンテナーが `develop` から昇格の PR を作る |
| `develop` | 蒸留済みの汎用スキル・ツール | 下の作業ブランチから PR |
| `distill/<topic>` | ゲームで試したものを汎用にしたもの | `develop` から切る → PR |
| `fix/<topic>` | 不具合の修正 | `develop` から切る → PR |
| `docs/<topic>` | 文書だけの変更 | `develop` から切る → PR |

**`game/<slug>` はリモートに上げない。** ゲームのブランチは、それぞれの人が自分の手元で自分のゲームのために使う試しの場所。ゲーム固有のものや、まだ確かめていないものが混ざるので共有しない（`.githooks/pre-push` が止める）。共有したいものは蒸留して `distill/<topic>` で出す。

ゲームのブランチは手元にしか無いので、消えると試した記録も消える。溜めずにこまめに蒸留する。

## 蒸留して出す

Claude Code を使うなら、本体のフォルダで `develop` に切り替えてから「game/<slug> を蒸留して」と頼む（スキル [distill-game-branch](.claude/skills/distill-game-branch/SKILL.md)）。手でするときも同じ手順:

1. `python tools/kit.py candidates <slug>` で、develop にまだ無い変更と記録を見る。
2. `git switch -c distill/<topic> develop`。変更を入れ直す（ゲーム固有の部分を外す）。`cherry-pick -x` は使わない（ゲームのコミットはリモートに無い）。
3. 記録（`docs/records/<YYYYMMDD>-<game>-<topic>.md`）を持ってきて `status: distilled` にし、「汎用化」を埋める。
4. `CHANGELOG.md` の「未リリース」に 1 行。
5. `python tools/kit.py check-generic` と、C# を変えたなら `python tools/check_compile.py <Unity プロジェクト>`。
6. push して `develop` 向けの PR。

## PR の条件

- [ ] 向き先は `develop`（`main` 向けはメンテナーの昇格だけ）。
- [ ] スキル・ツール・パッケージを足す・変えるなら、**記録がある**（なぜ足したか・運用した結果・問題と対策）。結果が 1 本のゲームだけなら、そう書く。
- [ ] ゲームの名前・型・シーン名が無い（`kit.py check-generic`）。記録には企画書の `public_name` を使う。
- [ ] C# を変えたら `check_compile.py` が通る。`Packages/` に足したファイルの `.meta` がある。
- [ ] `CHANGELOG.md` の「未リリース」、必要なら `README.md` / `docs/commands.md` / `SKILL.md` を直した。
- [ ] 文書は日本語。
- [ ] 1 つの PR に 1 つのまとまり。

マージはメンテナーのレビューのあと、マージコミットで（`develop` の歴史で蒸留の単位が見えるように）。

## 自分のゲームで使う

- 自分のゲームのブランチは `python tools/kit.py worktree <slug>` で作る（ブランチ・worktree・企画書のひな形 `docs/games/<slug>.md` ができる）。企画書はそのゲームのブランチにだけ置き、PR には含めない（計画は公開しない。`kit.py check-generic` が止める）。
- 作るゲームのジャンル・本数・進め方は自由。
- ゲームのコードはこのリポジトリに入れない。

## ライセンス

[MIT](LICENSE)。PR で出したものは、同じ MIT ライセンスで提供したものとして扱う。他人のコードを持ち込むときは、MIT と両立するライセンスか確かめ、出どころを記録に書く。

## 記録の書き方

[docs/operations.md の「記録の書き方」](docs/operations.md#記録の書き方)。うまくいかなかったもの・やめたものの記録も歓迎（`status: retired`）。同じ試みを繰り返さないため。
