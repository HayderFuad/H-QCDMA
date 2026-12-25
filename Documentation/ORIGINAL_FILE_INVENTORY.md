# ORIGINAL_FILE_INVENTORY — H-QCDMA (Stage 4)

**المثبّت الأصلي:** `QCDMA-Tool-Pro_V2.9.6.6_x64_Setup.exe`  
**الحجم:** `106,032,875` بايت (`101.1 MiB`)  
**SHA-256:** `aea8f54df543f25143b9595818c1bfc50721172f7266884189299a68a402b22b`  
**MD5:** `2045e05ab80a4662a06e31611396b6f7`  
**صيغة المثبّت:** PE32 (x86 GUI, 11 قسماً) — **Inno Setup 7.0.0.3** (`LZMA2 solid`, `64 MiB dict`, مرشح `inno_exe_decoder_5200`)  
**التوقيع الرقمي للمثبّت:** غير موقّع (`osslsigncode: No signature found`, `authenticode_present: disabled`)  
**نتيجة الاستخراج الآمن (دون تنفيذ):** **59 / 59 ملفاً — مطابقة SHA-256 كاملة (100%)**

> [!NOTE]
> تسميات الأدوار بين القوسين `[7..15]`, `[23..29]` (صور الواجهة) و`[32..47]` (ملفات ELF32 بـ 3 رؤوس مقاطع، متوافقة مع بنية Qualcomm MBN/Firehose) هي استدلالات موثقة من جدول `hdr0`؛ بقية العناصر الأساسية مطابقة بالبصمة `SHA-256` مباشرةً.

