# 作り方の決まりから外れている所を挙げる（直すかどうかは中身を見て決める）。
# 使い方: python lint.py [git diff の基準（既定は HEAD）]
#   1. 再生のはじめに戻していない static（ブリッジの再生はドメインリロードを省くので、前の再生の値が残る）
#      対象は Assets の下の C#（Editor フォルダ、lint-keep.txt の skipDirs は除く）。
#      わざと残すものは、プロジェクトの .claude/agentkit-lint-keep.txt に「ファイル名: 名前, 名前  # 理由」で書く。
#   2. 変更したエディターのコードで、Prefab やアセットをコードから組み立てている所（アセットを正にする方針）
# 終了コード: 0 = 何も無い / 1 = 指摘あり
import os, re, sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from project import unity_root, git

root = unity_root()
os.chdir(root)
base = sys.argv[1] if len(sys.argv) > 1 else 'HEAD'

# わざと戻さない static と、見ないフォルダ
keep, skip_dirs = {}, ['/Editor/', '/Plugins/', '/ThirdParty/', '/Samples/', '/TextMesh Pro/']
top = git('rev-parse', '--show-toplevel').strip() or root
for path in [os.path.join(top, '.claude', 'agentkit-lint-keep.txt'), os.path.join(root, '.claude', 'agentkit-lint-keep.txt')]:
    if not os.path.exists(path):
        continue
    for line in open(path, encoding='utf-8'):
        line = line.split('#', 1)[0].strip()
        if not line or ':' not in line:
            continue
        k, v = line.split(':', 1)
        if k.strip() == 'skipDirs':
            skip_dirs += [s.strip() for s in v.split(',') if s.strip()]
        else:
            keep.setdefault(k.strip(), set()).update(s.strip() for s in v.split(',') if s.strip())
    break  # 見つかった最初の 1 つだけ読む（リポジトリの根 → Unity プロジェクトの根の順）

fld = re.compile(r'^\s*((public|private|internal|protected)\s+)*static\s+(?!class\b|void\b|extern\b|partial\b|readonly\s+(?!(List|Dictionary|HashSet|Queue|Stack)))'
                 r'(?:readonly\s+)?(?:event\s+)?([\w<>\[\],.?]+(?:<[^;=()]*>)?)\s+(?!operator\b)(\w+)\s*(=[^>].*)?(;|\{\s*get;\s*(private |internal )?set;.*)\s*(//.*)?$')
reset = re.compile(r'RuntimeInitializeOnLoadMethod\((?:UnityEngine\.)?RuntimeInitializeLoadType\.SubsystemRegistration\)\]\s*\n\s*(?:private |internal |public )?static void \w+\(\)\s*(=>[^;]*;|\{.*?\n\s*\})', re.S)

problems = []
for d, _, files in os.walk('Assets'):
    rel = d.replace('\\', '/') + '/'
    if any(s in rel for s in skip_dirs):
        continue
    for f in files:
        if not f.endswith('.cs'):
            continue
        p = os.path.join(d, f).replace('\\', '/')
        src = open(p, encoding='utf-8', errors='ignore').read()
        names = [m.group(5) for line in src.split('\n') for m in [fld.match(line)] if m]
        if not names:
            continue
        bodies = ''.join(m.group(1) for m in reset.finditer(src))
        missing = [n for n in names if n not in keep.get(f, set()) and not re.search(r'\b' + n + r'\b', bodies)]
        if missing:
            problems.append(f'static を戻していない: {p}: {", ".join(missing)}（ResetPlayStatics に足す。残すなら .claude/agentkit-lint-keep.txt に理由つきで書く）')

# 変更したエディターのコードで、アセットを組み立てている所
changed = git('diff', '-U0', '--relative', base, '--', 'Assets')
build = re.compile(r'SaveAsPrefabAsset|CreatePrimitive|AssetDatabase\.CreateAsset|EditorSceneManager\.NewScene')
cur = None
for line in changed.split('\n'):
    if line.startswith('+++ '):
        cur = line[6:]
    elif line.startswith('+') and not line.startswith('+++') and cur and '/Editor/' in cur and build.search(line):
        problems.append(f'コードでアセットを作っている: {cur}: {line[1:].strip()[:100]}（一度きりなら bridge の編集コマンドで作ってアセットに残す）')

for p in problems:
    print(p)
print('指摘なし' if not problems else f'{len(problems)} 件')
sys.exit(1 if problems else 0)
