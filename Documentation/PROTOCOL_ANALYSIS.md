# PROTOCOL_ANALYSIS — H-QCDMA (Stage 5)

| البروتوكول | حالة التحقق | التفاصيل المُحقّقة | ما يُنفّذ في H-QCDMA |
|---|---|---|---|
| **ADB Text Protocol** (`adb.exe devices` / `install`) | **مُحقّق (Verified)** | تحليل مخرجات `List of devices attached` بفواصل `\t` (`device` / `unauthorized` / `offline`)؛ وتثبيت APK مع تحقق من الوجود والمهلة (`QInstaller.exe`). | يُنفّذ بالكامل مع تحليل صارم، مهلة زمنية قابلة للإلغاء، وحماية ضد حقن الأوامر (`ArgumentList` وليس `shell string`). |
| **صيغة الحزم `QSPKG001`** (`entry_30`, `49`, `50`) | **جزئي (Header only)** | ترويسة 8 بايت `QSPKG001` تليها `0x8c` (140) ونسخة `1` وعدد عناصر (`1`, `0x51=81`, `0x3d4=980`) مع بيانات عالية الإنتروبيا (`7.96–7.997`). | غير مطلوبة — يستخدم H-QCDMA ملفات `JSON` موثقة ومفتوحة ومؤمّنة بـ `SHA-256`. |
| **Qualcomm ELF32 / MBN Containers** (`entry_32..47`) | **جزئي (Header only)** | 16 ملفاً بترويسة `ELF32 LSB`، `e_type=2`, `e_machine=0`, `e_phnum=3`, `e_entry=0x0` (نسخة مكررة: `entry_41` و`entry_43`). | غير متضمنة ولا يُعاد اختراع أوامر بروتوكولات غير موثقة. |
| **بروتوكولات Qualcomm DIAG / Sahara / Firehose / Motorola / Unisoc** | **غير معروفة داخل الملف الأصلي** | الشيفرة التنفيذية محمية بـ VMProtect في `QCDMA-Pro.exe` و`DataRuntime.dll`. | **لا نخترع أي أوامر بروتوكولية.** نوفر طبقة مجردة (`IProtocolModule`) مع تنفيذ موثّق فقط لـ **ADB** و**Serial Diagnostic Echo/Status** (قراءة فقط ووضع اختبار موسوم صراحةً). |
