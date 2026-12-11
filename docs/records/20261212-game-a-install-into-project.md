---
title: プロジェクトにキットを導入するスキル（既存・新規の両方）
game: game-a
kind: skill
targets:
  - .claude/skills/install-into-project/SKILL.md
  - install.py
  - claude/templates/
status: distilled
created: 2026-12-12
---

# プロジェクトにキットを導入するスキル（既存・新規の両方）

## なぜ追加したか

install.py はパッケージ・スキル・hook・設定をコピーするだけで、導入のときに要る判断と、そのあとの準備は手でしていた。新しいプロジェクトに入れる手順を書き出すと（新しいゲームを始める前の検討）、次がキットに無かった。

- Unity のプロジェクトを作る（版とテンプレートを選ぶ）、git の準備（Unity 用の `.gitignore` / `.gitattributes`）。
- ゲームのコードとシナリオを asmdef に分ける（asmdef のシナリオは Assembly-CSharp を参照できないので、最初に決めないとあとで困る）。
- テスト用シーンと ScenarioRunner、つながるかの確認、シナリオ 1 本。
- ゲームのリポジトリの CLAUDE.md（企画書の場所、介入を記録すること、キットを直す場所）。エージェントだけで進める場面では、これが無いと記録が抜ける。
- キットの運用（worktree・企画書）とのつなぎ。

既存のプロジェクトでは、元のデバッグ環境・別のブリッジとの重なり、`file:` か `--embed` か（リポジトリを共有しているか）、の判断が要る。どちらも「見て判断する」部分なのでスキルにし、毎回同じ部分は install.py に寄せる。

## 何を追加・変えたか

- キット本体の `.claude/skills/install-into-project/`: 調べる → 決める（ユーザーに確かめる）→ install.py → Unity での準備と確認 → 報告、の手順。新規なら Unity のプロジェクトを作るところから。
- install.py: `--game <slug>`（ゲームの CLAUDE.md に企画書と worktree の場所を書く）、`--scaffold <名前>`（ゲームとシナリオの asmdef）、Unity 用の `.gitignore` / `.gitattributes`（無いときだけ）、CLAUDE.md の節（無ければ足す）。
- `claude/templates/`: ゲーム用 CLAUDE.md の節、`.gitignore`、`.gitattributes`。

## 運用した結果

| 日付 | ゲーム | 起きたこと | 評価 |
|---|---|---|---|
| 2026-12-12 | game-a | 新規。Unity 6000.2.14f1 の URP テンプレートから batchmode で作成（約 3 分。ライセンスのエラーがログに出たが作成は成功）→ install.py `--game --scaffold` → エージェントがエディターを起動 → ブリッジは 8 秒でつながり、コンパイルエラーなし → テスト用シーン・ScenarioRunner → 見本シナリオ smoke が PASS。lint の指摘なし。ユーザーの介入は 1 回（URP Material upgrade のダイアログ） | 効いた |

## 問題と対策

- 作ったばかりの URP のプロジェクトで「URP Material upgrade」のダイアログが出て止まった → ダイアログを内容に応じて押す仕組みを作った（[20261212-game-a-dialog-press.md](20261212-game-a-dialog-press.md)）。キットの既定の決まりで自動で押す。
- スキルでは「エディターを開くのはユーザー」としていたが、エージェントが `Unity.exe -projectPath` で開けた。スキルを「開いていなければ開く。サインインなどで進まなければユーザーに頼む」に直した。
- Unity は `-createProject` のときに `.csproj` も作った（Preferences を触らなくてよかった）。ほかの版・テンプレートで同じかは未確認。
- テンプレートの `.gitattributes` が `* text=auto` だけで、`core.autocrlf=true` のマシンでは、クローンし直すと `.claude/skills/unity-test/*.sh` が CRLF になり bash で動かなくなるところだった（最初のコミットで git の警告に気づいた）→ `* text=auto eol=lf` と `*.sh` / `*.py` を LF に固定。
- まだ試していないこと: 既存のプロジェクト（元のデバッグ環境からの移行）、`--embed`、2D テンプレート、Unity が既に開いているときの手順。

## 汎用化（蒸留）

- 汎用の部分: すべて（導入スキル、install.py の `--game` / `--scaffold`、Unity 用の `.gitignore` / `.gitattributes`、CLAUDE.md の節のひな形）。
- ゲーム固有で外した部分: なし（ゲームの名前・パスは引数と企画書から入る）。記録から、まだ公開しない計画に触れた書き方を外した。
- 確かめたゲーム: game-a（新規。Windows、Unity 6000.2、URP）。既存のプロジェクトへの導入は未確認。
- develop へのマージ: distill/install-into-project の PR（distill/dialog-press のあと）。
