---
name: unity-edit-assets
description: Unity のシーン（.unity）・Prefab（.prefab）・データアセット（ScriptableObject・マテリアル）を、開いている Unity エディターの EditorBridge コマンドで作る・直す。オブジェクトを置く・動かす・コンポーネントを足す・値を変える・Prefab やアセットを新しく作るとき、「シーンに置いて」「Prefab にして」「値を変えて」と言われたとき、新しい機能を実装してその見た目や配置をアセットとして残すときに使う。.unity / .prefab を YAML として直接書き換えない。
---

# シーン・Prefab・アセットを作る・直す

作ったものは、コードで毎回組み立てるのではなく、**Prefab やシーンのオブジェクト、データアセットとして残す**。コードは、そのアセットを参照して動かすだけにする。

- 繰り返し置くもの、あとから生成するものは Prefab にする。シーンにはその Prefab のインスタンスを置き、シーンごとの違いは上書き（オーバーライド）で持つ。
- エディタースクリプトで Prefab やシーンを組み立てる「ビルダー」を新しく書かない。一度きりの作業は、下のコマンドで直接作る。既存のビルダーを使うのは、ユーザーに頼まれたときか、同じものを大量に作り直すときだけ。
- 見た目の調整値（色・大きさ・位置・余白）をコードの定数に書かない。Prefab・シーン・ScriptableObject のフィールドに置く。

## 直接書き換えない

.unity / .prefab の YAML を Edit・Write・sed・リダイレクトなどで書き換えない（PreToolUse の hook で止まる）。参照（fileID・guid）が壊れやすく、開いているシーンなら Unity の「ディスク上で変わった」ダイアログの原因になる。読むだけ（grep・cat・Read）は構わない。

どうしても YAML を直す必要があるとき（コマンドで扱えない項目など）は、理由を添えてユーザーに確認する。

## コマンド

```bash
B=.claude/skills/unity-test/bridge.sh
bash $B help
```

`<target>` は `scene`（いま開いているシーン）か、Prefab のパス（`Assets/...prefab`）。変更はコマンドごとにすぐ保存される（シーンも Prefab も）。再生中は編集できない。

多く作るときは、コマンドを 1 行に 1 つずつファイルに書いて `bash $B batch <ファイル>` で送ると、1 つずつ送るより 10 倍ほど速い（ERROR の行で止まり、どこまでできたかを返す）。止まったら、直した行から後ろだけを流し直す（最初から流すと、できていた `add` がもう一度効いて同じ名前のものが 2 つになる。そのときは `notes:` に出る）。ScriptableObject は 1 つのクラスを同じ名前のファイル（`X.cs`）に置く（そうでないと `asset-new` が作らない）。

| コマンド | 内容 |
|---|---|
| `scene-new <Assets/...unity>` | 空のシーンを作って保存し、開く |
| `prefab-new <Assets/...prefab> [元の Prefab] [variant=1]` | 空の Prefab を作る。元を渡すとその複製、`variant=1` ならバリアント |
| `add <target> <Prefab のパス \| empty[:名前] \| primitive:Cube など> [parent= name= pos= rot= scale= world=1]` | 置く。Prefab を渡すとリンクを保ったインスタンスになる |
| `set <target> <パス> <コンポーネント> <プロパティ> <値>` | 値を変える |
| `component <target> <パス> <型> [remove]` | コンポーネントを足す・外す |
| `remove <target> <パス>` | オブジェクトを消す |
| `get <target> [パス] [コンポーネント] [プロパティ]` | 中身を見る（パスなしで階層、パスだけで Transform とコンポーネント一覧） |
| `open <シーン>` / `save` / `discard` | シーンを開く・保存・未保存の変更を捨てる |
| `asset-new <Assets/...asset> <型名 \| 元のアセットのパス \| shader:<シェーダー名>>` | データアセット（ScriptableObject）を作る。元のパス（`Assets/` か `Packages/`）を渡すとその複製。`shader:Universal Render Pipeline/Unlit` のようにするとマテリアル（`.mat`） |
| `asset-set <アセット[#サブアセット]> <プロパティ> <値>` | データアセット・マテリアルの値を変える（set と同じ書き方）。`importer.<プロパティ>` で取り込みの設定を変えて取り込み直す（例: `asset-set Assets/Art/A.png importer.spriteMode 1` で Sprite を Single に） |
| `asset-get <アセット> [プロパティ \| importer]` | データアセットの中身・取り込みの設定を見る |
| `tile-set <target> <Tilemap のパス> <タイル \| null> <x,y> [x2,y2]` | 1 マスか矩形にタイルを置く・消す |
| `tile-rows <target> <パス> <左上 x,y> <凡例 c=タイル;...> <行...>` | 文字の地図で塗る（行は上から 1 行ずつ y が下がる。`.` は消す、`_` はそのまま。空白は引数の頭で落ちるので使わない） |
| `tile-get <target> <パス> [凡例]` | 置いてあるタイルを文字の地図で見る |
| `menu "<メニューのパス>"` | プロジェクトのメニューを実行する（許すメニューは `ProjectSettings/AgentKitSettings.json` の `menuPrefixes`） |

