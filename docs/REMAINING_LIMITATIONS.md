# REMAINING_LIMITATIONS — H-QCDMA

1. **Reference Screenshot Version Gap:** The provided screenshot is **`QCDMA-Tool V2.3.2`**, not **`V2.9.6.6`**. Interior layouts for `3G / 4G`, `SAMSUNG`, `LG`, `ADB`, `Settings`, `Info`, and V2.9.6.6-only screens (`Motorola`, `Unisoc`, `WebView2`, `Scintilla`) have no reference screenshots and therefore follow the same verified dark-charcoal/emerald design system rather than claiming pixel-copy of unseen screens.
2. **Restricted / Undocumented Protocols:** Qualcomm NV/SPC/PWD/QCN, `Ers Policyman`, carrier unlocks (`Unlock CDMA`, `China Telecomm`, `Write 3G`, `Enable 4G LTE`), Samsung KG/CSC, LG LAF, and MagiskHide modules are **intentionally not implemented** and never faked. They appear in the classic UI muted with explicit `[UNAVAILABLE]` notices.
3. **Physical Hardware Untested:** No real Android devices, Samsung/LG handsets, or physical COM/modem hardware were connected in the VM or CI.
4. **Windows Visual GUI Inspection:** Rendered screenshots were captured on Linux `Xvfb` (Avalonia 11.3.24 renders identically via Skia, though minor font fallback differences exist vs Windows `Consolas`/`Segoe UI`).
5. **Code Signing:** `H-QCDMA.exe` and `H-QCDMA-Setup.exe` are unsigned (no commercial Authenticode certificate); Windows SmartScreen may show an unknown publisher prompt.
6. **Multi-DPI & Resize Testing:** Window enforces `MinWidth="960" MinHeight="680"` with `PerMonitorV2`, but manual testing across 125%/150%/200% Windows scaling monitors remains pending.
