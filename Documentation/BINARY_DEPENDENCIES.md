# BINARY_DEPENDENCIES — H-QCDMA (Stage 5)

المصدر المُحقّق: `ReverseEngineering/Evidence/pe_imports_and_entropy.json`

| الملف التنفيذي | الحجم | CLR (.NET) | الحماية | المكتبات المستوردة (`DLLs`) |
|---|---:|---|---|---|
| `QCDMA-Pro.exe` (`entry_02.bin`) | 58,051,072 | False* | VMProtect (`.ELF0/.ELF1/.ELF2`) | `bcrypt`, `Cabinet`, `ADVAPI32`, `CRYPT32`, `IPHLPAPI`, `ncrypt`, `ole32`, `OLEAUT32`, `Secur32`, `USER32`, `VERSION`, `WS2_32`, `KERNEL32`, `api-ms-win-crt-*` (8 DLLs) |
| `n1.exe` (`entry_00.bin`) | 9,903,104 | False* | VMProtect (`.vmp0/.vmp1/.vmp2`) | `ADVAPI32`, `bcrypt`, `CRYPT32`, `IPHLPAPI`, `KERNEL32`, `ncrypt`, `ole32`, `OLEAUT32`, `Secur32`, `USER32`, `VERSION`, `WS2_32`, `api-ms-win-crt-*` (7 DLLs) |
| `CompanionService.exe` (`entry_03.bin`) | 7,715,328 | False | VMProtect (`.vmp0/.vmp1/.vmp2`) | `bcrypt`, `KERNEL32` |
| `DataRuntime.dll` (`entry_57.bin`) | 7,799,296 | False | VMProtect (`.vmp0/.vmp1/.vmp2`) | `bcrypt`, `KERNEL32` |
| `QInstaller.exe` (`entry_51.bin`) | 330,752 | False | بدون حماية | `SHELL32`, `KERNEL32` |
| `QMaintenance.exe` (`entry_52.bin`) | 223,744 | False | بدون حماية | `bcrypt`, `SHELL32`, `ole32`, `KERNEL32` |
| `libusb-1.0.dll` (`entry_54.bin`) | 173,056 | False | بدون حماية | `KERNEL32`, `VCRUNTIME140`, `api-ms-win-crt-*` (6 DLLs) |
| `WebView2Loader.dll` (`entry_55.bin`) | 165,968 | False | موقّعة من Microsoft | `KERNEL32` |
| `EditorRuntime.dll` (`Scintilla.DLL`, `entry_58.bin`) | 1,338,880 | False | بدون حماية | `KERNEL32`, `USER32`, `GDI32`, `IMM32`, `ole32`, `OLEAUT32` |

\* ملاحظة: وجود `OriginalFilename: QCDMA-Pro.dll` و`n1.dll` مع `Cabinet.dll` و`ncrypt`/`Secur32`/`WS2_32` وغياب جدول CLR يطابق نمط تطبيقات **.NET NativeAOT أو .NET Single-File/Self-contained Host** تم تغليفها بـ VMProtect. (**درجة الثقة: متوسطة — استدلال بنيوي**).

## تبعيات خارجية متوقعة وقت التشغيل (مستدلة من `hdr0` و`QInstaller.exe`)
- `adb.exe` (مُستدعى بواسطة `QInstaller.exe` وموقوف في `hdr0` بـ `taskkill`).
- Microsoft Edge WebView2 Runtime (لاستخدام `WebView2Loader.dll` + مجلد `QCDMA-Tool\MotorolaWebView2` المذكور في `hdr0`).
- `7z.exe` / `7z.dll` / `7za.dll` / `7zxa.dll` (فك وضغط الأرشيفات).
- Windows CNG (`bcrypt.dll` / `ncrypt.dll`) للتشفير وحساب البصمات.
- Windows USB / `libusb-1.0.dll` للتواصل مع أجهزة USB في مساحة المستخدم.
