# HARDWARE_TEST_PLAN — H-QCDMA (Phase 2)

This test plan defines repeatable real-hardware validation steps to execute on a **Windows 10 / Windows 11 (x64)** test bench. No hardware compatibility claim is valid until these rows are executed and signed off on real devices.

## 1. Required Test Bench
- **Operating Systems:** Windows 10 22H2 (x64) and Windows 11 23H2/24H2 (x64)
- **Drivers / Tools:**
  - Android Platform Tools (`adb.exe` latest)
  - Google USB Driver / OEM ADB Driver (Samsung USB Driver, LG Mobile Driver, etc.)
  - USB-to-Serial adapter (FTDI / CP210x / CH340) or authorized modem exposing a COM port
- **Test Devices:**
  - 1+ Android handset with Developer Options & USB Debugging enabled (authorized + unauthorized state test)
  - 1+ non-production test APK (for `adb install -r` test)
  - 1+ USB-Serial adapter / modem supporting read-only `ATI` / `AT+CGMI` / `AT+CGMM` / `AT+CGMR`

## 2. Test Cases

| ID | Category | Test Case | Steps | Expected Result | Status on Host VM |
|---|---|---|---|---|---|
| `HW-01` | ADB Detection | Authorized handset detection | Connect phone, authorize RSA prompt, click `≡` | Listed as `Connected`, Model shown | Pending (no device) |
| `HW-02` | ADB Detection | Unauthorized handset | Connect phone, revoke USB debug auth, click `≡` | Listed as `Unauthorized` (never `Connected`) | Pending (no device) |
| `HW-03` | ADB Lifecycle | Disconnect & rescan | Unplug handset, click `≡` | Removed from list, `! DISCONNECTED: <id>` logged | Pending (mocked only) |
| `HW-04` | ADB Info | Read-only `getprop` | Select handset, click `Read Info` | Prints Manufacturer, Model, Android Ver, SDK, Security Patch, Build, Product, Hardware, Platform, CPU ABI | Pending (mocked only) |
| `HW-05` | ADB APK | Install valid test APK | Select `.apk`, click `Install APK` | `Application installed successfully.` + history entry | Pending (mocked only) |
| `HW-06` | ADB APK | Invalid/corrupt APK | Select empty or non-APK file | Clean error code (`APK_EXTENSION` / `APK_EMPTY_FILE` / `INSTALL_FAILED`) | Verified locally |
| `HW-07` | ADB Reboot | Confirmed reboot | Unchecked → refused; Checked → device reboots | Refuses without checkbox; reboots when confirmed | Pending (mocked only) |
| `HW-08` | USB Inventory | Windows PnP USB scan | Click `≡` on Windows 10/11 | Lists present USB/Ports devices with `VID:PID` | Pending (Windows host) |
| `HW-09` | Serial / COM | Open/close & signals | Select valid COM port, uncheck ATI, probe | Opens cleanly, prints `CTS/DSR/CD`, closes port | Pending (no COM device) |
| `HW-10` | Serial / COM | Read-only AT modem ID | Check `ATI` checkbox, probe supported modem | Prints `ATI`, `AT+CGMI`, `AT+CGMM`, `AT+CGMR` responses | Pending (no modem) |
| `HW-11` | Serial Error | Port in use / missing driver | Open same port in PuTTY or pick unplugged COM | `SERIAL_ACCESS_DENIED` or `SERIAL_NOT_FOUND` cleanly logged | Verified (missing port) |
| `HW-12` | Display / DPI | 100%, 125%, 150%, 200% scaling | Launch `H-QCDMA.exe` on Windows 10/11 | No clipping, `START` fully visible, crisp PerMonitorV2 text | Pending (Windows GUI) |
