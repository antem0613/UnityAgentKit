#!/usr/bin/env python3
"""キットの運用を助ける（ブランチ・worktree・記録）。決まりは docs/operations.md。

使い方:
  python tools/kit.py status                         ゲームのブランチごとに、develop から見た差と記録の状態を出す
  python tools/kit.py worktree <slug>                game/<slug> の worktree を ../UnityAgentKit-worktrees/<slug> に作る（あればパスを出す）
                                                     新しいゲームなら develop からブランチを作り、企画書のひな形 docs/games/<slug>.md を置く
  python tools/kit.py record <game> <topic> [--title "題"]   docs/records/<今日>-<game>-<topic>.md をひな形から作る
  python tools/kit.py records [--status <状態>]      記録の一覧（今のブランチのもの）
  python tools/kit.py setup                          クローンしたら一度流す（game/* を push させない hook を有効にする）
  python tools/kit.py candidates <slug>              game/<slug> の、develop にまだ無いコミットと、蒸留していない記録
  python tools/kit.py check-generic [<base>]         <base>（既定 develop）からの変更に、ゲームの名前（public_name 以外）や計画（企画書など）が入っていないか

<slug> / <game> はゲームのブランチ game/<slug> の名前（英小文字・数字・ハイフン）。
企画書 docs/games/<slug>.md はそのゲームのブランチにだけある（計画は公開しない）。
記録には、企画書の public_name（公開するときの名前）を使う。ゲームの本当の名前は公開しない。
"""
import datetime, os, re, secrets, subprocess, sys

KIT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
GAMES_DIR = os.path.join(KIT, 'docs', 'games')
RECORDS_DIR = os.path.join(KIT, 'docs', 'records')
TEMPLATE = os.path.join(KIT, 'docs', 'templates', 'record.md')
GAME_TEMPLATE = os.path.join(KIT, 'docs', 'templates', 'game.md')
SLUG = re.compile(r'[a-z0-9][a-z0-9-]*')
# 公開するブランチ（develop・distill・main）に入れてはいけない、手元だけの計画
PLAN_PATHS = re.compile(r'^(docs/games/(?!README\.md$)[^/]+\.md|docs/roadmap\.md|private/.*)$')
GENERIC_DIRS = ('Packages/', 'claude/')  # ゲームの名前を入れてはいけない場所
PUBLIC_DIRS = ('Packages/', 'claude/', '.claude/', 'docs/', 'tools/', 'README.md', 'CHANGELOG.md', 'CONTRIBUTING.md', 'CLAUDE.md', 'install.py')  # 公開する場所すべて
STATUSES = ('trial', 'adopted', 'distilled', 'released', 'retired')


def git(*args, check=True):
    r = subprocess.run(['git', '-C', KIT, *args], capture_output=True, text=True, encoding='utf-8')
    if check and r.returncode != 0:
        sys.exit(f'git {" ".join(args)} が失敗した:\n{r.stderr.strip()}')
    return r.stdout.strip()


def main_root():
    """worktree の中から流しても、本体のフォルダを返す。"""
    common = git('rev-parse', '--path-format=absolute', '--git-common-dir')
    return os.path.dirname(os.path.normpath(common))


def worktrees_dir():
    root = main_root()
    return os.path.join(os.path.dirname(root), os.path.basename(root) + '-worktrees')


def games():
    """ゲームのブランチ（game/<slug>）と、今の作業ツリーにある企画書から。"""
    found = {b[len('game/'):] for b in git('for-each-ref', '--format=%(refname:short)', 'refs/heads/game/').splitlines()}
    if os.path.isdir(GAMES_DIR):
        found |= {f[:-3] for f in os.listdir(GAMES_DIR) if f.endswith('.md') and f != 'README.md'}
    return sorted(found)


def need_game(slug):
    if slug not in games():
        sys.exit(f'知らないゲーム: {slug}（{", ".join(games()) or "まだ無い"}）。新しいゲームは python tools/kit.py worktree {slug} で始める')


def public_name(slug):
    """記録・PR で使う名前（企画書の public_name。無ければ slug のまま）。"""
    return parse_meta(game_doc(slug)).get('public_name') or slug


def game_doc(slug):
    """企画書の中身（今の作業ツリー → game/<slug> ブランチの順に探す）。無ければ空。"""
    path = os.path.join(GAMES_DIR, slug + '.md')
    if os.path.exists(path):
        with open(path, encoding='utf-8') as f:
            return f.read()
    return git('show', f'game/{slug}:docs/games/{slug}.md', check=False)