| # | الملف المستخرج | الحجم (بايت) | النوع | SHA-256 | الدور المُحقّق / المرجّح | التوقيع |
|---:|---|---:|---|---|---|---|
| 00 | `entry_00.bin` | 9,903,104 | PE32+ executable (console) x86-64 | `a1dbc0939b3afab947d90d78d651e92835d3d9fc4fa0cc36830bb13ce8261f71` | {tmp}\n1.exe (VMProtect admission/verification helper) | Unsigned |
| 01 | `entry_01.bin` | 67,646 | MS Windows icon resource - 1 icon | `123e71d2437c5f344ac7f39b82925eb4cfbb4e8c9d4d5031a12354c59962b3cd` | {app}\QPro.ico | — |
| 02 | `entry_02.bin` | 58,051,072 | PE32+ executable (GUI) x86-64 | `4c506a5b0071d4dacd4045fe9aa5766b4809d773bdc1db74c4c5028a0445e47f` | {app}\QCDMA-Pro.exe (Main app, VMProtect .ELF* sections) | Unsigned |
| 03 | `entry_03.bin` | 7,715,328 | PE32+ executable (GUI) x86-64 | `452eda8435149e7c3226ac4e3b14e31a630c6206ab28a18f36b6cf652a05291a` | {app}\CompanionService.exe (VMProtect; Defender exclusion target) | Unsigned |
| 04 | `entry_04.bin` | 468,992 | PE32+ executable (console) x86-64 | `344f076bb1211cb02eca9e5ed2c0ce59bcf74ccbc749ec611538fa14ecb9aad2` | {app}\7z.exe (7-Zip 19.00 x64) | Unsigned |
| 05 | `entry_05.bin` | 284,160 | PE32 executable (DLL) (GUI) Intel 80 | `a3fc74468477ba54517157efa5021eaa6ff72f8f5c31e53d89f07d59071c0ae7` | {app}\7za.dll (7-Zip 23.01 x86) | Unsigned |
| 06 | `entry_06.bin` | 161,792 | PE32 executable (DLL) (GUI) Intel 80 | `d88fe8b26519d30dbc1c754f5efa387b1f6f4f8035b197932c1442de77de0537` | {app}\7zxa.dll (7-Zip 23.01 x86) | Unsigned |
| 07 | `entry_07.bin` | 74,975 | JPEG image data | `a26f80ffdf32b5d6e5d09b5e8f48051965b1094c60d339cde8ca034c565d3bcb` | {app}\image\* (UI image asset) | — |
| 08 | `entry_08.bin` | 31,374 | JPEG image data | `f84bfdc6f38a8750fd7a36063347386cd6412788b7b71cf4718750c5bd13fe6a` | {app}\image\* (UI image asset) | — |
| 09 | `entry_09.bin` | 69,015 | PNG image data | `d0f99e998602a9ff0bf9b677b76631869446507ea098fc3fced7dacb9705161b` | {app}\image\* (UI image asset) | — |
| 10 | `entry_10.bin` | 107,928 | PNG image data | `3a83ff7ff05c6488120fd90f8f3e7ae90236f59815aa16a171ebceef8c98a63a` | {app}\image\* (UI image asset) | — |
| 11 | `entry_11.bin` | 73,797 | PNG image data | `c30420c4cb6c9b50201ff97945f138b1840bb138a6ad497b73e8c3c6a8ddec8f` | {app}\image\* (UI image asset) | — |
| 12 | `entry_12.bin` | 86,934 | PNG image data | `21aab05d89dc15fdb9b61ddca0e796b74da351957cd5b963cb9dcfd5359a0476` | {app}\image\* (UI image asset) | — |
| 13 | `entry_13.bin` | 30,469 | JPEG image data | `de8f93ba472d8708a456a1da833ad0a028789d2c6c73420e17f1659ab092e5c3` | {app}\image\* (UI image asset) | — |
| 14 | `entry_14.bin` | 109,379 | JPEG image data | `5af7881ee69a2cda9cdcfb3be9c6425715cce55a29666e25ead70a345bb1a463` | {app}\image\* (UI image asset) | — |
| 15 | `entry_15.bin` | 12,032 | PNG image data | `357f406a95b44c3109e0eb810bbfe4b8edbabacc15f5e1e34fbcb7cc98ff902e` | {app}\image\* (UI image asset) | — |
| 16 | `entry_16.bin` | 97,966 | Zip archive data | `d6505b804a09410fdcacb2a79b81c4769beec5938daf885d430501ebea64c9d5` | {app}\Tools\Modules\MagiskHide+Props+Config (ZIP) | — |
| 17 | `entry_17.bin` | 14,329 | Zip archive data | `6d9c42e4c6e102b85b442849e482bc28f46e9bf2e46a647c8232a86f0cb27646` | {app}\Tools\Modules\MTK-VoLTE-Module (ZIP) | — |
| 18 | `entry_18.bin` | 115,621 | Zip archive data | `f13cb01397eaecd1500c49f032491a8c25f57e1897665af35a90b7f5fe3d7f61` | {app}\Tools\Modules\OnePlus-MBN-Patch (ZIP) | — |
| 19 | `entry_19.bin` | 1,825 | Zip archive data | `21aa8c7c4af93027195401e31223559e3fdbd627b1d3b90bc98a4b22ae553837` | {app}\Tools\Modules\QCDMA-VoLTE-Enabler (ZIP) | — |
| 20 | `entry_20.bin` | 7,927 | Zip archive data | `d9b2605f0dffa7a0d85daecb637be1762f3afe8fc2aaa52c61051e06cd462930` | {app}\Tools\Modules\QCOM-VoTEL (ZIP) | — |
| 21 | `entry_21.bin` | 2,107 | Zip archive data | `d51d270a8195ccce5c0fe96ad0192c81423b6c7c230ec13598f5cf9474042db4` | {app}\Tools\Modules\VoLTE-5G-Enabler (ZIP) | — |
| 22 | `entry_22.bin` | 19,564 | Zip archive data | `d95d4597dee2db31aec077b028e3c74fa736be038db1cd6e05759de61c6247a9` | {app}\Tools\Modules\Volte-Wifi-Calling-Enabler (ZIP) | — |
| 23 | `entry_23.bin` | 45,478 | PNG image data | `b7fa08109d0b122aac11b52a4207e74de90da263598854d70c48147b48a799d9` | {app}\image\* (UI image asset) | — |
| 24 | `entry_24.bin` | 31,965 | JPEG image data | `d29a7078e6e4e00eed271d3b79d14b0ee930a0d9451212b269c4481d63e90427` | {app}\image\* (UI image asset) | — |
| 25 | `entry_25.bin` | 4,452 | PNG image data | `cd24e0a90e5e15abdd38834675078745b1ad4fda9b8145441a6ccc95f929333b` | {app}\image\* (UI image asset) | — |
| 26 | `entry_26.bin` | 108,653 | PNG image data | `83a6f974fc982f64994fc050f1ac7dee74c804174a70caaa48213cc08fa68d04` | {app}\image\* (UI image asset) | — |
| 27 | `entry_27.bin` | 4,231 | PNG image data | `7096c5fd7b3c16e439b56c622cad6507c25475d9194f89336c23a12043204f79` | {app}\image\* (UI image asset) | — |
| 28 | `entry_28.bin` | 3,945 | PNG image data | `dbd6d8b0ecd2cd034f06d8717ec61cff39c7ccad6bb0b5690e1a5e9556dad6f3` | {app}\image\* (UI image asset) | — |
| 29 | `entry_29.bin` | 22,299 | PNG image data | `ed3be78715fe85342d7c834c1fc61a29c8813a6c06edb686658b5c387238ce68` | {app}\image\* (UI image asset) | — |
| 30 | `entry_30.bin` | 7,157 | data | `3a4b09bc519aa757c37f412f786bab500e234e830c1a9249d264d1f73634eb9b` | {app}\Moto\Models.qfile (QSPKG001 encrypted) | — |
| 31 | `entry_31.bin` | 23,509,805 | data | `1288c77befc121585a0086ef2b9662d290557cad34f718489cd79dcf8938ea7b` | {app}\Tools\Binary (packed/encrypted 23.5 MB) | — |
| 32 | `entry_32.bin` | 72,292 | ELF 32-bit LSB executable | `02abc9b8c5e53728864e4121c7c9fa0536e634a995f08525497c4fc62261f7e8` | ELF32 (e_machine=0, phnum=3; Qualcomm MBN candidate) | — |
| 33 | `entry_33.bin` | 78,724 | ELF 32-bit LSB executable | `0040e641e43b595893ca47aa88905c4b0a12f04f944654ad0db805515a5fe385` | ELF32 (e_machine=0, phnum=3; Qualcomm MBN candidate) | — |
| 34 | `entry_34.bin` | 77,436 | ELF 32-bit LSB executable | `c2a29ed1352db655a0c7c60e2497cbde43f44438b9b25d21b59c1e32ad268b58` | ELF32 (e_machine=0, phnum=3; Qualcomm MBN candidate) | — |
| 35 | `entry_35.bin` | 83,080 | ELF 32-bit LSB executable | `6c6d9f95be85af58d8ad78e2857fd8f62c71e91aa115c218ae7309a1778699e2` | ELF32 (e_machine=0, phnum=3; Qualcomm MBN candidate) | — |
| 36 | `entry_36.bin` | 40,896 | ELF 32-bit LSB executable | `68dd48681e164dbd6321821fecc05df759d1a73b61df06704fb4b70ce98f4754` | ELF32 (e_machine=0, phnum=3; Qualcomm MBN candidate) | — |
| 37 | `entry_37.bin` | 55,204 | ELF 32-bit LSB executable | `783b04a2e54e5e5edeb5a2c3add606ac1bdc5e3aec0f0e961091193b9c17bc0d` | ELF32 (e_machine=0, phnum=3; Qualcomm MBN candidate) | — |
| 38 | `entry_38.bin` | 47,172 | ELF 32-bit LSB executable | `e4c8b024ddbaf7cbc63e805f75940e175b39e2ddb7618d4bca6b013bb5c0a449` | ELF32 (e_machine=0, phnum=3; Qualcomm MBN candidate) | — |
| 39 | `entry_39.bin` | 89,392 | ELF 32-bit LSB executable | `3479f1ada32b5c81a1a8970da466e3dfba96d01ab2c2f930f93f922322df9a30` | ELF32 (e_machine=0, phnum=3; Qualcomm MBN candidate) | — |
| 40 | `entry_40.bin` | 64,844 | ELF 32-bit LSB executable | `6bc6880c13973de74d3f01ddad6ad6f48d1a0278fb793ada5b10e75ba1e53b14` | ELF32 (e_machine=0, phnum=3; Qualcomm MBN candidate) | — |
| 41 | `entry_41.bin` | 64,476 | ELF 32-bit LSB executable | `640e01c6196d0fade10969a1a57f5e68c4d6bf1fa659352b3c5304c39ba0720e` | ELF32 (e_machine=0, phnum=3; Qualcomm MBN candidate) | — |
| 42 | `entry_42.bin` | 60,820 | ELF 32-bit LSB executable | `d56bbc37cff14b0b76ea2870c2ca10042ae0a2afb20e2cf72d5090c47f5accaf` | ELF32 (e_machine=0, phnum=3; Qualcomm MBN candidate) | — |
| 43 | `entry_43.bin` | 64,476 | ELF 32-bit LSB executable | `640e01c6196d0fade10969a1a57f5e68c4d6bf1fa659352b3c5304c39ba0720e` | ELF32 (e_machine=0, phnum=3; Qualcomm MBN candidate) | — |
| 44 | `entry_44.bin` | 83,340 | ELF 32-bit LSB executable | `34ff37e2fab125016e86eb0318dee6f19c045958b22d4c2bdbe60ef3119e0f81` | ELF32 (e_machine=0, phnum=3; Qualcomm MBN candidate) | — |
| 45 | `entry_45.bin` | 44,028 | ELF 32-bit LSB executable | `a2a1cdf83d009e314291fce2e45469972b903f64c0ccb38ce052a93c3a980a4f` | ELF32 (e_machine=0, phnum=3; Qualcomm MBN candidate) | — |
| 46 | `entry_46.bin` | 67,312 | ELF 32-bit LSB executable | `0325bad0cac22f043c01efc2c2552504bae2c500437cffd2007e537347148c61` | ELF32 (e_machine=0, phnum=3; Qualcomm MBN candidate) | — |
| 47 | `entry_47.bin` | 59,992 | ELF 32-bit LSB executable | `8ed744d7c6a9fe324e5627a414c18664423b5d012cc1b80802563f28972fb35e` | ELF32 (e_machine=0, phnum=3; Qualcomm MBN candidate) | — |
| 48 | `entry_48.bin` | 156 | XML 1.0 document | `5d2fe05d5cc501650c96bcd4f3d17559ab7ddfdea117ef502a7e203ab91db051` | {app}\QTheme.xml (XML theme config) | — |
| 49 | `entry_49.bin` | 147,089 | data | `78842256bafd0ff52cf26670d0756a9ea749c7e0c5b2945748f835a453fa046f` | {app}\QThemes (QSPKG001 encrypted) | — |
| 50 | `entry_50.bin` | 699,443 | data | `f56972e437e7a7d5564cd2b003a9e9d387b9a470572c7215df4ee8093b5f2b00` | {app}\QIcons (QSPKG001 encrypted) | — |
| 51 | `entry_51.bin` | 330,752 | PE32+ executable (console) x86-64 | `68fcc9577909ed134bbddf8dbc190dd6693d925136acdef83e22ddf381db6340` | {app}\Tools\QInstaller.exe (APK ADB installer helper, unprotected) | Unsigned |
| 52 | `entry_52.bin` | 223,744 | PE32+ executable (console) x86-64 | `0ace018bdcc473c03d56a720f082450b53178abea5a337ce0cb5c2a85db41a6e` | {app}\Tools\QMaintenance.exe (QDownloads maintenance helper, unprotected) | Unsigned |
| 53 | `entry_53.bin` | 1,679,360 | PE32+ executable (DLL) (GUI) x86-64 | `34ad9bb80fe8bf28171e671228eb5b64a55caa388c31cb8c0df77c0136735891` | {app}\7z.dll (7-Zip 19.00 x64) | Unsigned |
| 54 | `entry_54.bin` | 173,056 | PE32+ executable (DLL) (GUI) x86-64 | `5330e14de27398b15babd1e4f2d6f7fcff297d921afa2bef0cbf5fe3227706b3` | {app}\libusb-1.0.dll (libusb 1.0.26 x64) | Unsigned |
| 55 | `entry_55.bin` | 165,968 | PE32+ executable (DLL) (console) x86 | `462b36fd1be6ca9f7563466a89e57c41ef4a4def3e0a84fa885d203aea4a3aaf` | {app}\WebView2Loader.dll (Microsoft signed 1.0.2903.40 x64) | Microsoft Signed |
| 56 | `entry_56.bin` | 129,312 | MS Windows icon resource - 7 icons | `3e19536ed1448c80c6ab7fa835c6a7c7ba44108619c79b3aa099a832c47ed8c3` | {app}\Tools\QInstaller.ico | — |
| 57 | `entry_57.bin` | 7,799,296 | PE32+ executable (DLL) (GUI) x86-64 | `ac6b99a9a8499574586de15d273a9bf59e0426a5b7a44de1bbda2e0f9f3c0c03` | {app}\DataRuntime.dll (VMProtect) | Unsigned |
| 58 | `entry_58.bin` | 1,338,880 | PE32+ executable (DLL) (GUI) x86-64 | `1563fc1966e779f0fcb71753f15e73ec770e169a0ad6e3c5af736764d9bd5858` | {app}\EditorRuntime.dll (Scintilla 3.7.2 x64) | Unsigned |

## ملخص إحصائي
- إجمالي الملفات المستخرجة: **59**
- ملفات PE التنفيذية والمكتبات: **13** (12 غير موقّعة + 1 موقّعة من Microsoft: `WebView2Loader.dll`)
- ملفات محمية بـ VMProtect: **4** (`n1.exe`, `QCDMA-Pro.exe` بأقسام `.ELF*`, `CompanionService.exe`, `DataRuntime.dll`)
- ملفات ZIP (وحدات Magisk/VoLTE): **7**
- ملفات ELF32 (`e_machine=0, phnum=3`): **16** (توجد نسختان متطابقتان: `entry_41.bin` و`entry_43.bin` ببصمة `640e01c6196d...`)
- حزم مشفرة/ثنائية `QSPKG001` / بيانات: **4** (`entry_30`, `entry_31`, `entry_49`, `entry_50`)
- ملفات XML: **1** (`QTheme.xml`)
- صور/أيقونات (PNG/JPEG/ICO): **18**
