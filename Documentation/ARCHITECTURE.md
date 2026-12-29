# ARCHITECTURE — H-QCDMA v1.0.0 (Stage 7)

**المنتج:** H-QCDMA  
**الإصدار:** 1.0.0  
**المطوّر:** Hayder Fuad  
**المنصة:** .NET 8 LTS (`net8.0`, C# 12) + Avalonia UI 11 (Cross-platform Desktop؛ بناء Windows x64 `win-x64` مباشر عبر `dotnet publish`).

---

## 1. مخطط المعمارية الطبقية (Modular Architecture)

```mermaid
flowchart TD
    UI["Source/UI (Avalonia 11 MVVM Desktop - H-QCDMA.exe)"]
    DM["Source/DeviceManager (Orchestration & Lifecycle)"]
    PROT["Source/Protocols (ADB Parser, Maintenance, Project JSON)"]
    COMM["Source/Communication (AdbTransport, SerialPortScanner, TestMode)"]
    DB["Source/Database (Atomic History & Device Profile Stores)"]
    CFG["Source/Configuration (Versioned JSON, Backup/Restore)"]
    SEC["Source/Security (SHA-256, Zip-Slip Guard, Input Validation)"]
    LOG["Source/Logging (Structured Ring Buffer + JSONL File Sink)"]
    CORE["Source/Core (Contracts, OperationResult, ErrorHandler, Metadata)"]

    UI --> DM
    UI --> CFG
    UI --> DB
    UI --> LOG
    UI --> SEC
    DM --> COMM
    DM --> PROT
    DM --> DB
    DM --> SEC
    DM --> LOG
    COMM --> PROT
    COMM --> SEC
    COMM --> LOG
    DB --> SEC
    CFG --> SEC
    DM --> CORE
    COMM --> CORE
    PROT --> CORE
    DB --> CORE
    CFG --> CORE
    SEC --> CORE
    LOG --> CORE
```

## 2. مبدأ فصل المسؤوليات والأمان
- **Core (`H-QCDMA.Core`):** نماذج المجال (`DeviceInfo`, `DeviceState`, `OperationRecord`), `OperationResult<T>`, `CentralErrorHandler`, `AppMetadata`, ودورة حياة المحرك (`AppEngine`).
- **Logging (`H-QCDMA.Logging`):** سجل منظم خيطياً (Thread-safe) بذاكرة دائرية لعرض حي في الواجهة + كتابة خلفية غير متزامنة (`Channel<LogEntry>`) في ملفات `JSONL` يومية **بتوقيت UTC** (`hqcdma-YYYY-MM-DD.jsonl`) مع تنقيح الأسرار النصية وJSON وعلامات الاقتباس.
- **Security (`H-QCDMA.Security`):** تجزئة `SHA-256` مع مقارنة ثابتة الزمن، حماية مسارات ضد `Path Traversal` و`Zip-Slip`، حدود أمان للأرشيفات مع تنظيف الملفات الجزئية، والتحقق من المدخلات وعدم تخزين كلمات مرور بنص واضح.
- **Configuration (`H-QCDMA.Configuration`):** إعدادات موثقة الإصدار (`schemaVersion=1`) مع ترحيل تلقائي وحفظ القيم المطبّعة ونسخ احتياطي واستعادة مع تحقق `SHA-256` على JSON الخام.
- **Database (`H-QCDMA.Database`):** *(ملاحظة تسمية: هذا المشروع يستخدم ملفات JSON محلية ذرّية وليس محرك قاعدة بيانات SQL).* مخزن سجل العمليات وملفات الأجهزة بكتابة ذرّية (`write temp → fsync → move`) وتغليف بصمة `SHA-256` على النص الخام للـ Payload وعزل الملفات التالفة (`.corrupt.<ts>-<id>`).
- **Protocols (`H-QCDMA.Protocols`):** منطق نقي قابل للاختبار دون أجهزة حقيقية (`AdbProtocolParser` بمطابقة أسطر مثبتة، `DownloadsMaintenanceWorkflow` مع فصل `Hashed` عن `Verified`، و`ProjectFileFormat` بإلزام `FormatVersion >= 1`).
- **Communication (`H-QCDMA.Communication`):** `ProcessRunner` آمن يستخدم `ArgumentList` بحد أقصى للمخرجات وتقارير إلغاء منفصلة (`Canceled`)، `AdbTransport` بإعدادات متزامنة ومسارات SDK كاملة، `UsbDeviceScanner` أصلي عبر **Windows SetupAPI** (سريع، بدون PowerShell، ويشمل `WPD`/`AndroidUsbDeviceClass`/`Modem`/`Ports`/`USB`)، `SerialPortScanner` مدعّم بوصف PnP، و`ExplicitTestModeTransport` موسوم صراحةً `[TEST MODE]`.
- **DeviceManager (`H-QCDMA.DeviceManager`):** فحص متوازٍ (`Task.WhenAll`)، ربط وإزالة تكرار منافذ COM، توليد تلميحات WPD/MTP عند غياب ADB، وتوثيق متسق في كلٍ من السجل والتاريخ.
- **UI (`H-QCDMA.UI`):** واجهة Avalonia 11 حديثة بدعم **Dark/Light Mode**، شريط تنقل جانبي، لوحة تحكم، شريط تحذير بارز لوضع الاختبار، وموافقة صريحة قبل عمليات الحذف/التثبيت. يعمل التطبيق بصلاحية **`asInvoker`** دون أي استثناءات Defender.

## 3. لماذا .NET 8 + Avalonia 11 بدلاً من WPF/WinUI؟
- يتيح البناء والتشغيل والاختبار الحقيقي الكامل في بيئة **Linux x64** الحالية.
- ينتج ملف **Windows x64 `H-QCDMA.exe`** حقيقياً عبر `dotnet publish -r win-x64` بدون الحاجة لمحاكي.
- واجهة رسومية متجاوبة وعالية الجودة (`PerMonitorV2 DPI` + Dark/Light Mode).