def branch_exists(name):
    return subprocess.run(['git', '-C', KIT, 'rev-parse', '--verify', '--quiet', 'refs/heads/' + name],
                          capture_output=True).returncode == 0


def front_matter(path):
    with open(path, encoding='utf-8') as f:
        return parse_meta(f.read())


def parse_meta(text):
    m = re.match(r'---\n(.*?)\n---', text, re.S)
    meta = {}
    if m:
        for line in m.group(1).splitlines():
            k, sep, v = line.partition(':')
            if sep and not line.startswith(' '):
                meta[k.strip()] = v.split('#')[0].strip()
    return meta


def record_files(ref=None):
    """記録の (名前, front matter)。ref を渡すとそのブランチのものを git から読む。"""
    out = []
    if ref is None:
        for f in sorted(os.listdir(RECORDS_DIR)):
            if f.endswith('.md') and f != 'README.md':
                out.append((f, front_matter(os.path.join(RECORDS_DIR, f))))
        return out
    names = git('ls-tree', '--name-only', ref, 'docs/records/', check=False).splitlines()
    for n in names:
        f = os.path.basename(n)
        if not f.endswith('.md') or f == 'README.md':
            continue
        out.append((f, parse_meta(git('show', f'{ref}:{n}', check=False))))
    return out


def undistilled_files(br):
    """game ブランチで変えたファイルのうち、今も develop と中身が違うもの（計画のファイルは除く）。
    蒸留して develop に入ったもの・develop を取り込んだだけのもの・企画書は数えない。"""
    since_fork = set(git('diff', '--name-only', f'develop...{br}').splitlines())
    differ_now = set(git('diff', '--name-only', 'develop', br).splitlines())
    return sorted(p for p in since_fork & differ_now if not PLAN_PATHS.match(p))


def plan_only(sha):
    files = git('show', '--name-only', '--format=', sha).splitlines()
    return bool(files) and all(PLAN_PATHS.match(f) for f in files)


def cmd_status(_args):
    if not branch_exists('develop'):
        sys.exit('develop ブランチが無い（git branch develop main で作る）')
    worktrees = {}
    for block in git('worktree', 'list', '--porcelain').split('\n\n'):
        path = re.search(r'^worktree (.+)$', block, re.M)
        br = re.search(r'^branch refs/heads/(.+)$', block, re.M)
        if path and br:
            worktrees[br.group(1)] = path.group(1)
    behind_main = git('rev-list', '--count', 'main..develop') if branch_exists('main') else '?'
    print(f'develop: main より {behind_main} コミット先（main へ上げていないもの）')
    print()
    print(f'{"ゲーム":<16}{"先":>4}{"遅れ":>5}{"未蒸留":>7}  記録(trial/adopted/distilled)  worktree')
    print(f'{"":<16}{"":>4}{"":>5}{"(ファイル)":>7}')
    for slug in games():
        br = 'game/' + slug
        if not branch_exists(br):
            print(f'{slug:<16}  （ブランチなし）')
            continue
        ahead = git('rev-list', '--count', f'develop..{br}')
        behind = git('rev-list', '--count', f'{br}..develop')
        # git cherry: develop に同じ変更が無いコミット（+）。cherry-pick したものは数えない
        undistilled = len(undistilled_files(br))
        counts = {s: 0 for s in STATUSES}
        for _, meta in record_files(br):
            if meta.get('game') in (slug, public_name(slug)) and meta.get('status') in counts:
                counts[meta['status']] += 1
        rec = f'{counts["trial"]}/{counts["adopted"]}/{counts["distilled"]}'
        print(f'{slug:<16}{ahead:>4}{behind:>5}{undistilled:>7}  {rec:<29}  {worktrees.get(br, "-")}')
    print()
    print('先・遅れ はコミット数。未蒸留は、ゲームのブランチで変えて今も develop と違うファイルの数（企画書は数えない）。')
    print('遅れ > 0 なら、そのゲームのブランチで git merge develop。未蒸留が溜まったら distill/<topic> で develop へ（python tools/kit.py candidates <slug>）。')
    return 0


