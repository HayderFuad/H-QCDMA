# HARDWARE_COMPATIBILITY — H-QCDMA

| Interface / Workflow | Protocol Used | Verification Status | Real Hardware Tested? | Notes |
|---|---|---|---|---|
| **Android Debug Bridge (ADB)** | `adb devices -l`, `shell getprop`, `install -r`, `reboot` | Verified via unit + mocked `FakeProcessRunner` integration tests | **No (no physical handset attached to CI/VM)** | Works on any Windows 10/11 or Linux host with authorized USB debugging + `adb.exe`. |
| **Serial / COM Ports** | `System.IO.Ports.SerialPort` (`GetPortNames`, open/signals/optional read-only `ATI`/close) | Code built & error paths guarded (`UnauthorizedAccess`, `FileNotFound`, `IOException`, `PlatformNotSupported`) | **No (no physical USB-Serial/modem attached)** | Do NOT claim specific phone/modem compatibility until tested on actual hardware. |
| **Host Network Interfaces** | `System.Net.NetworkInformation` | **Verified live** (`lo`, `enp0s3` shown in `hqcdma_3g4g.png`) | Yes (host NICs) | Read-only enumeration. |
| **Explicit Test Mode** | `ExplicitTestModeTransport` | Verified via integration/functional tests | N/A (simulated) | Always labeled `[TEST MODE]` with amber banner. |
| **Qualcomm DIAG / Sahara / Firehose / QCN / NV** | Undocumented / proprietary | **Not implemented** | No | Requires documented OEM specification; never fabricated. |
| **Samsung Odin / KG / LG LAF / Unisoc** | Undocumented / restricted | **Not implemented / Excluded** | No | Outside scope and security policy. |
