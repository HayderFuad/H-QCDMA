# FEATURE_PARITY_MATRIX — H-QCDMA

Comparison between **observed original features** (`QCDMA-Tool V2.3.2` screenshot + `V2.9.6.6` static evidence) and the independent **H-QCDMA v1.0.0** implementation.

| Tab / Area | Original Feature / Control | Source | H-QCDMA Status | Implementation Notes |
|---|---|---|---|---|
| **Chrome** | Top title bar, custom icon/brand, red badge, min/close | V2.3.2 screenshot | **Implemented** | Rebranded: `H-QCDMA v1.0.0`, `Hayder Fuad`, `DIAG SUITE`, custom `hqcdma.png`/`hqcdma.ico`. |
| **Chrome** | 7 horizontal top tabs (`CDMA`, `3G / 4G`, `SAMSUNG`, `LG`, `ADB`, `Settings`, `Info`) | V2.3.2 screenshot | **Implemented** | Exact names & order, active emerald `#23A96E`. |
| **Right Panel** | Port/Device ComboBox + `≡` refresh button | V2.3.2 screenshot | **Implemented** | Scans real ADB devices + Serial/COM ports (`ScanDevicesCommand`). |
| **Right Panel** | Colored monospace log console (`#282F37`) | V2.3.2 screenshot | **Implemented** | Real color-coded events (yellow/green/pink/cyan/amber/red). |
| **Status Bar** | Left green tick + status text, right clock | V2.3.2 screenshot | **Implemented** | Live `StatusMessage` + `d/M/yyyy HH:mm` clock timer. |
| **CDMA** | `PWD/16 Digit`, `Network Mode` Read/Write | V2.3.2 screenshot | **Restricted / Unavailable** | Visible in classic layout (muted), logs `[UNAVAILABLE]` — never simulates success. |
| **CDMA** | `SPC` Send/Reset/Read | V2.3.2 screenshot | **Excluded (Policy)** | Security code / SPC bypass excluded. |
| **CDMA** | `Modem Config` Backup/Restore, `Include IMEI`, `SPC+INFO`, `Set Offline` | V2.3.2 screenshot | **Restricted / Unavailable** | Undocumented QCN/NV & IMEI modification excluded. |
| **CDMA** | `Services` (LG/China Telecom/All Unlock, `Fix Baseband`, `Fix Replace SIM`, `Ers Policyman`, toggles) | V2.3.2 screenshot | **Excluded / Restricted** | Carrier unlock & policy-file deletion disabled; never simulated. |
| **CDMA** | `Data` (`Write 3G Settings`, `Enable 4G LTE`, `Switch`) | V2.3.2 screenshot | **Restricted / Unavailable** | Undocumented carrier NV writes disabled. |
| **CDMA** | Large bottom `START` button | V2.3.2 screenshot | **Implemented (Safe)** | Runs real COM/ADB scan & read-only serial probe when a real port is selected. |
| **3G / 4G** | Serial/COM port probe + optional read-only `ATI` query | Independent (`SerialDiagnosticsService`) | **Implemented** | Real `System.IO.Ports` open/signal read/close w/ error handling. |
| **3G / 4G** | Active host network interfaces viewer | Independent | **Implemented** | Real `NetworkInterface.GetAllNetworkInterfaces()`. |
| **3G / 4G** | Band lock / Carrier MBN patch | V2.9.6.6 ZIP metadata | **Excluded (Policy)** | Proprietary/MagiskHide/carrier bypass excluded. |
| **SAMSUNG** | Authorized ADB scan, `getprop` info, confirmed reboot | Independent | **Implemented** | Requires explicit checkbox confirmation for reboot. |
| **SAMSUNG** | KG / lock bypass, CSC / carrier unlock | V2.9.6.6 `kg.png` / policy | **Excluded (Policy)** | Explicitly excluded. |
| **LG** | Authorized ADB scan, `getprop`, Serial probe | Independent | **Implemented** | Safe read-only diagnostics only. |
| **LG** | LG CDMA unlock / LG LAF flash | V2.3.2 screenshot | **Excluded / Unavailable** | Undocumented / restricted. |
| **ADB** | `adb devices -l` & states (`device`/`unauthorized`/`offline`) | V2.9.6.6 `QInstaller.exe` (`EV-16`) | **Implemented & Tested** | Safe `ArgumentList` execution (`AdbTransport`). |
| **ADB** | Read-only device info (`getprop`) | Verified ADB | **Implemented & Tested** | Populates Manufacturer/Model/Android/Build/Product. |
| **ADB** | APK Installer (`adb install -r` + Browse) | V2.9.6.6 `QInstaller.exe` (`EV-16`) | **Implemented & Tested** | Extension/existence validation, timeout, error classification. |
| **ADB** | Downloads Maintenance (`SHA-256` verify + confirmed delete) | V2.9.6.6 `QMaintenance.exe` (`EV-17`) | **Implemented & Tested** | Dry-run default, explicit confirmation checkbox. |
| **ADB** | Safe ZIP Archive Inspector (`Zip-Slip` & size guard) | V2.9.6.6 `7z` suite | **Implemented & Tested** | Lists entries safely and flags unsafe paths. |
| **Settings** | Custom ADB path, timeouts, baud rate, Dark theme, Test Mode | Independent + `QTheme.xml` | **Implemented & Tested** | Versioned JSON (`schemaVersion=1`), atomic write. |
| **Settings** | Backup / Restore config (`SHA-256`) + History list | Independent | **Implemented & Tested** | Quarantines corrupt files automatically. |
| **Info** | Branding, runtime/OS/.NET info, export/clear console log | Independent | **Implemented** | Real live diagnostics + honest policy disclosure. |
| **Global** | Defender exclusion (`Add-MpPreference`) / `n1.exe` licensing | V2.9.6.6 `hdr0` | **Excluded (Security)** | Explicitly omitted; runs `asInvoker`. |
