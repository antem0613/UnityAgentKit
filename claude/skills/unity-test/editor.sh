#!/bin/bash
# Unity エディターを起動する・止める（エージェントが自分で。既定はバッチモード = 画面を出さない）。
# 使い方:
#   editor.sh start [--gui]   起動して、ブリッジがつながるまで待つ（既に動いていれば何もしない）
#                             既定は -batchmode（画面なし。ブリッジ・再生・シナリオ・スクショは同じに使える）
#                             --gui は画面のあるエディター（ユーザーが見る・触るとき）
#   editor.sh stop            ブリッジの quit で閉じる（未保存のシーンがあれば止めて理由を返す）
#   editor.sh status          動いているか・バッチモードか
# エディターの場所: UNITY_EDITOR（Unity.exe のパス）→ Unity Hub の置き場（secondaryInstallPath.json）→ 既定の置き場。
#   版は ProjectSettings/ProjectVersion.txt に合わせる。
# バッチモードのログ: <プロジェクト>/Logs/AgentKit-Editor.log
# 待つ時間の上限は EDITOR_START_TIMEOUT（秒、既定 600。初回の取り込みは長い）。
# 終了コード: 0 = つながった / 止まった、1 = 起動・停止に失敗、2 = 使い方の誤り、4 = エディターが見つからない
. "$(dirname "$0")/project.sh"
cd "$ROOT" || exit 4
B="$(dirname "$0")/bridge.sh"
DIR=Temp/EditorBridge
HB=$DIR/heartbeat
LOG=Logs/AgentKit-Editor.log

hb_age() { [ -f $HB ] || { echo 9999; return; }; echo $(( $(date +%s) - $(date -r $HB +%s) )); }
alive() { [ "$(hb_age)" -lt 6 ]; }

find_editor() {
  [ -n "${UNITY_EDITOR:-}" ] && { echo "$UNITY_EDITOR"; return; }
  local ver dirs d
  ver=$(grep -o 'm_EditorVersion: *[^ ]*' ProjectSettings/ProjectVersion.txt | sed 's/.*: *//' | tr -d '\r')
  [ -n "$ver" ] || return 1
  dirs=()
  for f in "${APPDATA:-}/UnityHub/secondaryInstallPath.json" "$HOME/Library/Application Support/UnityHub/secondaryInstallPath.json" "$HOME/.config/UnityHub/secondaryInstallPath.json"; do
    [ -f "$f" ] && d=$(sed 's/^"//; s/"$//; s/\\\\/\//g' "$f" | tr -d '\r\n') && [ -n "$d" ] && dirs+=("$d")
  done
  dirs+=("C:/Program Files/Unity/Hub/Editor" "/Applications/Unity/Hub/Editor" "$HOME/Unity/Hub/Editor")
  for d in "${dirs[@]}"; do
    for exe in "$d/$ver/Editor/Unity.exe" "$d/$ver/Unity.app/Contents/MacOS/Unity" "$d/$ver/Editor/Unity"; do
      [ -x "$exe" ] || [ -f "$exe" ] && { echo "$exe"; return; }
    done
  done
  echo "版 $ver のエディターが見つからない（UNITY_EDITOR に Unity.exe のパスを入れる）" >&2
  return 1
}

case "$1" in
  start)
    gui=""; [ "$2" = "--gui" ] && gui=1
    if alive; then echo "もう動いている"; bash "$B" status | grep -m1 '^batchmode:'; exit 0; fi
    exe=$(find_editor) || exit 4
    mkdir -p Logs $DIR
    started=$(date +%s)
    if [ -n "$gui" ]; then
      nohup "$exe" -projectPath "$ROOT" >/dev/null 2>&1 &
    else
      nohup "$exe" -batchmode -projectPath "$ROOT" -logFile "$LOG" >/dev/null 2>&1 &
    fi
    pid=$!
    limit=${EDITOR_START_TIMEOUT:-600}
    while true; do
      if [ -f $HB ] && [ "$(date -r $HB +%s)" -ge "$started" ] && alive; then
        echo "つながった（$(( $(date +%s) - started )) 秒、$([ -n "$gui" ] && echo 画面あり || echo バッチモード)）: $exe"
        exit 0
      fi
      if ! kill -0 $pid 2>/dev/null; then
        echo "エディターが終わってしまった（同じプロジェクトを開いている Unity がある・ライセンス・コンパイルエラーなど）"
        [ -z "$gui" ] && [ -f "$LOG" ] && grep -iE 'error|another unity|already open|licens' "$LOG" | grep -v 'Licensing::Client\] Error: HandshakeResponse\|Failed to handshake\|Access token is unavailable' | tail -10
        exit 1
      fi
      if [ $(( $(date +%s) - started )) -ge "$limit" ]; then
        echo "TIMEOUT: ${limit} 秒たってもブリッジがつながらない（$LOG を見る）"
        exit 1
      fi
      sleep 1
    done
    ;;
  stop)
    if ! alive; then echo "動いていない"; exit 0; fi
    out=$(bash "$B" quit); echo "$out" | sed -n '6,$p'
    echo "$out" | grep -q '^quitting' || exit 1
    for i in $(seq 1 120); do alive || { echo "止まった"; exit 0; }; sleep 1; done
    echo "120 秒たっても止まらない"; exit 1
    ;;
  status)
    if alive; then bash "$B" status | sed -n '6,$p'; else echo "動いていない（最後の合図から $(hb_age) 秒）"; fi
    ;;
  *)
    sed -n '2,13p' "$0" | sed 's/^# \{0,1\}//'
    exit 2
    ;;
esac
