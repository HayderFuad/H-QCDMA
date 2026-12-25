# BUILD_INSTRUCTIONS — H-QCDMA v1.0.0

## المتطلبات
- **.NET 8 SDK** (أو أحدث مع استهداف `net8.0`).
- **(اختياري على Windows فقط لبناء المثبّت):** Inno Setup 6 (`ISCC.exe`).

## البناء والتشغيل والاختبار (Linux أو Windows)
```bash
# 1. استعادة الحزم وبناء الحل الكامل (Debug)
dotnet build H-QCDMA.sln -c Debug

# 2. تشغيل جميع مجموعات الاختبار الخمس (29 اختباراً)
dotnet test H-QCDMA.sln -c Debug --no-build

# 3. بناء وإنتاج نسخة Windows x64 مستقلة (H-QCDMA.exe)
dotnet publish Source/UI/H-QCDMA.UI.csproj -c Release -r win-x64 --self-contained true -o Build/Release/win-x64

# 4. اختبار البدء الذاتي
dotnet Source/UI/bin/Debug/net8.0/H-QCDMA.dll --self-test
# أو على Windows:
.\Build\Release\win-x64\H-QCDMA.exe --self-test
```

## بناء المثبّت `H-QCDMA-Setup.exe` (على Windows)
```powershell
& "C:\Program Files (x86)\Inno Setup 6\ISCC.exe" Installer\H-QCDMA.iss
```
يتوفر أيضاً سير عمل GitHub Actions جاهز في `.github/workflows/windows-release.yml` يقوم تلقائياً بالبناء والاختبار وبناء المثبّت واختبار التثبيت/الإلغاء الصامت على `windows-latest`.
