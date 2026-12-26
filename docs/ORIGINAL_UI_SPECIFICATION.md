# ORIGINAL_UI_SPECIFICATION — H-QCDMA

## 1. Reference Sources & Version Honesty

| Source | Version | Scope & Verification Status |
|---|---|---|
| User-supplied screenshot (`/home/antigravity/upload/.../image.png`, `1115 × 772` RGBA) | **`QCDMA-Tool V2.3.2`** (`Alseery-Soft`, `6/6/2022 17:50`) | **Verified visually** — main window, `CDMA` tab active, right COM port selector & rich colored log console, bottom status bar. |
| Static analysis of `QCDMA-Tool-Pro_V2.9.6.6_x64_Setup.exe` (`QTheme.xml`, `hdr0`, `EV-07`–`EV-18`) | **`V2.9.6.6`** (`Basem Almansory` / `Dev-Time`) | **Static metadata only** — confirms tabbed UI (`TabFontSize=8.75`, `ComboItemFontSize=6.75`), `PerMonitorV2` DPI, `WebView2Loader.dll`, `Scintilla.DLL`, `libusb-1.0.dll`, `QInstaller.exe`, `QMaintenance.exe`. Main GUI binary is VMProtect-wrapped; **no V2.9.6.6 screenshots are available**. |

> **Honesty Rule:** Every pixel coordinate, color hex, and control label in Sections 2–5 is measured directly from the supplied **`QCDMA-Tool V2.3.2`** screenshot. Tabs whose contents are not shown in the screenshot (`3G / 4G`, `SAMSUNG`, `LG`, `ADB`, `Settings`, `Info`) and V2.9.6.6-only screens (e.g., Motorola/Unisoc/WebView2 panels) are **explicitly marked as unverified visually** and must not be claimed as exact pixel copies of unseen screens.

---

## 2. Window Dimensions & Proportions (Measured from `1115 × 772`)

- **Default Window Size:** `1115 × 772` px (resizable, `MinWidth=960`, `MinHeight=680`, centered).
- **Chrome Style:** Classic flat dark utility window with custom header bar + minimize/close icons (`ExtendClientArea` / compact dark header).

| Region | X Range | Y Range | Size (px) | Share |
|---|---|---|---:|---:|
| Top Title Bar | `0–1115` | `0–60` | `1115 × 60` | Top bar |
| Horizontal Tab Strip (left column only) | `18–568` | `60–104` | `550 × 44` | Left column |
| Left Tab Content Panel | `18–568` | `104–738` | `550 × 634` | ~`49.3%` width |
| Vertical Divider / Gap | `568–585` | `60–738` | `17 × 678` | Center gap |
| Right COM Port Selector Row | `585–1100` | `60–104` | `515 × 44` | Right column top |
| Right Colored Console Log Panel | `585–1100` | `104–738` | `515 × 634` | ~`46.2%` width |
| Bottom Status Bar | `0–1115` | `739–772` | `1115 × 33` | Full width |

### Left Panel Internal Vertical Layout (`CDMA` Tab)
| Group / Control | Y Range | Height (px) |
|---|---|---:|
| `Tools` outer GroupBox (contains 2×2 sub-boxes) | `118–333` | `215` |
| — Top-left: `PWD/16 Digit` | `132–224` | `92` |
| — Top-right: `Network Mode` | `132–224` | `92` |
| — Bottom-left: `SPC` | `238–326` | `88` |
| — Bottom-right: `Modem Config` | `238–326` | `88` |
| `Services` GroupBox | `346–545` | `199` |
| `Data` GroupBox | `557–637` | `80` |
| Large bottom `START` button | `646–731` | `85` |

---

## 3. Color Palette (Median RGB Extracted from Screenshot)

| Token | Hex | Role |
|---|---|---|
| `HeaderBg` | `#2E2F31` | Top title bar, tab strip inactive background, bottom status bar |
| `PanelBg` | `#404549` | Main left workspace & GroupBox interior background |
| `ConsoleBg` | `#282F37` | Right monospace rich log console background |
| `InputBg` | `#313233` | TextBox and ComboBox dark recessed interior |
| `TabInactiveBg` | `#2F2F31` | Unselected horizontal tab fill |
| `AccentGreen` | `#23A96E` | Active tab fill, primary buttons (`PWD`, `Read`, `Write`, `Send`, `Reset`, `Backup`, `Restore`, `Write 3G Settings`, `Enable 4G LTE`, `Switch`, `START`), `ON` toggle track |
| `AccentGreenHover` | `#29BE7C` | Button hover state |
| `AccentGreenBorder` | `#36BA80` | Green control subtle border |
| `BorderLight` | `#AAAFB1` | Classic GroupBox hairline border & divider frame |
| `BadgeRed` | `#E50C0B` | Title bar highlight label (`4G LTE` / mode badge) |
| `CloseRed` | `#D8322E` | Title bar close `[×]` button fill |
| `LogYellow` | `#E6E244` | `> PORT : ...` highlight |
| `LogGreen` | `#4BE07C` | `...OK` status and banner |
| `LogPink` | `#E098A4` | `>> Section ...` step headers |
| `LogCyan` | `#56D4E8` | Key/value parameter lines |
| `LogMuted` | `#9CA3AF` | Footer & subtle metadata |
| `TextPrimary` | `#F3F4F6` | Main light foreground text |

