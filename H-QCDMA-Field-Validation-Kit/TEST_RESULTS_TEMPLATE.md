# H-QCDMA Field Validation Worksheet (Physical Windows Bench)

Complete this template after executing the PowerShell scripts in this kit on a **real Windows 10/11 (x64)** computer.  
Do **not** include personal IMEI, serial numbers, passwords, or account emails.

## 1. Environment
- **Date:**
- **Windows Edition / Build:**
- **Display Scaling Tested:** [ ] 100%  [ ] 125%  [ ] 150%  [ ] 200%
- **Windows Defender Enabled:** [ ] Yes (required — zero exclusions)
- **H-QCDMA Version & SHA-256 Match:** [ ] Match  [ ] Mismatch  [ ] Not Tested

## 2. Hardware Tests

| Test ID | Hardware Model (No Serial) | Driver Version | Expected Result | Actual Result | Status (`PASS` / `FAIL` / `NOT TESTED`) |
|---|---|---|---|---|---|
| `HW-01` | | | Authorized handset detected as `Connected` | | NOT TESTED |
| `HW-02` | | | Unauthorized handset detected as `Unauthorized` | | NOT TESTED |
| `HW-03` | | | Disconnect removes handset & logs `! DISCONNECTED` | | NOT TESTED |
| `HW-04` | | | Read-only `getprop` returns 10 fields | | NOT TESTED |
| `HW-05` | | | Non-production `.apk` installs via `adb install -r` | | NOT TESTED |
| `HW-06` | | | Invalid/empty `.apk` rejected cleanly | | NOT TESTED |
| `HW-07` | | | Reboot blocked unchecked, succeeds checked | | NOT TESTED |
| `HW-08` | | | Real USB PnP `VID:PID` items enumerated | | NOT TESTED |
| `HW-09` | | | COM port opens, reads `CTS/DSR/CD`, closes cleanly | | NOT TESTED |
| `HW-10` | | | Read-only `ATI`/`AT+CGMI`/`AT+CGMM`/`AT+CGMR` | | NOT TESTED |
| `HW-11` | | | Port-in-use / missing COM error handled cleanly | | NOT TESTED |
| `HW-12` | | | All 7 tabs & `_File` menu clean at 100%–200% DPI | | NOT TESTED |

## 3. UI & Project Workflow Sign-Off
- [ ] All 7 tabs switch cleanly (`CDMA`, `3G / 4G`, `SAMSUNG`, `LG`, `ADB`, `Settings`, `Info`).
- [ ] `File > New Project`, `Open Project...`, `Save Project`, `Save Project As...`, `Recent Projects` work via native dialogs.
- [ ] No text clipping, overlap, or hidden buttons at `960×680` minimum size.
- [ ] Clean uninstall removes `H-QCDMA.exe` cleanly.
