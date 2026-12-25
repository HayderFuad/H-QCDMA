# TEST_REPORT — H-QCDMA v1.0.0 (Stage 9 & Stage 11)

**تاريخ التنفيذ:** 2026-12-25 (UTC)  
**بيئة الاختبار:** Ubuntu 24.04.5 LTS x86_64 — .NET SDK `8.0.134` / `10.0.115` — وضع **Release** (بعد ترقية `Avalonia` إلى `11.3.24`)

## 1. نتائج البناء
- `dotnet build H-QCDMA.sln -c Release`: **نجاح كامل — 0 أخطاء، 0 تحذيرات** (14 مشروعاً).
- `dotnet Source/UI/bin/Release/net8.0/H-QCDMA.dll --self-test`: **`HQCDMA_SELF_TEST_OK v1.0.0`**.
- `Build/Release/win-x64/H-QCDMA.exe`: **`PE32+ executable (GUI) x86-64, for MS Windows`** (`191K`)  
  `SHA-256`: `d5f6e3123a575ba1aa9880d8e1dac4a14fb55aabf1aeeba63e4c870799f95438`
- `Build/Release/win-x64/H-QCDMA.dll`:  
  `SHA-256`: `c0e30c525568089931f7f4603f2b7f2e020e01890e335ecef6a3fc9227dbda59`

## 2. نتائج مجموعات الاختبار الآلية (Release)

| المجموعة | المشروع | الإجمالي | الناجح | الفاشل | المتخطّى | المدة |
|---|---|---:|---:|---:|---:|---:|
| Unit Tests | `H-QCDMA.UnitTests` | 11 | **11** | 0 | 0 | 829 ms |
| Integration Tests | `H-QCDMA.IntegrationTests` | 2 | **2** | 0 | 0 | 584 ms |
| Security Tests | `H-QCDMA.SecurityTests` | 11 | **11** | 0 | 0 | 272 ms |
| Functional Tests | `H-QCDMA.FunctionalTests` | 2 | **2** | 0 | 0 | 653 ms |
| Performance Tests | `H-QCDMA.PerformanceTests` | 3 | **3** | 0 | 0 | 116 ms |
| **الإجمالي** | — | **29** | **29** | **0** | **0** | — |

## 3. الاختبارات غير المنفّذة / القيود الصريحة
- **تشغيل واجهة Windows الرسومية على Windows 10/11 نظيف:** غير منفّذ داخل Linux VM.
- **اختبار أجهزة Android/USB/COM فعلية:** غير متوفرة في هذا الخادم (تم التحقق عبر محاكي `FakeProcessRunner` ووضع `[TEST MODE]` الصريح).
- **تجميع وتجربة التثبيت/الإلغاء لـ `H-QCDMA-Setup.exe`:** يتطلب بيئة Windows (`ISCC.exe` / Inno Setup 6)؛ السكربت [H-QCDMA.iss](../Installer/H-QCDMA.iss) وخط CI [windows-release.yml](../.github/workflows/windows-release.yml) جاهزان.
- **إشعار VSTest طفيف:** تحذير بيئي فقط (`VSTEST_ARTIFACTS_DIRECTORY`) لا يؤثر على النتائج؛ لا يُدّعى أن البرنامج خالٍ من الأخطاء بنسبة 100%.
