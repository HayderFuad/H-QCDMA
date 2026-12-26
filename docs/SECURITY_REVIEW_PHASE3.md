# SECURITY_REVIEW_PHASE3 — H-QCDMA

**Review Date:** 2026-12-26  
**Scope:** Process execution, command argument handling, file imports, `.hqproj` load/save, archive extraction, backup/restore, structured logging, USB/serial communication, installer & manifest privileges.

---

## 1. Security Controls Reviewed & Findings

| Area | Files Audited | Findings & Controls | Status |
|---|---|---|---|
| **Process Execution & Command Injection** | `CommunicationLayer.cs`, `UsbDeviceScanner.cs` | `ProcessRunner` uses `UseShellExecute = false` and `ProcessStartInfo.ArgumentList` (no shell string concatenation). Serial numbers checked by `InputValidator.ValidateDeviceSerial` (`^[A-Za-z0-9._:\-]{1,128}$`). PowerShell command in `UsbDeviceScanner` is a compile-time `const` read-only string with zero user input interpolated. | **PASS** |
| **Unobserved Task Faults / Process Cleanup** | `CommunicationLayer.cs` | Added fault-observation continuations on `stdoutTask` / `stderrTask` after `OperationCanceledException` + `process.Kill(entireProcessTree: true)` to prevent unobserved exceptions and zombie processes. | **FIXED** |
| **Project Loading & Saving (`.hqproj`)** | `ProtocolModules.cs`, `ConfigurationManager.cs`, `MainWindowViewModel.cs` | Enforced `.hqproj` extension, rejected directories/missing files/empty files/files > 5 MB/null bytes/comments/JSON depth > 16/non-object roots/future & negative versions/control chars in name. Uses `PathSafety.AtomicWriteAllText` so failed saves never corrupt existing projects. `RecentProjects` normalized & capped at 10. | **PASS** |
| **Path Traversal & Unsafe Overwrites** | `SecurityServices.cs` | `PathSafety.ResolveSafeChildPath` normalizes `\` and `/` separators, rejects rooted paths and null bytes, checks trailing-separator prefix. Hardened `AtomicWriteAllText` to reject empty/null-byte paths and directory targets before creating unique GUID temp files (`FileMode.CreateNew`, `FileShare.None`, `fs.Flush(true)`). | **HARDENED** |
| **Archive Extraction (Zip-Slip & Zip Bombs)** | `SecurityServices.cs` | `ArchiveInspector.ExtractZipSafely` enforces `ResolveSafeChildPath` on every entry, max entry count (`2000`), declared + actual written byte limit (`512 MB`), and **fixed mid-stream bomb cleanup** to delete partial output files when `ZIP_BOMB_LIMIT` trips. | **HARDENED** |
| **Backup & Restore** | `ConfigurationManager.cs`, `DataStores.cs` | SHA-256 integrity envelope verified via `CryptographicOperations.FixedTimeEquals`. Corrupt JSON quarantined to `.corrupt.<timestamp>` rather than silently crashing. Atomic writes prevent truncated config/history files. | **PASS** |
| **Logging & Sensitive Data** | `StructuredLogger.cs` | Added compiled regex redaction (`RedactSensitive`) scrubbing `password=`, `passwd=`, `pwd=`, `secret=`, `token=`, `api_key=`, `spc=`, and `Bearer <token>` values before storing in memory or writing daily JSONL logs. Note: no credentials or SPC codes are collected or stored by H-QCDMA. | **HARDENED** |
| **USB & Serial Communication** | `UsbDeviceScanner.cs`, `SerialDiagnosticsService.cs`, `DeviceManagerService.cs` | Strictly read-only queries (`Get-PnpDevice`, Linux `sysfs`, `ATI`, `AT+CGMI`, `AT+CGMM`, `AT+CGMR`). Bounded `SafeReadTrim` to 256 chars. Validated baud rates & timeouts (`1 ms–60 s`). Safe `Close()`/`Dispose()` inside `finally`. Added `_stateGate` locking in `DeviceManagerService`. Zero undocumented commands or identifier writes. | **HARDENED** |
| **Privilege Level & Windows Defender** | `Source/UI/app.manifest`, `Installer/H-QCDMA.iss` | `requestedExecutionLevel="asInvoker"`, `PrivilegesRequired=lowest`, zero `Add-MpPreference` / Defender exclusions, zero suspicious bundled services. | **PASS** |
| **NuGet Dependencies** | `H-QCDMA.sln` | Verified via `dotnet list package --vulnerable --include-transitive` (recorded in `PHASE3_TEST_REPORT.md`). | **VERIFIED** |

---

## 2. Residual Security & Operational Notes

- **Code Signing:** `H-QCDMA.exe` and `H-QCDMA-Setup.exe` are currently **unsigned** (no commercial EV/OV code-signing certificate available). Windows SmartScreen will display an "Unknown Publisher" prompt until signed.
- **Custom ADB Path:** Users can choose an explicit `adb.exe` path in `Settings`; H-QCDMA trusts the user-selected executable without signature pinning.
- **Daily Log Rotation:** JSONL logs rotate daily (`hqcdma-YYYY-MM-DD.jsonl`) without an automatic retention/purge cap; future work may add a configurable max-age cleanup option.
- **Policy Exclusions Preserved:** No VMProtect cracking, no licensing bypass, no FRP/KG/MDM/carrier unlock, no SPC extraction, no IMEI/MEID/serial/MAC modification, and no unauthorized NV/QCN writes exist anywhere in the codebase.
