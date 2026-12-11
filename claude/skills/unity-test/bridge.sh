#!/bin/bash
# Unity エディターの EditorBridge にコマンドを送り、返事を表示する。
# 使い方: bridge.sh <コマンド> [引数...]   例: bridge.sh status / bridge.sh hook Scenario / bridge.sh help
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
mkdir -p $DIR
id=$RANDOM$RANDOM
{ echo $id; for a in "$@"; do echo "$a"; done; } > $DIR/request.tmp
mv $DIR/request.tmp $DIR/request.txt
f=$DIR/response-$id.txt
limit=${BRIDGE_TIMEOUT:-300}
start=$SECONDS
next_probe=$((SECONDS + 8))

heartbeat_age() {
  [ -f $DIR/heartbeat ] || { echo 9999; return; }
  echo $(( $(date +%s) - $(date -r $DIR/heartbeat +%s) ))
}

while true; do
  if [ -f $f ]; then cat $f; rm -f $f; exit 0; fi
  if [ $SECONDS -ge $next_probe ]; then
    next_probe=$((SECONDS + 10))
    if [ "$(heartbeat_age)" -ge 6 ] && command -v powershell >/dev/null 2>&1; then
      probe=$(powershell -NoProfile -ExecutionPolicy Bypass -File "$PROBE" 2>/dev/null | tr -d '\r')
      dialog=$(echo "$probe" | grep '^dialog:')
      if [ -n "$dialog" ]; then
        rm -f $DIR/request.txt
        echo "BLOCKED: Unity がダイアログで止まっている（ブリッジからは閉じられない。ユーザーにボタンを押してもらう）"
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
    command -v powershell >/dev/null 2>&1 && powershell -NoProfile -ExecutionPolicy Bypass -File "$PROBE" 2>/dev/null | tr -d '\r'
    exit 5
  fi
  sleep 0.1
done
