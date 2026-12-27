# H-QCDMA Field Validation Kit

**Developer:** Hayder Fuad  
**Target Platform:** Windows 10 (22H2+) / Windows 11 (23H2/24H2+) x64  
**Safety Policy:** **100% Read-Only & Non-Destructive** — zero driver installs, zero device modifications, zero Windows Defender exclusions, zero credential collection.

This kit lets you validate **H-QCDMA** on your physical Windows computer and attached Android/USB/Serial hardware, then generate a sanitized JSON + Markdown report.

---

## Contents

| File | Purpose |
|---|---|
| `Collect-System-Info.ps1` | Captures OS build, architecture, .NET runtime presence, and display scaling (sanitized). |
| `Test-ADB.ps1` | Checks installed `adb.exe`, version, and connected device states (device serials are masked). |
| `Test-USB.ps1` | Lists present Windows PnP USB & Ports devices with `VID:PID`, status, and driver info. |
| `Test-Serial.ps1` | Lists COM ports; optional `-Port COMx -OpenTest` checks open/close/signals & `-QueryReadOnlyAt` sends read-only `ATI`/`AT+CGMI`/`AT+CGMM`/`AT+CGMR`. |
| `Test-HQCDMA-Installation.ps1` | Checks H-QCDMA installation path, runs `--self-test`, checks Defender policy & sanitized logs. |
| `Validate-SHA256.ps1` | Verifies `H-QCDMA.exe`, `H-QCDMA-Setup.exe`, or portable ZIP against `SHA256SUMS.txt`. |
| `Generate-Report.ps1` | Runs all safe checks (or aggregates existing JSON reports) into `Reports\field_validation_summary.json` & `.md`. |
| `TEST_RESULTS_TEMPLATE.md` | Printable/editable worksheet for real-hardware and multi-DPI manual validation sign-off. |

---

## Quick Start (PowerShell)

Open PowerShell (standard user — **Administrator is NOT required**) inside this folder:

```powershell
# 1. Verify downloaded binary hashes (optional if SHA256SUMS.txt is in the same folder)
.\Validate-SHA256.ps1 -ChecksumsFile .\SHA256SUMS.txt -TargetDirectory .

# 2. Run all safe read-only checks and generate summary reports in .\Reports\
.\Generate-Report.ps1
```

You can also run any script individually:
```powershell
.\Collect-System-Info.ps1
.\Test-ADB.ps1
.\Test-USB.ps1
.\Test-Serial.ps1 -Port COM3 -OpenTest -QueryReadOnlyAt
.\Test-HQCDMA-Installation.ps1
```

> **Note on PowerShell Execution Policy:** If Windows blocks local scripts, run a single-process bypass without changing system policy:
> ```powershell
> powershell -NoProfile -ExecutionPolicy Bypass -File .\Generate-Report.ps1
> ```
> **Do not** disable Windows Defender or add antivirus exclusions.

---

## Privacy & Sanitization

All generated JSON reports automatically redact/mask:
- Windows username & computer hostname
- Android ADB serial numbers (keeps only short prefix + SHA-256 fingerprint suffix)
- Potential secrets/tokens in copied log excerpts
