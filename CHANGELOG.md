# CHANGELOG — H-QCDMA

## [1.0.0] — 2026-12-25
### Added
- **Stages 1–3:** Environment inspection, REA 7.2.0 setup + Antigravity MCP registration (288 tools verified), Ghidra 12.2 + OpenJDK 25 integration (`rea doctor: healthy`).
- **Stage 4:** Safe static extraction and 59/59 SHA-256 verification of original Inno Setup 7.0.0.3 installer (zero Windows execution), full file inventory, and security assessment.
- **Stages 5–6:** Ghidra 12.2 + REA analysis of unprotected helpers (`QInstaller.exe`, `QMaintenance.exe`), complete evidence index (`EV-01`–`EV-18`), and feature comparison matrix.
- **Stages 7–8:** Independent **.NET 8 LTS + Avalonia 11** modular solution (`Core`, `Logging`, `Security`, `Configuration`, `Database`, `Protocols`, `Communication`, `DeviceManager`, `UI`) with unique H-QCDMA icon/branding, Dark/Light themes, explicit `[TEST MODE]` indicator, least-privilege `asInvoker` manifest, zero Defender exclusions, and no unauthorized device operations.
- **Stage 9:** Automated xUnit suites across `UnitTests`, `IntegrationTests`, `FunctionalTests`, `SecurityTests`, and `PerformanceTests`.
- **Stage 10:** Cross-published Windows x64 (`win-x64`) release (`H-QCDMA.exe`), clean Inno Setup script (`Installer/H-QCDMA.iss`), and GitHub Actions Windows CI pipeline (`.github/workflows/windows-release.yml`).
