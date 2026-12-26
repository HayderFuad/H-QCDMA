# PROJECT_FILE_MANAGEMENT — H-QCDMA (`.hqproj`)

**Format Version:** `1` (backward-compatible migration from legacy `v0`)  
**Extension:** `.hqproj` (UTF-8 JSON, human-readable independent format replacing the proprietary opaque `.myp` file)  
**Primary Source Files:**
- `Source/Protocols/ProtocolModules.cs` (`HqProjectDocument`, `ProjectFileFormat`)
- `Source/Configuration/ConfigurationManager.cs` (`AppSettings.RecentProjects`, `AddRecentProject`, `RemoveRecentProject`, `ClearRecentProjects`)
- `Source/UI/MainWindowViewModel.cs` (`NewProject`, `OpenProject`, `SaveProject`, `SaveProjectAs`, `OpenRecentProject`, `ClearRecentProjects`)
- `Source/UI/MainWindow.axaml` & `Source/UI/MainWindow.axaml.cs` (compact classic `_File` menu in the title bar + keyboard shortcuts `Ctrl+N`, `Ctrl+O`, `Ctrl+S`, `Ctrl+Shift+S`)

---

## 1. Supported User Workflows

| Menu Item | Shortcut | Behavior |
|---|---|---|
| `File > New Project` | `Ctrl+N` | Creates an unsaved `HqProjectDocument` (`v1`), resets notes & path, sets dirty flag (`*` in title bar), logs to console. |
| `File > Open Project...` | `Ctrl+O` | Opens native `.hqproj` file picker, validates path/size/JSON/version/name, restores `Name`, `Notes`, `SelectedTab`, `BaudRate`, updates `RecentProjects`. |
| `File > Save Project` | `Ctrl+S` | Saves atomically to `CurrentProjectPath`; if no path is set, automatically opens `Save Project As...`. |
| `File > Save Project As...` | `Ctrl+Shift+S` | Prompts for `.hqproj` destination, validates & saves atomically via `PathSafety.AtomicWriteAllText`. |
| `File > Recent Projects` | — | Lists up to 10 deduplicated `.hqproj` paths persisted in `settings.json`; removes missing entries on open attempt; includes `Clear Recent Projects`. |

---

## 2. Schema & Validation Rules

```json
{
  "FormatVersion": 1,
  "Name": "Field Test",
  "CreatedBy": "Hayder Fuad",
  "SavedAtUtc": "2026-12-26T15:00:00+00:00",
  "Notes": "Read-only diagnostics session",
  "ReferencedPaths": [],
  "SelectedTab": "ADB",
  "TargetPort": "COM3",
  "BaudRate": 115200
}
```

- **Path Checks:** Rejects empty/whitespace/null-byte paths (`PROJ_INVALID_PATH`), non-`.hqproj` extensions (`PROJ_EXTENSION`), directory paths (`PROJ_IS_DIRECTORY`), and missing files on open (`PROJ_NOT_FOUND`).
- **Size & Content Safety:** Rejects empty files (`PROJ_EMPTY`), files > `5 MB` (`PROJ_TOO_LARGE`), null-byte/binary files (`PROJ_CORRUPT`), JSON comments, nesting depth > `16`, non-object roots (`PROJ_INVALID`), malformed JSON (`PROJ_CORRUPT`).
- **Version Compatibility:**
  - `FormatVersion == 0` or missing (legacy `v0`, including legacy `projectName` alias): migrated automatically to `FormatVersion = 1` with safe defaults for missing optional fields.
  - `FormatVersion < 0`: rejected (`PROJ_INVALID_VERSION`).
  - `FormatVersion > 1`: rejected (`PROJ_UNSUPPORTED_VERSION`) without overwriting or corrupting current workspace state.
- **Document Limits:** Name must be `1–128` printable characters (`PROJ_INVALID_NAME`); notes ≤ `64 KB` (`PROJ_NOTES_TOO_LARGE`); referenced paths ≤ `200` with no null bytes (`PROJ_TOO_MANY_REFS`, `PROJ_INVALID_REF`).
- **Atomic Save Guarantee:** Writes to a unique `<target>.<guid>.tmp` file using `FileMode.CreateNew` + `FileShare.None`, calls `fs.Flush(true)`, then atomically moves it over the target (`File.Move(..., overwrite: true)`). Failed validations or write errors leave any existing `.hqproj` file untouched and report an honest `ERROR [CODE]` message.
- **UI Preservation:** Placed as a compact classic `_File` menu inside the existing top title bar right beside `H-QCDMA v1.0.0`. All seven horizontal tabs (`CDMA`, `3G / 4G`, `SAMSUNG`, `LG`, `ADB`, `Settings`, `Info`) and GroupBox layouts remain unchanged.