def cmd_worktree(args):
    if len(args) != 1:
        print(__doc__); return 2
    slug = args[0]
    if not SLUG.fullmatch(slug):
        sys.exit('slug は英小文字・数字・ハイフンで（例 my-game）')
    br = 'game/' + slug
    path = os.path.join(worktrees_dir(), slug)
    if os.path.isdir(path):
        print(path)
        return 0
    if not branch_exists(br):
        base = 'develop' if branch_exists('develop') else 'HEAD'
        git('branch', br, base)
        print(f'{br} を {base} から作った')
    os.makedirs(worktrees_dir(), exist_ok=True)
    git('worktree', 'add', path, br)
    print(f'worktree を作った: {path}')
    doc = os.path.join(path, 'docs', 'games', slug + '.md')
    if not os.path.exists(doc):
        with open(GAME_TEMPLATE, encoding='utf-8') as f:
            text = (f.read().replace('{slug}', slug).replace('{title}', slug)
                    .replace('{public_name}', 'game-' + secrets.token_hex(2)))
        os.makedirs(os.path.dirname(doc), exist_ok=True)
        with open(doc, 'w', encoding='utf-8', newline='\n') as f:
            f.write(text)
        print(f'企画書のひな形を置いた: {doc}（書いて、{br} にコミットする。push はしない）')
    print(f'ゲームに入れる: python "{os.path.join(path, "install.py")}" <Unity プロジェクトのパス> --game {slug}')
    return 0


def cmd_record(args):
    title = None
    if '--title' in args:
        i = args.index('--title')
        if i + 1 >= len(args):
            sys.exit('--title の後に題を書く')
        title = args[i + 1]
        args = args[:i] + args[i + 2:]
    if len(args) != 2:
        print(__doc__); return 2
    game, topic = args
    need_game(game)
    if not SLUG.fullmatch(topic):
        sys.exit('topic は英小文字・数字・ハイフンで（例 ui-click-by-label）')
    today = datetime.date.today()
    slug, game = game, public_name(game)  # 記録には公開するときの名前を使う
    path = os.path.join(RECORDS_DIR, f'{today:%Y%m%d}-{game}-{topic}.md')
    if os.path.exists(path):
        sys.exit(f'もうある: {path}')
    with open(TEMPLATE, encoding='utf-8') as f:
        text = f.read()
    text = text.replace('{title}', title or topic).replace('{game}', game).replace('{date}', today.isoformat())
    with open(path, 'w', encoding='utf-8', newline='\n') as f:
        f.write(text)
    branch = git('branch', '--show-current', check=False)
    if branch != 'game/' + slug:
        print(f'注意: 今のブランチは {branch or "(なし)"}。ゲームでの試しなら game/{slug}（の worktree）で作る')
    print(os.path.relpath(path, KIT))
    return 0


def cmd_records(args):
    want = None
    if '--status' in args:
        i = args.index('--status')
        want = args[i + 1] if i + 1 < len(args) else None
    for f, meta in record_files():
        if want and meta.get('status') != want:
            continue
        print(f'{meta.get("status", "?"):<10} {meta.get("game", "?"):<14} {f}  {meta.get("title", "")}')
    return 0


def cmd_setup(_args):
    git('config', 'core.hooksPath', '.githooks')
    print('core.hooksPath = .githooks（game/* の push を止める pre-push hook が効く）')
    if not os.path.exists(os.path.join(KIT, '.githooks', 'pre-push')):
        print('注意: このブランチに .githooks/pre-push が無い。git merge develop で取り込む')
    for br in git('for-each-ref', '--format=%(refname:short) %(upstream:short)', 'refs/heads/game/').splitlines():
        name, _, up = br.partition(' ')
        if up:
            git('branch', '--unset-upstream', name)
            print(f'{name}: 追跡していたリモート（{up}）を外した')
    return 0


def cmd_candidates(args):
    if len(args) != 1:
        print(__doc__); return 2
    slug = args[0]
    need_game(slug)
    br = 'game/' + slug
    if not branch_exists(br):
        sys.exit(f'{br} が無い')
    files = undistilled_files(br)
    print(f'## {br} で変えて、今も develop と違うファイル')
    print('\n'.join(f'    {f}' for f in files) if files else '（なし）')
    print()
    print(f'## それを含む、develop にまだ無いコミット（古い順。企画書だけのコミットは除く）')
    lines = [l for l in git('cherry', '-v', 'develop', br).splitlines()
             if l.startswith('+') and not plan_only(l.split(' ', 2)[1])
             and set(git('show', '--name-only', '--format=', l.split(' ', 2)[1]).splitlines()) & set(files)]
    if not lines:
        print('（なし）')
    for l in lines:
        _, sha, subject = l.split(' ', 2)
        files = git('show', '--name-only', '--format=', sha).splitlines()
        print(f'{sha[:9]} {subject}')
        for f in files:
            print(f'    {f}')
    print()
    print(f'## {br} の記録で、蒸留していないもの（trial / adopted）')
    on_develop = {f for f, _ in record_files('develop')}
    found = False
    for f, meta in record_files(br):
        if meta.get('status') in ('trial', 'adopted'):
            mark = '' if f not in on_develop else '（develop にもある）'
            print(f'{meta["status"]:<8} docs/records/{f}  {meta.get("title", "")}{mark}')
            found = True
    if not found:
        print('（なし）')
    return 0


