# Unity エディターのウィンドウを調べる。-Press を付けたときだけ、ダイアログのボタンを押す。
# 使い方:
#   unity-windows.ps1                               調べるだけ
#   unity-windows.ps1 -Press <ボタン> [-Title <タイトル>]   そのボタンを持つダイアログ（タイトルも指定すればそれに限る）のボタンを押す
#     出力: pressed: <タイトル> | <ボタン>  /  notfound: <理由>
#     押し方: ダイアログに WM_COMMAND（BN_CLICKED）を送る。キー入力・マウスは使わない（ほかのウィンドウに漏れない）
# 出力（調べるとき。1 行ずつ）:
#   dialog: <タイトル> | buttons: <ボタン1>, <ボタン2> ... | text: <本文>   … Windows の標準ダイアログ（#32770）が開いている = エディターが止まっている
#   busy: <タイトル>                                         … Unity の進捗表示（Hold on / Running managed callbacks など）。待てば消える
#   hung: <タイトル>                                         … メインウィンドウが「応答なし」
#   window: <タイトル> (<クラス>)                             … そのほかの見えているウィンドウ（進捗表示など）
#   none                                                      … Unity が動いていない
param([string]$Press = '', [string]$Title = '')
$ErrorActionPreference = 'SilentlyContinue'
[Console]::OutputEncoding = [Text.Encoding]::UTF8  # bash・python に UTF-8 で渡す（既定は ANSI で、日本語のタイトル・本文が化ける）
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
  [DllImport("user32.dll")] public static extern int GetDlgCtrlID(IntPtr h);
  [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
  [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, StringBuilder l, uint flags, uint timeout, out IntPtr result);
  // ほかのプロセスの Edit の中身は GetWindowText では取れないので WM_GETTEXT を送る（止まっていても 200ms で諦める）
  public static string GetText(IntPtr h) { var s = new StringBuilder(4096); IntPtr r; SendMessageTimeout(h, 0x000D, (IntPtr)4096, s, 0x0002, 200, out r); return s.ToString(); }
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
  public static string Body(IntPtr h) {
    var parts = new List<string>();
    EnumChildWindows(h, (c, p) => { var k = Cls(c); if (k == "Static" || k == "Edit") { var t = GetText(c).Trim(); if (t.Length > 0) parts.Add(t); } return true; }, IntPtr.Zero);
    return string.Join(" / ", parts).Replace("\r", " ").Replace("\n", " ");
  }
  // ボタンの文字（& を除いて比べる）が一致するボタンを押す。押せたら true
  public static bool Click(IntPtr dlg, string label) {
    IntPtr found = IntPtr.Zero;
    EnumChildWindows(dlg, (c, p) => { if (Cls(c) == "Button" && Text(c).Replace("&", "") == label) { found = c; return false; } return true; }, IntPtr.Zero);
    if (found == IntPtr.Zero) return false;
    int id = GetDlgCtrlID(found);
    const uint WM_COMMAND = 0x0111; // wParam: 下位 = コントロール ID、上位 = BN_CLICKED(0)
    return PostMessage(dlg, WM_COMMAND, (IntPtr)(id & 0xFFFF), found);
  }
}
"@
$procs = Get-Process -Name Unity -ErrorAction SilentlyContinue
if (-not $procs) { 'none'; exit }
$pids = New-Object 'System.Collections.Generic.HashSet[uint32]'
foreach ($p in $procs) { [void]$pids.Add([uint32]$p.Id) }
if ($Press -ne '') {
  foreach ($h in [UnityWin]::Top($pids)) {
    if ([UnityWin]::Cls($h) -ne '#32770') { continue }
    $t = [UnityWin]::Text($h)
    if ($Title -ne '' -and $t -ne $Title) { continue }
    if (-not ([UnityWin]::Buttons($h) -contains $Press)) { continue }
    if ([UnityWin]::Click($h, $Press)) {
      for ($i = 0; $i -lt 20 -and [UnityWin]::IsWindow($h) -and [UnityWin]::IsWindowVisible($h); $i++) { Start-Sleep -Milliseconds 100 }
      "pressed: $t | $Press"; exit 0
    }
  }
  "notfound: ボタン「$Press」を持つダイアログが無い"; exit 1
}
foreach ($h in [UnityWin]::Top($pids)) {
  $title = [UnityWin]::Text($h); $cls = [UnityWin]::Cls($h)
  if ($cls -eq '#32770') {
    $b = [UnityWin]::Buttons($h) -join ', '
    if ($title -match '^Hold on|\(busy for ' -or $b -match 'Skip Transcoding') { "busy: $title" }
    else { "dialog: $title | buttons: $b | text: $([UnityWin]::Body($h))" }
  } elseif ([UnityWin]::IsHungAppWindow($h)) {
    "hung: $title"
  } elseif ($title.Length -gt 0) {
    "window: $title ($cls)"
  }
}
