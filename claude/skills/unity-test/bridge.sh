#!/bin/bash
# Unity エディターの EditorBridge にコマンドを送り、返事を表示する。
# 使い方: bridge.sh <コマンド> [引数...]   例: bridge.sh status / bridge.sh hook Scenario / bridge.sh help
#
# エディターに送らず、この場で動くもの（エディターがダイアログで止まっていても使える。Windows だけ）:
#   bridge.sh dialog                                今出ているダイアログ（タイトル・ボタン・本文）
#   bridge.sh dialog-press <ボタン> [タイトル] [--confirmed]
#                                                   内容を読んで判断し、ボタンを押す。作業が消えうるボタン（Don't Save・Discard など）は
#                                                   ユーザーの了解を得てから --confirmed を付けたときだけ押す
#
# 返事を待つ間にダイアログが出たら、自動で押してよいもの（dialogs.json と ProjectSettings/AgentKitDialogs.json）は
# 押して待ち続ける（1 回のコマンドで 5 回まで）。押したものは Temp/EditorBridge/dialogs.log と出力の AUTO-PRESSED: に残る。
#
# 返事が来ないときは、エディターの「生きている合図」（Temp/EditorBridge/heartbeat）と Unity のウィンドウを見て、
# 止まっている理由が分かればすぐ知らせて終わる（4 分待たない）。ウィンドウを見るのは Windows だけ（PowerShell）。
# ほかの OS では、ダイアログで止まっても時間切れ（5）になるまで分からない。
# 終了コード: 0 = 返事あり / 3 = ダイアログで止まっている / 4 = 応答なし・Unity が無い / 5 = 時間切れ
# 待つ時間の上限は BRIDGE_TIMEOUT（秒、既定 300。ドメインリロードの間も待つため長め）。
. "$(dirname "$0")/project.sh"
cd "$ROOT" || exit 4
DIR=Temp/EditorBridge
PROBE="$(dirname "$0")/unity-windows.ps1"
DIALOGS="python $(dirname "$0")/dialogs.py"
export UNITY_ROOT="$ROOT"
mkdir -p $DIR

probe() { powershell -NoProfile -ExecutionPolicy Bypass -File "$PROBE" "$@" 2>/dev/null | tr -d '\r'; }

if [ "$1" = "dialog" ]; then
  command -v powershell >/dev/null 2>&1 || { echo "ダイアログを調べられるのは Windows だけ"; exit 4; }
  out=$(probe | grep '^dialog:'); [ -n "$out" ] && echo "$out" || echo "ダイアログは出ていない"; exit 0
fi
if [ "$1" = "dialog-press" ]; then
  command -v powershell >/dev/null 2>&1 || { echo "ダイアログを押せるのは Windows だけ"; exit 4; }
  shift; confirmed=""; args=()
  for a in "$@"; do [ "$a" = "--confirmed" ] && confirmed=1 || args+=("$a"); done
  button="${args[0]}"; title="${args[1]:-}"
  [ -n "$button" ] || { echo "使い方: bridge.sh dialog-press <ボタン> [タイトル] [--confirmed]"; exit 2; }
  line=$(probe | grep '^dialog:' | { if [ -n "$title" ]; then grep -F "dialog: $title |"; else cat; fi; } | head -1)
  [ -n "$line" ] || { echo "ダイアログは出ていない"; exit 1; }
  if ! $DIALOGS check "$button" && [ -z "$confirmed" ]; then
    echo "REFUSED: 「$button」は作業が消えうるボタン。ユーザーに内容を伝えて了解を得てから --confirmed を付ける"
    echo "$line"; exit 3
  fi
  if [ -n "$title" ]; then res=$(probe -Press "$button" -Title "$title"); else res=$(probe -Press "$button"); fi
  echo "$res"
  case "$res" in pressed:*) $DIALOGS log "${confirmed:+user-confirmed}${confirmed:-agent}" "$line" "$button"; exit 0 ;; *) exit 1 ;; esac
fi
if [ "$1" = "batch" ]; then
  # 1 行に 1 コマンドのファイル（- なら標準入力）を 1 回で送る。空の行と # で始まる行は飛ばす
  src="${2:--}"; [ "$src" = "-" ] && src=/dev/stdin
  [ "$src" = /dev/stdin ] || [ -f "$src" ] || { echo "使い方: bridge.sh batch <ファイル|->"; exit 2; }
  mapfile -t blines < <(tr -d '\r' < "$src" | grep -v '^[[:space:]]*\(#\|$\)')
  set -- batch "${blines[@]}"
fi
id=$RANDOM$RANDOM
{ echo $id; for a in "$@"; do echo "$a"; done; } > $DIR/request.tmp
mv $DIR/request.tmp $DIR/request.txt
f=$DIR/response-$id.txt
limit=${BRIDGE_TIMEOUT:-300}
start=$SECONDS
next_probe=$((SECONDS + 8))
auto_pressed=0

heartbeat_age() {
  [ -f $DIR/heartbeat ] || { echo 9999; return; }
  echo $(( $(date +%s) - $(date -r $DIR/heartbeat +%s) ))
}

while true; do
  if [ -f $f ]; then cat $f; rm -f $f; exit 0; fi
  if [ $SECONDS -ge $next_probe ]; then
    next_probe=$((SECONDS + 10))
    if [ "$(heartbeat_age)" -ge 6 ] && command -v powershell >/dev/null 2>&1; then
      probe=$(probe)
      dialog=$(echo "$probe" | grep '^dialog:' | head -1)
      if [ -n "$dialog" ]; then
        button=$($DIALOGS match "$dialog")
        if [ -n "$button" ] && [ $auto_pressed -lt 5 ] && probe -Press "$button" | grep -q '^pressed:'; then
          auto_pressed=$((auto_pressed + 1))
          $DIALOGS log auto "$dialog" "$button"
          echo "AUTO-PRESSED: ${dialog#dialog: } -> $button" >&2
          next_probe=$((SECONDS + 2))
          continue
        fi
        rm -f $DIR/request.txt
        echo "BLOCKED: Unity がダイアログで止まっている。内容を読んで、押しても何も失わないなら bridge.sh dialog-press <ボタン> で押してやり直す。作業が消えうる選択（保存しない・破棄など）や判断がつかないものはユーザーに伝える"
        echo "$dialog"
        exit 3
      fi
      if echo "$probe" | grep -q '^none'; then rm -f $DIR/request.txt; echo "NO UNITY: Unity エディターが起動していない"; exit 4; fi
      # busy: は進捗表示（コンパイル・リロード中）。止まっているわけではないので待ち続ける。
      if ! echo "$probe" | grep -q '^busy:' && echo "$probe" | grep -q '^hung:' && [ $((SECONDS - start)) -ge 60 ]; then
        echo "NOT RESPONDING: Unity が 1 分以上「応答なし」（コンパイル・リロードが長いだけのこともある）"
        echo "$probe" | grep '^hung:'
        exit 4
      fi
    fi
  fi
  if [ $((SECONDS - start)) -ge "$limit" ]; then
    rm -f $DIR/request.txt
    echo "TIMEOUT: ${limit} 秒たっても返事が無い（最後の合図から $(heartbeat_age) 秒）"
    command -v powershell >/dev/null 2>&1 && probe
    exit 5
  fi
  sleep 0.1
done