### パス

- `Root/Child/Leaf` のように `/` でたどる。同じ名前が並ぶときは `Name[1]`（0 から）。
- Prefab の中では、ルート自身は `.`、子は `Ball` のようにルートからのパスで書く。

### set の値

- Transform: `position` `euler` `rotation` `scale`（ローカル）、`worldposition` `worldeuler`、`parent <パス>`、`sibling <番号>`
- GameObject: `active` `name` `tag` `layer`（名前か番号）
- それ以外はシリアライズされたフィールド名。`m_` は省ける（`mass` → `m_Mass`）。Inspector の表示名ではなく、フィールドの名前を使う。分からなければ `get <target> <パス> <コンポーネント>` で一覧を見る。
- 配列の末尾に足すときは `items[+]`（長さを 1 増やして、最後の要素に値を入れる）。`items.Array.data[2]` で途中の要素。`a, b, c` を渡すと中身ごと入れ替え、`[]` で空にする（要素が 1 つの値のとき。ベクトル・色は要素ごとに）。
- 書き方: 数・`true/false`・列挙は名前か番号・色は `#RRGGBB(AA)` か `r,g,b[,a]`（正確な値は後者）・ベクトルは `x,y,z`・配列の長さは `<field>.Array.size`・参照は `null` / `Assets/...` のパス（サブアセットは `#名前`）/ `path:<同じシーンか Prefab の中のパス>`

## 手順

1. `get` / `asset-get` で今の中身を見る。
2. まとめて変える。Prefab の中身は Prefab に、シーンごとの違いはシーンのインスタンスに入れる。
3. `bash $B shot …` / `shot-prefab …` で見た目を確かめる（再生しない。unity-test スキルの「見る」）。
4. 動きを確かめるなら、unity-test スキルで関係するシナリオだけを流す。

例: Prefab を作り、シーンに置いて、そこだけ大きくする。

```bash
bash $B prefab-new Assets/Prefabs/Bridge.prefab
bash $B add Assets/Prefabs/Bridge.prefab primitive:Cube name=Deck scale=4,0.2,1
bash $B set Assets/Prefabs/Bridge.prefab Deck BoxCollider isTrigger false
bash $B open Assets/Scenes/Tests/T02_Sandbox.unity
bash $B add scene Assets/Prefabs/Bridge.prefab name=Bridge pos=0,0,12
bash $B set scene Bridge/Deck Transform scale 6,0.2,1
```

例: 似たアイテムを複製して、新しいアイテムにする。

```bash
bash $B prefab-new Assets/Prefabs/Items/Lamp.prefab Assets/Prefabs/Items/Torch.prefab
bash $B asset-new Assets/Data/Items/Lamp.asset Assets/Data/Items/Torch.asset
bash $B asset-set Assets/Data/Items/Lamp.asset prefab Assets/Prefabs/Items/Lamp.prefab
bash $B asset-set Assets/Data/ItemCatalog.asset 'items[+]' Assets/Data/Items/Lamp.asset
```

## プロジェクトのメニュー・ビルダーを書くとき

ダイアログを出すとブリッジから操作できなくなる。入口で `UnityAgentKit.Editor.EditorGuards` を使う:

- `ConfirmLeaveScenes()`: シーンを切り替える前。ブリッジからなら、未保存のシーンがあると止めて理由を返事に添える。
- `ConfirmOverwrite("何を")`: 手で直したアセットを初期の状態に戻すメニュー。ブリッジからは実行しない（手で実行したときは確かめる）。
- 既にあるアセットの値は上書きしない（無いものだけ作る）。

## 止まったとき

- `ERROR: ... unsaved changes` : 開いているシーンに未保存の変更がある。残すなら `save`、捨てるなら `discard`。どちらか分からなければユーザーに聞く。
- `ERROR: ... open in Prefab Mode` : その Prefab をエディターの Prefab Mode で開いている。ユーザーに閉じてもらう。
- 終了コード 3（`BLOCKED:`）: Unity がダイアログで止まっている。タイトルとボタンをユーザーに伝えて押してもらう（unity-test スキルの「終了コードと、止まったとき」）。

## 報告

最後に、作った・変えたアセットのパス（Prefab・シーン・データアセット）と、シーンに置いたオブジェクトの名前を並べる。コードで組み立てたまま残ったもの（アセットになっていないもの）があれば、それも書く。
