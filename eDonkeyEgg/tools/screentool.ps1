# 开发用：整屏截图 / 按物理屏幕坐标点击（DPI-aware）。
# 用法：
#   powershell -ExecutionPolicy Bypass -File tools\screentool.ps1 -action shot -out screen.png
#   powershell -ExecutionPolicy Bypass -File tools\screentool.ps1 -action click -x 1800 -y 1040 -button right
param(
    [string]$action = "shot",
    [string]$out = "screen.png",
    [int]$x = 0,
    [int]$y = 0,
    [string]$button = "left",
    [switch]$double,
    [int]$delayMs = 700
)

Add-Type -AssemblyName System.Drawing
Add-Type @"
using System;
using System.Runtime.InteropServices;
public class ScreenTool {
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint flags, int dx, int dy, uint data, IntPtr extra);
  [DllImport("user32.dll")] public static extern int GetSystemMetrics(int index);
}
"@

[ScreenTool]::SetProcessDPIAware() | Out-Null

if ($action -eq "shot") {
    $w = [ScreenTool]::GetSystemMetrics(0)
    $h = [ScreenTool]::GetSystemMetrics(1)
    $bmp = New-Object System.Drawing.Bitmap $w, $h
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen(0, 0, 0, 0, (New-Object System.Drawing.Size $w, $h))
    $bmp.Save($out, [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $bmp.Dispose()
    Write-Output ("SAVED " + $out + " " + $w + "x" + $h)
    exit 0
}

if ($action -eq "click") {
    [ScreenTool]::SetCursorPos($x, $y) | Out-Null
    Start-Sleep -Milliseconds 150
    $down = 0x0002; $up = 0x0004
    if ($button -eq "right") { $down = 0x0008; $up = 0x0010 }
    [ScreenTool]::mouse_event($down, 0, 0, 0, [IntPtr]::Zero)
    Start-Sleep -Milliseconds 60
    [ScreenTool]::mouse_event($up, 0, 0, 0, [IntPtr]::Zero)
    if ($double) {
        Start-Sleep -Milliseconds 80
        [ScreenTool]::mouse_event($down, 0, 0, 0, [IntPtr]::Zero)
        Start-Sleep -Milliseconds 60
        [ScreenTool]::mouse_event($up, 0, 0, 0, [IntPtr]::Zero)
    }
    Write-Output ("CLICKED " + $x + "," + $y + " " + $button)
    exit 0
}

Write-Output ("UNKNOWN_ACTION " + $action)
exit 1
