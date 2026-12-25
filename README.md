# H-QCDMA v1.0.0

**المطوّر:** Hayder Fuad  
**المنصة:** Windows 10/11 (x64) — مبني بـ **.NET 8 LTS + Avalonia UI 11**  
**الغرض:** تطبيق مستقل واحترافي لإدارة وتشخيص أجهزة الاتصالات، كشف منافذ USB/Serial وADB، تثبيت تطبيقات `.apk` بأمان، التحقق من سلامة التنزيلات بـ `SHA-256`، وفحص الأرشيفات المحمي من `Zip-Slip`.

> **الشفافية والأمان:**  
> تم تطوير **H-QCDMA** من الصفر بمعمارية وشيفرة وهوية بصرية مستقلة بالكامل. لا ينسخ أي شيفرة أو أصول أو آليات ترخيص من البرنامج الأصلي، ويعمل بأقل صلاحيات (`asInvoker`) دون أي استثناءات Windows Defender، ولا يتضمن أي عمليات غير مصرح بها (مثل تعديل معرّفات الأجهزة أو تجاوز الحماية أو MagiskHide).

## هيكل المشروع
- `Original/` — المثبّت الأصلي والملفات المستخرجة (مستبعدة من Git عبر `.gitignore` مع الاحتفاظ بالبصمات والجرد).
- `ReverseEngineering/` — أدلة REA 7.2.0 ومشروع Ghidra 12.2 (`HQCDMA_Analysis`) وملفات JSON الخام.
- `Source/` — الوحدات التسع المستقلة (`Core`, `Logging`, `Security`, `Configuration`, `Database`, `Protocols`, `Communication`, `DeviceManager`, `UI`).
- `Tests/` — 5 مشاريع اختبار xUnit (`UnitTests`, `IntegrationTests`, `FunctionalTests`, `SecurityTests`, `PerformanceTests`).
- `Documentation/` — جميع تقارير المراحل 1–11 والأدلة والمعمارية.
- `Build/Release/win-x64/` — الإصدار المترجَم لنظام Windows x64 (`H-QCDMA.exe`).
- `Installer/H-QCDMA.iss` — سكربت مثبّت Inno Setup نظيف.
- `.github/workflows/windows-release.yml` — خط بناء واختبار وتغليف تلقائي على `windows-latest`.

## أهم المستندات
- [ENVIRONMENT_REPORT.md](Documentation/ENVIRONMENT_REPORT.md)
- [REA_SETUP_REPORT.md](Documentation/REA_SETUP_REPORT.md)
- [GHIDRA_SETUP_REPORT.md](Documentation/GHIDRA_SETUP_REPORT.md)
- [ORIGINAL_FILE_INVENTORY.md](Documentation/ORIGINAL_FILE_INVENTORY.md)
- [SECURITY_ASSESSMENT.md](Documentation/SECURITY_ASSESSMENT.md)
- [GHIDRA_ANALYSIS_REPORT.md](Documentation/GHIDRA_ANALYSIS_REPORT.md)
- [FEATURE_COMPARISON.md](Documentation/FEATURE_COMPARISON.md)
- [ARCHITECTURE.md](Documentation/ARCHITECTURE.md)
- [TEST_REPORT.md](Documentation/TEST_REPORT.md)
- [SECURITY_TEST_REPORT.md](Documentation/SECURITY_TEST_REPORT.md)
- [BUILD_INSTRUCTIONS.md](Documentation/BUILD_INSTRUCTIONS.md)
- [INSTALL_INSTRUCTIONS.md](Documentation/INSTALL_INSTRUCTIONS.md)
- [CHANGELOG.md](CHANGELOG.md)
