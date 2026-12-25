# TEST_PLAN — H-QCDMA v1.0.0 (Stage 9)

## 1. نطاق الاختبار
1. **اختبارات الوحدة (`Tests/UnitTests`):** `AdbProtocolParser`, `ConfigurationManager` (Save/Load/Backup/Restore/Tamper), `OperationHistoryStore` (quarantine), `DownloadsMaintenanceWorkflow` (dry-run vs confirmed delete), `ProjectFileFormat`, `AppMetadata`.
2. **اختبارات التكامل (`Tests/IntegrationTests`):** تكامل `DeviceManagerService` مع `AdbTransport` (مُحاكى بـ `FakeProcessRunner`) و`SerialPortScanner` و`ExplicitTestModeTransport` و`OperationHistoryStore` و`DeviceProfileStore`.
3. **الاختبارات الوظيفية (`Tests/FunctionalTests`):** أوامر التنقل في `MainWindowViewModel`، فحص الأرشيف الآمن، التحقق من إعدادات المهلة، وظهور شريط `[TEST MODE]`.
4. **اختبارات الأداء (`Tests/PerformanceTests`):** تحليل 1,000 سطر جهاز ADB في أقل من 500ms، الالتزام بسقف ذاكرة `StructuredLogger`، وتجزئة 10MB بـ `SHA-256` في أقل من 1500ms.
5. **اختبارات الأمان (`Tests/SecurityTests`):** منع `Path Traversal`، منع `Zip-Slip`، رفض حقن أوامر الشيل في معرّف الجهاز، رفض امتدادات غير `.apk`، ورفض قيم التكوين الخارجة عن الحدود.

## 2. اختبارات خارج نطاق Linux VM (مؤجلة لبيئة Windows)
- تشغيل واجهة `H-QCDMA.exe` الرسومية على Windows 10/11 نظيف.
- تواصل `adb.exe` و`COM` مع هواتف Android/USB فعلية.
- بناء وتثبيت وإلغاء تثبيت `H-QCDMA-Setup.exe` عبر Inno Setup 6 على Windows (مُعدّ تلقائياً في `.github/workflows/windows-release.yml`).
