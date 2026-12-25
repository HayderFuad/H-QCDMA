# DEVICE_COMMUNICATION_ANALYSIS — H-QCDMA (Stage 5)

## 1. قنوات التواصل المُحقّقة ساكنياً
1. **ADB (Android Debug Bridge):**
   - دليل مباشر من `QInstaller.exe` (`entry_51.bin`): يشغّل `adb.exe` عبر `CreateProcessW` مع أنابيب توجيه خرج `CreatePipe`، ينفذ:
     - `adb.exe devices` ويحلل الأسطر بعد `List of devices attached`، ويميّز بين: `device` (جاهز)، `unauthorized` (غير مصرح به)، `offline` (غير متصل).
     - `adb.exe install <apk_path>` مع مهلة زمنية (Timeout) ومعالجة أخطاء الاتصال/المهلة/الفشل.
2. **USB في مساحة المستخدم (`libusb-1.0.dll` v1.0.26.11724):**
   - دليل مباشر من وجود `entry_54.bin` (`libusb-1.0.dll` x64) بجانب التطبيق الرئيسي؛ يتيح اكتشاف والتخاطب مع أجهزة USB عبر WinUSB/libusb.
   - **قيد:** لم يُعثر على استدعاءات مباشرة غير مشفرة لأن `QCDMA-Pro.exe` و`DataRuntime.dll` محميان بـ VMProtect.
3. **منافذ COM التسلسلية (Serial Ports):**
   - إشارة دلالية (`PortOpen.png`، وطبيعة أدوات QCDMA)، لكن **تفاصيل أرقام البود/الاستجواب/الأوامر غير قابلة للاستخراج ساكنياً** بسبب VMProtect.

## 2. ما يُعاد تنفيذه في H-QCDMA
- **AdbTransport حقيقي:** يكتشف وجود `adb` في النظام، ينفذ `adb devices -l`، يقرأ معلومات الجهاز التشخيصية القياسية (`ro.product.manufacturer`, `ro.product.model`, `ro.build.version.release`, `ro.serialno` عند التصريح)، ويثبّت ملفات `.apk` المختارة بأمان مع التحقق والمهلة الزمنية.
- **SerialPortScanner حقيقي:** يعدد منافذ COM / `/dev/tty*` الفعلية على النظام (`System.IO.Ports.SerialPort.GetPortNames()` أو بدائل Linux/Windows القياسية) مع إدارة حالة الاتصال والمهل وفصل الاتصال الآمن.
- **USB Device Inventory:** قراءة أجهزة USB المتصلة عبر واجهات نظام التشغيل القياسية، وعند غياب أجهزة فعلية يتم توفير **وضع اختبار محاكى موسوم بوضوح (`[TEST MODE]`)** دون الادعاء بتعديل جهاز حقيقي.
