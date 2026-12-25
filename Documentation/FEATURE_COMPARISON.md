# FEATURE_COMPARISON — H-QCDMA (Stage 6)

| Feature | Original Verified | H-QCDMA Implemented | Test Status |
|---|---|---|---|
| Main Interface (Dashboard / Sidebar / Dark & Light) | Partially verified (`QTheme.xml`, UI assets) | Pending | Pending |
| Device Detection (ADB Devices & States) | Verified (`QInstaller.exe`, `EV-16`/`EV-18`) | Pending | Pending |
| Serial / COM Port Enumeration | Partially verified (`PortOpen.png`, `libusb`) | Pending | Pending |
| Device Information (Authorized ADB Properties) | Partially verified (`adb.png`, `MiADB.png`) | Pending | Pending |
| Communication Layer (ADB + Serial + Explicit Test Mode) | Verified (ADB) / Partial (USB/Serial) | Pending | Pending |
| APK Installer (`adb install` w/ timeout & validation) | Verified (`QInstaller.exe`, `EV-16`) | Pending | Pending |
| Downloads / Workspace Maintenance (`SHA-256` verify & clean) | Verified (`QMaintenance.exe`, `EV-17`) | Pending | Pending |
| Archive Inspection (Safe ZIP list/extract w/ Zip-Slip guard) | Partially verified (`7z` suite) | Pending | Pending |
| Logs (Structured Diagnostic & Operational Logs) | Partially verified (`Scintilla.DLL`, `minotoring.png`) | Pending | Pending |
| Settings & Configuration (Versioned JSON, Backup/Restore) | Verified (`QTheme.xml`, `hdr0`) | Pending | Pending |
| Operation History (Persistent JSON Store w/ Atomic Write) | Unknown (`QCDMA-Pro.exe` packed) | Pending | Pending |
| About / Branding / Version Info | Verified (metadata) | Pending | Pending |
| Project Files (`.hqproj` open JSON replacing opaque `.myp`) | Unknown (`.myp` header only) | Pending | Pending |
| Internal Qualcomm / Motorola / Unisoc Protocols | Unknown (VMProtect + `QSPKG001`) | Unsupported (no invented commands) | N/A |
| Admission / Licensing Verification (`n1.exe`) | Excluded (Legal/Policy) | Unsupported (excluded) | N/A |
| Defender Exclusion (`Add-MpPreference`) | Excluded (Security Risk) | Unsupported (excluded) | N/A |
| MagiskHide / Root / KG / Device ID Modification | Excluded (Legal/Security Policy) | Unsupported (excluded) | N/A |
