# INSTALL_INSTRUCTIONS — H-QCDMA v1.0.0

## خيار 1: النسخة المحمولة (`Build/Release/win-x64/`)
1. انسخ كامل محتويات مجلد `Build/Release/win-x64/` إلى جهاز **Windows 10 أو Windows 11 (64-bit)**.
2. شغّل `H-QCDMA.exe` مباشرةً — **لا يتطلب صلاحيات مسؤول** (`asInvoker`) ولا يتطلب تثبيت .NET Runtime لأنه مبني بوضع `self-contained`.
3. **(اختياري لاكتشاف أجهزة Android):** ثبّت Android Platform Tools (`adb.exe`) وأضفه إلى `PATH` أو عيّن مساره من صفحة **Settings** داخل البرنامج.

## خيار 2: المثبّت (`H-QCDMA-Setup.exe`)
1. ابْنِ المثبّت على Windows باستخدام `Installer/H-QCDMA.iss` أو نزّله من مخرجات `GitHub Actions` (`.github/workflows/windows-release.yml`).
2. شغّل `H-QCDMA-Setup.exe`، واختر مسار التثبيت (الافتراضي ضمن مجلد المستخدم دون طلب صلاحيات Admin أو تعديل Windows Defender).
3. للإلغاء: من `Apps & features` في Windows أو عبر `unins000.exe` داخل مجلد التثبيت.

> [!NOTE]
> في هذه الجلسة (Linux VM)، تم نشر الملف التنفيذي الحقيقي `Build/Release/win-x64/H-QCDMA.exe` والتحقق من بنيته، بينما يتطلب إنشاء وتشغيل `H-QCDMA-Setup.exe` جهاز Windows فعلياً أو تشغيل CI `windows-latest`.
