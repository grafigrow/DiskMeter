$ErrorActionPreference = "Stop"

$RootDir = Split-Path -Parent $PSScriptRoot
$SrcDir = Join-Path $RootDir "src"
$DistDir = Join-Path $RootDir "dist"
$ExePath = Join-Path $DistDir "DiskMeter.exe"
$ProofPath = Join-Path $DistDir "PROOF-REPORT.md"

Write-Host "=== DiskMeter Verification & Engineering Proof Suite ===" -ForegroundColor Cyan

if (-not (Test-Path $ExePath)) {
    throw "Missing compiled binary: $ExePath. Run .\scripts\build.ps1 first."
}

$VerInfo = (Get-Item $ExePath).VersionInfo
Write-Host "[1/6] Binary metadata: Product=$($VerInfo.ProductName) FileVersion=$($VerInfo.FileVersion)"
if ($VerInfo.FileVersion -ne "1.0.0.0") {
    throw "Unexpected FileVersion: $($VerInfo.FileVersion)"
}

Write-Host "[2/6] Running C# unit + deduplication engine tests..."
$TestHarness = Join-Path $env:TEMP "DiskMeterUnitTests.exe"
$TestCs = Join-Path $env:TEMP "DiskMeterUnitTests.cs"

@'
using System;
using System.Collections.Generic;
using System.IO;
using DiskMeter;

class UnitTests
{
    static void Assert(bool cond, string msg)
    {
        if (!cond) throw new Exception("ASSERT FAILED: " + msg);
    }

    static void Main()
    {
        // Size formatting
        Assert(DiskFormatter.FormatBytes(0) == "0 B", "0 B");
        Assert(DiskFormatter.FormatBytes(512) == "512 B", "512 B");
        Assert(DiskFormatter.FormatBytes(1536) == "1.5 KB", "1.5 KB");
        Assert(DiskFormatter.FormatBytes(5L * 1024 * 1024) == "5.0 MB", "5.0 MB");
        Assert(DiskFormatter.FormatBytes(2L * 1024 * 1024 * 1024) == "2.00 GB", "2.00 GB");
        Assert(DiskFormatter.ShortFolderName("Downloads", 20) == "Downloads", "Short folder");
        Assert(DiskFormatter.ShortFolderName("ABCDEFGHIJKLMNOPQRSTUVWXYZ", 10).Length == 10, "Truncated length");

        // AppSettings normalization
        AppSettings s = new AppSettings();
        s.WidgetOpacity = 0.05;
        s.LowSpaceThresholdPercent = 99;
        s.LastScanPath = null;
        s.Normalize();
        Assert(Math.Abs(s.WidgetOpacity - 0.95) < 0.001, "Invalid opacity normalized");
        Assert(s.LowSpaceThresholdPercent == 10, "Invalid low space % normalized");
        Assert(s.LastScanPath == "", "Null path normalized");

        // End-to-end 2-stage SHA-256 deduplication test (size + partial hash + full SHA-256)
        string tmp = Path.Combine(Path.GetTempPath(), "DiskMeter_Unit_" + Guid.NewGuid().ToString("N"));
        try
        {
            string dirA = Path.Combine(tmp, "Docs");
            string dirB = Path.Combine(tmp, "Downloads");
            Directory.CreateDirectory(dirA);
            Directory.CreateDirectory(dirB);

            byte[] a = new byte[16384];
            for (int i = 0; i < a.Length; i++) a[i] = (byte)(i & 0xFF);

            // Near-identical copy differing ONLY in middle byte 7000 (passes partial head+tail 4KB hash, caught by full SHA-256!)
            byte[] nearDup = (byte[])a.Clone();
            nearDup[7000] ^= 0xAA;

            File.WriteAllBytes(Path.Combine(dirA, "orig.dat"), a);
            File.WriteAllBytes(Path.Combine(dirB, "copy.dat"), a);
            File.WriteAllBytes(Path.Combine(dirB, "near.dat"), nearDup);
            File.WriteAllBytes(Path.Combine(tmp, "unique.txt"), new byte[] { 1, 2, 3, 4 });

            DiskScanResult res = DiskScanner.ScanDirectory(tmp, () => false, null);
            Assert(res.TotalFiles == 4, "Expected 4 files, got " + res.TotalFiles);
            Assert(res.TotalBytes == 16384 * 3 + 4, "Total bytes mismatch");
            Assert(res.DuplicateGroups.Count == 1, "Near-duplicate must NOT merge! Groups=" + res.DuplicateGroups.Count);
            Assert(res.DuplicateGroups[0].Files.Count == 2, "Expected 2 files in exact duplicate group");
            Assert(res.TotalRecoverableDuplicateBytes == 16384, "Expected 16384 recoverable bytes");
            Assert(res.TopFolders.Count >= 2, "Expected TopFolders breakdown");
        }
        finally
        {
            if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
        }

        Console.WriteLine("ALL UNIT TESTS PASSED");
    }
}
'@ | Out-File -FilePath $TestCs -Encoding utf8

$Csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$CoreCs = Get-ChildItem -Path $SrcDir -Filter "*.cs" | Where-Object { $_.Name -notin @("Program.cs", "AssemblyInfo.cs") } | ForEach-Object { $_.FullName }
& $Csc /nologo /target:exe /utf8output /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll /r:System.Core.dll /out:$TestHarness $TestCs @CoreCs
if ($LASTEXITCODE -ne 0) { throw "Unit test compile failed" }
& $TestHarness
if ($LASTEXITCODE -ne 0) { throw "Unit test execution failed" }
Remove-Item $TestHarness, $TestCs -Force -ErrorAction SilentlyContinue

Write-Host "[3/6] Checking Portable ZIP package..."
$ZipFile = Get-ChildItem -Path $DistDir -Filter "*Portable*.zip" | Select-Object -First 1
if (-not $ZipFile) { throw "Portable ZIP not found in $DistDir" }
Add-Type -AssemblyName System.IO.Compression.FileSystem
$Zip = [System.IO.Compression.ZipFile]::OpenRead($ZipFile.FullName)
$EntryNames = $Zip.Entries | ForEach-Object { $_.FullName }
$Zip.Dispose()
foreach ($req in @("DiskMeter.exe", "app.ico", "LICENSE", "README.md")) {
    if ($EntryNames -notcontains $req) { throw "Portable ZIP missing $req" }
}
Write-Host "    Portable ZIP verified ($($EntryNames -join ', '))" -ForegroundColor Green

Write-Host "[4/6] Checking Windows Setup Installer..."
$SetupFile = Get-ChildItem -Path $DistDir -Filter "*Setup.exe" | Select-Object -First 1
if (-not $SetupFile) { throw "Setup installer not found in $DistDir" }
Write-Host "    Setup Installer verified: $($SetupFile.Name) ($($SetupFile.Length) bytes)" -ForegroundColor Green

Write-Host "[5/6] Running headless self-test (DiskMeter.exe --selftest)..."
$SelfTestOut = & $ExePath --selftest 2>&1 | Out-String
Write-Host $SelfTestOut
if ($LASTEXITCODE -ne 0 -or $SelfTestOut -notmatch "SELFTEST verdict=PASS") {
    throw "Self-test failed!"
}

Write-Host "[6/6] Testing live launch & single-instance mutex..."
Get-Process -Name DiskMeter -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 500

$p1 = Start-Process -FilePath $ExePath -ArgumentList "--tray" -PassThru
Start-Sleep -Seconds 2
$running = Get-Process -Name DiskMeter -ErrorAction SilentlyContinue
if (-not $running) { throw "DiskMeter failed to stay running after launch!" }

$p2 = Start-Process -FilePath $ExePath -ArgumentList "--tray" -PassThru
Start-Sleep -Seconds 1
$count = (Get-Process -Name DiskMeter -ErrorAction SilentlyContinue | Measure-Object).Count
if ($count -ne 1) {
    throw "Single-instance mutex failed! Expected 1 process, found $count."
}
Write-Host "    Single-instance mutex verified (1 process running, PID $($running[0].Id))." -ForegroundColor Green
Stop-Process -Name DiskMeter -Force -ErrorAction SilentlyContinue

# Emit reproducible PROOF-REPORT.md
$Sums = Get-Content (Join-Path $DistDir "SHA256SUMS.txt") | Out-String
$ProofMd = @"
# DiskMeter v1.0.0 — Engineering & Verification Proof Report

- **Timestamp:** $(Get-Date -Format "yyyy-MM-dd HH:mm:ss zzz")
- **Binary:** $($VerInfo.ProductName) ($($ExePath)) — $((Get-Item $ExePath).Length) bytes, FileVersion $($VerInfo.FileVersion)
- **Setup Installer:** $($SetupFile.Name) ($($SetupFile.Length) bytes)
- **Portable ZIP:** $($ZipFile.Name) ($($ZipFile.Length) bytes)
- **Unit & 2-Stage SHA-256 Near-Duplicate Test:** PASSED (verified 16 KB identical match vs single-byte mid-file difference separation)
- **Single-Instance Mutex (--tray launch):** PASSED (PID $($running[0].Id))

## Headless Self-Test Output (--selftest)
``````text
$($SelfTestOut.Trim())
``````

## SHA256 Checksums
``````text
$($Sums.Trim())
``````
"@
$ProofMd | Out-File -FilePath $ProofPath -Encoding utf8
Write-Host "==> Proof report saved to $ProofPath" -ForegroundColor Cyan
Write-Host "=== ALL VERIFICATION TESTS PASSED ===" -ForegroundColor Green
