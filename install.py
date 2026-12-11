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
"""
import json, os, shutil, subprocess, sys

KIT = os.path.dirname(os.path.abspath(__file__))
PKG_NAME = 'com.unityagentkit.bridge'
PKG = os.path.join(KIT, 'Packages', PKG_NAME)


def main():
    args = [a for a in sys.argv[1:] if not a.startswith('--')]
    flags = {a for a in sys.argv[1:] if a.startswith('--')}
    if len(args) != 1:
        print(__doc__)
        return 2
    proj = os.path.abspath(args[0])
    if not (os.path.isdir(os.path.join(proj, 'Assets')) and os.path.isdir(os.path.join(proj, 'ProjectSettings'))):
        print(f'Unity プロジェクトではない（Assets と ProjectSettings が無い）: {proj}')
        return 2

    install_package(proj, embed='--embed' in flags)
    write_settings(proj)
    if '--no-claude' not in flags:
        install_claude(proj)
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


if __name__ == '__main__':
    sys.exit(main())
