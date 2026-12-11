# 开发用：按窗口内物理像素坐标点击 / 右键 / 滚轮。
# 用法：
#   powershell -ExecutionPolicy Bypass -File tools\click-rel.ps1 -x 670 -y 100
#   powershell -ExecutionPolicy Bypass -File tools\click-rel.ps1 -x 200 -y 300 -button right
param(
    [int]$x = 0,
    [int]$y = 0,
    [string]$button = "left",
    [switch]$double
)

Add-Type @"
using System;
using System.Runtime.InteropServices;
public class RelClick {
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT r);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint flags, int dx, int dy, uint data, IntPtr extra);
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
}
"@

[RelClick]::SetProcessDPIAware() | Out-Null
$proc = Get-Process eDonkeyEgg -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
if (-not $proc) { Write-Output "WINDOW_NOT_FOUND"; exit 1 }
$hwnd = $proc.MainWindowHandle
[RelClick]::SetForegroundWindow($hwnd) | Out-Null
Start-Sleep -Milliseconds 250

$rect = New-Object RelClick+RECT
[RelClick]::GetWindowRect($hwnd, [ref]$rect) | Out-Null
$px = $rect.Left + $x
$py = $rect.Top + $y
[RelClick]::SetCursorPos($px, $py) | Out-Null
Start-Sleep -Milliseconds 150

$down = 0x0002; $up = 0x0004
if ($button -eq "right") { $down = 0x0008; $up = 0x0010 }
[RelClick]::mouse_event($down, 0, 0, 0, [IntPtr]::Zero)
Start-Sleep -Milliseconds 60
[RelClick]::mouse_event($up, 0, 0, 0, [IntPtr]::Zero)
if ($double) {
    Start-Sleep -Milliseconds 80
    [RelClick]::mouse_event($down, 0, 0, 0, [IntPtr]::Zero)
    Start-Sleep -Milliseconds 60
    [RelClick]::mouse_event($up, 0, 0, 0, [IntPtr]::Zero)
}
Write-Output ("CLICKED window+($x,$y) -> screen($px,$py) window=$($rect.Left),$($rect.Top)")
