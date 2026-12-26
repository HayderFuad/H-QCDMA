# V2966_FEATURE_INVENTORY — QCDMA Tool Pro V2.9.6.6

This inventory strictly separates **verified `V2.9.6.6` static evidence** from the **`V2.3.2` user-provided screenshot** and flags every unverified item honestly.

> **Critical Version Separation:**  
> - `QCDMA-Tool V2.3.2` screenshot (`1115 × 772`): visually verified classic layout (`CDMA` tab only).  
> - `QCDMA-Tool-Pro V2.9.6.6 (x64)` installer (`SHA-256: aea8f54df543f25143b9595818c1bfc50721172f7266884189299a68a402b22b`): static analysis only (`QCDMA-Pro.exe` is **VMProtect-wrapped**; no runtime execution or screenshots exist).  
> - **Do NOT assume V2.3.2 and V2.9.6.6 have identical screens or feature sets.**

---

## 1. Evidence-Backed Features Observed in V2.9.6.6 Artifacts

| # | Feature / Component | Evidence Source | Verification Level | Missing Evidence | Security / Legal Eligibility |
|---:|---|---|---|---|---|
| 1 | **Tabbed Desktop UI with custom theme/font sizes & `PerMonitorV2` DPI** | `entry_48.bin` (`QTheme.xml`: `TabFontSize=8.75`, `ComboItemFontSize=6.75`), `QCDMA-Pro.exe` manifest | Verified (metadata) | Exact tab names/order and screen layouts in V2.9.6.6 | Eligible (independent Avalonia UI) |
| 2 | **APK Installation via ADB** (`adb devices`, `adb install`, timeout, `--self-test`) | `entry_51.bin` (`QInstaller.exe`), Ghidra 12.2 (`EV-16`), REA (`EV-18`) | **Verified (full static)** | V2.9.6.6 embedded launcher dialog visuals | **Eligible & Implemented** |
| 3 | **Downloads Directory Maintenance & Hash Verification** (`QDownloads`, `BCrypt*`, `checked/verified/removed`) | `entry_52.bin` (`QMaintenance.exe`), Ghidra 12.2 (`EV-17`) | **Verified (full static)** | Exact retention/deletion rules inside `FUN_140003290` | **Eligible & Implemented** |
| 4 | **Userspace USB Communication Library** | `entry_54.bin` (`libusb-1.0.dll` v1.0.26.11724) | Verified (presence) | Exact USB VID/PID tables & transfer commands (VMProtect) | Eligible (read-only USB enumeration implemented) |
| 5 | **Archive Tooling** (`7z.exe`, `7z.dll`, `7za.dll`, `7zxa.dll`) | `extracted_detailed_inventory.json` (`EV-09`) | Verified (presence) | Exact archive workflows invoked by main app | Eligible (safe ZIP inspector implemented) |
| 6 | **Embedded Web Content (`WebView2Loader.dll`)** | `entry_55.bin` (Microsoft-signed) + `hdr0` (`MotorolaWebView2`) | Verified (presence) | URLs/UI rendered inside WebView2 | UNVERIFIED (not implemented) |
| 7 | **Embedded Text/Log/Code Editor (`Scintilla.DLL` 3.7.2)** | `entry_58.bin` (`EditorRuntime.dll`) | Verified (presence) | Whether used for logs, XML, scripts, or hex view | Eligible (read-only colored console & log export implemented) |
| 8 | **Theme & Icon Resource Packs (`QThemes`, `QIcons`)** | `entry_49.bin`, `entry_50.bin` (`QSPKG001`, entropy `7.997`) | **UNVERIFIED (encrypted)** | Encryption format & visual contents | Do not copy proprietary assets |
| 9 | **Motorola Model Catalog & Workflows** | `hdr0` (`Moto\Models.qfile`, `\QCDMA-Tool\Motorola`) | **UNVERIFIED (encrypted)** | Supported models, protocols, and UI workflow | Pending documented OEM specs |
| 10 | **Unisoc Component** | `hdr0` (`\UnisocDemo\auth_store.json`) | **UNVERIFIED** | Exact UI, auth flow, supported chips | Excluded if auth/security bypass |
| 11 | **Qualcomm ELF32 / MBN Containers (16 files)** | `entry_32..47` (`ELF32 LSB`, `e_machine=0`, `phnum=3`) | **UNVERIFIED (purpose)** | Target chipsets, Firehose/Sahara usage (VMProtect) | Do not bundle proprietary loaders |
| 12 | **VoLTE / MBN Magisk Modules (6 ZIPs)** | `entry_17..22` (`module.prop`) | Verified (metadata) | Exact runtime trigger & legal carrier status | Excluded (requires root/Magisk/carrier modification) |
| 13 | **`MagiskHidePropsConf` (SafetyNet CTS spoofing)** | `entry_16.bin` (`module.prop`) | Verified (metadata) | — | **Excluded (policy — device fingerprint spoofing)** |
| 14 | **Project File Association (`.myp`)** | `hdr0` (`QCDMA-ToolProFile.myp`) | Verified (registry key) | Binary/text schema of `.myp` | Replaced with open JSON `.hqproj` |
| 15 | **APK File Association (`QCDMA.Apk` / `Install with QCDMA`)** | `hdr0` (`Software\Classes\QCDMA.Apk`) | Verified (registry key) | — | Eligible (documented future enhancement) |
| 16 | **Admission/Licensing Helper (`n1.exe`) & `HostUpdates\v2`** | `entry_00.bin` (VMProtect), `hdr0` | Verified (presence only) | — | **Excluded (licensing/activation mechanism)** |
| 17 | **Companion Service & Defender Exclusion (`Add-MpPreference`)** | `entry_03.bin` (VMProtect), `hdr0` | Verified (PowerShell string) | Runtime purpose of `CompanionService.exe` | **Excluded (high security risk)** |
| 18 | **UI Asset Clues (`adb.png`, `MiADB.png`, `PortOpen.png`, `minotoring.png`, `Qdashings.png`, `kg.png`, `hwid.png`, `OneClick_Make_Root.png`, `QRoot_Mode_ON/OFF.png`, `SMTST.png`)** | `hdr0` strings (`EV-07`) | **UNVERIFIED (filenames only)** | Actual screens using these assets | Root/KG/HWID bypass features **Excluded** |
| 19 | **Legacy V2.3.2 `CDMA` tab controls (`PWD/16 Digit`, `SPC`, `Modem Config`, `Unlock CDMA`, `Ers Policyman`, `Write 3G`, `Enable 4G LTE`)** | User screenshot (`V2.3.2` ONLY) | **UNVERIFIED in V2.9.6.6** | Whether these exact controls still exist in V2.9.6.6 | Carrier unlock / SPC / IMEI / Policyman **Excluded** |

---

## 2. Summary of Unknown / Missing Evidence
To reach verified feature parity with **V2.9.6.6**, the following would be legally and technically required:
1. Genuine user-supplied screenshots or official user manual of **V2.9.6.6** showing every tab/dialog.
2. Official documented OEM/chipset specifications for any diagnostic protocol beyond standard ADB (`adb`) and standard 3GPP TS 27.007 read-only AT queries.
3. Physical test hardware (Android devices, USB-Serial modems) connected to a Windows 10/11 test bench.
