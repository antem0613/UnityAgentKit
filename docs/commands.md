# EditorBridge のコマンド

`bash .claude/skills/unity-test/bridge.sh <コマンド> [引数...]`。引数に空白を含むときは引用符で囲む。

## やりとり

- `Temp/EditorBridge/request.txt` に、1 行目 id、2 行目コマンド、3 行目以降に引数を 1 行ずつ書く（bridge.sh は一度 `.tmp` に書いて名前を変える）。
- エディターは 0.5 秒ごとに読み、`response-<id>.txt` に返す。先頭 5 行が見出し（`id` / `command` / 時刻 / `playing=… compiling=… compileFailed=…` / `---`）、6 行目から中身。
- `Temp/EditorBridge/heartbeat` を毎回書き換える（エディターが生きている合図）。
- 返事の末尾の `notes:` は、頼まれたこと以外にしたこと（ディスクから読み直した、ビルド一覧に足した、未保存の変更をバックアップして捨てた、メニューを止めた、など）。

## 一覧

| コマンド | 再生中 | 内容 |
|---|---|---|
| `ping` / `status` / `help` | 可 | 生きているか・状態（再生・コンパイル・エラー・開いているシーン・未保存か） |
| `batch <ファイル \| ->` | 可 | 1 行に 1 コマンドを順に実行する（`#` の行と空の行は飛ばす。ERROR で止まる。`play` `stop` `refresh` `reimport` `menu` `quit` は入れられない） |
| `quit` | 不可 | エディターを閉じる（未保存のシーンがあれば止めて理由を返す）。`editor.sh stop` が使う |
| `refresh` | 可 | 変更を取り込む（コンパイルが始まる） |
| `reimport <asset...>` | 不可 | 取り込み直す |
| `menu "<メニュー>"` | 不可 | `menuPrefixes` の頭で始まるメニューだけ |
| `open <scene>` | 不可 | 開く。未保存のシーンがあれば止めて理由を返す |
| `reload <scene>` | 不可 | ディスクから読み直す（未保存の変更はバックアップして捨てる） |
| `save` / `discard` | 不可 | 開いているシーンを保存 / 未保存の変更を捨てる（`Temp/EditorBridge/backup` に残す） |
| `play [scene] [reload]` | — | 再生する。ドメインリロードは省く（`reload` を付けるとする）。シーンをビルド一覧に足す |
| `stop` | 可 | 止める |
| `screenshot <png> [w h]` | 再生中だけ | ゲームの画面。バッチモードでは Game ビューが無いので、有効なカメラを直に描く（画面に重ねる UI も一緒に。既定 1600x900） |
| `shot <png> x y z tx ty tz [fov] [w] [h]` | 可（編集中に使う） | 一時的なカメラで (x,y,z) から (tx,ty,tz) を描く。シーンは変えない |
| `shot-prefab <prefab> <png> [yaw] [pitch]` | 可（編集中に使う） | Prefab だけを描く（yaw 0 は -Z 側から） |
| `where <name>` | 可 | 名前を含むオブジェクトの位置と外形 |
| `logs [keep]` / `clear-logs` | 可 | 前回からのログ（`keep` で消さない） |
| `hook <name> [args...]` | 再生中だけ | `[BridgeHooks]` クラスの `public static string Name(string[] args)` を呼ぶ |
| `memory [unload \| <Type>]` | 可 | 読み込まれているオブジェクトの数を型ごとに（unload: 解放して数え直す / 型名: その型の名前ごと） |

### 編集（再生中は不可。コマンドごとに保存）

`<target>` は `scene`（開いているシーン）か `Assets/...prefab`。

| コマンド | 内容 |
|---|---|
| `scene-new <path>` | 空のシーンを作って開く |
| `prefab-new <path> [元の Prefab] [variant=1]` | 空の Prefab・複製・バリアント |
| `add <target> <prefab \| empty[:名前] \| primitive:Cube> [parent= name= pos= rot= scale= world=1]` | 置く（同じ階層に同じ名前があれば `notes:` で知らせる。パスは最初のものに合い、ほかは `名前[1]` で指す） |
| `set <target> <path> <Component> <property> <value>` | 値を変える（`items[+]` で配列の末尾に足す。配列に `a, b, c` で中身ごと、`[]` で空に） |
| `component <target> <path> <Type> [remove]` | コンポーネントを足す・外す |
| `remove <target> <path>` | 消す |
| `get <target> [path] [Component] [property]` | 中身を見る |
| `asset-new <path> <型名 \| 元のアセット \| shader:<シェーダー名>>` | ScriptableObject を作る・アセットを複製する（元は `Assets/` か `Packages/`）・マテリアルを作る。ScriptableObject のクラスが同じ名前のファイル（`X.cs`）に無ければ作らない |
| `asset-set <asset[#sub]> <property \| importer.<property>> <value>` | アセットの値を変える。`importer.` で取り込みの設定（TextureImporter など）を変えて取り込み直す |
| `asset-get <asset> [property \| importer \| importer.<property>]` | アセットの中身・取り込みの設定を見る |
| `tile-set <target> <Tilemap のパス> <タイル \| null> <x,y> [x2,y2]` | 1 マスか矩形にタイルを置く・消す（Tilemap モジュールがあるとき） |
| `tile-rows <target> <パス> <左上 x,y> <凡例 c=タイル;...> <行...>` | 文字の地図で塗る（行は上から、`.` は消す、`_` はそのまま）。塗ったあと、その Tilemap の当たり判定の形を作り直す |
| `tile-get <target> <パス> [凡例]` | 置いてあるタイルを文字の地図で見る |

