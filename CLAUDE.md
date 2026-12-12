# UnityAgentKit で作業するエージェントへ

このリポジトリは、Unity でゲームを作るときに AI が使うスキルとツールのキット。ゲームを作りながら改良する。運用の決まりの正本は [docs/operations.md](docs/operations.md)。

## まず確かめる

- 今のブランチ（`git branch --show-current`）。ブランチで、してよいことが違う:
  - `game/<slug>`: そのゲームのための試し。自由に直してよい。直したら記録を書く。**リモートに push しない**（`.githooks/pre-push` が止める）。
  - `distill/<topic>`: ゲームの変更を汎用にする。ゲームの名前・型・シーン名を残さない（`python tools/kit.py check-generic`）。
  - `develop`: 機能は `distill/*`・`fix/*` から入れる（リモートがあれば PR）。蒸留はスキル `distill-game-branch` の手順で、`develop` にいるときだけ始める。
  - `main`: 直接コミットしない。昇格の条件（operations.md）を満たしたときだけ `develop` をマージする。ユーザーに確かめてから。
- `python tools/kit.py status` で、各ゲームのブランチの状態が見える。
- `git config core.hooksPath` が `.githooks` でなければ `python tools/kit.py setup`。
- 協力のしかたと PR の条件は [CONTRIBUTING.md](CONTRIBUTING.md)。push と PR はユーザーに確かめてから。

## 変えるときの決まり

- スキル・ツール・パッケージを足す・変えるときは、**先に記録を作って「なぜ追加したか」を書く**（`python tools/kit.py record <game> <topic> --title "…"`）。記録と変更は同じコミットにする。
- 使った結果（効いた・効かなかった・副作用）が分かったら、記録の「運用した結果」に日付付きで足す。やめたものは消さず `status: retired` にして理由を書く。
- ゲームを作っていてユーザーが手を出したら（ダイアログを押した・Unity を再起動した・言い直した）、`docs/games/<slug>.md` の「介入と困りごと」に 1 行足す（そのゲームのブランチで）。
- ゲーム固有のもの（フック・シナリオ・設定）はキットに入れず、ゲームのプロジェクトに置く。
- コミットの先頭に場所を付ける: `[<slug>]`、`[distill]`、`[docs]`。
- C# を変えたら `python tools/check_compile.py <Unity プロジェクト>` で確かめる。Packages の `.meta` はコミットする。
- 文書は日本語。README・docs/commands.md・SKILL.md を中身と合わせる。

## 構成

- `Packages/com.unityagentkit.bridge/` Unity パッケージ
- `claude/` Claude Code 用のスキルと hook（install.py がゲームの `.claude/` にコピー）
- `docs/operations.md` 運用、`docs/records/` スキル・ツールの記録（蒸留済み）、`docs/templates/` ひな形
- 計画（目標・ロードマップ・ゲームの企画書）は公開しない: 企画書は各 `game/<slug>` の `docs/games/<slug>.md`、全体の計画は `private/`（.gitignore）。develop・distill・main に入れない
- `tools/kit.py` 運用の補助、`tools/check_compile.py` Unity なしのコンパイル
- `.claude/skills/` このリポジトリで使うスキル（distill-game-branch、install-into-project）。`claude/skills/` はゲームに入れるスキルで別物
- `.githooks/pre-push` game/* の push を止める
