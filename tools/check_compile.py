#!/usr/bin/env python3
"""キットの C#（Runtime と Editor）を、Unity を使わずに dotnet でコンパイルする。

使い方: python tools/check_compile.py <Unity プロジェクトのパス> [--game]
  そのプロジェクトの Assembly-CSharp-Editor.csproj（Unity が作るもの）の参照を借りる。
  一時フォルダにプロジェクトを作ってビルドし、エラーだけを出す。終了コード 0 = エラーなし。
  --game: キットではなくゲームの C# を確かめる（claude/skills/unity-test/compile.py を流す。ゲームに入れたスキルからも使える）。
"""
import os, re, subprocess, sys, tempfile

KIT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PKG = os.path.join(KIT, 'Packages', 'com.unityagentkit.bridge').replace('\\', '/')

def errors_of(stdout):
    return sorted({l.strip() for l in stdout.splitlines() if re.search(r': error ', l)})

def main():
    args = [a for a in sys.argv[1:] if a != '--game']
    if len(args) != 1:
        print(__doc__); return 2
    if '--game' in sys.argv:
        return subprocess.run([sys.executable, os.path.join(KIT, 'claude', 'skills', 'unity-test', 'compile.py'), args[0]]).returncode
    csproj = os.path.join(args[0], 'Assembly-CSharp-Editor.csproj')
    if not os.path.exists(csproj):
        print(f'見つからない: {csproj}（Unity の Preferences > External Tools で .csproj を作る）'); return 2
    text = open(csproj, encoding='utf-8').read()
    refs = re.findall(r'<HintPath>([^<]+)</HintPath>', text)
    # プロジェクト自身のスクリプト（ScriptAssemblies）と、キット自身は借りない
    refs = [r for r in refs if 'ScriptAssemblies' not in r and 'UnityAgentKit' not in r]
    items = '\n'.join(f'    <Reference Include="{os.path.splitext(os.path.basename(r))[0]}"><HintPath>{r}</HintPath><Private>false</Private></Reference>' for r in refs)
    lang = (re.search(r'<LangVersion>([^<]+)</LangVersion>', text) or [None, '9.0'])[1]

    def proj(name, src, extra=''):
        return f'''<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><TargetFramework>netstandard2.1</TargetFramework><LangVersion>{lang}</LangVersion>
    <EnableDefaultCompileItems>false</EnableDefaultCompileItems><NoStdLib>true</NoStdLib>
    <DisableImplicitFrameworkReferences>true</DisableImplicitFrameworkReferences>
    <AssemblyName>{name}</AssemblyName><NoWarn>CS0618;CS0649;MSB3245;MSB3243</NoWarn></PropertyGroup>
  <ItemGroup><Compile Include="{src}/**/*.cs" /></ItemGroup>
  <ItemGroup>
{items}
  </ItemGroup>
  {extra}
</Project>'''

    work = tempfile.mkdtemp(prefix='agentkit-check-')
    os.makedirs(os.path.join(work, 'rt')); os.makedirs(os.path.join(work, 'ed'))
    open(os.path.join(work, 'rt', 'UnityAgentKit.csproj'), 'w').write(proj('UnityAgentKit', PKG + '/Runtime'))
    open(os.path.join(work, 'ed', 'UnityAgentKit.Editor.csproj'), 'w').write(
        proj('UnityAgentKit.Editor', PKG + '/Editor', '<ItemGroup><ProjectReference Include="../rt/UnityAgentKit.csproj" /></ItemGroup>'))
    r = subprocess.run(['dotnet', 'build', '-nologo', os.path.join(work, 'ed')], capture_output=True, text=True, encoding='utf-8', errors='replace')
    errors = errors_of(r.stdout)
    for e in errors:
        print(e)
    print(f'エラー {len(errors)} 件' + ('' if r.returncode == 0 or errors else f'（dotnet の終了コード {r.returncode}）'))
    return 0 if r.returncode == 0 else 1

if __name__ == '__main__':
    sys.exit(main())
