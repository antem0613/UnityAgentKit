# ゲームの企画書

ゲームの企画書と運用の記録（`<slug>.md`）は、**そのゲームのブランチ（`game/<slug>`）にだけ置く**。ゲームのブランチは push しないので、企画書もリモートには上がらない。`develop`・`distill/*`・`main` にはこの README だけを置く。

- 新しいゲームは `python tools/kit.py worktree <slug>` で、ブランチ・worktree・企画書のひな形（[../templates/game.md](../templates/game.md)）ができる。
- 決まりは [../operations.md](../operations.md)。
