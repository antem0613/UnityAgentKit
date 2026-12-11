#!/usr/bin/env python3
"""Unity のダイアログを自動で押してよいか決める・押したことを残す（bridge.sh から呼ぶ）。

  python dialogs.py match "<dialog: … の行>"      押してよいボタンを出す（無ければ何も出さず終了コード 1）
  python dialogs.py check "<ボタン>"               作業が消えうるボタンなら終了コード 1（手で押すときの確認）
  python dialogs.py log <how> "<dialog: … の行>" "<ボタン>"   Temp/EditorBridge/dialogs.log に 1 行足す

決まり: このフォルダの dialogs.json（キットの既定）と <プロジェクト>/ProjectSettings/AgentKitDialogs.json。
UNITY_ROOT（bridge.sh が渡す）がプロジェクトの根。
"""
import datetime, json, os, re, sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.environ.get('UNITY_ROOT', '.')
# 押すと作業や変更が消えうるボタン。自動では押さない。手で押すときも --confirmed が要る
DESTRUCTIVE = re.compile(r"don'?t save|discard|delete|revert|replace|overwrite|remove|reset|clear|lose|force quit|"
                         r"保存しない|破棄|削除|元に戻す|置き換え|上書き|消去", re.I)


def parse(line):
    m = re.match(r'dialog:\s*(.*?)\s*\|\s*buttons:\s*(.*?)(?:\s*\|\s*text:\s*(.*))?$', line.strip())
    if not m:
        return None
    buttons = [b.strip() for b in m.group(2).split(',') if b.strip()]
    return {'title': m.group(1), 'buttons': buttons, 'text': m.group(3) or ''}


def rules():
    out = []
    for path in (os.path.join(HERE, 'dialogs.json'), os.path.join(ROOT, 'ProjectSettings', 'AgentKitDialogs.json')):
        try:
            with open(path, encoding='utf-8') as f:
                out += json.load(f).get('rules', [])
        except FileNotFoundError:
            pass
        except (OSError, ValueError) as e:
            print(f'読めない: {path}: {e}', file=sys.stderr)
    return out


def match(line):
    d = parse(line)
    if not d:
        return None
    for r in rules():
        if 'title' in r and r['title'] != d['title']:
            continue
        if 'titleRegex' in r and not re.search(r['titleRegex'], d['title']):
            continue
        if 'title' not in r and 'titleRegex' not in r:
            continue  # タイトルの指定が無い決まりは使わない（広すぎる）
        if r.get('textContains') and r['textContains'] not in d['text']:
            continue
        b = r.get('button', '')
        if b in d['buttons'] and not DESTRUCTIVE.search(b):
            return b
    return None


def log(how, line, button):
    d = parse(line) or {'title': line, 'text': ''}
    path = os.path.join(ROOT, 'Temp', 'EditorBridge', 'dialogs.log')
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, 'a', encoding='utf-8') as f:
        f.write(f'{datetime.datetime.now():%Y-%m-%d %H:%M:%S}\t{how}\t{d["title"]}\t{button}\t{d["text"][:200]}\n')


def main():
    sys.stdout.reconfigure(encoding='utf-8')
    a = sys.argv[1:]
    if len(a) == 2 and a[0] == 'match':
        b = match(a[1])
        if b:
            print(b)
            return 0
        return 1
    if len(a) == 2 and a[0] == 'check':
        return 1 if DESTRUCTIVE.search(a[1]) else 0
    if len(a) == 4 and a[0] == 'log':
        log(a[1], a[2], a[3])
        return 0
    print(__doc__)
    return 2


if __name__ == '__main__':
    sys.exit(main())
