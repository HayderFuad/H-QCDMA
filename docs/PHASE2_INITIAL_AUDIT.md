# PHASE2_INITIAL_AUDIT — H-QCDMA

**Audit Date:** 2026-12-26  
**Baseline Commit:** `d46331f`  
**Host Environment:** Ubuntu 24.04.5 LTS x86_64, .NET SDK `8.0.134` / `10.0.115`, `adb 1.0.41` (`37.0.1-15733141` at `/opt/android-sdk/platform-tools/adb`), `/dev/ttyS0` (`root:dialout`, `0660`), no `/dev/ttyUSB*`, no `/dev/ttyACM*`, no `/sys/bus/usb/devices/`, no attached Android handset.

---

## 1. Existing Docs & Codebase Reviewed

Reviewed all six reports under `docs/`:
- `docs/ORIGINAL_UI_SPECIFICATION.md`
- `docs/FEATURE_PARITY_MATRIX.md`
- `docs/UI_COMPARISON_REPORT.md`
- `docs/HARDWARE_COMPATIBILITY.md`
- `docs/TEST_RESULTS.md`
- `docs/REMAINING_LIMITATIONS.md`

Inspected all source modules under `Source/`:
- `Core/CoreModels.cs`
- `Logging/StructuredLogger.cs`
- `Security/SecurityServices.cs`
- `Configuration/ConfigurationManager.cs`
- `Database/DataStores.cs`
- `Protocols/ProtocolModules.cs`
- `Communication/CommunicationLayer.cs`
- `Communication/SerialDiagnosticsService.cs`
- `DeviceManager/DeviceManagerService.cs`
- `UI/App.axaml`, `UI/App.axaml.cs`, `UI/Program.cs`, `UI/MainWindow.axaml`, `UI/MainWindow.axaml.cs`, `UI/MainWindowViewModel.cs`

Inspected all 5 test projects under `Tests/` (`31 / 31` baseline passing tests).

---

## 2. Honest Feature-by-Feature Audit (Pre-Phase 2 Changes)

### A. Fully Implemented & Verified Locally (Host / Non-Hardware)
- **Window chrome, branding, 7 horizontal tabs (`CDMA`, `3G / 4G`, `SAMSUNG`, `LG`, `ADB`, `Settings`, `Info`), colored console log, status bar & live clock** — visually verified via `Xvfb` captures (`docs/screenshots/*.png`).
- **Downloads Maintenance (`DownloadsMaintenanceWorkflow`)** — SHA-256 verification, dry-run default, explicit deletion confirmation (verified in `UnitTests`).
- **Safe ZIP Archive Inspector (`ArchiveInspector`)** — Zip-Slip guard, entry count limit, uncompressed size bomb limit (verified in `SecurityTests` & `FunctionalTests`).
- **Configuration Manager (`ConfigurationManager`)** — versioned JSON (`schemaVersion=1`), atomic write, validation, corruption quarantine, SHA-256 backup/restore (verified in `UnitTests`, `SecurityTests`, `FunctionalTests`).
- **Operation History & Device Profile Stores (`DataStores.cs`)** — atomic write, SHA-256 integrity envelope, `.corrupt.<ts>` quarantine (verified in `UnitTests`, `IntegrationTests`).
- **Structured Logger (`StructuredLogger`)** — bounded ring buffer + daily JSONL file sink (verified in `PerformanceTests`).
- **Host Network Interface Enumeration (`MainWindowViewModel.HostNetworkSummary`)** — verified live (`lo`, `enp0s3`).
- **Explicit Test Mode (`ExplicitTestModeTransport`)** — clearly labeled `[TEST MODE]` with amber banner (verified in `IntegrationTests` & `FunctionalTests`).

### B. Implemented — Not Hardware Verified (Mocked / Untested on Real Devices)
- **ADB Device Detection (`AdbTransport.EnumerateDevicesAsync`)** — tested with `FakeProcessRunner`; not yet verified with real `adb` binary inside automated tests or physical phones.
- **ADB Device Info (`AdbTransport.ReadDeviceInfoAsync` / `getprop`)** — extracts only 5 properties (`manufacturer`, `model`, `release`, `display.id`, `product`); misses useful authorized read-only fields (`sdk`, `security_patch`, `hardware`, `board.platform`, `cpu.abi`).
- **APK Installer (`AdbTransport.InstallApkAsync`)** — tested with mock runner & validation tests; no physical device install test.
- **ADB Reboot (`AdbTransport.RebootAsync` / `RebootSelectedDeviceAsync`)** — only confirmation-refusal path was tested; success/error paths lacked dedicated tests.
- **Serial/COM Port Enumeration (`SerialPortScanner`)** — uses `SerialPort.GetPortNames()`; no real USB-Serial/modem attached.
- **Serial Port Probe (`SerialDiagnosticsService.ProbeAsync`)** — **0 dedicated unit/error tests existed before Phase 2**, uses blocking `Thread.Sleep(250)`, doesn't validate `baudRate`, and only queries `ATI` (no `AT+CGMI`/`AT+CGMM`/`AT+CGMR` read-only IDs).

