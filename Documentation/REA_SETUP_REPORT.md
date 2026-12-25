# REA_SETUP_REPORT — H-QCDMA (Stage 2)

**تاريخ الإعداد والتحقق:** 2026-12-25 (UTC)  
**إطار العمل:** REA — Reverse Engineer Anything (`rea-agents`)  
**المصدر الرسمي:** `https://github.com/morluto/rea` | `https://rea.tools/`  
**الإصدار المُحقّق:** `7.2.0`

---

## 1. ملخص التثبيت والإصلاح

- تم التحقق من وجود حزمة `rea-agents@7.2.0` الرسمية تحت:
  `/opt/nvm/versions/node/v22.23.5/lib/node_modules/rea-agents/`
- كانت الروابط التنفيذية مفقودة من `/opt/nvm/versions/node/v22.23.5/bin/`، فتم إنشاؤها بنجاح:
  - `/opt/nvm/current/bin/rea` -> `../lib/node_modules/rea-agents/scripts/rea.mjs`
  - `/opt/nvm/current/bin/rea-agents` -> `../lib/node_modules/rea-agents/scripts/rea.mjs`
- التحقق من الإصدار: `rea --version` أخرج `7.2.0`.

---

## 2. تكامل Antigravity وملف MCP

تدعم `rea-agents@7.2.0` عميل `antigravity` مباشرةً ضمن `SupportedClients.js`. تم تنفيذ:

```bash
rea setup --client antigravity --yes
```

النتائج المُحقّقة:
1. تم إنشاء ملف تكوين MCP في:
   `/home/antigravity/.gemini/config/mcp_config.json`
   ```json
   {
     "mcpServers": {
       "rea": {
         "command": "/opt/nvm/current/bin/node",
         "args": [
           "/opt/nvm/current/bin/rea",
           "mcp"
         ],
         "env": {
           "JAVA_HOME": "/usr/lib/jvm/java-21-openjdk-amd64"
         },
         "timeoutSeconds": 450
       }
     }
   }
   ```
2. تم تثبيت مهارة REA المرفقة في:
   `/home/antigravity/.gemini/config/skills/reverse-engineer-anything`

> [!NOTE]
> جلسة Antigravity البعيدة الحالية تحمّل خوادم MCP عند بدء المحادثة، لذا تبقى أدوات `context7` و`figma` هي المحمّلة داخل واجهة MCP لهذه الجلسة، بينما تم التحقق عملياً من تشغيل خادم REA MCP عبر `stdio JSON-RPC` بنجاح، ويمكن استخدام REA مباشرةً عبر CLI (`rea <command>`) أو جلسة MCP برمجية داخل هذه الجلسة حتى إعادة تشغيل العميل/بدء جلسة جديدة.

---

## 3. التحقق من بدء التشغيل واكتشاف الأدوات (MCP Handshake)

تم تشغيل اختبار اتصال حي عبر JSON-RPC (`initialize` + `notifications/initialized` + `tools/list`) وحُفظ الدليل في:
`ReverseEngineering/REA/mcp_handshake_verification.json`

| المعيار | النتيجة |
|---|---|
| `initialize_ok` | `true` |
| `serverInfo.name` | `rea` |
| `serverInfo.version` | `7.2.0` |
| `protocolVersion` | `2024-11-05` |
| عدد الأدوات المكتشفة (`tool_count`) | **288** أداة |
| أدوات ذات صلة بـ PE / Native / Ghidra | `binary_overview`, `batch_decompile`, `decompile_all`, `inspect_pe_load_config`, `inspect_pe_overlay`, `inspect_signature`, `inspect_binary_hardening`, `inspect_with_objdump`, وغيرها |

---

## 4. نتيجة فحص `rea doctor`

| الفحص | الحالة | التفاصيل |
|---|---|---|
| `node` | سليم (`ok: true`) | `22.23.5` |
| `host` | سليم (`ok: true`) | `ubuntu 24.04` |
| `ghidra` | غير مهيّأ (`missing_analysis_engine`) | `GHIDRA_INSTALL_DIR is not set`. يتطلب **JDK 25 (64-bit) أو أحدث** مع **Ghidra 12.x (>=12.2)** |
| `ida` | غير مهيّأ | اختياري |
| `jadx` | غير مهيّأ | اختياري (لتطبيقات Android) |
| `kuna` | غير مهيّأ | اختياري |
| `hopper` | غير مهيّأ | اختياري |

> [!IMPORTANT]
> اكتشاف مهم من `rea doctor`: إصدار **REA 7.2.0** يشترط صراحةً **64-bit JDK 25 أو أحدث** مع **Ghidra 12.2+** لتفعيل موفر Ghidra بالكامل. Java 21 المثبّتة حالياً غير كافية لهذا الإصدار من Ghidra/REA، وسيُعالج ذلك في المرحلة 3.

---

## 5. المهام المكتملة والمشكلات العالقة والخطوات التالية

### مكتمل (Stage 2)
- [x] التحقق من إصدار `rea-agents` (`7.2.0`) ومصدره الرسمي.
- [x] إصلاح الروابط الرمزية `rea` و`rea-agents` في `PATH`.
- [x] تنفيذ `rea setup --client antigravity --yes`.
- [x] التحقق من ملف `/home/antigravity/.gemini/config/mcp_config.json`.
- [x] التحقق من بدء خادم `rea mcp`، المصافحة (`initialize`)، واكتشاف 288 أداة (`tools/list`).
- [x] حفظ دليل التحقق في `ReverseEngineering/REA/mcp_handshake_verification.json`.

### مشكلات عالقة
- موفر Ghidra غير مثبّت وغير مضبوط بعد (`GHIDRA_INSTALL_DIR` غير معرّف، ويُشترط JDK 25+).
- لن تظهر أدوات REA كأدوات MCP مضمّنة في هذه المحادثة المفتوحة إلا بعد إعادة تشغيل/بدء جلسة جديدة، لكن CLI و`stdio` يعملان بالكامل.

### الخطوات التالية (Stage 3)
- التحقق من أحدث إصدار رسمي من Ghidra 12.x (>=12.2) من `https://github.com/NationalSecurityAgency/ghidra/releases`.
- تثبيت OpenJDK 25 (أو Temurin 25 رسمي) إن لزم، ثم تثبيت Ghidra والتحقق من `analyzeHeadless`.
- ربط `GHIDRA_INSTALL_DIR` (و`JAVA_HOME` لـ JDK 25) في `rea config` و`mcp_config.json`، والتحقق من نجاح `rea doctor`.
- إصدار `Documentation/GHIDRA_SETUP_REPORT.md` / تحديث تقارير المرحلة 3.
