# DiskMeter

**Visual Windows 10 & 11 Storage Analyzer & Safe SHA-256 Duplicate File Finder — zero bloat, zero paywalls, 100% offline.**

[![Windows 10 / 11](https://img.shields.io/badge/Windows-10%20%2F%2011-0078D4?style=flat-square&logo=windows)](https://github.com/grafigrow/DiskMeter/releases)
[![.NET Framework 4.x](https://img.shields.io/badge/.NET%20Framework-4.x%20Built--in-512BD4?style=flat-square)](https://github.com/grafigrow/DiskMeter)
[![License: MIT](https://img.shields.io/badge/License-MIT-34D399?style=flat-square)](LICENSE)

> **Zero subscriptions. Zero artificial file limits. Recycle-Bin safe.**
> Most "free" duplicate finders and disk cleaners let you scan for free and then demand \$15–\$30 just to delete more than a handful of duplicates. **DiskMeter by GrafiGrow** is completely free, open source, offline, and beginner-safe.

---

## Key Features

- **Visual Space Breakdown Bar Chart** — Instantly see which folders (Downloads, Videos, Archives, Backups) are filling up your drive.
- **Exact 2-Stage SHA-256 Duplicate Finder** — Groups identical files by size, checks head+tail partial SHA-256, and verifies full SHA-256 before ever flagging a duplicate. Automatically keeps the oldest/original file unchecked and calculates exact recoverable GB.
- **Beginner-Safe Recycle Bin Cleanup** — Uses Windows Shell `FOF_ALLOWUNDO` so deleted duplicates and large files move safely to the Windows Recycle Bin (never permanently wiped without recovery).
- **Largest Files Explorer** — Lists the top 150 largest files in any scanned drive or folder with double-click folder jump and CSV report export.
- **Optional Taskbar Free-Space Strip & Low-Space Alert** — Keep an eye on `C:` free GB directly on your taskbar and get a friendly warning if free space drops below 10%.
- **Zero Telemetry & Zero Network Calls** — Built in native C# (.NET Framework 4.x); everything stays strictly local.

---

## Build & Verify From Source (Windows 10 / 11)

```powershell
git clone https://github.com/grafigrow/DiskMeter.git
cd DiskMeter
.\scripts\build.ps1
.\scripts\test.ps1
```

Running `.\scripts\test.ps1` builds unit tests + runs `DiskMeter.exe --selftest` + verifies single-instance mutex and emits a reproducible `dist\PROOF-REPORT.md` with exact SHA-256 checksums.

---

## Controls & CLI Flags

- `DiskMeter.exe` — Opens DiskMeter Studio + optional taskbar strip
- `DiskMeter.exe --tray` — Starts minimized to the taskbar/tray
- `DiskMeter.exe --reset` — Resets taskbar strip position
- `DiskMeter.exe --selftest` — Runs headless storage & 2-stage SHA-256 verification
