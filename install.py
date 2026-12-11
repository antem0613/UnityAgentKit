#!/usr/bin/env python3
"""UnityAgentKit を Unity プロジェクトに入れる（入れ直すと更新になる）。

使い方:
  python install.py <Unity プロジェクトのパス> [--link | --embed] [--no-claude]

  --link   （既定）Packages/manifest.json から、このフォルダのパッケージを file: で参照する。
           キットを直すとそのままプロジェクトに効く（キットを改良しながら使うとき）。
           パスはこのマシンのものなので、チームで共有するリポジトリには --embed か git の URL を使う。
  --embed  パッケージを <プロジェクト>/Packages/com.unityagentkit.bridge にコピーする（プロジェクトのリポジトリに入る）。
  --no-claude  Claude Code 用のスキル・hook を入れない（パッケージだけ）。

Claude Code 用のもの（プロジェクトのリポジトリの根の .claude/ に入れる）:
  skills/unity-test, skills/unity-edit-assets, hooks/guard-unity-yaml.js
  settings.json に hook を足す（既にあれば足さない。ほかの設定は残す）
ProjectSettings/AgentKitSettings.json が無ければ既定値で作る。

リポジトリの根に（--no-claude でなければ）:
  .gitignore / .gitattributes   無いときだけ Unity 用のものを作る（あれば触らない。Library/ が無ければ注意を出す）
  CLAUDE.md                     キットの使い方の節（<!-- agentkit:begin --> 〜 end）を足す。入れ直すとこの節だけ書き換える

  --game <slug>      キットを育てるゲームとして入れる。CLAUDE.md の節に、企画書（docs/games/<slug>.md）と
                     キットを直す場所（このフォルダ。game/<slug> の worktree）、介入を記録する決まりを書く
  --scaffold <名前>  ゲームのコードとシナリオの asmdef を作る（新しいプロジェクト向け。既にあれば作らない）:
                     Assets/Scripts/<名前>.asmdef、Assets/Tests/Scenarios/<名前>.Scenarios.asmdef と SmokeScenarios.cs
                     シナリオはエディターと AGENTKIT_SCENARIOS を定義したビルドにだけ入る
"""
import json, os, re, shutil, subprocess, sys

KIT = os.path.dirname(os.path.abspath(__file__))
PKG_NAME = 'com.unityagentkit.bridge'
PKG = os.path.join(KIT, 'Packages', PKG_NAME)


def parse_args(argv):
    opts = {'proj': None, 'embed': False, 'claude': True, 'game': None, 'scaffold': None}
    i = 0
    while i < len(argv):
        a = argv[i]
        if a in ('--game', '--scaffold'):
            if i + 1 >= len(argv):
                raise SystemExit(f'{a} の後に値を書く')
            opts[a[2:]] = argv[i + 1]
            i += 2
            continue
        if a == '--embed':
            opts['embed'] = True
        elif a == '--link':
            opts['embed'] = False
        elif a == '--no-claude':
            opts['claude'] = False
        elif a.startswith('--'):
            raise SystemExit(f'知らないオプション: {a}')
        elif opts['proj'] is None:
            opts['proj'] = a
        else:
            raise SystemExit('プロジェクトのパスは 1 つだけ')
        i += 1
    return opts


def main():
    opts = parse_args(sys.argv[1:])
    if not opts['proj']:
        print(__doc__)
        return 2
    proj = os.path.abspath(opts['proj'])
    if not (os.path.isdir(os.path.join(proj, 'Assets')) and os.path.isdir(os.path.join(proj, 'ProjectSettings'))):
        print(f'Unity プロジェクトではない（Assets と ProjectSettings が無い）: {proj}')
        return 2
    if opts['game'] and not os.path.exists(os.path.join(KIT, 'docs', 'games', opts['game'] + '.md')):
        print(f'企画書が無い: docs/games/{opts["game"]}.md（docs/templates/game.md を写して作る）')
        return 2
    if opts['scaffold'] and not re.fullmatch(r'[A-Za-z_][A-Za-z0-9_]*', opts['scaffold']):
        print(f'--scaffold の名前は C# の名前として使えるもの（英字で始まる英数字）: {opts["scaffold"]}')
        return 2

    install_package(proj, embed=opts['embed'])
    write_settings(proj)
    if opts['scaffold']:
        scaffold(proj, opts['scaffold'])
    if opts['claude']:
        root = install_claude(proj)
        write_repo_files(root)
        write_claude_md(root, proj, opts['game'], opts['scaffold'])
    print('\n終わり。Unity に戻ると取り込まれる。Tools/Agent Kit/Editor Bridge/Enable でブリッジが有効か確かめる（既定で有効）。')
    return 0


