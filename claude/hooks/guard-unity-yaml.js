// PreToolUse hook: シーン(.unity)と Prefab(.prefab)の YAML を直接書き換えるのを止める。
// 直接書くと Unity が「ディスク上で変更されました」ダイアログを出したり、参照が壊れたりする。
// 代わりに EditorBridge の編集コマンドを使う。読むだけ(grep/cat/Read)は止めない。
let raw = '';
process.stdin.on('data', d => (raw += d));
process.stdin.on('end', () => {
  let input;
  try { input = JSON.parse(raw); } catch { process.exit(0); }
  const tool = input.tool_name || '';
  const ti = input.tool_input || {};
  const ext = /\.(unity|prefab)\b/i;
  let hit = null;

  if (['Edit', 'Write', 'MultiEdit'].includes(tool)) {
    const f = ti.file_path || '';
    if (/\.(unity|prefab)$/i.test(f)) hit = f;
  } else if (tool === 'Bash' || tool === 'PowerShell') {
    const cmd = ti.command || '';
    if (ext.test(cmd)) {
      // どれも「同じ行の中で .unity/.prefab に書いている」ときだけ当てる（文章中に拡張子が出るだけでは止めない）。
      const T = String.raw`[^|;&\n]*\.(unity|prefab)\b`;
      const writes = [
        new RegExp(String.raw`\bsed\b[^|;&\n]*\s-i` + T, 'i'),                  // sed -i ... x.unity
        /(^|[\s;&|(]|\d)>{1,2}\s*["']?[^\s"'|;&]*\.(unity|prefab)\b/im,       // > x.prefab / >> x.unity（<名前>.prefab のような書き方は除く）
        new RegExp(String.raw`\btee\b` + T, 'i'),                               // tee x.unity
        new RegExp(String.raw`\b(perl|ruby)\b[^|;&\n]*\s-[a-z]*i` + T, 'i'),    // perl -pi ... x.unity
        /open\(\s*[^,)\n]*\.(unity|prefab)["']?\s*,\s*["'][^"']*[wa+]/i,       // open("x.unity", "w")
        /\.(unity|prefab)["']?\s*\)?\.write_(text|bytes)/i,                    // Path("x.unity").write_text
        /(writeFileSync|WriteAllText|WriteAllBytes)\(\s*[^,)\n]*\.(unity|prefab)/i,
        new RegExp(String.raw`\b(Set-Content|Out-File|Add-Content|cp|mv|Copy-Item|Move-Item)\b` + T, 'i'),
      ];
      if (writes.some(r => r.test(cmd))) hit = cmd.split('\n')[0].slice(0, 160);
    }
  }
  if (!hit) process.exit(0);

  process.stderr.write(
    `Blocked: シーン/Prefab の YAML を直接書き換えようとしています (${hit})。\n` +
    `EditorBridge の編集コマンドを使ってください (bash .claude/skills/unity-test/bridge.sh <cmd> ...):\n` +
    `  scene-new / prefab-new <path> [source] / add / set / remove / component / get / save / discard\n` +
    `詳しくは bridge.sh help。読むだけ(grep/cat/Read)は問題ありません。\n` +
    `どうしても YAML を直す必要がある場合は、理由を書いてユーザーに確認してください。`
  );
  process.exit(2);
});
