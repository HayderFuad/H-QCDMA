# DEPENDENCY_ANALYSIS — H-QCDMA (Stage 5)

## مقارنة تبعيات البرنامج الأصلي مقابل التصميم المستقل لـ H-QCDMA

| المكوّن | في البرنامج الأصلي | في H-QCDMA (تصميم مستقل) |
|---|---|---|
| منصة التشغيل | Native/AOT PE32+ محمي بـ VMProtect (`QCDMA-Pro.exe`) | **.NET 8 LTS (C#)** مع بنية نظيفة ومجزأة (`Core`, `DeviceManager`, `Communication`, `Protocols`, `Database`, `Logging`, `Configuration`, `Security`, `UI`) |
| الواجهة | غير مكشوفة ساكنياً + `WebView2Loader.dll` + `Scintilla.DLL` | **Avalonia UI (أو WPF/WinForms لـ Windows) + لوحة ويب/مكوّنات أصلية خفيفة** — نعتمد معمارية **Core Library مستقلة بالكامل** + واجهة **Avalonia UI** (تعمل فعلياً وتُبنى وتُختبر على Linux x64 **وتُنشر كـ Windows x64 `win-x64` `.exe`!**) |
| USB / Serial | `libusb-1.0.dll` (1.0.26) | `System.IO.Ports` (COM / tty) + تجريد `IDeviceTransport` قابل لإضافة `LibUsbDotNet` لاحقاً |
| ADB | استدعاء `adb.exe` خارجي عبر `CreateProcessW` | `AdbClient` آمن يستخدم `ProcessStartInfo.ArgumentList` مع مهلة وإلغاء (`CancellationToken`) |
| قاعدة البيانات والتكوين | ملفات JSON + `QSPKG001` مشفر | `System.Text.Json` بإعدادات موثقة الإصدار (Schema v1) + `SHA-256` للنسخ الاحتياطية + SQLite اختياري (أو مستودع JSON آمن Atomic Write لسجل العمليات بدون تعقيد غير ضروري) |
| الأمان | بدون توقيع + Defender exclusion + VMProtect | `asInvoker`، صفر استثناءات Defender، تحقق صارم من المدخلات والمسارات (منع Path Traversal)، تخزين سليم دون أسرار نصية |
| الأرشيفات | `7z.exe` 19.00 (قديم نسبياً) | `System.IO.Compression.ZipFile` القياسي + فحص سلامة المسارات (Zip-Slip protection) |
| الاختبارات | اختبار ذاتي بسيط داخل `QInstaller.exe` | مشروع **xUnit** شامل (Unit, Integration, Functional, Security, Performance) |