def install_package(proj, embed):
    manifest_path = os.path.join(proj, 'Packages', 'manifest.json')
    with open(manifest_path, encoding='utf-8') as f:
        manifest = json.load(f)
    deps = manifest.setdefault('dependencies', {})
    dst = os.path.join(proj, 'Packages', PKG_NAME)
    if embed:
        if os.path.exists(dst):
            shutil.rmtree(dst)
        shutil.copytree(PKG, dst)  # .meta ごと（スクリプトの GUID をどのプロジェクトでも同じにする）
        deps.pop(PKG_NAME, None)  # 埋め込みパッケージは manifest に書かない
        print(f'パッケージをコピーした: {dst}')
    else:
        if os.path.exists(dst):
            print(f'注意: 埋め込みのパッケージがある（{dst}）。そちらが優先されるので、使わないなら消す')
        deps[PKG_NAME] = 'file:' + PKG.replace('\\', '/')
        print(f'manifest.json に足した: {PKG_NAME} -> {deps[PKG_NAME]}')
    with open(manifest_path, 'w', encoding='utf-8', newline='\n') as f:
        json.dump(manifest, f, indent=2, ensure_ascii=False)
        f.write('\n')


def write_settings(proj):
    p = os.path.join(proj, 'ProjectSettings', 'AgentKitSettings.json')
    if os.path.exists(p):
        print(f'設定はそのまま: {p}')
        return
    settings = {
        'menuPrefixes': ['Tools/'],
        'testScenesDir': 'Assets/Scenes/Tests',
        'excludeTestScenesFromBuild': False,
        'addPlayedSceneToBuild': True,
    }
    with open(p, 'w', encoding='utf-8', newline='\n') as f:
        json.dump(settings, f, indent=4, ensure_ascii=False)
        f.write('\n')
    print(f'設定を作った: {p}（menuPrefixes にプロジェクトのメニューの頭を足す）')


def install_claude(proj):
    top = subprocess.run(['git', '-C', proj, 'rev-parse', '--show-toplevel'], capture_output=True, text=True).stdout.strip()
    root = os.path.abspath(top) if top else proj
    claude = os.path.join(root, '.claude')
    for name in ('unity-test', 'unity-edit-assets'):
        src, dst = os.path.join(KIT, 'claude', 'skills', name), os.path.join(claude, 'skills', name)
        os.makedirs(dst, exist_ok=True)
        for f in os.listdir(src):
            if f == '__pycache__':
                continue
            shutil.copy2(os.path.join(src, f), os.path.join(dst, f))
        print(f'スキルを入れた: {dst}')
    os.makedirs(os.path.join(claude, 'hooks'), exist_ok=True)
    shutil.copy2(os.path.join(KIT, 'claude', 'hooks', 'guard-unity-yaml.js'), os.path.join(claude, 'hooks', 'guard-unity-yaml.js'))

    settings_path = os.path.join(claude, 'settings.json')
    settings = {}
    if os.path.exists(settings_path):
        with open(settings_path, encoding='utf-8') as f:
            settings = json.load(f)
    with open(os.path.join(KIT, 'claude', 'settings.hooks.json'), encoding='utf-8') as f:
        add = json.load(f)['hooks']['PreToolUse'][0]
    pre = settings.setdefault('hooks', {}).setdefault('PreToolUse', [])
    if any('guard-unity-yaml.js' in h.get('command', '') for m in pre for h in m.get('hooks', [])):
        print('hook は設定済み')
    else:
        pre.append(add)
        with open(settings_path, 'w', encoding='utf-8', newline='\n') as f:
            json.dump(settings, f, indent=2, ensure_ascii=False)
            f.write('\n')
        print(f'hook を足した: {settings_path}')
    if os.path.normcase(root) != os.path.normcase(proj):
        print(f'Unity プロジェクトはリポジトリの {os.path.relpath(proj, root)} にある。スクリプトは自分で探すが、見つからなければ UNITY_PROJECT を設定する')
    return root


def write_new(path, text, label):
    if os.path.exists(path):
        print(f'{label}はそのまま: {path}')
        return False
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, 'w', encoding='utf-8', newline='\n') as f:
        f.write(text)
    print(f'{label}を作った: {path}')
    return True


def template(name):
    with open(os.path.join(KIT, 'claude', 'templates', name), encoding='utf-8') as f:
        return f.read()


def write_repo_files(root):
    gi = os.path.join(root, '.gitignore')
    if not write_new(gi, template('gitignore.unity'), '.gitignore '):
        with open(gi, encoding='utf-8', errors='replace') as f:
            if not re.search(r'library|\[ll\]ibrary', f.read().lower()):
                print('注意: .gitignore に Library/ が無い（Unity の生成物がコミットされる）。claude/templates/gitignore.unity を参考に足す')
    write_new(os.path.join(root, '.gitattributes'), template('gitattributes.unity'), '.gitattributes ')


