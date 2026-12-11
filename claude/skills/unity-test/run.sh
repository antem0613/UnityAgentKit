#!/bin/bash
# テスト用シーンを再生して ScenarioRunner のシナリオを流し、結果を表示する。
# 使い方: run.sh [シーン] <シナリオ ...|all>
#   シーン: テスト用シーンのフォルダ（AgentKitSettings.json の testScenesDir）のファイル名の頭だけでもよい（例: T06）。
#           省くと、シナリオをすべて既定の一覧（ScenarioRunner.sceneScenarios）に持つシーンを選ぶ。
#   シナリオ: "名前:キー" で、Section で分けたシナリオのうちキーを含むセクションだけ流す（例: door-puzzles:red）。
#   例: run.sh T06 door-open bridge-fall / run.sh door-puzzles:red
#       run.sh --changed [基準]   変更したファイルから、流す価値のあるシナリオの候補を出す（流さない）
#       run.sh --reload T06 ...   再生のときにドメインリロードをする（既定は省く。static の持ち越しが疑わしいとき）
# 終了コード: 0 = すべて PASS / 1 = FAIL あり / 2 = 実行できなかった
set -u
DIR="$(cd "$(dirname "$0")" && pwd)"
B="$DIR/bridge.sh"
. "$DIR/project.sh"
cd "$ROOT" || exit 2

[ $# -ge 1 ] || { sed -n 2,10p "$0"; exit 2; }
if [ "$1" = "--changed" ]; then shift; python "$DIR/candidates.py" "$@"; exit 0; fi
PLAY_OPT=""
if [ "$1" = "--reload" ]; then PLAY_OPT=reload; shift; fi

SCENE=""
# 先頭がテスト用シーンの名前（の頭）ならシーン。シナリオの名前と重なるときはシーンが勝つ
cand=$(ls "$TESTS_DIR"/"$1"*.unity 2>/dev/null | head -1)
[ -n "$cand" ] && { SCENE="$cand"; shift; }
NAMES=("$@"); [ ${#NAMES[@]} -gt 0 ] || NAMES=(all)
if [ -z "$SCENE" ]; then
  # シナリオをすべて既定の一覧に持つシーンを選ぶ（シーンの ScenarioRunner の sceneScenarios）
  for f in "$TESTS_DIR"/*.unity; do
    ok=1
    for n in "${NAMES[@]}"; do
      [ "$n" = all ] && ok=0
      grep -qE "sceneScenarios\.Array\.data\[[0-9]+\]" "$f" || ok=0
      grep -A1 -E "sceneScenarios\.Array\.data\[[0-9]+\]" "$f" | grep -qE "^ +value: ${n%%:*}\s*$" || ok=0
    done
    [ $ok = 1 ] && { SCENE="$f"; break; }
  done
  [ -n "$SCENE" ] || { echo "シーンを決められない（どのシーンの既定の一覧にも全部は入っていない）。シーンを先頭に書く: run.sh <シーン> ${NAMES[*]}"; exit 2; }
fi

field() { bash "$B" status | grep -o "$1: [A-Za-z]*" | head -1 | cut -d' ' -f2; }
wait_compile() {
  for _ in $(seq 1 120); do [ "$(field compiling)" = "False" ] && return 0; sleep 2; done
  echo "コンパイルが終わらない"; exit 2
}

out=$(BRIDGE_TIMEOUT=30 bash "$B" ping) || { echo "$out"; exit 2; }

# ドメインリロードが遅くなっていたら知らせる（Unity を開いている間に伸びていく。再起動で戻る）
last_reload=$(grep -o "Domain Reload Profiling: [0-9]*ms" "$EDITOR_LOG" 2>/dev/null | tail -1 | grep -o "[0-9]*")
[ -n "$last_reload" ] && [ "$last_reload" -gt 20000 ] && echo "注意: 直前のドメインリロードに $((last_reload / 1000)) 秒かかっている。Unity を再起動すると数秒に戻る（ユーザーに勧める）"

# 再生中なら止めてから、変更を取り込んでコンパイルを待つ
[ "$(field playing)" = "True" ] && bash "$B" stop >/dev/null && sleep 2
bash "$B" refresh >/dev/null
sleep 2
wait_compile
[ "$(field compileFailed)" = "True" ] && { echo "コンパイルエラーがある（bridge.sh logs で確認）"; exit 2; }

# テストの前にシーンをディスクから読み直す（エディター上の古い状態や未保存の変更を持ち込まない。
# 未保存の変更があれば Temp/EditorBridge/backup に控えてから捨てる）
reload=$(bash "$B" reload "$SCENE" | sed -n '6,$p')
case "$reload" in reloaded*) ;; *) echo "シーンを読み直せない: $reload"; exit 2 ;; esac
case "$reload" in *dropped*) echo "注意: $reload" ;; esac
bash "$B" play $PLAY_OPT >/dev/null   # play はログも消す
for _ in $(seq 1 60); do [ "$(field playing)" = "True" ] && break; sleep 1; done
[ "$(field playing)" = "True" ] || { echo "再生が始まらない"; exit 2; }

# ScenarioRunner が現れるまで再試行して開始
started=""
for _ in $(seq 1 30); do
  out=$(bash "$B" hook Run "${NAMES[@]}" | tail -n +6)
  case "$out" in
    started:*) started="$out"; break ;;
    unknown*|"no scenario"*) echo "$out"; bash "$B" stop >/dev/null; exit 2 ;;
  esac
  sleep 1
done
[ -n "$started" ] || { echo "シナリオを開始できない: $out"; bash "$B" stop >/dev/null; exit 2; }
echo "$SCENE: $started"

result=""
for _ in $(seq 1 240); do
  sleep 5
  result=$(bash "$B" hook Scenario | tail -n +6)
  case "$result" in *DONE*) break ;; esac
done
bash "$B" stop >/dev/null
# 再生のあとでシーンが「変更あり」になっていたら捨てる（次のメニューやシーンの切り替えで保存確認のダイアログが出ないように）
for _ in $(seq 1 20); do [ "$(field playing)" = "False" ] && break; sleep 0.5; done
if bash "$B" status | grep -q "dirty: True"; then
  echo "注意: 再生のあとシーンが「変更あり」になっていたので、ディスクの内容に戻した（原因を調べる価値あり）"
  bash "$B" discard >/dev/null
fi

case "$result" in
  *DONE*fail=0*) echo "$result"; exit 0 ;;
  *DONE*) echo "${result%% failures:*}"; echo "失敗:"; echo "${result#* failures: }" | sed 's/ | /\n/g' | sed 's/^/  - /'; exit 1 ;;
  *) echo "20 分で終わらなかった（最後の状態: $result）"; exit 2 ;;
esac
