# RUNTIME_ANALYSIS — H-QCDMA (Stage 5)

> [!IMPORTANT]
> **لم يتم تنفيذ أي مراقبة ديناميكية للمثبّت أو البرنامج الأصلي** لأن البيئة الحالية هي Linux (Ubuntu 24.04) وليست Windows VM معزولة، وبسبب المؤشرات الأمنية الموثقة في `SECURITY_ASSESSMENT.md` (انعدام التوقيع الرقمي + استثناء Defender لـ `CompanionService.exe`).

## التمييز بين السلوك الثابت والسلوك المرصود وقت التشغيل
| المجال | السلوك الساكن المستنتج من `hdr0` والملفات | السلوك الديناميكي المُلاحظ |
|---|---|---|
| العمليات | يستدعي `taskkill /F /T /IM adb.exe`, `qcdma-pro.exe`, `qcm.xml`؛ يشغّل `n1.exe` و`powershell.exe` و`adb.exe`. | **غير مُنفَّذ (Linux VM)** |
| الملفات | يثبّت تحت `{commonpf64}\QCDMA-Tool Pro` ويستخدم مسارات بيانات `\QCDMA-Tool\Motorola`, `\QCDMA-Tool\.state`, `\QCDMA\ValProtocol`, `\QDownloads`, `\UnisocDemo\auth_store.json`. | **غير مُنفَّذ** |
| السجل (Registry) | يكتب `Software\QCDMA-Tool Pro\Installer\CompanionDefender`، وروابط `.apk` (`QCDMA.Apk`) و`.myp` (`QCDMA-ToolProFile.myp`). | **غير مُنفَّذ** |
| الشبكة | يستورد `WS2_32.dll`, `IPHLPAPI.DLL`, `Secur32.dll`, `CRYPT32.dll`؛ وروابط `https://www.qcdma-tool.com` و`HostUpdates\v2`. | **غير مُنفَّذ** |
| الأجهزة | يستخدم `libusb-1.0.dll` و`adb.exe` وواجهة `PortOpen`. | **غير مُنفَّذ (لا أجهزة USB/COM مرفقة)** |
