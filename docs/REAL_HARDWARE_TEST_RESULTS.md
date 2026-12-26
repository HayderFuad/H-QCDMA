# REAL_HARDWARE_TEST_RESULTS — H-QCDMA (Phase 3)

This document strictly separates results into four categories as required:
1. **`REAL HARDWARE TEST`** — Executed against a physical phone, USB device, USB-to-Serial adapter, or modem.
2. **`HOST ENVIRONMENT TEST`** — Executed against real local OS tools/layers with **no** target device attached (e.g., `adb` CLI with 0 phones, missing COM port error path). **Does NOT prove device compatibility.**
3. **`MOCK / SIMULATED TEST`** — Executed with `ScriptedRunner` / `FakeProcessRunner` / synthetic `sysfs` / explicit `[TEST MODE]`.
4. **`NOT TESTED`** — Cannot be executed until physical hardware or a real Windows desktop is connected.

No result has been fabricated, and zero-device ADB / nonexistent COM tests are **never** classified as real hardware tests.

---

## 1. Test Inventory Matrix (Mapped to `docs/HARDWARE_TEST_PLAN.md`)

| Test ID | Hardware Model | OS | Driver Version | Connection Type | Expected Behavior | Actual Behavior | Category | Result | Evidence / Log Ref |
|---|---|---|---|---|---|---|---|---|---|
| `HW-01` | None attached | Ubuntu 24.04.5 VM | N/A | USB / ADB | Detect authorized handset as `Connected` | Not executed — 0 phones attached | `NOT TESTED` | **NOT TESTED** | `adb devices -l` empty |
| `HW-02` | None attached | Ubuntu 24.04.5 VM | N/A | USB / ADB | Detect unauthorized handset as `Unauthorized` | Not executed — 0 phones attached | `NOT TESTED` | **NOT TESTED** | No physical handset |
| `HW-03` | None attached | Ubuntu 24.04.5 VM | N/A | USB / ADB | Remove unplugged device & log `! DISCONNECTED` | Only verified via scripted runner (`DeviceManager_UpdatesStateImmediatelyWhenDeviceDisconnectsDuringGetProp`, `DeviceManager_TracksDisconnectionBetweenScans`) | `MOCK / SIMULATED TEST` | **PASS (Mock only)** | `Phase3DisconnectAndErrorTests.cs` |
| `HW-04` | None attached | Ubuntu 24.04.5 VM | N/A | USB / ADB | Read-only `getprop` returns 10 device properties | Only verified via `MockedAdb_ReadsExtendedPropertiesChecksStateAndReboots` | `MOCK / SIMULATED TEST` | **PASS (Mock only)** | `Phase2CommunicationIntegrationTests.cs` |
| `HW-05` | None attached | Ubuntu 24.04.5 VM | N/A | USB / ADB | Install non-production test APK via `adb install -r` | Not executed on real handset | `NOT TESTED` | **NOT TESTED** | No physical handset |
| `HW-06` | Local FS (no phone) | Ubuntu 24.04.5 VM | N/A | Local file validation | Reject invalid/empty/non-APK files cleanly | Returns `APK_EXTENSION` / `APK_EMPTY_FILE` / `APK_NOT_FOUND` | `HOST ENVIRONMENT TEST` | **PASS** | `SecurityBoundaryTests.cs` |
| `HW-07` | None attached | Ubuntu 24.04.5 VM | N/A | USB / ADB | Refuse reboot without checkbox; reboot with confirmation | Verified refusal + scripted runner confirmation only | `MOCK / SIMULATED TEST` | **PASS (Mock only)** | `ViewModelFunctionalTests.cs`, `Phase2CommunicationIntegrationTests.cs` |
| `HW-08` | None exposed (`/sys/bus/usb/devices` absent) | Ubuntu 24.04.5 VM / `windows-latest` CI | N/A | USB PnP / `sysfs` | Enumerate real USB `VID:PID` devices | Real VM has no `sysfs` USB tree; synthetic `sysfs` & Windows JSON parser tested | `MOCK / SIMULATED TEST` | **PASS (Mock only)** | `Phase2DiagnosticsTests.cs`, `Phase3DisconnectAndErrorTests.cs` |
| `HW-09` | None attached (`/dev/ttyS0` only, no adapter) | Ubuntu 24.04.5 VM | N/A | USB-to-Serial / COM | Open real port, read `CTS/DSR/CD`, close cleanly | Not executed — no USB-Serial adapter attached | `NOT TESTED` | **NOT TESTED** | `ls /dev/ttyUSB* /dev/ttyACM*` empty |
| `HW-10` | None attached | Ubuntu 24.04.5 VM | N/A | Serial Modem | Read-only `ATI`, `AT+CGMI`, `AT+CGMM`, `AT+CGMR` | Not executed — no modem attached | `NOT TESTED` | **NOT TESTED** | No physical modem |
| `HW-11` | Nonexistent `/dev/ttyUSB250` | Ubuntu 24.04.5 VM | N/A | OS Serial API | Clean error code without crash | Returns `SERIAL_NOT_FOUND` / `SERIAL_IO_ERROR` / `SERIAL_ACCESS_DENIED` | `HOST ENVIRONMENT TEST` | **PASS** | `Phase2CommunicationIntegrationTests.cs` |
| `HW-12` | No Windows desktop | Windows 10 / 11 | N/A | Display / DPI | Crisp UI at 100%, 125%, 150%, 200% | Not executed — see `docs/WINDOWS_GUI_VALIDATION.md` | `NOT TESTED` | **NOT TESTED** | No interactive Windows session |

