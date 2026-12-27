# PHASE4_AUTOMATED_UI_TESTS — H-QCDMA

**Test Technology:** `Avalonia.Headless.XUnit 11.3.24` (`UseHeadlessDrawing = true`)  
**Test Project & File:** `Tests/UITests/H-QCDMA.UITests.csproj` → `Tests/UITests/Phase4HeadlessUiTests.cs`  
**Classification:** **`AUTOMATED UI TEST (HEADLESS / OFFSCREEN)`** — **NOT** a physical Windows 10/11 desktop or multi-DPI (`100%–200%`) screenshot test.

---

## 1. Automated UI Test Cases Added (`+5` tests)

| Test Method | What It Verifies on the Live `MainWindow` Visual Tree |
|---|---|
| `MainWindow_InitializesWithClassicDimensionsAndBranding` | Instantiates & shows `MainWindow`; asserts `1115×772`, `MinWidth=960`, `MinHeight=680`, title `H-QCDMA v1.0.0`, developer `Hayder Fuad`, default tab `CDMA`, `IsVisible == true`. |
| `MainWindow_VisualTreeContainsAllSevenTabsAndFileMenu` | Walks the real Avalonia visual tree confirming exact order of all 7 `.qtab` buttons (`CDMA`, `3G / 4G`, `SAMSUNG`, `LG`, `ADB`, `Settings`, `Info`) and `FileMenuItem` containing `_New Project`, `_Open Project...`, `_Save Project`, `Save Project _As...`, `_Recent Projects`. |
| `MainWindow_SwitchesAllSevenTabsAndUpdatesActiveVisualClass` | Executes every rendered tab button's `Command` directly from the visual tree and confirms `vm.ActivePage` transitions correctly across all 7 tabs. |
| `MainWindow_ProjectCreateSaveLoadAndErrorReflectInWindowTitleAndConsole` | Creates `.hqproj` (`Headless Bench*` in `window.Title`), switches tab to `ADB`, saves atomically (`*` cleared), opens a corrupt `.hqproj` and verifies `ERROR [PROJ_CORRUPT]` in both `StatusMessage` and `ConsoleLines`, then reloads the valid project. |
| `MainWindow_SettingsInfoAndResponsiveResizeWorkCleanly` | Verifies Settings validation error & valid save, Info tab properties, responsive resizing across `(1115×772)`, `(960×680)`, and `(1440×900)` with `UpdateLayout()`, and clean `window.Close()`. |

---

## 2. What Headless Testing *Cannot* Replace

Because neither the remote Linux VM nor the `windows-latest` GitHub Actions runner provides an interactive Windows user desktop with real monitors and DPI scaling:
- Real Windows 10/11 font rendering (`Consolas`, `Inter`), native OS `OpenFilePicker` / `SaveFilePicker` dialog chrome, and PerMonitorV2 scaling at `100%`, `125%`, `150%`, and `200%` remain **`NOT TESTED`**.
- Use `H-QCDMA-Field-Validation-Kit/TEST_RESULTS_TEMPLATE.md` and `docs/WINDOWS_GUI_VALIDATION.md` on a physical Windows machine to capture authentic desktop screenshots.
