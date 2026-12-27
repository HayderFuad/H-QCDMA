# PHASE4_SECURITY_REPORT — H-QCDMA

**Review Date:** 2026-12-27  
**Scope:** NuGet dependencies, third-party packages, `Installer/H-QCDMA.iss`, `H-QCDMA-Field-Validation-Kit/*.ps1`, `.github/workflows/windows-release.yml`, process execution, file handling, `.hqproj` import/export, logging, and diagnostic output.

---

## 1. Dependency & Supply-Chain Review

- **Core / Logging / Security / Configuration / Database / Protocols:** **0** external NuGet packages.
- **Communication / DeviceManager:** `System.IO.Ports 8.0.0` (official Microsoft package).
- **UI:** `Avalonia 11.3.24` (`Desktop`, `Themes.Fluent`, `Fonts.Inter`).
- **FunctionalTests (test-only, not shipped in `H-QCDMA.exe`):** `Avalonia.Headless.XUnit 11.3.24`, `Microsoft.NET.Test.Sdk 17.11.1`, `xunit 2.9.2`, `xunit.runner.visualstudio 2.8.2`.
- **Vulnerability Audit (`dotnet list H-QCDMA.sln package --vulnerable --include-transitive`):** **`0` vulnerable packages** across all 14 projects (verified on both Linux and `windows-latest` CI).

---

## 2. Security Checklist Across New Phase 4 Components

| Area | Check | Result |
|---|---|---|
| **Original QCDMA Installer** | Never executed; never downloaded into CI; zero VMProtect cracking or Defender exclusions reproduced | **PASS** |
| **Installer (`Installer/H-QCDMA.iss`)** | `PrivilegesRequired=lowest`, zero `Add-MpPreference`, zero bundled services, clean uninstall | **PASS** |
| **Field Validation Kit (`.ps1`)** | Read-only only; no driver installs; no registry/security edits; no device writes; masks ADB serials (`prefix***#hash8`), omits raw USB `InstanceId`, redacts usernames & secrets from logs | **PASS** |
| **`Validate-SHA256.ps1`** | Rejects `..` traversal and rooted paths in `SHA256SUMS.txt` labels (`REJECTED_UNSAFE_PATH`) | **PASS** |
| **`Test-Serial.ps1`** | Whitelists baud rates & `^COM\d{1,3}$` port names; sends only read-only `ATI`, `AT+CGMI`, `AT+CGMM`, `AT+CGMR` when `-QueryReadOnlyAt` is explicitly passed; disposes `SerialPort` in `finally` | **PASS** |
| **Process Execution** | `UseShellExecute = false` + `ArgumentList` in `ProcessRunner`; strict serial regex; no shell interpolation | **PASS** |
| **Project Files (`.hqproj`)** | Atomic temp-file write (`CreateNew` + GUID), `5 MB` cap, depth `16`, comment disallow, version validation, legacy `v0` migration | **PASS** |
| **Logging & Diagnostics** | `StructuredLogger.RedactSensitive` scrubs `password=`, `passwd=`, `pwd=`, `secret=`, `token=`, `api_key=`, `spc=`, and `Bearer` headers | **PASS** |
| **GitHub Actions Permissions** | Reduced workflow permission from `contents: write` to **`contents: read`** (least privilege; auto-release publishing disabled) | **HARDENED** |
| **Network Connections** | Zero telemetry, zero auto-update pings, zero unexpected outbound connections in `H-QCDMA.exe` | **PASS** |

---

## 3. Known Security & Operational Limitations

- **Authenticode Code Signing:** `H-QCDMA.exe` and `H-QCDMA-Setup.exe` remain **unsigned** (no commercial EV/OV certificate configured), so Windows SmartScreen may show an "Unknown Publisher" prompt.
- **Custom ADB Executable:** User-configured `CustomAdbPath` in `Settings` is executed directly without signature pinning.
- **Log Retention:** Daily JSONL log files in `%LOCALAPPDATA%\H-QCDMA\Logs\` are not auto-purged by age yet.
