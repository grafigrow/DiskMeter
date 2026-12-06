$ErrorActionPreference = "Stop"

$RootDir = Split-Path -Parent $PSScriptRoot
$OutDir = Join-Path $RootDir "store-assets\screenshots"
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

$ExePath = Join-Path $RootDir "dist\DiskMeter.exe"
if (-not (Test-Path $ExePath)) { throw "Missing $ExePath. Run .\scripts\build.ps1 first." }

Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.Windows.Forms
Add-Type @"
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

public class DiskCapHelper {
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }
    public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int X, int Y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint dwFlags, int dx, int dy, uint dwData, UIntPtr dwExtraInfo);

    public static List<IntPtr> FindPidWindows(uint pid, string titleContains) {
        var list = new List<IntPtr>();
        EnumWindows((h, l) => {
            if (!IsWindowVisible(h)) return true;
            uint p;
            GetWindowThreadProcessId(h, out p);
            if (p != pid) return true;
            RECT r;
            GetWindowRect(h, out r);
            if ((r.Right - r.Left) < 20 || (r.Bottom - r.Top) < 15) return true;
            var sb = new StringBuilder(256);
            GetWindowText(h, sb, 256);
            if (string.IsNullOrEmpty(titleContains) || sb.ToString().IndexOf(titleContains, StringComparison.OrdinalIgnoreCase) >= 0) {
                list.Add(h);
            }
            return true;
        }, IntPtr.Zero);
        return list;
    }

    public static void LeftClick(int x, int y) {
        SetCursorPos(x, y);
        System.Threading.Thread.Sleep(80);
        mouse_event(0x0002, 0, 0, 0, UIntPtr.Zero);
        mouse_event(0x0004, 0, 0, 0, UIntPtr.Zero);
    }
}
"@

[DiskCapHelper]::SetProcessDPIAware() | Out-Null

function Save-FullScreen([string]$fileName) {
    $bounds = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $bmp = New-Object System.Drawing.Bitmap $bounds.Width, $bounds.Height
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($bounds.Location, [System.Drawing.Point]::Empty, $bounds.Size)
    $outPath = Join-Path $OutDir $fileName
    $bmp.Save($outPath, [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose()
    $bmp.Dispose()
    Write-Host "Saved $outPath ($($bounds.Width)x$($bounds.Height))" -ForegroundColor Green
}

# Create clean Store-safe sample folder so real scans show crisp bar chart & exact duplicates without exposing private user folders
$SampleDir = Join-Path $env:TEMP "DiskMeter_Showcase_Workspace"
if (Test-Path $SampleDir) { Remove-Item -Recurse -Force $SampleDir }
New-Item -ItemType Directory -Force -Path "$SampleDir\Design_Assets", "$SampleDir\Project_Backups", "$SampleDir\Archives", "$SampleDir\Screenshots" | Out-Null

function New-DummyFile([string]$p, [int]$kb, [byte]$seed) {
    $b = New-Object byte[] ($kb * 1024)
    for ($i = 0; $i -lt $b.Length; $i++) { $b[$i] = [byte](($i + $seed) -band 0xFF) }
    [System.IO.File]::WriteAllBytes($p, $b)
}
New-DummyFile "$SampleDir\Design_Assets\Hero_Banner_Master.png" 4200 11
New-DummyFile "$SampleDir\Design_Assets\Product_Showcase_4K.psd" 6800 22
New-DummyFile "$SampleDir\Project_Backups\Hero_Banner_Master_Copy.png" 4200 11
New-DummyFile "$SampleDir\Archives\SDK_Bundle_Backup.zip" 5100 33
New-DummyFile "$SampleDir\Project_Backups\SDK_Bundle_Backup (1).zip" 5100 33
New-DummyFile "$SampleDir\Screenshots\Desktop_Capture_01.png" 1600 44
New-DummyFile "$SampleDir\Project_Backups\Desktop_Capture_01_dup.png" 1600 44

Write-Host "Temporarily minimizing background windows for clean Store screenshots (~14s)..." -ForegroundColor Cyan
Start-Sleep -Seconds 2
$shell = New-Object -ComObject Shell.Application
$shell.MinimizeAll()
Start-Sleep -Milliseconds 900

Get-Process DiskMeter -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 300

# Launch DiskMeter scanning the clean sample workspace directly
$proc = Start-Process -FilePath $ExePath -ArgumentList "--scan `"$SampleDir`"" -PassThru
Start-Sleep -Seconds 3

$mainWins = [DiskCapHelper]::FindPidWindows([uint32]$proc.Id, "DiskMeter by GrafiGrow")
$stripWins = [DiskCapHelper]::FindPidWindows([uint32]$proc.Id, "") | Where-Object { $_ -notin $mainWins }

$bounds = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
$wa = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea

if ($stripWins.Count -gt 0) {
    $sHwnd = $stripWins[0]
    $sr = New-Object DiskCapHelper+RECT
    [DiskCapHelper]::GetWindowRect($sHwnd, [ref]$sr) | Out-Null
    $sw = $sr.Right - $sr.Left
    $sh = $sr.Bottom - $sr.Top
    $tbH = $bounds.Height - $wa.Bottom
    $sy = $wa.Bottom + [int][Math]::Max(2, ($tbH - $sh) / 2)
    [DiskCapHelper]::SetWindowPos($sHwnd, [IntPtr](-1), 1600 - $sw - 12, $sy, 0, 0, 0x0001 -bor 0x0010) | Out-Null
}

if ($mainWins.Count -gt 0) {
    $mHwnd = $mainWins[0]
    $mr = New-Object DiskCapHelper+RECT
    [DiskCapHelper]::GetWindowRect($mHwnd, [ref]$mr) | Out-Null
    $mw = $mr.Right - $mr.Left
    $mh = $mr.Bottom - $mr.Top
    $mx = [int](($bounds.Width - $mw) / 2)
    $my = [int](($wa.Bottom - $mh) / 2)
    [DiskCapHelper]::SetWindowPos($mHwnd, [IntPtr](-1), $mx, $my, 0, 0, 0x0001) | Out-Null
    Start-Sleep -Milliseconds 300

    Start-Sleep -Seconds 2
    [DiskCapHelper]::SetCursorPos($mx + 20, $my + 20) | Out-Null
    Start-Sleep -Milliseconds 300
    Save-FullScreen "01-space-breakdown.png"

    # Click Duplicate Finder tab button (header=74, drives=74, titlebar~32 -> tab bar Y ~201)
    [DiskCapHelper]::LeftClick($mx + 260, $my + 201)
    Start-Sleep -Milliseconds 600
    Save-FullScreen "02-duplicate-finder.png"

    # Click Largest Files tab button
    [DiskCapHelper]::LeftClick($mx + 422, $my + 201)
    Start-Sleep -Milliseconds 600
    Save-FullScreen "03-largest-files.png"
}

Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue
if (Test-Path $SampleDir) { Remove-Item -Recurse -Force $SampleDir }
Start-Sleep -Milliseconds 300
$shell.UndoMinimizeAll()
Write-Host "ALL DISKMETER SCREENSHOTS CAPTURED in $OutDir" -ForegroundColor Cyan
