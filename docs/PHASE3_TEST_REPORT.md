# PHASE3_TEST_REPORT — H-QCDMA

**Date:** 2026-12-26  
**Local Build (Release — Linux x64, .NET 8):** `0 Warning(s), 0 Error(s)` (verified after fixing `CS8604` in `SaveProjectAs`)  
**NuGet Security Audit (`--vulnerable --include-transitive`):** **`0` vulnerable packages** across all 14 projects  
**Baseline Preserved:** All **`56 / 56`** pre-Phase 3 tests preserved untouched; extended by **+34 new tests** to **`90 / 90` passed (`0` failed, `0` skipped)**.

---

## 1. Suite Breakdown

| Suite | Phase 2 | Phase 3 Added | Total | Failed | Skipped |
|---|---:|---:|---:|---:|---:|
| `H-QCDMA.UnitTests` | 27 | +21 | **48** | 0 | 0 |
| `H-QCDMA.IntegrationTests` | 6 | +8 | **14** | 0 | 0 |
| `H-QCDMA.FunctionalTests` | 9 | +5 | **14** | 0 | 0 |
| `H-QCDMA.SecurityTests` | 11 | 0 | **11** | 0 | 0 |
| `H-QCDMA.PerformanceTests` | 3 | 0 | **3** | 0 | 0 |
| **Total** | **56** | **+34** | **90** | **0** | **0** |

---

## 2. New Phase 3 Test Coverage

- **`Phase3ProjectAndHardeningTests.cs` (+21 unit test cases):**
  - `.hqproj` create/save/load round-trip (all optional fields included).
  - Extension rejection (`.txt`, `.json`, extensionless), missing file, directory path.
  - Empty, whitespace, malformed JSON, array root, missing `name`, null-byte binary rejection.
  - Future format version (`99` → `PROJ_UNSUPPORTED_VERSION`) & negative version (`-2` → `PROJ_INVALID_VERSION`).
  - Legacy `v0` backward-compatibility migration (`projectName` alias & missing optional fields).
  - Invalid project name (`Bad\nName`) preserves existing file on failed save.
  - Oversized file rejection (`> 5 MB` → `PROJ_TOO_LARGE`).
  - `RecentProjects` deduplication, move-to-front, cap at `10`, reload persistence, remove, clear.
  - `StructuredLogger.RedactSensitive` scrubbing `password=`, `token=`, and `Bearer <token>`.
  - `SerialDiagnosticsService.ProbeAsync` timeout bounds (`0ms`, `-100ms`, `61000ms`).
  - `UsbDeviceScanner.EnumerateLinuxSysfs` cancellation token handling.
- **`Phase3DisconnectAndErrorTests.cs` (+8 integration test cases):**
  - `AdbTransport.ReadDeviceInfoAsync` classification of `DEVICE_DISCONNECTED`, `DEVICE_OFFLINE`, `DEVICE_UNAUTHORIZED`, `ADB_TIMEOUT`.
  - `DeviceManagerService.RefreshSelectedDeviceInfoAsync` immediately transitions device state to `Disconnected` and populates `LastDisconnectedIds` when device vanishes during `getprop`.
  - USB device disconnect tracking across scans (synthetic `sysfs` on Linux; safe `Get-PnpDevice` execution check on Windows).
  - Graceful `ScanDevicesAsync` cancellation without unhandled exceptions.
  - `ProcessRunner` real timeout and cancellation termination (`sleep` on Linux / `ping` on Windows).
- **`Phase3ProjectUiTests.cs` (+5 functional test cases):**
  - ViewModel `NewProject`, dirty flag, `SaveProjectAs`, `SaveProject`, `OpenProject` restoration across instances.
  - `SaveProject` without path returns `PROJ_PATH_REQUIRED`.
  - Opening corrupt `.hqproj` logs `ERROR [PROJ_CORRUPT]` without corrupting currently open project.
  - `OpenRecentProject` auto-removes missing files; `ClearRecentProjects` empties list.
  - Static classic layout check (`1115×772`, `MinWidth=960`, `MinHeight=680`, all 7 tabs, `_File` menu items).

---

## 3. Clear Separation of Verification Modes

- **Real Hardware Tests (`REAL HARDWARE TEST`):** `0` executed (no physical Android handsets, USB-Serial adapters, or modems attached).
- **Windows Interactive GUI/DPI Tests (`100%–200%`):** `0` executed (see `docs/WINDOWS_GUI_VALIDATION.md`).
- **Host Environment Tests (`HOST ENVIRONMENT TEST`):** Real `adb 1.0.41` CLI (0 phones), missing serial port error, invalid serial timeout, `ProcessRunner` timeout/cancel, host NICs, APK file validation.
- **Automated Unit / Mock / Static Tests:** `90 / 90` passing locally (Windows CI run recorded after push to `master`).
