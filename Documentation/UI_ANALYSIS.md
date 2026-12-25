# UI_ANALYSIS — H-QCDMA (Stage 5)

> [!IMPORTANT]
> بسبب حماية `QCDMA-Pro.exe` بـ VMProtect وعدم تشغيل المثبّت على Windows، فإن هذا التحليل مبني حصراً على الأدلة الساكنة (`QTheme.xml`، `hdr0`، قائمة الصور والأيقونات، `Scintilla.DLL`، `WebView2Loader.dll`، و`QInstaller.exe`). **لم تتم معاينة النوافذ التفاعلية الحية للبرنامج الأصلي.**

## العناصر الموثَّقة ساكنياً
1. **إعدادات المظهر (`entry_48.bin` = `QTheme.xml`):**
   - `<TabFontSize>8.75</TabFontSize>` (يؤكد اعتماد واجهة مبنية على تبويبات Tabs).
   - `<ComboItemFontSize>6.75</ComboItemFontSize>` (يؤكد وجود قوائم منسدلة ComboBoxes).
   - توجد حزمتا `QThemes` و`QIcons` مشفرتان بصيغة `QSPKG001` (تخصيص الثيمات والأيقونات).
2. **أيقونات وصور الواجهة المرصودة أسماؤها في `hdr0` (`{app}\image\*`):**
   - `adb.png`, `MiADB.png` (واجهات/أقسام ADB).
   - `PortOpen.png` (مؤشر/حالة فتح المنفذ التسلسلي COM / USB).
   - `minotoring.png` (مراقبة الأجهزة/السجلات).
   - `Qdashings.png` (لوحة تحكم / Dashboard).
   - `Menuas.png`, `User2.png`, `SMTST.png`, `crtl.jpg`, `sims.jpg`, `hwid.png`, `kg.png`, `OneClick_Make_Root.png`, `QRoot_Mode_ON.png`, `QRoot_Mode_OFF.png`.
3. **مكونات عرض وتحرير مضمّنة:**
   - **WebView2** (`WebView2Loader.dll` + مجلد `MotorolaWebView2`): لعرض محتوى ويب مضمّن (مستدَل).
   - **Scintilla 3.7.2** (`EditorRuntime.dll`): لمحرر نصوص/سجلات/شيفرات/ملفات XML أو إعدادات متقدمة.
4. **تكامل قوائم السياق في Windows (`hdr0`):**
   - `.apk` → `Install with QCDMA` (`{app}\Tools\QInstaller.exe "%1"`).
   - `.myp` → فتح بواسطة `QCDMA-Pro.exe "%1"`.
5. **مقياس DPI:** يدعم `PerMonitorV2, PerMonitor` في بيان `QCDMA-Pro.exe`.
