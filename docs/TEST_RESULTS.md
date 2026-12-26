# TEST_RESULTS — H-QCDMA (Classic UI Replication Update)

## 1. Automated Tests (Release — Linux x64, .NET 8)

Build: **`0 Warning(s), 0 Error(s)`** (14 projects)

| Suite | Passed | Failed | Skipped | Duration |
|---|---:|---:|---:|---:|
| `H-QCDMA.UnitTests` | **11** | 0 | 0 | 736 ms |
| `H-QCDMA.IntegrationTests` | **2** | 0 | 0 | 674 ms |
| `H-QCDMA.FunctionalTests` *(updated: all 7 classic tabs, restricted-action honesty, reboot confirmation)* | **4** | 0 | 0 | 219 ms |
| `H-QCDMA.SecurityTests` | **11** | 0 | 0 | 112 ms |
| `H-QCDMA.PerformanceTests` | **3** | 0 | 0 | 109 ms |
| **Total** | **31** | **0** | **0** | — |

## 2. Visual Verification Tests (`Xvfb :99`, `1115 × 772`)
- Launched `Source/UI/bin/Release/net8.0/H-QCDMA.dll --tab <TAB>` across all 7 tabs (`CDMA`, `3G4G`, `SAMSUNG`, `LG`, `ADB`, `Settings`, `Info`).
- Verified every screenshot is non-blank (`avg luminance 59.0–64.9`), free of bottom/edge clipping, with emerald `#23A96E` accents and full-width stretched grid buttons.
- Captured side-by-side comparison in `docs/screenshots/comparison_original_vs_hqcdma.png`.

## 3. Real Hardware Tests
- **Not executed** — no physical Android handsets or USB-Serial/CDMA modems are attached to the remote VM or GitHub Actions runner.

## 4. Windows Build, Installer & CI
- Verified automatically on push via `.github/workflows/windows-release.yml` (`windows-latest` runner): Release build, tests, NuGet audit, `H-QCDMA.exe`, `H-QCDMA-Setup.exe`, clean silent install/self-test/uninstall.
