# PHASE2_TEST_REPORT — H-QCDMA

**Date:** 2026-12-26  
**Build (Release — Linux x64, .NET 8):** `0 Warning(s), 0 Error(s)` (14 projects)  
**NuGet Security Audit (`--vulnerable --include-transitive`):** `0` vulnerable packages across all 14 projects  
**Baseline Preserved:** All `31 / 31` pre-Phase 2 tests preserved untouched; extended to **`56 / 56`** passing tests.

---

## 1. Suite Summary

| Suite | Previous | Phase 2 | Failed | Skipped | Duration |
|---|---:|---:|---:|---:|---:|
| `H-QCDMA.UnitTests` | 11 | **27** | 0 | 0 | 1 s |
| `H-QCDMA.IntegrationTests` | 2 | **6** | 0 | 0 | 2 s |
| `H-QCDMA.FunctionalTests` | 4 | **9** | 0 | 0 | 2 s |
| `H-QCDMA.SecurityTests` | 11 | **11** | 0 | 0 | 131 ms |
| `H-QCDMA.PerformanceTests` | 3 | **3** | 0 | 0 | 145 ms |
| **Total** | **31** | **56** | **0** | **0** | — |

---

## 2. Real Host vs Mocked / Simulated Test Breakdown

| Test / Category | Mode | What Was Tested | Expected Result | Actual Result | Status |
|---|---|---|---|---|---|
| `RealAdbBinary_VersionAndDevicesExecuteCleanlyIfInstalled` | **Real CLI (`/opt/android-sdk/platform-tools/adb 1.0.41`)** | Executes real `adb version` and `adb devices -l` | Clean version string & exit 0 (0 phones attached) | Passed cleanly | PASS |
| `RealSerialErrorHandling_NonexistentPortReturnsCleanFailure` | **Real OS Serial Layer** | Calls `SerialDiagnosticsService.ProbeAsync` on `/dev/ttyUSB250` | Clean error code without crash | Returns `SERIAL_NOT_FOUND` / `SERIAL_IO_ERROR` / `SERIAL_ACCESS_DENIED` | PASS |
| `MockedAdb_ReadsExtendedPropertiesChecksStateAndReboots` | **Mock (`FakeProcessRunner`)** | `adb version`, `get-state`, extended `getprop` (`SDK`, `SecurityPatch`, `Hardware`, `Platform`, `CpuAbi`), confirmed `reboot` | All 5 extended props populated; reboot blocked without confirmation and succeeds with confirmation | Passed | PASS |
| `DeviceManager_TracksDisconnectionBetweenScans` | **Mock (`FakeProcessRunner`)** | Device present on scan 1, absent on scan 2 | `LastDisconnectedIds` contains `LOST01` | Passed | PASS |
| `Phase2DiagnosticsTests` (16 tests) | **Unit (synthetic inputs)** | `ParseAdbVersion`, `ParseGetStateOutput`, `IsSupportedBaudRate`, `CleanAtResponse`, invalid port/baud/cancel, Windows PnP JSON, Linux synthetic `sysfs` & missing `sysfs` | Exact classification & graceful error handling | Passed | PASS |
| `Phase2UiInteractionTests` (5 tests) | **UI ViewModel Integration** | `ScanDevicesAsync` (`[TEST MODE]` clearly flagged), `ClearLogsCommand`, atomic `ExportLogFile()`, `BackupConfig`/`RestoreConfig` round-trip, `ProbeSerial` w/o selection, `RunMaintenance` dry-run | Real state updates, atomic files, honest errors | Passed | PASS |
| Pre-Phase 2 `Unit`/`Integration`/`Functional`/`Security`/`Performance` (31 tests) | **Preserved** | Protocol, config, history quarantine, maintenance, Zip-Slip, path traversal, shell-injection rejection, 7-tab nav, restricted honesty, throughput/memory | All 31 pass unchanged | All 31 pass | PASS |
| Physical Android handset / USB-Serial modem / Windows 10 & 11 GUI | **Real Hardware** | `HW-01`–`HW-12` in `docs/HARDWARE_TEST_PLAN.md` | Verified on physical devices | **Not executed (no hardware attached)** | PENDING |

---

## 3. Windows CI Validation
- Triggered automatically on push to `master` via `.github/workflows/windows-release.yml` (`windows-latest` runner): Release build, all 56 tests, NuGet vulnerability audit, `H-QCDMA.exe` publish + `--self-test`, Inno Setup 6 `H-QCDMA-Setup.exe`, clean silent install → `--self-test` → clean silent uninstall.
