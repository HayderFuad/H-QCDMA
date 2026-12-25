# GHIDRA_ANALYSIS_REPORT — H-QCDMA (Stage 5)

**المحرك:** Ghidra 12.2 (`analyzeHeadless` + `ExportAnalysisEvidence.java`) بالتكامل مع **REA 7.2.0** (`rea analyze`)  
**مشروع Ghidra:** `ReverseEngineering/Ghidra/project/HQCDMA_Analysis`  
**الأدلة الخام:** `ReverseEngineering/Evidence/ghidra_QInstaller.json`، `ghidra_QMaintenance.json`، `rea_analyze_QInstaller.json`

---

## 1. ملخص الملفات المحلَّلة

| الملف | الدور | المعمارية / Format | Base Address | عدد الدوال | الداخلية | المستوردات | حالة الحماية |
|---|---|---|---:|---:|---:|---:|---|
| `entry_51.bin` | `Tools\QInstaller.exe` | `x86:LE:64:default:windows` (PE32+) | `0x140000000` | **1,062** | 940 | 92 | **غير محمي (محلَّل بالكامل)** |
| `entry_52.bin` | `Tools\QMaintenance.exe` | `x86:LE:64:default:windows` (PE32+) | `0x140000000` | **729** | 598 | 104 | **غير محمي (محلَّل بالكامل)** |
| `entry_02.bin` | `QCDMA-Pro.exe` | PE32+ x86-64 | — | غير متاح ساكنياً | — | 21 DLL | **VMProtect (`.ELF0/.ELF1/.ELF2`, إنتروبيا `.ELF2=7.16`)** |
| `entry_03.bin` | `CompanionService.exe` | PE32+ x86-64 | — | غير متاح ساكنياً | — | 2 DLL | **VMProtect (`.vmp0/.vmp1/.vmp2`)** |
| `entry_57.bin` | `DataRuntime.dll` | PE32+ x86-64 DLL | — | غير متاح ساكنياً | — | 2 DLL | **VMProtect (`.vmp0/.vmp1/.vmp2`)** |
| `entry_00.bin` | `n1.exe` | PE32+ x86-64 | — | لم يُحلَّل عمداً | — | 19 DLL | **VMProtect (مساعد تحقق/ترخيص — خارج النطاق)** |

---

## 2. نتائج التحليل التفصيلية لـ `QInstaller.exe` (`entry_51.bin`)

تأكيد متقاطع بين **Ghidra 12.2 Headless** و**REA 7.2.0 (`rea analyze`)**:
- `REA`: `procedure_count=1062`, `string_count=556`, `segment_count=8` (`.text`, `.rdata`, `.data`, `.pdata`, `.fptable`, `.reloc`, `Headers`, `tdb`).
- **المستوردات البارزة:** `KERNEL32.DLL::CreateProcessW`, `CreatePipe`, `CreateFileW`, `FindFirstFileExW`, `SHELL32.dll`.
- **السلوك المُحقّق من السلاسل والدوال:**
  - أداة سطر أوامر لتثبيت حزم `.apk` على أجهزة Android عبر `adb.exe` (`140039a10`).
  - تستعلم أولاً بـ `adb.exe devices` (`140039a20`) وتحلل خرج `List of devices attached` (`1400398f0`) للتمييز بين حالات `device` و`unauthorized` و`offline`.
  - تنفذ `adb.exe install` (`140039b30`) مع مهلة زمنية ورسائل خطأ واضحة (`Installation timed out...`, `Application installed successfully.`, `Application installation failed.`).
  - تدعم وضع اختبار ذاتي `--self-test` (`140039978`) يُخرج `APK_HELPER_SELF_TEST_OK` (`140039958`).
  - **مستوى الثقة:** **مرتفع (Observed)**.

---

## 3. نتائج التحليل التفصيلية لـ `QMaintenance.exe` (`entry_52.bin`)

- `Ghidra 12.2`: `function_count=729`, `internal=598`, `import_count=104`.
- **المستوردات البارزة:** `BCRYPT.DLL::BCryptOpenAlgorithmProvider`, `BCryptCreateHash`, `BCryptHashData`, `BCryptFinishHash` (حساب تجزئات تشفيرية عبر Windows CNG)، بالإضافة إلى `KERNEL32.DLL::FindFirstFileW`/`CreateFileW`/`CancelIoEx`/`CreateThread` و`SHELL32.dll` و`ole32.dll`.
- **السلوك المُحقّق من السلاسل والمستوردات:**
  - أداة صيانة لمجلدات `\Downloads` (`140024e18`) و`\QDownloads` (`140024e30`) و`\QCDMA-Tool Pro\QDownloads` (`140024e48`).
  - تفحص وتتحقق بالبصمة عبر `BCrypt*` ثم تحذف الملفات التالفة/غير المطابقة أو القديمة (`qcdma-tool-pro v` عند `140024e80`).
  - تطبع خلاصة العملية بصيغة: `Maintenance finished. checked=%u verified=%u removed=%u` (`140024fe0`).
  - **مستوى الثقة:** **مرتفع (Observed)** لدور التنظيف والتحقق بالهاش؛ **متوسط** لتفاصيل معايير الحذف الداخلية.

---

## 4. قيود التحليل الساكن (شفافية كاملة)
- تم التحقق من `QCDMA-Pro.exe`, `CompanionService.exe`, `DataRuntime.dll`, و`n1.exe`: أقسام `.text/.rdata/.data/.pdata` الخام فارغة (`RawSize = 0`) والمنطق التنفيذي محمي داخل أقسام **VMProtect** عالية الإنتروبيا (`7.12–7.16`).
- لا يمكن استرجاع أسماء دوال أو عناوين المنطق الداخلي للبرنامج الرئيسي ساكنياً دون فك حماية VMProtect — وهو ما **نرفضه التزاماً بالسياسة القانونية للمشروع**.
- لوحظ تنبيه معروف في Ghidra 12.2 أورده REA (`ghidra-9996`) يتعلق بجداول `switch` المترجمة بـ `clang -O0` (لا يؤثر جوهرياً هنا لكنه موثق في `rea_analyze_QInstaller.json`).
