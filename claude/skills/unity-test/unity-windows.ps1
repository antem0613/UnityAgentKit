# Unity エディターのウィンドウを調べる（読むだけ。押したり閉じたりはしない）。
# 出力（1 行ずつ）:
#   dialog: <タイトル> | buttons: <ボタン1>, <ボタン2> ...   … Windows の標準ダイアログ（#32770）が開いている = エディターが止まっている
#   busy: <タイトル>                                         … Unity の進捗表示（Hold on / Running managed callbacks など）。待てば消える
#   hung: <タイトル>                                         … メインウィンドウが「応答なし」
#   window: <タイトル> (<クラス>)                             … そのほかの見えているウィンドウ（進捗表示など）
#   none                                                      … Unity が動いていない
$ErrorActionPreference = 'SilentlyContinue'
Add-Type @"
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
public static class UnityWin {
  public delegate bool EnumProc(IntPtr h, IntPtr p);
  [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc f, IntPtr p);
  [DllImport("user32.dll")] public static extern bool EnumChildWindows(IntPtr parent, EnumProc f, IntPtr p);
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] public static extern bool IsHungAppWindow(IntPtr h);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
  public static string Text(IntPtr h) { var s = new StringBuilder(512); GetWindowText(h, s, 512); return s.ToString(); }
  public static string Cls(IntPtr h) { var s = new StringBuilder(256); GetClassName(h, s, 256); return s.ToString(); }
  public static List<IntPtr> Top(HashSet<uint> pids) {
    var list = new List<IntPtr>();
    EnumWindows((h, p) => { uint pid; GetWindowThreadProcessId(h, out pid); if (pids.Contains(pid) && IsWindowVisible(h)) list.Add(h); return true; }, IntPtr.Zero);
    return list;
  }
  public static List<string> Buttons(IntPtr h) {
    var list = new List<string>();
    EnumChildWindows(h, (c, p) => { if (Cls(c) == "Button") { var t = Text(c); if (t.Length > 0) list.Add(t.Replace("&", "")); } return true; }, IntPtr.Zero);
    return list;
  }
}
"@
$procs = Get-Process -Name Unity -ErrorAction SilentlyContinue
if (-not $procs) { 'none'; exit }
$pids = New-Object 'System.Collections.Generic.HashSet[uint32]'
foreach ($p in $procs) { [void]$pids.Add([uint32]$p.Id) }
foreach ($h in [UnityWin]::Top($pids)) {
  $title = [UnityWin]::Text($h); $cls = [UnityWin]::Cls($h)
  if ($cls -eq '#32770') {
    $b = [UnityWin]::Buttons($h) -join ', '
    if ($title -match '^Hold on|\(busy for ' -or $b -match 'Skip Transcoding') { "busy: $title" }
    else { "dialog: $title | buttons: $b" }
  } elseif ([UnityWin]::IsHungAppWindow($h)) {
    "hung: $title"
  } elseif ($title.Length -gt 0) {
    "window: $title ($cls)"
  }
}
