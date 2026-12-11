# bridge.sh / run.sh が読み込む共通の設定。
# ROOT: Unity プロジェクトの根（Assets と ProjectSettings があるフォルダ）。UNITY_PROJECT で指定できる。
#       省くと、このスクリプトの場所から上へ探し、無ければ今のフォルダから上へ探す。
# TESTS_DIR: テスト用シーンのフォルダ（ProjectSettings/AgentKitSettings.json の testScenesDir。既定 Assets/Scenes/Tests）
# EDITOR_LOG: Unity エディターのログ（OS ごとの既定の場所）
find_unity_root() {
  local d="$1"
  while [ -n "$d" ] && [ "$d" != "/" ]; do
    [ -d "$d/Assets" ] && [ -d "$d/ProjectSettings" ] && { echo "$d"; return 0; }
    d="$(dirname "$d")"
  done
  return 1
}
if [ -n "${UNITY_PROJECT:-}" ]; then ROOT="$UNITY_PROJECT"
else ROOT="$(find_unity_root "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)" || find_unity_root "$(pwd)" || true)"; fi
[ -n "$ROOT" ] || { echo "Unity プロジェクトが見つからない（UNITY_PROJECT でパスを指定する）"; exit 4; }

TESTS_DIR=$(grep -o '"testScenesDir": *"[^"]*"' "$ROOT/ProjectSettings/AgentKitSettings.json" 2>/dev/null | sed 's/.*: *"//; s/"$//')
TESTS_DIR=${TESTS_DIR:-Assets/Scenes/Tests}

case "$(uname -s)" in
  MINGW*|MSYS*|CYGWIN*) EDITOR_LOG="$LOCALAPPDATA/Unity/Editor/Editor.log" ;;
  Darwin) EDITOR_LOG="$HOME/Library/Logs/Unity/Editor.log" ;;
  *) EDITOR_LOG="$HOME/.config/unity3d/Editor.log" ;;
esac
