# APPLICATION_OVERVIEW — H-QCDMA (Stage 5)

**المنتج الأصلي المحلَّل:** `QCDMA-Tool Pro V2.9.6.6 (x64)`  
**الناشر / الشركة:** `Basem Almansory` / `Dev-Time` (`https://www.qcdma-tool.com`)  
**معرّف التثبيت (AppId):** `{B7D0A716-6E6A-4B2F-9B35-2C4E3F8E5A91}`

## البنية العامة كما كشفها التحليل الساكن
1. **واجهة وتطبيق رئيسي (`QCDMA-Pro.exe`، 58 MB):** يطلب `requireAdministrator` و`PerMonitorV2 DPI`، ومحمّي بـ VMProtect (أقسام `.ELF0/.ELF1/.ELF2`).
2. **خدمة/مكتبات مساندة محمية:** `CompanionService.exe` (7.7 MB، هدف استثناء Defender)، `DataRuntime.dll` (7.8 MB)، `n1.exe` (9.9 MB، مساعد تحقق/ترخيص وقت التثبيت).
3. **أدوات مساعدة غير محمية:**
   - `Tools\QInstaller.exe`: تثبيت تطبيقات `.apk` عبر `adb.exe` ورابط قائمة السياق في Windows (`Install with QCDMA`).
   - `Tools\QMaintenance.exe`: فحص وصيانة مجلد `QDownloads` باستخدام `BCrypt`.
4. **مكتبات مفتوحة/قياسية مضمّنة:** `libusb-1.0.dll` (1.0.26)، `WebView2Loader.dll` (1.0.2903.40)، `Scintilla.DLL` (3.7.2 باسم `EditorRuntime.dll`)، `7-Zip` (`7z.exe`/`7z.dll` 19.00، `7za.dll`/`7zxa.dll` 23.01).
5. **أصول ومجلدات بيانات مرصودة في المثبّت (`hdr0`):**
   - سمات ومظاهر: `QTheme.xml`, `QThemes`, `QIcons` (الحزمتان الأخيرتان مشفرتان بصيغة `QSPKG001`).
   - دعم ملفات/أدوات Motorola وUnisoc: إشارات في `hdr0` إلى `\QCDMA-Tool\Motorola`, `Moto\Models.qfile`, `\QCDMA-Tool\MotorolaWebView2`, `\UnisocDemo\auth_store.json`.
   - 16 ملف `ELF32` (`e_machine=0, phnum=3`) مطابقة لبنية حزم `Qualcomm MBN/loader`.
   - 7 حزم ZIP لوحدات Magisk/VoLTE (بعضها خارج النطاق القانوني لـ H-QCDMA مثل `MagiskHidePropsConf`).
   - رابط ملفات `.myp` (`QCDMA-ToolProFile.myp`).
