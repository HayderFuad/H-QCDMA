# EVIDENCE_INDEX — H-QCDMA (Stage 5)

| المعرّف | المسار | الأداة / المصدر | الوصف |
|---|---|---|---|
| `EV-01` | `ReverseEngineering/REA/mcp_handshake_verification.json` | REA 7.2.0 MCP stdio | إثبات المصافحة (`initialize`) واكتشاف 288 أداة |
| `EV-02` | `ReverseEngineering/REA/rea_doctor_ghidra_verified.json` | `rea doctor --json` | إثبات `healthy: true` وتفعيل Ghidra 12.2 + JDK 25 |
| `EV-03` | `ReverseEngineering/Evidence/installer_pe_overlay.json` | `rea inspect-pe-overlay` | تخطيط PE32 وحجم الـ Overlay (`105,010,923` بايت، إنتروبيا `7.9583`) |
| `EV-04` | `ReverseEngineering/Evidence/installer_hardening.json` | `rea inspect-binary-hardening` | خصائص الحماية والتوقيع للمثبّت (`authenticode_present=disabled`) |
| `EV-05` | `ReverseEngineering/Evidence/installer_pe_load_config.json` | `rea inspect-pe-load-config` | فحص جدول Load Config للمثبّت |
| `EV-06` | `ReverseEngineering/Evidence/installer_signature.json` | `rea inspect-signature` | قيد منصة macOS في مزوّد REA (عُوّض بـ `osslsigncode`) |
| `EV-07` | `ReverseEngineering/Evidence/inno_header_strings.json` | Python Inno 7.0.0.3 Parser | 872 سلسلة نصية فريدة من ترويسة `hdr0` (تضم أوامر PowerShell Defender) |
| `EV-08` | `ReverseEngineering/Evidence/extracted_raw_inventory.json` | Python LZMA2 + `inno_exe_decoder_5200` | مطابقة `SHA-256` كاملة لـ **59/59** ملفاً |
| `EV-09` | `ReverseEngineering/Evidence/extracted_detailed_inventory.json` | `file` + `osslsigncode` + `zipfile` | جرد تفصيلي لأنواع الملفات وحالات التوقيع ومحتويات ZIP |
| `EV-10` | `ReverseEngineering/Evidence/pe_binary_inventory.json` | Python PE Parser | معمارية PE ومعلومات الإصدار والأقسام |
| `EV-11` | `ReverseEngineering/Evidence/pe_imports_and_entropy.json` | Python PE Parser | المستوردات (`DLLs`) وإنتروبيا الأقسام لجميع الملفات الرئيسية |
| `EV-12` | `ReverseEngineering/Evidence/hardening_entry_02.json` | `rea inspect-binary-hardening` | فحص صلابة `QCDMA-Pro.exe` |
| `EV-13` | `ReverseEngineering/Evidence/hardening_entry_51.json` | `rea inspect-binary-hardening` | فحص صلابة `QInstaller.exe` |
| `EV-14` | `ReverseEngineering/Evidence/hardening_entry_52.json` | `rea inspect-binary-hardening` | فحص صلابة `QMaintenance.exe` |
| `EV-15` | `ReverseEngineering/Evidence/hardening_entry_54.json` | `rea inspect-binary-hardening` | فحص صلابة `libusb-1.0.dll` |
| `EV-16` | `ReverseEngineering/Evidence/ghidra_QInstaller.json` | Ghidra 12.2 Headless | 1,062 دالة، 92 مستورداً، سلاسل وشيفرة زائفة لـ `QInstaller.exe` |
| `EV-17` | `ReverseEngineering/Evidence/ghidra_QMaintenance.json` | Ghidra 12.2 Headless | 729 دالة، 104 مستورداً، سلاسل وشيفرة زائفة لـ `QMaintenance.exe` |
| `EV-18` | `ReverseEngineering/Evidence/rea_analyze_QInstaller.json` | `rea analyze` (Ghidra 12.2) | حزمة Evidence v2 الرسمية لتحليل `QInstaller.exe` |
