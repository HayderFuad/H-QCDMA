# RELEASE_READINESS — H-QCDMA (Pre-v1.1.0 Gate)

**Decision:** **READY FOR BETA / PRE-RELEASE TESTING — NOT YET CLAIMED AS FULL V2.9.6.6 PARITY**  
**Release Published?** **No** (per Phase 8 instruction — no `v1.1.0` tag or GitHub Release has been published yet).  
**Previous Published Release:** [`v1.0.0`](https://github.com/HayderFuad/H-QCDMA/releases/tag/v1.0.0)

---

## 1. Readiness Gate Checklist

| Gate | Status | Evidence |
|---|---|---|
| Classic UI preserved (no redesign) | **PASS** | `MainWindow.axaml` untouched structurally; all 7 classic tabs verified in `docs/screenshots/` |
| Release build (Linux x64, .NET 8) | **PASS** | `0 Warning(s), 0 Error(s)` across 14 projects |
| Automated tests (preserved 31 + 25 new) | **PASS** | **`56 / 56`** passed (`Unit=27`, `Integration=6`, `Functional=9`, `Security=11`, `Performance=3`) |
| NuGet vulnerability audit | **PASS** | `0` vulnerable packages (direct or transitive) |
| Windows x64 CI build, installer & clean install/uninstall | **PASS (CI pending latest push confirmation)** | `.github/workflows/windows-release.yml` verified green on `d46331f` (`Run #52004881172`); re-runs automatically on this commit |
| Security policy compliance | **PASS** | `asInvoker`, zero Defender exclusions, zero VMProtect/licensing bypass, zero IMEI/SPC/KG/carrier unlock routines, `ArgumentList` only, atomic SHA-256 writes |
| Real hardware validation (`HW-01`–`HW-12`) | **PENDING** | No physical Android handsets or USB-Serial/CDMA modems attached to VM or CI |
| Windows 10/11 interactive GUI & multi-DPI check | **PENDING** | CI validates headless silent install/CLI `--self-test`/uninstall only |
| Authenticode code signing | **PENDING** | Unsigned binaries; SmartScreen unknown-publisher prompt expected |
| `V2.9.6.6` full UI & feature parity | **NOT ACHIEVED** | No `V2.9.6.6` screenshots available; proprietary/restricted routines intentionally excluded |

---

## 2. Known Limitations & Remaining Implementation Gaps
1. **No physical device test evidence** for ADB handset detection, APK install, reboot, Windows PnP USB scan, or serial modem AT responses (`docs/HARDWARE_TEST_PLAN.md`).
2. **No `V2.9.6.6` screenshots** — only `V2.3.2` `CDMA` tab visual reference exists.
3. **Intentionally excluded / unavailable features:** Qualcomm NV/SPC/PWD/QCN, `Ers Policyman`, carrier unlocks, Samsung KG/CSC, LG LAF, MagiskHide, `n1.exe` licensing, `CompanionService.exe` Defender exclusion.
4. **Pending UI wiring for `.hqproj`:** `ProjectFileFormat` is implemented and unit-tested, but open/save dialog buttons are not yet wired into the classic UI.
5. **No commercial Authenticode certificate** for `H-QCDMA.exe` / `H-QCDMA-Setup.exe`.

---

## 3. Recommended Conditions Before Publishing `v1.1.0`
1. Confirm the `windows-latest` CI run for this Phase 2 commit finishes green (`56 / 56` tests + installer smoke test).
2. Execute `docs/HARDWARE_TEST_PLAN.md` (`HW-01` through `HW-12`) on a physical Windows 10/11 PC with at least one real Android handset and one USB-Serial adapter.
3. Optionally obtain an Authenticode code-signing certificate to eliminate SmartScreen warnings.
4. Once reviewed and approved by **Hayder Fuad**, tag and publish **`v1.1.0`** (marked as a **pre-release / diagnostic utility release**, not claiming parity with restricted V2.9.6.6 features).
