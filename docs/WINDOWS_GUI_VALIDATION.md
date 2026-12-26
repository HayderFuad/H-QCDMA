# WINDOWS_GUI_VALIDATION — H-QCDMA (Phase 3)

> **HONEST LIMITATION:** A genuine **Windows 10 / Windows 11 interactive desktop session is NOT available** in this remote Linux VM or on headless GitHub Actions (`windows-latest`) CI runners.  
> **Linux `Xvfb` screenshots (captured in Phase 1 under `docs/screenshots/`) are NOT a substitute for Windows GUI validation** and are NOT counted as passed Windows DPI checks below.

---

## 1. Current Validation Status

| Target OS | Scaling | Status | Reason |
|---|---|---|---|
| Windows 10 22H2 (x64) | 100% | **NOT TESTED** | No interactive Windows 10 desktop session |
| Windows 10 22H2 (x64) | 125% | **NOT TESTED** | No interactive Windows 10 desktop session |
| Windows 10 22H2 (x64) | 150% | **NOT TESTED** | No interactive Windows 10 desktop session |
| Windows 10 22H2 (x64) | 200% | **NOT TESTED** | No interactive Windows 10 desktop session |
| Windows 11 23H2/24H2 (x64) | 100% | **NOT TESTED** | No interactive Windows 11 desktop session |
| Windows 11 23H2/24H2 (x64) | 125% | **NOT TESTED** | No interactive Windows 11 desktop session |
| Windows 11 23H2/24H2 (x64) | 150% | **NOT TESTED** | No interactive Windows 11 desktop session |
| Windows 11 23H2/24H2 (x64) | 200% | **NOT TESTED** | No interactive Windows 11 desktop session |

### What *Was* Verified Automatically
- `Source/UI/app.manifest` declares `PerMonitorV2, PerMonitor` DPI awareness and `asInvoker` (least privilege).
- `MainWindow.axaml` static layout check (`ClassicMainWindow_XamlContainsAllTabsFileMenuAndMinDimensions`) verifies `Width="1115" Height="772"`, `MinWidth="960" MinHeight="680"`, all 7 tabs, and `_File` menu items.
- Headless `--self-test` & Inno Setup clean silent install → launch → uninstall execute on `windows-latest` CI (verifies binary startup, **not** visual rendering or scaling).

---

## 2. Reproducible Manual Test Procedure (Windows 10 & Windows 11)

Execute the following steps on a clean Windows 10 (22H2) and Windows 11 (23H2/24H2) x64 machine with display resolution ≥ `1920×1080` (and test `1366×768` at 100%/125%).

### Prerequisites
1. Install `H-QCDMA-Setup.exe` (or extract the portable ZIP) under a standard non-administrator user account.
2. Confirm Windows Defender remains **enabled** and zero exclusions are added.
3. For each scaling level (`100%`, `125%`, `150%`, `200%`), set **Settings → System → Display → Scale**, sign out/in (or relaunch `H-QCDMA.exe`), and run the checklist below.

### Per-Scaling Visual & Interaction Checklist

- [ ] **Startup & Shutdown:** App launches cleanly without console flicker or crash; `×` closes cleanly and terminates `H-QCDMA.exe` in Task Manager.
- [ ] **Title Bar:** `H-QCDMA v1.0.0`, `_File` menu dropdown, centered `hqcdma.png`, `Hayder Fuad`, red `DIAG SUITE`, minimize `—`, and red close `×` do not overlap or clip. Dragging empty title bar moves the window; clicking `_File` opens menu without dragging.
- [ ] **File Menu Dialogs:**
  - `File > New Project` (`Ctrl+N`) appends `— Untitled Project*` cleanly without colliding with centered branding (check especially at `125%`/`150%`/`200%` and `960px` min width!).
  - `File > Save Project As...` opens native Windows save dialog filtered to `*.hqproj`.
  - `File > Open Project...` opens native Windows open dialog and loads cleanly.
  - `File > Recent Projects` renders readable submenu items.
- [ ] **Tab 1 — `CDMA`:** All 3 GroupBoxes (`Tools`, `Services`, `Data`), sub-boxes (`PWD/16 Digit`, `Network Mode`, `SPC`, `Modem Config`), checkboxes, and bottom `START` button fit without clipping or overflow.
- [ ] **Tab 2 — `3G / 4G`:** Baud rate dropdown, `ATI` checkbox, `Probe Port` button, and network adapters text fit cleanly.
- [ ] **Tab 3 — `SAMSUNG`:** All read-only diagnostic buttons and muted restricted buttons render clearly without overlap.
- [ ] **Tab 4 — `LG`:** All controls render clearly without clipping.
- [ ] **Tab 5 — `ADB`:** `Browse APK`, `Install APK`, `Reboot` + confirmation checkbox, `Downloads Maintenance`, `Archive Inspector` table/list scroll cleanly.
- [ ] **Tab 6 — `Settings`:** All numeric/text fields, `Save`, `Backup`, `Restore`, and history list remain readable and scrollable.
- [ ] **Tab 7 — `Info`:** Branding, runtime summary, and `Export Log` button display cleanly.
- [ ] **Right Console Panel:** Port ComboBox, `≡` button, colored `Consolas` monospace text, scrollbar, and `Clear` button render sharply.
- [ ] **Bottom Status Bar:** Status text and `d/M/yyyy HH:mm` clock never truncate or overlap.
- [ ] **Resize & Minimum Size:** Resize from `1115×772` down to `960×680` and maximize to full screen; verify no control disappears or crashes.
- [ ] **Evidence Capture:** Save real Windows PNG screenshots named:
  `win{10|11}_{100|125|150|200}_{cdma|3g4g|samsung|lg|adb|settings|info}.png`
  and attach them to the repository before moving this table from `NOT TESTED` to `VERIFIED`.