### C. Partially Implemented / Real Gaps Found
1. **No USB device enumeration service** — `DeviceManagerService` enumerates ADB and Serial ports only; there is no cross-platform read-only USB device scanner (e.g., Windows PnP/WMI or Linux sysfs/`lsusb`).
2. **No `adb version` environment check** — app detects `adb` file path existence only; does not verify the executable runs or report its version.
3. **No disconnect/reconnect lifecycle handling** — `ScanDevicesAsync` replaces `_devices` and keeps `_selectedDevice` if ID matches, but does not log explicit disconnect events or provide an ADB disconnect/reconnect probe.
4. **Error handling gaps in UI helper actions:**
   - `MainWindowViewModel.ExportLogFile()` writes directly with `File.WriteAllLines` without `try/catch` or `PathSafety.AtomicWriteAllText`.
   - `MainWindowViewModel.RestoreConfig()` calls `Directory.GetFiles` without error handling.
   - `MainWindowViewModel.BackupConfig()` writes without reporting failure clearly to console log.
5. **No `SerialDiagnosticsService` unit tests, no `UsbDeviceScanner`, no `adb version` test, no UI `ClearLogs`/`ExportLog`/`BackupConfig`/`RestoreConfig`/`ScanDevices` tests.**
6. **`FEATURE_PARITY_MATRIX.md` used non-standard status labels** (Phase 2 requires only the 6 defined labels).

### D. UI-Only / Unavailable / Excluded Controls (Classic `CDMA`, `3G / 4G`, `SAMSUNG`, `LG` Tabs)
- `CDMA`: `PWD/16 Digit`, `Network Mode` Read/Write, `SPC` Send/Reset/Read, `Modem Config` Backup/Restore & checkboxes (`Include IMEI`, `SPC + INFO`, `Set Offline`), `Services` (`Unlock CDMA (LG/New LG/China Telecomm/All)`, `Fix Baseband`, `Fix Replace SIM`, `Ers Policyman`, toggle switches), `Data` (`Write 3G Settings`, `Enable 4G LTE`, `Switch`). All are muted and honestly report `[UNAVAILABLE]` via `RestrictedActionCommand` without simulating success.
- `3G / 4G`: `Band Lock (OEM Req.)`, `Carrier MBN Patch (Excluded)`.
- `SAMSUNG`: `KG / Lock Bypass (Excluded)`, `CSC / Carrier Unlock (Excluded)`.
- `LG`: `LG CDMA Unlock (Excluded)`, `LG LAF Flash (OEM Req.)`.

### E. Missing Evidence
- **Zero screenshots of `QCDMA Tool Pro V2.9.6.6`.** The only visual reference is `QCDMA-Tool V2.3.2`.
- **Zero physical device tests** (Android handset, Samsung/LG device, USB-Serial/CDMA modem).
- **Zero Windows interactive GUI / multi-DPI tests** (CI runs silent headless CLI install/self-test/uninstall only).

---

## 3. Phase 2 Remediation Plan (Prioritized)

1. **Priority 1 (Detection & Diagnostics):** Add cross-platform read-only `UsbDeviceScanner`, add `AdbTransport.CheckVersionAsync()`, add explicit disconnect detection/logging in `DeviceManagerService`, harden `SerialDiagnosticsService` (baud validation, async cancellation-aware reads, read-only standard `AT`/`ATI`/`AT+CGMI`/`AT+CGMM`/`AT+CGMR` modem ID option).
2. **Priority 2 (Read-Only Device Info):** Extend `AdbTransport.ReadDeviceInfoAsync` and `MainWindowViewModel.RefreshInfoAsync` to display `SDK`, `Security Patch`, `Hardware`, `Platform`, and `CPU ABI` when present in `getprop`.
3. **Priority 3 (Safe Maintenance & Error Handling):** Harden `ExportLogFile()`, `BackupConfig()`, and `RestoreConfig()` with atomic writes and clean error handling (preserving classic UI layout exactly).
4. **Priority 4 (Testing & Honest Documentation):** Preserve all `31/31` tests, add comprehensive new tests (including real `adb` binary execution and real `/dev/ttyS0` permission-denied error test), update `docs/FEATURE_PARITY_MATRIX.md`, and write `docs/V2966_FEATURE_INVENTORY.md`, `docs/HARDWARE_TEST_PLAN.md`, `docs/PHASE2_TEST_REPORT.md`, and `docs/RELEASE_READINESS.md`.
