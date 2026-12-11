<!-- agentkit:begin（UnityAgentKit の install.py が足した節。入れ直すとこの節だけ書き換わる） -->
## Unity Agent Kit

このプロジェクトは UnityAgentKit で、開いている Unity エディターを操作して作る・確かめる。

- 変更を確かめる: スキル `unity-test`（コンパイル → 読む → 再生しないスクショ → 関係するシナリオだけ、の順に安い方法から）。
- シーン・Prefab・アセットを作る・直す: スキル `unity-edit-assets`（.unity / .prefab の YAML を直接書き換えない）。
- static は再生のはじめに戻す（`ResetPlayStatics`）。`python .claude/skills/unity-test/lint.py` で確かめる。
{scaffold}
### キットを育てる（{game}）

このゲームはキットを改良しながら作っている（区分: {mode}）。

- 企画と記録: `{game_doc}`
- キットを直す場所: `{worktree}`（ブランチ `game/{game}`。push しない）
- **ユーザーが手を出したら**（ダイアログを押した・Unity を再起動した・手で直した・指示を言い直した）、企画書の「介入と困りごと」に 1 行足す。エージェントが同じ失敗を繰り返した・遠回りしたときも書く。
- キットのスキル・ツールを直すときは、上の場所で `python tools/kit.py record {game} <topic> --title "…"` で記録を作り、「なぜ追加したか」を先に書く。直したら `python {worktree_install} <このプロジェクト>` で入れ直す。
- このプロジェクトの `.claude/skills/` を直接直さない（入れ直すと消える）。キットの側で直す。
<!-- agentkit:end -->