def game_mode(slug):
    with open(os.path.join(KIT, 'docs', 'games', slug + '.md'), encoding='utf-8') as f:
        m = re.search(r'^mode:\s*([\w-]+)', f.read(), re.M)
    return {'ai-driven': 'AI 完全駆動', 'co-op': 'ユーザーと一緒に作る'}.get(m.group(1) if m else '', '未記入')


def write_claude_md(root, proj, game, scaffold_name):
    path = os.path.join(root, 'CLAUDE.md')
    text = ''
    if os.path.exists(path):
        with open(path, encoding='utf-8') as f:
            text = f.read()
    m = re.search(r'<!-- agentkit:begin.*?<!-- agentkit:end -->\n?', text, re.S)
    if m:
        # 入れ直しで --game / --scaffold を省いても、前の節の中身を引き継ぐ
        old = m.group(0)
        if not game:
            g = re.search(r'ブランチ `game/([\w-]+)`', old)
            if g and os.path.exists(os.path.join(KIT, 'docs', 'games', g.group(1) + '.md')):
                game = g.group(1)
        if not scaffold_name:
            a = re.search(r'asmdef `([A-Za-z_][A-Za-z0-9_]*)`', old)
            scaffold_name = a.group(1) if a else None
    section = template('CLAUDE.agentkit.md')
    scaffold_text = ''
    if scaffold_name:
        scaffold_text = (f'- ゲームのコードは `Assets/Scripts/`（asmdef `{scaffold_name}`）に置く。Assembly-CSharp に置くとシナリオから参照できない。\n'
                         f'- シナリオは `Assets/Tests/Scenarios/`（asmdef `{scaffold_name}.Scenarios`。製品のビルドには入らない）。\n')
    section = section.replace('{scaffold}', scaffold_text)
    if game:
        rel = lambda p: p.replace('\\', '/')
        section = (section.replace('{game}', game).replace('{mode}', game_mode(game))
                   .replace('{game_doc}', rel(os.path.join(KIT, 'docs', 'games', game + '.md')))
                   .replace('{worktree_install}', rel(os.path.join(KIT, 'install.py')))
                   .replace('{worktree}', rel(KIT)))
    else:
        start = section.index('### キットを育てる')
        section = section[:start] + section[section.index('<!-- agentkit:end -->'):]
    if m:
        text = text[:m.start()] + section + text[m.end():]
        print(f'CLAUDE.md の agentkit の節を書き換えた: {path}')
    else:
        if not text:
            name = os.path.basename(os.path.normpath(proj))
            text = f'# {name}\n\n'
        elif not text.endswith('\n\n'):
            text = text.rstrip('\n') + '\n\n'
        text += section
        print(f'CLAUDE.md に agentkit の節を足した: {path}')
    with open(path, 'w', encoding='utf-8', newline='\n') as f:
        f.write(text)


def scaffold(proj, name):
    game_asmdef = {'name': name, 'rootNamespace': name, 'references': [], 'autoReferenced': True}
    write_new(os.path.join(proj, 'Assets', 'Scripts', name + '.asmdef'),
              json.dumps(game_asmdef, indent=4, ensure_ascii=False) + '\n', 'ゲームの asmdef ')
    scen = {
        'name': name + '.Scenarios',
        'rootNamespace': name + '.Scenarios',
        'references': ['UnityAgentKit', name],
        'autoReferenced': False,
        # エディターと、AGENTKIT_SCENARIOS を定義したビルド（-agentScenario で流すとき）にだけ入る
        'defineConstraints': ['UNITY_EDITOR || AGENTKIT_SCENARIOS'],
    }
    d = os.path.join(proj, 'Assets', 'Tests', 'Scenarios')
    write_new(os.path.join(d, name + '.Scenarios.asmdef'), json.dumps(scen, indent=4, ensure_ascii=False) + '\n', 'シナリオの asmdef ')
    write_new(os.path.join(d, 'SmokeScenarios.cs'), f'''using System.Collections;
using UnityAgentKit;
using UnityEngine;

namespace {name}.Scenarios
{{
    // 導入の確認用（install.py --scaffold が作った）。ゲームのシナリオが増えたら消してよい。
    public class SmokeScenarios : ScenarioSuite
    {{
        [Scenario("smoke", "テスト用シーンが再生できて、フレームが進む")]
        IEnumerator Smoke()
        {{
            int start = Time.frameCount;
            yield return Expect(() => Time.frameCount > start + 10, 3f, "3 秒以内に 10 フレーム進む");
        }}
    }}
}}
''', 'シナリオの見本')


if __name__ == '__main__':
    sys.exit(main())