---

## 4. Exact Control Inventory (`CDMA` Tab — Verified from Screenshot)

### Title Bar
- Left: App icon + Title (**replaced:** `H-QCDMA v1.0.0`, originally `QCDMA-Tool V2.3.2`)
- Center: Custom brand emblem (**replaced:** H-QCDMA geometric icon + `Hayder Fuad`, originally `Alseery-Soft` logo) + red status text badge (`DIAG SUITE` / `4G LTE`)
- Right: Minimize (`—`) button and red Close (`×`) button

### Horizontal Top Tabs (Left Column, Exact Order)
1. `CDMA` *(active emerald green `#23A96E`)*
2. `3G / 4G` *(contents not in screenshot)*
3. `SAMSUNG` *(contents not in screenshot)*
4. `LG` *(contents not in screenshot)*
5. `ADB` *(contents not in screenshot — backed by real ADB findings from V2.9.6.6 `QInstaller.exe`)*
6. `Settings` *(contents not in screenshot — backed by `ConfigurationManager`)*
7. `Info` *(contents not in screenshot — app metadata & system diagnostics)*

### `CDMA` Tab Sub-Controls
1. **`Tools` GroupBox**
   - **`PWD/16 Digit`:** password text box (`FFFFFFFFFFFFFFFF` sample), preset dropdown (`Default` w/ `≡` button), green `PWD` button. *(Undocumented Qualcomm NV password write — marked unavailable/restricted in H-QCDMA.)*
   - **`Network Mode`:** combo dropdown (mode list w/ `≡`), green `Read` button, green `Write` button. *(Undocumented NV write — marked unavailable/restricted.)*
   - **`SPC`:** green `Send` button, 6-digit box (`000000`), green `Reset` button, green `Read` button, target dropdown (`NV` w/ `≡`). *(Security/SPC unlock — **restricted & excluded by policy**.)*
   - **`Modem Config`:** green `Backup` button, green `Restore` button, checkboxes: `Include IMEI`, `SPC + INFO`, `Set Offline`. *(Proprietary QCN/NV read/write & IMEI handling — **restricted/unavailable without OEM protocol**.)*
2. **`Services` GroupBox**
   - Radio buttons (left column): `Unlock CDMA (LG)`, `Unlock CDMA (New LG)`, `Unlock China Telecomm`, `Unlock CDMA Mode (All)` *(all carrier/security unlock routines — **restricted & excluded**)*
   - Middle column: `Fix Baseband`, `Fix Replace SIM`, checkbox `[x] Ers Policyman` *(undocumented/destructive policy deletion — **restricted & excluded**)*
   - Right column toggle switches (`ON`/`OFF` green pill): `<- CDMA_LTE`, `<- 3G Data`, `<- Auto Reboot` *(bound strictly to explicit warning/read-only state; never fake success)*
3. **`Data` GroupBox**
   - `Write 3G Settings` button *(undocumented carrier config)*
   - `Enable 4G LTE` button *(undocumented carrier config)*
   - Combo dropdown (`Reset` w/ `≡`) + `Switch` button *(typo `Swith` in original fixed to `Switch` — undocumented mode switch)*
4. **Bottom Primary Action Button**
   - Full-width large emerald button: **`START`** (85 px tall) — in H-QCDMA, executes **only verified safe actions** on the active tab (e.g., on `CDMA`: real Serial Port probe/info read when connected or explicit status message if an unavailable restricted service is selected; on `ADB`: real ADB device scan/info/install; on `3G / 4G`: safe read-only diagnostics).

### Right Column (Persistent Across All Tabs)
- **Top Port Selector Bar:** ComboBox displaying live detected COM / Serial / ADB endpoints (e.g., `No serial/ADB device detected` or real port name + hamburger refresh `≡` button triggering live scan).
- **Rich Monospace Log Console:** Dark `#282F37` scrollable color-coded output log matching the original `> PORT : ...`, `>> ...`, `...OK`, `# Elapsed Time` structure — displaying **only genuine real events** (never simulated OK messages for unimplemented hardware operations!).

### Bottom Status Bar
- Left: thin green vertical accent bar + live status text (e.g., `Ready` / `ADB: ...` / `Serial: ...` / `[TEST MODE]`)
- Right: live local timestamp (`dd/MM/yyyy HH:mm`)

---

## 5. Missing Screenshots / Unverified Screens
- `3G / 4G` tab interior layout (V2.3.2 & V2.9.6.6)
- `SAMSUNG` tab interior layout (V2.3.2 & V2.9.6.6)
- `LG` tab interior layout (V2.3.2 & V2.9.6.6)
- `ADB` tab interior layout (V2.3.2 & V2.9.6.6)
- `Settings` & `Info` tabs interior layout
- Any `V2.9.6.6`-exclusive screens (`Motorola`, `Unisoc`, `WebView2`, `Scintilla` editor dialogs, `QInstaller` dialog)

These tabs follow the **exact same dark-charcoal (`#404549`) + emerald (`#23A96E`) + thin-gray-border (`#AAAFB1`) GroupBox design language** of the verified `CDMA` tab so the entire window feels unified and faithful, while explicitly disclosing in `docs/UI_COMPARISON_REPORT.md` that their original layouts were not provided as screenshots.
