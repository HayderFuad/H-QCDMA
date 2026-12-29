# H-QCDMA v1.0.0 — Windows Static & Runtime Audit Fixes Report

- **Repository:** `https://github.com/HayderFuad/H-QCDMA`
- **Branch:** `master`
- **Audit-Fix Commits:**
  - `2278bb4` — Full source, packaging, test, and documentation fixes across 26 files (+3,253 / -839).
  - `2fac8db` — Test cleanup fix (dispose `StructuredLogger` / `MainWindowViewModel` before temp directory deletion on Windows) + CI failure-detail logging & `if: always()` report upload.
- **Verified Windows Cloud CI Run:** [`52432211036`](https://github.com/HayderFuad/H-QCDMA/actions/runs/52432211036) (`windows-latest`, `2m27s`, **SUCCESS**)
- **Classification:** `WINDOWS CLOUD CI TEST` + `LOCAL LINUX RELEASE TEST` — **NOT** a physical Windows 10/11 desktop or physical phone/modem hardware test.
- **Release Policy:** GitHub Release auto-publish remains **DISABLED** (`contents: read`). `v1.1.0` was **NOT** published.

---

## 1. Critical / High-Severity Fixes

| # | Defect | Resolution | Key File(s) |
|---|---|---|---|
| 1 | Orphaned broken root `H-QCDMA.exe` & missing `H-QCDMA-Field-Validation-Kit.zip` in `SHA256SUMS.txt` | Stopped shipping root apphost stub; workflow fails if `release-assets\H-QCDMA.exe` exists or any `SHA256SUMS.txt` entry is missing; bundled `H-QCDMA-Field-Validation-Kit.zip` into `H-QCDMA-win-x64-artifacts`. | `.github/workflows/windows-release.yml` |
| 2 | `StructuredLogger.RedactSensitive` skipped JSON & quoted secrets; sync file I/O swallowed errors | Added compiled regexes for JSON/double-quoted, single-quoted, unquoted, and Bearer tokens preserving separators; switched file sink to bounded async `Channel<LogEntry>` with `Flush()`/`Dispose()`, `WriteErrorOccurred`, `LastWriteError`, and `JsonStringEnumConverter`. | `Source/Logging/StructuredLogger.cs` |
| 3 | `DeviceProfileStore.Load()` silently lost corrupt files on next `Upsert()` | Added `IAppLogger` injection, corrupt-file quarantine, `IsWriteProtectedDueToError`, raw-JSON SHA-256 verification, `Load()` returning `OperationResult`, and wired `DeviceProfiles` into `MainWindow` (`Settings` tab). | `Source/Database/DataStores.cs`, `Source/UI/App.axaml.cs`, `Source/UI/MainWindowViewModel.cs`, `Source/UI/MainWindow.axaml` |
| 4 | `UsbDeviceScanner` spawned PowerShell (`10–12s` timeout), missed `WPD`/`AndroidUsbDeviceClass`/`Modem`, marked all PnP devices `Connected` | Replaced PowerShell `Get-PnpDevice` with native `WindowsSetupApiEnumerator` (`setupapi.dll` / `cfgmgr32.dll` P/Invoke). Covers `WPD`, `AndroidUsbDeviceClass`, `Modem`, `Ports`, and filtered `USB` (noise excluded); uses `DeviceConnectionState.Detected`; emits actionable WPD/MTP → enable USB Debugging hint when 0 ADB devices exist. | `Source/Communication/UsbDeviceScanner.cs`, `Source/Core/CoreModels.cs` |
| 5 | `AdbProtocolParser` NRE on null `stderr`, false-positive `Success.apk` & `unauthorized_app.apk`, missed `more than one device` and modes | Added null guards, line-anchored token matching (`^Success\s*$`, `^Failure`, `error:`), `MULTIPLE_DEVICES`, multi-word `no permissions`, and explicit states (`Authorizing`, `Recovery`, `Sideload`, `Bootloader`, `Rescue`, `NoPermissions`). | `Source/Protocols/ProtocolModules.cs`, `Source/Core/CoreModels.cs` |
| 6 | No global exception handler, fire-and-forget tasks, no `IsBusy` guard, no cancel button, unguarded `async void` | Added `AppDomain.UnhandledException` & `TaskScheduler.UnobservedTaskException` handlers; `SemaphoreSlim` + `IsBusy` `CanExecute` re-entrancy guard; `CancellationTokenSource` + `Cancel` button; `try/catch` around all `async void` and `KeyDown` handlers. | `Source/UI/Program.cs`, `Source/UI/MainWindowViewModel.cs`, `Source/UI/MainWindow.axaml`, `Source/UI/MainWindow.axaml.cs` |

## 2. Medium-Severity Fixes

| # | Defect | Resolution | Key File(s) |
|---|---|---|---|
| 7 | `DownloadsMaintenanceWorkflow` inflated `Verified` without expected hashes, hashed temp files, aborted on locked files | Separated `Hashed` vs `Verified`; skipped hashing `.tmp`/`.partial` files; added locked-file & recent-write guards, per-file error isolation, and optional `recursive` scanning. | `Source/Protocols/ProtocolModules.cs`, `Source/DeviceManager/DeviceManagerService.cs` |
| 8 | Fake `--self-test` | Added `SelfTestRunner` validating assemblies, `ConfigurationManager`, `StructuredLogger`, `OperationHistoryStore`, `ProjectFileFormat`, `ArchiveInspector`, `AdbTransport.ResolveAdbExecutable()`, and temp-dir checks; returns non-zero on failure. | `Source/UI/Program.cs` |
| 9 | `SerialPortScanner` generic names, fake `ReadDeviceInfoAsync` OK, `SerialDiagnosticsService` fixed delay / hidden clamps / forced DTR+RTS / swallowed cancel / unlocked `_selectedDevice` | Enriched COM ports with native SetupAPI PnP descriptions (distinguishing AMT SOL/virtual ports); `ReadDeviceInfoAsync` returns `UNSUPPORTED_OPERATION`; added AT terminator read loop, matched `100ms–60s` timeouts (no hidden `500ms`/`10s` clamp), `dtrEnable=false`/`rtsEnable=false` defaults, `CANCELED` classification, and `_stateGate` protection. | `Source/Communication/CommunicationLayer.cs`, `Source/Communication/SerialDiagnosticsService.cs`, `Source/DeviceManager/DeviceManagerService.cs` |
| 10 | `ProcessRunner.RunAsync` conflated cancel with error & unbounded output | Added `bool Canceled` on `CommandExecutionResult`, `4 MB` output cap with `[OUTPUT TRUNCATED]`, and bounded 500ms daemon pipe drain; handled `res.Canceled` in `AdbTransport`. | `Source/Communication/CommunicationLayer.cs` |
| 11 | `AdbTransport.ResolveAdbExecutable()` path gaps & unsynchronized settings | Checks `AppContext.BaseDirectory`, `PATH`, `ANDROID_HOME`, `ANDROID_SDK_ROOT` fallback, and `%LOCALAPPDATA%\Android\Sdk\platform-tools\adb.exe`; uses immutable volatile `SettingsSnapshot`. | `Source/Communication/CommunicationLayer.cs` |
| 12 | Sequential scan & logger/history warning mismatch | Runs scanners concurrently via `Task.WhenAll`; deduplicates COM ports against USB `Ports`; logs scan warnings to `IAppLogger.Warn`. | `Source/DeviceManager/DeviceManagerService.cs` |
| 13 | `MainWindowViewModel` UI-thread zip inspection, null/sync issues in `SaveSettings`, incomplete `RestoreConfig`, backup collisions, lost dirty state, unvalidated `--tab`, partial `ReferencedPaths`, missing `IDisposable` | Moved inspection to `InspectArchiveAsync` (`Task.Run`); null-guarded & synced `SaveSettings`; `RestoreConfig(string?)` refreshes transport + `RecentProjects` + `AdbStatus` with picker; UTC+ms+GUID backup names; unsaved `.hqproj` discard prompt; `--tab` validation via `ProjectFileFormat.NormalizeTab`; full `ReferencedPaths` round-trip; `ClearConsole` via `PostToUi`; implemented `IDisposable`. | `Source/UI/MainWindowViewModel.cs`, `Source/UI/MainWindow.axaml.cs`, `Source/UI/App.axaml.cs` |
| 14 | Config/Storage/Validation/Security gaps | `AddRecentProject` rejects non-`.hqproj`; `Load()` persists normalized config; `Save()` never mutates caller & validates `DownloadsDirectory`; `RawJsonEnvelope` hashes raw UTF-8 payload (with v1.0.0 indented fallback); `OperationHistoryStore` guards `maxEntries` & avoids mutating on write failure; `ProjectFileFormat` rejects `FormatVersion < 1` & invalid `SelectedTab`/`BaudRate`/`ReferencedPaths`; `InputValidator` rejects `COM0`, accepts `COM1–COM9999` & IPv6 `[fe80::1]:5555`; `PathSafety.ResolveSafeChildPath` wraps `Path.GetFullPath` in `try/catch`; `ArchiveInspector` cleans up partial files on limit abort. | `Source/Configuration/ConfigurationManager.cs`, `Source/Database/DataStores.cs`, `Source/Protocols/ProtocolModules.cs`, `Source/Security/SecurityServices.cs` |

## 3. Cleanup, Inconsistencies & Packaging Hygiene

- Removed 8 dead bound properties (`IncludeImei`, `SpcCode`, `PwdValue`, `NetworkMode`, `SwitchMode`, `Toggle3gData`, `ToggleAutoReboot`, `ToggleCdmaLte`) and 5 unused restricted fields; preserved exact classic 7-tab layout.
- Removed dev-note string (`"Original V2.3.2 screenshot..."`) and `"QInstaller.exe Parity"` / `"QMaintenance.exe Parity"` labels.
- `ProjectFileFormat.CreateNew` defaults `CreatedBy` to `Environment.UserName` instead of hardcoded author name.
- Clarified UTC log filename convention and JSON-file storage (`H-QCDMA.Database`) in `Documentation/ARCHITECTURE.md`.
- Added conditional `Avalonia.Win32` + `Avalonia.Skia` (`HQCDMA_WIN_DIRECT`) for `win-*` RID publishes — verified **0** non-Windows Avalonia/DBus DLLs and **0** `.pdb` files in `H-QCDMA-v1.0.0-win-x64-portable.zip` (`.pdb` symbols separated into `H-QCDMA-win-x64-symbols`).
- Aligned `Installer/H-QCDMA.iss` `VersionInfo`: `ProductName=H-QCDMA`, `FileVersion=1.0.0.0`, `CompanyName=Hayder Fuad`, `LegalCopyright=Copyright © 2026 Hayder Fuad`, `OriginalFilename=H-QCDMA-Setup.exe`, `FileDescription=H-QCDMA Windows x64 Setup`.
- Documented Authenticode `NotSigned` status and `adb.exe` detection policy in `docs/SIGNING.md`.

## 4. Verification Results (`Run #52432211036`, commit `2fac8db`)

### Build & Security
- **Release x64 Build:** `0 Warning(s), 0 Error(s)` across all 15 projects.
- **NuGet Vulnerability Audit:** `0` vulnerable packages across all 15 projects (including transitive dependencies).
- **Field Validation Kit PowerShell Syntax Check:** `7/7` `.ps1` scripts parsed cleanly.

### Automated Tests (Verified from CI `.trx` XML)
| Suite | Passed | Failed | Skipped | Total |
|---|---:|---:|---:|---:|
| `UnitTests.trx` | 74 | 0 | 0 | 74 |
| `IntegrationTests.trx` | 20 | 0 | 0 | 20 |
| `FunctionalTests.trx` | 19 | 0 | 0 | 19 |
| `SecurityTests.trx` | 11 | 0 | 0 | 11 |
| `PerformanceTests.trx` | 3 | 0 | 0 | 3 |
| `UITests.trx` (Avalonia Headless) | 5 | 0 | 0 | 5 |
| **Total** | **132** | **0** | **0** | **132** |

*Note:* Initial Windows CI run [`52431542402`](https://github.com/HayderFuad/H-QCDMA/actions/runs/52431542402) (`2278bb4`) failed `IntegrationTests` (`19/20`) and `FunctionalTests` (`17/19`) due to missing `StructuredLogger.Dispose()` / `vm.Dispose()` before `Directory.Delete(dir, true)` after switching `StructuredLogger` to async `Channel<LogEntry>`. Fixed in `2fac8db`; run `52432211036` passed `132/132`.

### Portable ZIP & Installer Verification
- **Portable ZIP entries:** `218` files, **`0` `.pdb`**, **`0` forbidden non-Windows assemblies** (`Avalonia.FreeDesktop`, `Avalonia.X11`, `Avalonia.Native`, `Tmds.DBus.Protocol`, `.so`, `.dylib`).
- **Portable `H-QCDMA.exe --self-test`:** `HQCDMA_SELF_TEST_OK v1.0.0 (8/8 checks passed)` (`SHA-256`: `763142118be27eeb4b6c4d373fa230c6928af0cf3308e4782989481c9b31048b`).
- **Clean Silent Install → `--self-test` → Silent Uninstall:** `HQCDMA_SELF_TEST_OK v1.0.0 (8/8 checks passed)` — **PASSED**.

### Shipped CI Artifacts (`Run #52432211036`)
| Artifact Name | Artifact ID | Size (bytes) |
|---|---:|---:|
| `H-QCDMA-win-x64-artifacts` | `18107950838` | `77,574,387` |
| `H-QCDMA-win-x64-symbols` | `18107736156` | `126,272` |
| `H-QCDMA-Field-Validation-Kit` | `18108065603` | `11,937` |
| `H-QCDMA-ci-reports-and-logs` | `18106423403` | `88,503` |

### Exact `SHA256SUMS.txt` (Independently verified with `sha256sum -c`)
```text
01e8e389a5ee50d0beeb372608fc947ce5b15972adc198bf2fbc8f9ede7f1c99  H-QCDMA-Setup.exe
6021cf004ec4c47f7116cd0c9aa18dcac7cd47594d12feed11d67b1e39c40800  H-QCDMA-v1.0.0-win-x64-portable.zip
7783a4d03eccab5bb243e2f7c7a52651cdf855ea1a0060aed3be5d5065738c23  H-QCDMA-Field-Validation-Kit.zip
```

## 5. Honest Remaining Limitations

1. **Physical Hardware Validation Pending:** Native `WindowsSetupApiEnumerator` ran cleanly on `windows-latest`, but has **not** yet been re-tested on your physical Windows PC with the Honor/Huawei phone (`USB\VID_339B&PID_107F` in WPD/MTP mode) or Intel AMT `COM3`.
2. **Authenticode Code Signing:** Shipped binaries remain `NotSigned` (no code-signing certificate configured in GitHub Secrets); setup instructions are documented in `docs/SIGNING.md`.
3. **Interactive Windows Desktop DPI Validation:** Avalonia headless UI tests (`5/5`) do not substitute for interactive Windows 10/11 visual checks across 100%/125%/150%/200% scaling.
4. **Bundled `adb.exe`:** Platform-tools are intentionally not redistributed; H-QCDMA resolves existing installs via `AppContext.BaseDirectory`, `PATH`, `ANDROID_HOME`, `ANDROID_SDK_ROOT`, and `%LOCALAPPDATA%\Android\Sdk\platform-tools\adb.exe`.
5. **Existing GitHub Release `v1.0.0`:** Not modified automatically; update/publish only after your physical hardware verification with `H-QCDMA-Field-Validation-Kit.zip`.
