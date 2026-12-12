# 使うときに知っておくこと

README から分けた、道具の細かい前提と設定。

## 道具が前提にしていること

- **ブリッジの再生はドメインリロードを省く**（待ちを短くするため）。static は前の再生の値のまま残る。static を持つクラスに次を入れておくと、リロードしたときと同じに始まる。`lint.py` が戻していない static を挙げる（わざと残すものは `.claude/agentkit-lint-keep.txt` に書く）。
  ```csharp
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
  static void ResetPlayStatics() { Instance = null; s_All.Clear(); Changed = null; }
  ```
- **プロジェクトのメニュー・ビルダーをブリッジから実行するとき**は、ダイアログで止まらないよう、シーンを切り替える前に `EditorGuards.ConfirmLeaveScenes()`、手で直したアセットを戻すときは `EditorGuards.ConfirmOverwrite("…")` を通す。実行してよいメニューは `menuPrefixes` に入れる。
- **シーン・Prefab の YAML の直接編集**は、同梱の hook が止める（設定は `.claude/settings.json`）。

## 設定（ProjectSettings/AgentKitSettings.json）

| 項目 | 既定 | 内容 |
|---|---|---|
| `menuPrefixes` | `["Tools/"]` | `menu` コマンドで実行してよいメニューの頭 |
| `testScenesDir` | `Assets/Scenes/Tests` | テスト用シーンのフォルダ（run.sh がシーンを探す） |
| `excludeTestScenesFromBuild` | `false` | テスト用シーンをプレイヤーのビルドから外す（ビルドの処理を差し替えるので、ほかで差し替えているならオフ） |
| `addPlayedSceneToBuild` | `true` | `play` のとき、そのシーンをビルド一覧に足す（Netcode などのダイアログを防ぐ） |

## 注意

- **Unity を開いている間、ドメインリロードが遅くなっていく。** Unity の文字表示が、リロードのたびに OS フォントの FontAsset・Material・Atlas（DontSave）を溜めて解放しない（Unity 6000.2 で確認。1 回で 14 個）。数百回で 1 回が 1 分を超える。`bridge.sh memory FontAsset` で溜まり具合が見える。`memory unload` でも消えない。直るのは Unity の再起動だけ。`run.sh` は直前のリロードが 20 秒を超えると警告を出す。
- 同じプロジェクトを 2 つの Unity で開けないので、エディターは 1 つを使う。ユーザーが開いていればそれを、無ければ `editor.sh start` でバッチモード（画面なし）のエディターを起動して同じに使う（ブリッジ・再生・シナリオ・スクショ・ビルドとも動く。Unity 6000.2 で確認）。
- コマンドは 0.5 秒ごとに読むので、1 往復に 1 秒近くかかる。多く送るときは `batch` でまとめる。
