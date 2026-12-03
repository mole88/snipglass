Add-Type @'
using System;
using System.Runtime.InteropServices;
using System.Text;
public class WEnum {
  public delegate bool EnumProc(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint p);
  [DllImport("user32.dll")] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
  public struct RECT { public int L, T, R, B; }
}
'@
$procId = (Get-Process TextSnap | Select-Object -First 1).Id
$results = New-Object System.Collections.ArrayList
$cb = [WEnum+EnumProc]{
  param($h, $l)
  $p = 0
  [void][WEnum]::GetWindowThreadProcessId($h, [ref]$p)
  if ($p -eq $procId) {
    $c = New-Object Text.StringBuilder 256
    [void][WEnum]::GetClassName($h, $c, 256)
    $r = New-Object WEnum+RECT
    [void][WEnum]::GetWindowRect($h, [ref]$r)
    $ex = [WEnum]::GetWindowLong($h, -20)
    [void]$results.Add("vis=$([WEnum]::IsWindowVisible($h)) ex=0x$($ex.ToString('X')) rect=$($r.L),$($r.T),$($r.R),$($r.B) class=$c")
  }
  return $true
}
[void][WEnum]::EnumWindows($cb, [IntPtr]::Zero)
Write-Output "procId=$procId count=$($results.Count)"
$results | ForEach-Object { Write-Output $_ }
