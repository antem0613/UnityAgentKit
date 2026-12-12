# キットを改良する

ブランチと記録の決まりは [operations.md](operations.md)。ここはコードを直すときの技術的なメモ。

## 進め方

1. 使っているプロジェクトに `install.py <プロジェクト>`（既定の `file:` 参照）で入れておくと、`Packages/` の C# を直せば Unity がそのまま取り込む。
2. スキル・スクリプト（`claude/`）はプロジェクトの `.claude/` にコピーされているので、キットで直したら `install.py` をもう一度流す（設定は上書きしない）。プロジェクトの `.claude/` で直したものは、キットに戻してからコミットする。
3. プロジェクト固有のもの（そのゲームのフック・シナリオ・lint で残す static・メニューの頭）はキットに入れない。キットには「どのプロジェクトでも同じに使えるもの」だけを置く。

## Unity を使わずにコンパイルを確かめる

Unity が作った、どれかのプロジェクトの `.csproj` から参照（HintPath）を借りて、キットだけをビルドする。

```bash
# 例: Unity プロジェクト P の Assembly-CSharp-Editor.csproj の参照を使う
python tools/check_compile.py <Unity プロジェクトのパス>
```

ゲームの C# は `python tools/check_compile.py <Unity プロジェクトのパス> --game`（ゲームに入れたスキルの `compile.py` と同じ。Unity が作った .csproj をそのままビルドし、まだ取り込まれていない .cs の名前を出す）。

出力の最後に `0 エラー`（`0 Error(s)`）が出ればよい。Unity のバージョンごとに API が違うので、最後は実際の Unity で確かめる。

## .meta

`Packages/com.unityagentkit.bridge` の `.meta` はコミットする。スクリプトの GUID が変わると、シーンに置いた `ScenarioRunner` の参照が切れる（`file:` と `--embed` の切り替え、別のマシンでも同じ GUID にするため）。ファイルを足したら、Unity が作った `.meta` もコミットする。

## 構成の考え方

- **やりとりはファイル。** ソケットやサーバーを立てない。エディターが止まっていても、ファイルは残るので、bridge.sh が heartbeat とウィンドウを見て理由を判断できる。
- **ダイアログを出さない。** ブリッジから来た処理は、ダイアログを出す代わりに止めて理由を返す（`EditorGuards.FromBridge`）。どうしても出たものは、Windows では `unity-windows.ps1` が `#32770` のウィンドウを見つけ、ボタンの名前を返す（押さない）。
- **再生でドメインリロードを省く。** `play` は `EnterPlayModeOptions` を一時的に変え、再生が終わったら元に戻す（SessionState に前の値を持つので、途中でリロードが起きても戻る）。ユーザーが手で再生するときは今までどおり。
- **シナリオは属性で登録。** 辞書に手で足す方式は、足し忘れと書き写しの古さが出たので、`[Scenario]` と型の走査にした。走査は初回だけ（型はドメインリロードまで変わらない）。
- **フックも属性で。** `[BridgeHooks]` を付けたクラスの `public static string X(string[])`。プロジェクトのフックとキットのフックが同じ名前なら、先に見つかった方（順番は決まらない）になるので、名前を重ねない。

## これからの候補

- ブリッジのコマンド・シナリオのテストを、空の Unity プロジェクトで流す仕組み（CI）。
- macOS / Linux でのダイアログの検出。
- `hook` を編集中にも呼べるようにする（再生しない確認を増やす）。
- 2 つのインスタンスをつなぐテスト（Netcode のマルチプレイヤー）の手順の一般化（Multiplayer Play Mode / ParrelSync）。
