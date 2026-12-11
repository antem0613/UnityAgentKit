# candidates.py / lint.py が使う共通の設定（project.sh と同じ決まり）。
import json, os, subprocess

def _find(d):
    d = os.path.abspath(d)
    while True:
        if os.path.isdir(os.path.join(d, 'Assets')) and os.path.isdir(os.path.join(d, 'ProjectSettings')):
            return d
        parent = os.path.dirname(d)
        if parent == d:
            return None
        d = parent

def unity_root():
    r = os.environ.get('UNITY_PROJECT') or _find(os.path.dirname(os.path.abspath(__file__))) or _find(os.getcwd())
    if not r:
        raise SystemExit('Unity プロジェクトが見つからない（UNITY_PROJECT でパスを指定する）')
    return r

def settings():
    try:
        with open(os.path.join(unity_root(), 'ProjectSettings', 'AgentKitSettings.json'), encoding='utf-8') as f:
            return json.load(f)
    except (OSError, ValueError):
        return {}

def tests_dir():
    return settings().get('testScenesDir', 'Assets/Scenes/Tests')

def git(*args):
    return subprocess.run(['git', *args], capture_output=True, text=True, encoding='utf-8').stdout