def game_names():
    names = set()
    for slug in games():
        meta = parse_meta(game_doc(slug))
        title, public = meta.get('title', ''), (meta.get('public_name') or '').lower()
        for n in (slug, slug.replace('-', '_'), slug.replace('-', ''), title, title.replace(' ', '')):
            if len(n) >= 4 and n.lower() != public:
                names.add(n.lower())
    return sorted(names)


def cmd_check_generic(args):
    base = args[0] if args else 'develop'
    fork = git('merge-base', base, 'HEAD')
    diff = git('diff', '--unified=0', '--no-color', fork, '--', *PUBLIC_DIRS)  # まだコミットしていない変更も含む
    names = game_names()
    hits, path, line_no = [], None, 0
    for line in diff.splitlines():
        if line.startswith('+++ '):
            path = line[6:] if line.startswith('+++ b/') else None
        elif line.startswith('@@'):
            m = re.search(r'\+(\d+)', line)
            line_no = int(m.group(1)) if m else 0
        elif line.startswith('+') and path:
            low = line[1:].lower()
            for n in names:
                if re.search(r'(?<![a-z0-9])' + re.escape(n) + r'(?![a-z0-9])', low):
                    hits.append(f'{path}:{line_no}: {n}: {line[1:].strip()[:100]}')
            line_no += 1
    # まだ git に足していない新しいファイル（diff に出ない）
    added_paths = git('diff', '--name-only', '--diff-filter=AR', fork, '--', *PUBLIC_DIRS).splitlines()
    for path in added_paths + git('ls-files', '--others', '--exclude-standard', '--', *PUBLIC_DIRS).splitlines():
        low = path.lower()
        for n in names:
            if re.search(r'(?<![a-z0-9])' + re.escape(n) + r'(?![a-z0-9])', low):
                hits.append(f'{path}: {n}: ファイル名')
    for path in git('ls-files', '--others', '--exclude-standard', '--', *PUBLIC_DIRS).splitlines():
        try:
            with open(os.path.join(KIT, path), encoding='utf-8') as f:
                lines = f.read().splitlines()
        except (UnicodeDecodeError, OSError):
            continue
        for i, text in enumerate(lines, 1):
            low = text.lower()
            for n in names:
                if re.search(r'(?<![a-z0-9])' + re.escape(n) + r'(?![a-z0-9])', low):
                    hits.append(f'{path}:{i}: {n}: {text.strip()[:100]}')
    # 手元だけの計画（企画書・ロードマップ・private/）が入っていないか
    changed = git('diff', '--name-only', '--diff-filter=AMR', fork).splitlines()
    changed += git('ls-files', '--others', '--exclude-standard').splitlines()
    plans = sorted({p for p in changed if PLAN_PATHS.match(p)})
    if hits:
        print(f'ゲームの名前が残っている（{base} から足した行・ファイル名。記録には企画書の public_name を使う）:')
        print('\n'.join(hits))
    if plans:
        print('手元だけの計画が入っている（公開するブランチに入れない。企画書は game/<slug> にだけ置く）:')
        print('\n'.join(plans))
    if hits or plans:
        return 1
    print(f'OK: {base} からの変更に、ゲームの名前も計画のファイルも無い')
    return 0


def main():
    if len(sys.argv) < 2 or sys.argv[1] in ('-h', '--help', 'help'):
        print(__doc__); return 0
    cmd, args = sys.argv[1], sys.argv[2:]
    fn = {'status': cmd_status, 'worktree': cmd_worktree, 'record': cmd_record, 'records': cmd_records,
          'setup': cmd_setup, 'candidates': cmd_candidates, 'check-generic': cmd_check_generic}.get(cmd)
    if not fn:
        print(__doc__); return 2
    return fn(args)


if __name__ == '__main__':
    sys.stdout.reconfigure(encoding='utf-8')
    sys.exit(main())
