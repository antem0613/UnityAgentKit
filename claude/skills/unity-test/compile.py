#!/usr/bin/env python3
"""ゲームの C# を、Unity を使わずに dotnet でコンパイルする（数秒）。

使い方: python .claude/skills/unity-test/compile.py [Unity プロジェクトのパス（既定: 今のフォルダ）]
  Unity が作った .csproj（Assembly-CSharp・asmdef ごと。キットの UnityAgentKit* は除く）を dotnet build し、エラーだけを出す。
  どの .csproj にも無い .cs（Unity がまだ取り込んでいない新しいファイル）は名前を出す（`bash $B refresh` で入る）。
  .csproj に書いてあるのにもう無いファイル（消したあと Unity が作り直していない）も名前を出し、それを外した写しでビルドする（エラーに数えない）。
  終了コード: 0 = エラーなし、1 = エラーか、まだ取り込まれていないファイルがある、2 = .csproj が無い。
"""
import os, re, subprocess, sys, tempfile

def errors_of(stdout):
    return sorted({l.strip() for l in stdout.splitlines() if re.search(r': error ', l)})

def check_game(project):
    projs = [f for f in sorted(os.listdir(project)) if f.endswith('.csproj') and not f.startswith('UnityAgentKit')]
    if not projs:
        print(f'.csproj が無い: {project}（Unity の Preferences > External Tools で .csproj を作る）'); return 2
    listed = set()
    for f in projs:
        for inc in re.findall(r'<Compile Include="([^"]+)"', open(os.path.join(project, f), encoding='utf-8').read()):
            listed.add(os.path.normcase(os.path.normpath(os.path.join(project, inc))))
    unknown = []
    for root, dirs, files in os.walk(os.path.join(project, 'Assets')):
        for n in files:
            if n.endswith('.cs'):
                full = os.path.normcase(os.path.normpath(os.path.join(root, n)))
                if full not in listed:
                    unknown.append(os.path.relpath(os.path.join(root, n), project).replace('\\', '/'))
    for u in unknown:
        print(f'Unity がまだ知らない（コンパイルしていない）: {u}')
    gone = sorted(os.path.relpath(f, project).replace('\\', '/') for f in listed if not os.path.exists(f))
    for g in gone:
        print(f'.csproj が古い（もう無いファイル）: {g}')
    out = tempfile.mkdtemp(prefix='agentkit-game-')
    errors, code = [], 0
    # 古い .csproj（もう無いファイルがある）は、それを外した写しを横に置いてビルドする（無いファイルがあると、ほかのエラーまで
    # 出なくなるため）。写しを参照する .csproj も、参照先を写しに替えた写しにする
    texts = {f: open(os.path.join(project, f), encoding='utf-8').read() for f in projs}
    copies = {}
    for f, text in texts.items():
        missing = [inc for inc in re.findall(r'<Compile Include="([^"]+)"', text) if not os.path.exists(os.path.join(project, inc))]
        if missing:
            for inc in missing:
                text = re.sub(r'\s*<Compile Include="' + re.escape(inc) + r'"\s*/>', '', text)
            copies[f] = text
    changed = True
    while changed:
        changed = False
        for f in projs:
            text = copies.get(f, texts[f])
            for g in list(copies):
                ref = f'Include="{g}"'
                if ref in text:
                    text = text.replace(ref, f'Include="{g[:-7]}.agentkit-check.csproj"')
                    copies[f] = text
                    changed = True
    temps = []
    try:
        for f, text in copies.items():
            t = os.path.join(project, f[:-7] + '.agentkit-check.csproj')
            open(t, 'w', encoding='utf-8').write(text)
            temps.append(t)
        for f in projs:
            target = os.path.join(project, f[:-7] + '.agentkit-check.csproj') if f in copies else os.path.join(project, f)
            r = subprocess.run(['dotnet', 'build', '-nologo', '-v', 'q', target, '-o', os.path.join(out, f[:-7])],
                               capture_output=True, text=True, encoding='utf-8', errors='replace')
            errors += errors_of(r.stdout)
            code = code or r.returncode
    finally:
        for t in temps:
            if os.path.exists(t):
                os.remove(t)
    errors = sorted(set(errors))
    for e in errors:
        print(e)
    print(f'エラー {len(errors)} 件（{len(projs)} 個の .csproj）' + (f'、Unity がまだ知らないファイル {len(unknown)} 個' if unknown else '')
          + (f'、.csproj が古い（Unity が作り直すまで。バッチモードでは作り直さないことがある）' if gone else ''))
    return 0 if code == 0 and not unknown else 1

if __name__ == '__main__':
    sys.exit(check_game(sys.argv[1] if len(sys.argv) > 1 else '.'))
