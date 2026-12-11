# 記録

スキル・ツール・パッケージを**なぜ足したか、使ってどうだったか、どう直したか**を残す。

- 1 つの変更のまとまりに 1 ファイル: `<YYYYMMDD>-<game>-<topic>.md`。
- `python tools/kit.py record <game> <topic> --title "…"` でひな形（[../templates/record.md](../templates/record.md)）から作る。
- `python tools/kit.py records` で一覧（状態つき）。
- やめたものも消さずに `status: retired` にして理由を書く。

状態の意味と書き方は [../operations.md](../operations.md#記録の書き方)。
