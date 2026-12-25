# SECURITY_ASSESSMENT — H-QCDMA (Stage 4)

**الهدف المفحوص:** `QCDMA-Tool-Pro_V2.9.6.6_x64_Setup.exe`  
**SHA-256:** `aea8f54df543f25143b9595818c1bfc50721172f7266884189299a68a402b22b`  
**طريقة الفحص:** تحليل ساكن كامل على Linux دون تنفيذ المثبّت أو أي ملف مستخرج إطلاقاً.

---

## 1. ملخص تقييم المخاطر

| البند | الخطورة | الدليل المُحقّق |
|---|---|---|
| غياب التوقيع الرقمي للمثبّت ولـ 12 ملف PE | **عالية** | `osslsigncode` و`rea inspect-binary-hardening`: `authenticode_present=disabled` للكل عدا `WebView2Loader.dll` (موقّعة من Microsoft). |
| إضافة استثناء Windows Defender عبر PowerShell | **عالية** | ترويسة Inno Setup (`hdr0`) تحوي أمر `Add-MpPreference -ExclusionPath $p` لملف `{app}\CompanionService.exe` (SHA-256 `452eda8435149e7c3226ac4e3b14e31a630c6206ab28a18f36b6cf652a05291a`) وهو **غير موقّع ومغلّف بـ VMProtect**. |
| طلب صلاحيات المسؤول (`requireAdministrator`) | **متوسطة–عالية** | البيان المضمّن (Manifest) في `QCDMA-Pro.exe`: `<requestedExecutionLevel level="requireAdministrator" uiAccess="false" />`. |
| استخدام VMProtect على 4 ملفات رئيسية + حزم بيانات مشفرة | **متوسطة** | `.vmp0/.vmp1/.vmp2` في `n1.exe` و`CompanionService.exe` و`DataRuntime.dll`، و`.ELF0/.ELF1/.ELF2` (إنتروبيا `7.16`) في `QCDMA-Pro.exe`، وحزم `QSPKG001` (إنتروبيا `7.96–7.997`). هذا يمنع التحقق الكامل من السلوك الداخلي دون بيئة معزولة. |
| تعطيل `guard_cf` (CFG) في ملفات PE المفحوصة | **متوسطة** | `rea inspect-binary-hardening` على `entry_02`, `entry_51`, `entry_52`, `entry_54`: `guard_cf=disabled` رغم `dynamic_base=enabled` و`nx_compat=enabled`. |
| إيقاف عمليات النظام/التصحيح قسراً | **منخفضة–متوسطة** | سكريبت المثبّت يستدعي `taskkill.exe /F /T /IM adb.exe` و`qcdma-pro.exe` و`qcm.xml`. |
| أنماط فحص/تنظيف ملفات خاصة بالتطبيق | **معلوماتية** | وجود أنماط `*qcdma*c*r*k.*` و`*qcdma*d*m*p.*` في ترويسة المثبّت (`hdr0`). |
| شهادة توقيع `WebView2Loader.dll` | **معلوماتية** | الشهادة منتهية منذ `Aug 20 2025 GMT` لكن مطابقة البصمة صحيحة (`SHA256` متطابق؛ طبيعي لملفات Microsoft المؤرخة عند إصدار 2024 دون إعادة تحزيم). |
| حزم MagiskHide / SafetyNet / VoLTE | **معلوماتية–قانونية** | `entry_16.bin` هو `MagiskHidePropsConf` (يعدّل خصائص الجهاز لتجاوز فحص SafetyNet CTS). **لن يُدرج أو يُعاد بناؤه في H-QCDMA.** |

---

## 2. حدود الفحص
- **لم يتم تنفيذ أي ملف Windows** في هذا الفحص التزاماً بقاعدة السلامة والقيود البيئية (Linux VM).
- **أداة ClamAV غير مثبّتة** ولم تُفحص الملفات ضد قاعدة بيانات تواقيع برمجيات خبيثة خارجية (AV engine) أو VirusTotal.
- **قرار الأمان:** نظراً لإضافة استثناء Windows Defender لملف غير موقّع ومغلّف بـ VMProtect وعدم وجود توقيع رقمي للبرنامج الرئيسي، **لا يُنصح بتشغيل المثبّت الأصلي خارج بيئة Windows VM معزولة تماماً وقابلة للاسترجاع (Snapshot)**.

---

## 3. سياسة الأمان الإلزامية لـ H-QCDMA
1. **لا استثناءات Defender مطلقاً** ولا تعديل في إعدادات الحماية.
2. **أقل صلاحيات ممكنة (`asInvoker`)**، دون طلب صلاحيات Admin إلا عند الضرورة الفعلية المصرّح بها.
3. **لا نسخ لآليات VMProtect أو `n1.exe`** أو أنماط مكافحة الكراك/التحقق.
4. **لا تضمين لوحدات MagiskHide أو تعديل معرّفات الأجهزة أو تجاوز المصادقة/الشبكة.**
5. **لا تشفير ملفات مستخدمين عشوائي ولا تخزين أسرار بنص واضح.**
