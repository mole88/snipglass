param(
  [Parameter(Mandatory = $true)][ValidateSet("shot", "compare", "drag", "escape", "click", "rightclick")]
  [string]$Action,
  [string]$Path,
  [string]$Frag,
  [int]$X, [int]$Y, [int]$X2, [int]$Y2
)

Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type @'
using System;
using System.Runtime.InteropServices;
public class DpiHelper {
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint f, uint dx, uint dy, uint d, IntPtr e);
  [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, IntPtr extra);
  [DllImport("user32.dll")] public static extern int GetSystemMetrics(int i);
}
'@
[void][DpiHelper]::SetProcessDPIAware()

function Take-Shot {
  $w = [DpiHelper]::GetSystemMetrics(0)
  $h = [DpiHelper]::GetSystemMetrics(1)
  $bmp = New-Object System.Drawing.Bitmap $w, $h
  $g = [System.Drawing.Graphics]::FromImage($bmp)
  $g.CopyFromScreen(0, 0, 0, 0, (New-Object System.Drawing.Size $w, $h))
  $bmp.Save($Path, [System.Drawing.Imaging.ImageFormat]::Png)
  Write-Output "shot=$Path size=${w}x${h}"
  $g.Dispose(); $bmp.Dispose()
}

function Compare-Crop {
  $full = [System.Drawing.Bitmap]::FromFile($Path)
  $fragment = [System.Drawing.Bitmap]::FromFile($Frag)
  $w = $fragment.Width; $h = $fragment.Height
  $identical = 0; $different = 0; $maxDiff = 0
  for ($yy = 0; $yy -lt $h; $yy += 3) {
    for ($xx = 0; $xx -lt $w; $xx += 3) {
      $a = $full.GetPixel($X + $xx, $Y + $yy)
      $b = $fragment.GetPixel($xx, $yy)
      $d = [Math]::Abs($a.R - $b.R) + [Math]::Abs($a.G - $b.G) + [Math]::Abs($a.B - $b.B)
      if ($d -eq 0) { $identical++ } else { $different++; if ($d -gt $maxDiff) { $maxDiff = $d } }
    }
  }
  Write-Output "cropCompare identical=$identical different=$different maxSumDiff=$maxDiff"
  $full.Dispose(); $fragment.Dispose()
}

switch ($Action) {
  "shot" { Take-Shot }
  "compare" { Compare-Crop }
  "drag" {
    [void][DpiHelper]::SetCursorPos($X, $Y)
    Start-Sleep -Milliseconds 250
    [DpiHelper]::mouse_event(0x0002, 0, 0, 0, [IntPtr]::Zero)
    Start-Sleep -Milliseconds 120
    for ($i = 1; $i -le 12; $i++) {
      [void][DpiHelper]::SetCursorPos($X + [int](($X2 - $X) * $i / 12), $Y + [int](($Y2 - $Y) * $i / 12))
      Start-Sleep -Milliseconds 25
    }
    Start-Sleep -Milliseconds 120
    [DpiHelper]::mouse_event(0x0004, 0, 0, 0, [IntPtr]::Zero)
    Write-Output "dragged $X,$Y -> $X2,$Y2"
  }
  "escape" {
    [DpiHelper]::keybd_event(0x1B, 0, 0, [IntPtr]::Zero)
    [DpiHelper]::keybd_event(0x1B, 0, 2, [IntPtr]::Zero)
    Write-Output "escape sent"
  }
  "click" {
    [void][DpiHelper]::SetCursorPos($X, $Y)
    Start-Sleep -Milliseconds 200
    [DpiHelper]::mouse_event(0x0002, 0, 0, 0, [IntPtr]::Zero)
    Start-Sleep -Milliseconds 50
    [DpiHelper]::mouse_event(0x0004, 0, 0, 0, [IntPtr]::Zero)
    Write-Output "clicked $X,$Y"
  }
  "rightclick" {
    [void][DpiHelper]::SetCursorPos($X, $Y)
    Start-Sleep -Milliseconds 200
    [DpiHelper]::mouse_event(0x0008, 0, 0, 0, [IntPtr]::Zero)
    Start-Sleep -Milliseconds 50
    [DpiHelper]::mouse_event(0x0010, 0, 0, 0, [IntPtr]::Zero)
    Write-Output "right-clicked $X,$Y"
  }
}
