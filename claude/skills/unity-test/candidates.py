# 変更したファイルから、流す価値のあるシナリオの候補を挙げる（run.sh --changed から呼ぶ）。
# 使い方: python candidates.py [git diff の基準（既定は HEAD）]
# 見るもの:
#   - 変更した C# のクラス名・Prefab / アセットの名前を、どのシナリオの本体（と、そこから呼ぶメソッド）が使っているか
#   - そのシナリオがどのテスト用シーンの既定の一覧（ScenarioRunner.sceneScenarios）にあるか（無ければ "?"）
# シナリオは [Scenario("名前", "説明")] を付けた IEnumerator メソッド（UnityAgentKit.ScenarioSuite の中）。
# 名前の一致だけで選ぶので、候補は多めにも少なめにもなる。最後は変更の中身を見て決める。
import os, re, subprocess, sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from project import unity_root, tests_dir, git

root = unity_root()
os.chdir(root)
base = sys.argv[1] if len(sys.argv) > 1 else 'HEAD'
changed = git('diff', '--name-only', '--relative', base).split() + git('ls-files', '--others', '--exclude-standard').split()
changed = sorted(set(f for f in changed if f.startswith('Assets/') and not f.endswith('.meta')))

# シナリオの入っているファイル
suite_files, cs_files = [], []
for d, _, files in os.walk('Assets'):
    for f in files:
        if f.endswith('.cs'):
            p = os.path.join(d, f).replace('\\', '/')
            cs_files.append(p)
            if '[Scenario(' in open(p, encoding='utf-8', errors='ignore').read():
                suite_files.append(p)

# メソッド名 → 本体（宣言から次の宣言まで）と、シナリオ名 → メソッド名
# 宣言 = 字下げ + 型 + 名前( で、行が ; で終わらない（式本体 => は可）。制御文・return などは除く
decl = re.compile(r'^[ \t]+(?:(?:public|private|protected|internal|static|override|virtual|async)\s+)*'
                  r'(?!(?:return|new|await|yield|throw|else|if|while|for|foreach|switch|using|lock|catch|case)\b)'
                  r'[\w<>\[\],.?]+ (\w+)\((?:[^;\n]*|.*=>.*)$', re.M)
scen = re.compile(r'\[Scenario\("([\w-]+)"[^\]]*\]\s*(?:(?:public|private|protected|internal)\s+)?IEnumerator (\w+)\(')
bodies, scenario_method = {}, {}
for f in suite_files:
    text = open(f, encoding='utf-8').read()
    for m in scen.finditer(text):
        scenario_method[m.group(1)] = m.group(2)
    ms = list(decl.finditer(text))
    for i, m in enumerate(ms):
        bodies.setdefault(m.group(1), '')
        bodies[m.group(1)] += text[m.start(): ms[i + 1].start() if i + 1 < len(ms) else len(text)]

call = re.compile(r'\b(\w+)\(')
def scenario_text(method):
    body = bodies.get(method, '')
    return body + ''.join(bodies[c] for c in set(call.findall(body)) if c in bodies and c != method)

# シーン → 既定のシナリオ
scene_of = {}
if os.path.isdir(tests_dir()):
    for f in sorted(os.listdir(tests_dir())):
        if f.endswith('.unity'):
            text = open(os.path.join(tests_dir(), f), encoding='utf-8', errors='ignore').read()
            for m in re.finditer(r"propertyPath: '?sceneScenarios\.Array\.data\[\d+\]'?\s*\n\s*value: ([\w-]+)", text):
                scene_of.setdefault(m.group(1), os.path.splitext(f)[0])

def tokens(path):
    name = os.path.splitext(os.path.basename(path))[0]
    toks = set()
    if path.endswith('.cs'):
        if path in suite_files or '/Editor/' in path:
            return toks
        src = open(path, encoding='utf-8', errors='ignore').read() if os.path.exists(path) else ''
        toks |= set(re.findall(r'\b(?:class|struct|enum|interface)\s+(\w+)', src)) or {name.split('.')[0]}
    elif path.endswith(('.prefab', '.asset', '.mat', '.unity')):
        toks.add(re.sub(r'^\d+_', '', name))
    return {t for t in toks if len(t) >= 4}

hits = {}
for path in changed:
    for t in tokens(path):
        pat = re.compile(r'\b' + re.escape(t) + r'\b')
        for sc, method in scenario_method.items():
            if pat.search(scenario_text(method)):
                hits.setdefault(sc, set()).add(t)

if not scenario_method:
    print('シナリオが無い（[Scenario("名前")] を付けた IEnumerator を ScenarioSuite の中に書く）')
elif not changed:
    print('変更が無い')
elif not hits:
    print('名前で結びつくシナリオが無い（コンパイル・読む・スクショで足りるか、シナリオを足すか考える）')
else:
    for sc in sorted(hits, key=lambda s: (scene_of.get(s, '~'), s)):
        print(f"{scene_of.get(sc, '?'):12} {sc:28} ← {', '.join(sorted(hits[sc]))}")
