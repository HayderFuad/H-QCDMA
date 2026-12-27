# PHASE4_HARDWARE_TEST_GUIDE — H-QCDMA

**Purpose:** Repeatable, lawful, read-only procedure for testing **H-QCDMA** on a physical Windows 10/11 (x64) bench using the downloadable **`H-QCDMA-Field-Validation-Kit.zip`**.  
**Cloud Status:** All physical hardware tests below are **`NOT TESTED`** in this remote cloud environment because no USB ports, Android handsets, or serial modems are attached.

---

## 1. Safety Rules

- Keep **Windows Defender** enabled with zero exclusions.
- Use only **authorized** Android handsets (USB debugging accepted by the device owner).
- Keep all modem/serial queries **strictly read-only** (`ATI`, `AT+CGMI`, `AT+CGMM`, `AT+CGMR`).
- Do **not** install untrusted drivers automatically or modify IMEI/MEID/NV/QCN/carrier locks.

---

## 2. Individual Hardware Test Procedures

| Test ID | Required Hardware | Expected Result | Execution Procedure | Evidence Required | Cloud Status |
|---|---|---|---|---|---|
| `HW-01` | Android handset (USB Debugging ON, RSA authorized) | Listed as `Connected` with model name | Run `.\Test-ADB.ps1`; click `≡` in H-QCDMA | `Reports\adb_report.json` + masked log | **NOT TESTED** |
| `HW-02` | Android handset (RSA prompt declined / revoked) | Listed as `Unauthorized` (never `Connected`) | Revoke USB debugging auth; click `≡` | Console line showing `Unauthorized` | **NOT TESTED** |
| `HW-03` | Android handset (unplug during session) | Removed from list; `! DISCONNECTED:` logged | Click `≡`, unplug USB cable, click `≡` again | Exported log snippet | **NOT TESTED** (mocked only) |
| `HW-04` | Authorized Android handset | Prints 10 read-only `getprop` fields | Select device, click `Read Info` | Sanitized `ConsoleLines` export | **NOT TESTED** (mocked only) |
| `HW-05` | Authorized Android handset + non-prod `.apk` | `Application installed successfully.` | Browse `.apk` on `ADB` tab, click `Install APK` | History entry + console output | **NOT TESTED** |
| `HW-06` | None (local invalid/empty file) | Rejected cleanly (`APK_EXTENSION` / `APK_EMPTY_FILE`) | Select empty or `.txt` file | `SecurityBoundaryTests` pass | **HOST TEST PASSED** |
| `HW-07` | Authorized Android handset | Refuses unchecked; reboots checked | Test `Reboot` unchecked then checked | Console output & handset reboot | **NOT TESTED** (mocked only) |
| `HW-08` | Windows 10/11 PC + USB device(s) | Enumerates present USB/Ports with `VID:PID` & driver ver | Run `.\Test-USB.ps1`; click `≡` in H-QCDMA | `Reports\usb_report.json` | **NOT TESTED** (Windows PnP) |
| `HW-09` | USB-to-Serial adapter (FTDI / CP210x / CH340) | Opens cleanly, prints `CTS/DSR/CD`, closes port | Run `.\Test-Serial.ps1 -Port COMx -OpenTest` | `Reports\serial_report.json` | **NOT TESTED** |
| `HW-10` | Supported AT modem on COM port | Returns read-only `ATI`, `AT+CGMI`, `AT+CGMM`, `AT+CGMR` | Run `.\Test-Serial.ps1 -Port COMx -OpenTest -QueryReadOnlyAt` | `Reports\serial_report.json` | **NOT TESTED** |
| `HW-11` | Occupied or nonexistent COM port | Returns `SERIAL_ACCESS_DENIED` or `SERIAL_NOT_FOUND` | Probe unplugged COM port | `Reports\serial_report.json` | **HOST TEST PASSED** (Linux missing port) |
| `HW-12` | Windows 10/11 monitor (`100%–200%` DPI) | All 7 tabs, `_File` menu, `START` clean without clipping | Follow `docs/WINDOWS_GUI_VALIDATION.md` | Real Windows PNG screenshots | **NOT TESTED** |
