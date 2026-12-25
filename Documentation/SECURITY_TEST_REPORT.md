# SECURITY_TEST_REPORT — H-QCDMA v1.0.0 (Stage 9 & Stage 11)

## 1. فحص ثغرات التبعيات (NuGet)
- **الفحص الأول (مع `Avalonia 11.2.3`):** اكتشف ثغرة عابرة عالية الخطورة في `Tmds.DBus.Protocol 0.20.0` (`GHSA-xrw6-gwf8-vvr9`) داخل `H-QCDMA.UI` و`H-QCDMA.FunctionalTests`.
- **الإصلاح:** ترقية جميع حزم `Avalonia` إلى **`11.3.24`**.
- **إعادة الفحص (`dotnet list H-QCDMA.sln package --vulnerable --include-transitive`):** **0 حزم مصابة عبر جميع المشاريع الـ 14**.

## 2. فحص صلابة الملف التنفيذي (`rea inspect-binary-hardening`)
المفحوص: `Build/Release/win-x64/H-QCDMA.exe` (`x86_64` PE32+):

| الخاصية | H-QCDMA.exe | الأصلي (`QCDMA-Pro.exe`) |
|---|---|---|
| `dynamic_base` (ASLR) | `enabled` | `enabled` |
| `high_entropy_va` | `enabled` | `enabled` |
| `nx_compat` (DEP) | `enabled` | `enabled` |
| `guard_cf` (CFG) | **`enabled`** | `disabled` |
| `cfg_instrumented` | `enabled` | `enabled` |
| `authenticode_present` | `disabled` (يتطلب شهادة Code Signing تجارية عند النشر العام) | `disabled` |

## 3. اختبارات الحدود الأمنية (`Tests/SecurityTests` — 11 / 11 ناجح)
- منع `Path Traversal` (`../`, `sub/../../`, `/etc/passwd`, `\0`).
- منع استخراج `Zip-Slip` (حظر `../escaped.txt` وتأكيد عدم كتابة الملف خارج المجلد الهدف).
- رفض محاولات حقن أوامر الشيل في معرّف الجهاز (`;`, `$(...)`, `|`, الفراغات) مع استخدام `ProcessStartInfo.ArgumentList` فقط (لا `shell string`).
- رفض الملفات غير `.apk` في مثبّت APK.
- رفض القيم الخارجة عن الحدود الآمنة في `ConfigurationManager`.

## 4. سياسات الأمان والخصوصية
- يعمل التطبيق بصلاحية **`asInvoker`** (أقل صلاحيات ممكنة).
- لا يستدعي PowerShell ولا يضيف أي استثناء Windows Defender.
- لا يفتح أي اتصالات شبكة غير متوقعة أو تخفية.
- لا يخزّن كلمات مرور أو مفاتيح بنص واضح.
- جميع ملفات الإعدادات والسجل والنسخ الاحتياطية تستخدم **Atomic Write** وبصمة **`SHA-256`**.