値の書き方は unity-edit-assets スキルの「set の値」。

## 組み込みのフック（再生中）

| フック | 内容 |
|---|---|
| `Run <名前...\|all>` / `Scenario` | シナリオを始める / 結果（run.sh が使う） |
| `Scenarios` | 登録されているシナリオ |
| `Tree [ルート] [深さ]` | 階層（有効か・コンポーネント・位置か UI の大きさ・文字） |
| `Find <名前の一部>` | 名前を含むオブジェクトのパスと位置 |
| `Bounds <パス>` | Renderer ごとのメッシュ・頂点数・外形 |
| `Overview x y z tx ty tz \| off` | 確認用のカメラを置く（`screenshot` で撮る） |
| `UIClick <ボタンの文字>` | uGUI のボタンを文字で探して押す（ぴったり合うものを先に。部分一致が複数なら押さずに候補を返す。押せないボタンは押さない） |
| `TimeScale [値]` | 時間の進み |
| `KeyDown <キー...>` / `KeyUp <キー...>` / `KeysRelease` | 仮のキーボードで押す・離す・全部離す（Input System があるとき。キーは `UnityEngine.InputSystem.Key` の名前） |
| `MouseClick <x> <y> [right]` / `MouseClickWorld <x> <y> <z> [right]` | 仮のマウスで、画面の座標（左下が 0,0）か、ワールドの点を Camera.main で写した所をクリックする。シナリオからは `AgentInput.Click` / `ClickWorld` |
| `PerfStart` / `PerfStop` | フレーム時間と GC を測り始める / 結果（フレーム数・平均・95%・最大の時間、1 フレームの GC の平均と最大、GC の回数）。シナリオからは `AgentPerf.Measure(秒, r => …)`。バッチモードは描画しないので、描画込みの時間は画面のエディターで |

## bridge.sh の終了コード

0 返事あり / 3 ダイアログで止まっている（Windows。`dialog-press` で押さなかったときも）/ 4 Unity が無い・1 分以上応答なし / 5 時間切れ（`BRIDGE_TIMEOUT`、既定 300 秒）

## ダイアログ（エディターに送らず、bridge.sh がその場で扱う。Windows だけ）

| コマンド | 内容 |
|---|---|
| `dialog` | 今出ているダイアログ（タイトル・ボタン・本文）。エディターが止まっていても使える |
| `dialog-press <ボタン> [タイトル] [--confirmed]` | そのボタンを押す（ダイアログに BN_CLICKED を送る。キー入力・マウスは使わない）。作業が消えうるボタン（Don't Save・Discard・Delete・Revert・Replace・Overwrite など）は `--confirmed` が要る |

- 返事を待つ間にダイアログが出たら、`claude/skills/unity-test/dialogs.json`（キットの既定）と `ProjectSettings/AgentKitDialogs.json`（プロジェクト）の決まりに合うものは自動で押して待ち続ける（1 回のコマンドで 5 回まで。出力に `AUTO-PRESSED:`）。決まりは `{"rules": [{"title": "…", "button": "OK", "why": "…"}]}`。`titleRegex`・`textContains` も使える。作業が消えうるボタンは、決まりに書いても押さない。
- 押したものは `Temp/EditorBridge/dialogs.log` に残る（日時・auto / agent / user-confirmed・タイトル・ボタン・本文）。

## エディターの起動・停止（editor.sh）

`bash .claude/skills/unity-test/editor.sh start [--gui] | stop | status`。`start` は既定でバッチモード（`-batchmode`。画面なし）で起動し、ブリッジがつながるまで待つ。版は `ProjectSettings/ProjectVersion.txt`、場所は `UNITY_EDITOR` → Unity Hub の置き場 → 既定の置き場。ログは `Logs/AgentKit-Editor.log`。`status` の返事に `batchmode: True/False` が入る。