---

## 2. Additional Host Environment Checks (Not Real Hardware)

| Check | Host Tool | Actual Result | Category |
|---|---|---|---|
| ADB binary execution | `/opt/android-sdk/platform-tools/adb` (`1.0.41` / `37.0.1-15733141`) | `adb version` and `adb devices -l` execute cleanly, 0 devices attached | `HOST ENVIRONMENT TEST` |
| Process timeout & cancel | `sleep 5` (Linux) / `ping` (Windows CI) | Returns `TimedOut=true` or canceled cleanly with `ExitCode=-1` and tree kill | `HOST ENVIRONMENT TEST` |
| Serial invalid timeout rejection | `SerialDiagnosticsService.ProbeAsync` | Returns `INVALID_TIMEOUT` for `0ms`, `-100ms`, `61000ms` | `HOST ENVIRONMENT TEST` |
| Active host NIC list | `NetworkInterface.GetAllNetworkInterfaces()` | Enumerates host adapters read-only | `HOST ENVIRONMENT TEST` |

---

## 3. Summary Counts

- **`REAL HARDWARE TEST`:** **0** executed (0 physical Android handsets, 0 USB-Serial adapters, 0 modems available).
- **`HOST ENVIRONMENT TEST`:** **5** executed & passing (local CLI, missing port, invalid input, timeout/cancel, NIC list).
- **`MOCK / SIMULATED TEST`:** All scripted/synthetic protocol, disconnect, and `[TEST MODE]` suites passing.
- **`NOT TESTED`:** `HW-01`, `HW-02`, `HW-05`, `HW-09`, `HW-10`, `HW-12` (awaiting real Windows bench with physical hardware).

---

## 4. Operator Execution Harness (When Hardware Is Connected)

On a Windows 10/11 bench with physical devices attached, run:
1. `H-QCDMA.exe` (keep Windows Defender enabled; verify **TEST MODE** is OFF in `Settings`).
2. Click `≡` in the right panel to populate ADB, COM, and USB PnP devices.
3. Run each `HW-01`–`HW-12` case in `docs/HARDWARE_TEST_PLAN.md`.
4. Click `Export Log` on the `Info` tab (or inspect `%LOCALAPPDATA%\H-QCDMA\hqcdma-YYYY-MM-DD.jsonl`) and record exact device model, OS build, driver version, and log excerpt in the table above.
5. Reclassify a row to `REAL HARDWARE TEST` **only** with attached log evidence.
