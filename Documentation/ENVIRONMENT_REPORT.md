# H-QCDMA — Environment Report (Stage 1)

**Generated:** 2026-12-25  
**Workspace:** `/home/antigravity/H-QCDMA`  
**Stage:** 1 — Environment Preparation

---

## 1. Host Operating System & Hardware

| Property | Detected Value |
|---|---|
| Operating System | **Ubuntu 24.04.5 LTS (Noble Numbat)** (Linux container/VM) |
| Kernel | `Linux devbox 6.18.65 #1-DevBox SMP PREEMPT_DYNAMIC x86_64` |
| CPU Architecture | `x86_64` (64-bit, Little Endian) |
| CPU | 4 × Intel(R) Xeon(R) CPU @ 2.00GHz (KVM) |
| Total RAM | `15 GiB` (`15 GiB` available) |
| Swap | `8.0 GiB` |
| Available Disk | `85 GiB` free of `98 GiB` (`9%` used) on `/` |
| Current User | `antigravity` (`sudo apt-get` available) |

> **Important Platform Finding:** This environment is **Linux (Ubuntu 24.04.5 LTS)**, **not Windows 10/11 x64**.
> - Static binary analysis (Ghidra, REA CLI, PE inspection, strings, disassembly, decompilation, .NET metadata inspection) can run natively on Linux.
> - Safe archive extraction (`7z`, `innoextract`, Python tools) can run on Linux without executing Windows installers.
> - **Dynamic runtime observation of a Windows installer (`QCDMA-Tool-Pro_V2.9.6.6_(x64)_Setup.exe`) in a disposable Windows VM is NOT available in this Linux sandbox.**
> - **Native Windows-only frameworks (WPF/WinUI 3 runtime testing, native Visual Studio Build Tools, Windows Inno Setup execution) cannot be executed natively here.** Cross-platform .NET 8/10 builds (`dotnet publish -r win-x64`) and Linux-hostable Avalonia UI (plus unit/integration/functional tests) *can* be compiled and verified here, with Windows installer packaging documented/prepared (e.g. Inno Setup `.iss` script or cross-built WiX/NSIS via `makensis`).

---

## 2. Detected Development & Analysis Toolchain

| Component | Status | Path | Version |
|---|---|---|---|
| Git | Found | `/usr/bin/git` | `2.56.1` |
| Node.js | Found | `/opt/nvm/current/bin/node` | `v22.23.5` |
| npm | Found | `/opt/nvm/current/bin/npm` | `12.2.2` |
| npx | Found | `/opt/nvm/current/bin/npx` | `12.2.2` |
| pnpm | Found | `/opt/nvm/current/bin/pnpm` | `12.21.0` |
| yarn | Found | `/opt/nvm/current/bin/yarn` | `1.22.22` |
| Python 3 | Found | `/opt/pyenv/shims/python3` | `3.12.16` |
| pip / pip3 | Found | `/opt/pyenv/shims/pip` | `26.3` |
| .NET SDK | Found | `/usr/lib/dotnet/dotnet` | `8.0.134`, `10.0.115` |
| .NET Runtimes | Found | `/usr/lib/dotnet/shared/` | `Microsoft.NETCore.App 8.0.34, 10.0.15`; `Microsoft.AspNetCore.App 8.0.34, 10.0.15` |
| NuGet Source | Enabled | — | `https://api.nuget.org/v3/index.json` |
| Java / JDK | Found | `/usr/bin/java`, `/usr/bin/javac` | `OpenJDK 21.0.13.0.3` (`/usr/lib/jvm/java-21-openjdk-amd64`) |
| Gradle | Found | `/usr/share/gradle/bin/gradle` | Installed |
| Maven | Found | `/usr/share/maven/bin/mvn` | `3.9.15` |
| GCC / G++ | Found | `/usr/bin/gcc`, `/usr/bin/g++` | `13.3.0` |
| CMake / Make | Found | `/usr/bin/cmake`, `/usr/bin/make` | `3.28.3` / `4.3` |
| Go | Found | `/usr/local/go/bin/go` | `1.24.3` |
| Rust / Cargo | Found | `/opt/cargo/bin/rustc` | `1.100.0` |
| Docker | Found | `/usr/bin/docker` | `29.10.0` |
| ripgrep (`rg`) | Found | `/usr/bin/rg` | `14.1.0` |
| jq | Found | `/usr/bin/jq` | `1.7` |
| curl / wget | Found | `/usr/bin/curl`, `/usr/bin/wget` | `8.5.0` / `1.21.4` |
| `file`, `strings`, `objdump`, `readelf`, `nm`, `gdb`, `unzip`, `tar` | Found | `/usr/bin/` | Standard Ubuntu 24.04 packages |

---

## 3. Missing Components & Planned Resolution

| Component | Status | Impact | Planned Resolution |
|---|---|---|---|
| **REA (`rea-agents`)** | Missing (available on npm: `7.2.0`) | Required for Stage 2 investigation orchestration | Install via official npm package `rea-agents` in Stage 2 |
| **Ghidra** | Missing | Required for Stage 3 native binary analysis | Download official release from `NationalSecurityAgency/ghidra` releases (OpenJDK 21 is already installed) |
| **7-Zip (`7z`)** | Missing | Needed for safe extraction of Windows installers | Install via `sudo apt-get install -y p7zip-full` |
| **InnoExtract (`innoextract`)** | Missing | Needed if original setup EXE is an Inno Setup installer | Install via `sudo apt-get install -y innoextract` |
| **NSIS (`makensis`)** | Missing | Optional Linux-side Windows installer builder | Evaluate/install `nsis` in Stage 10 for building `H-QCDMA-Setup.exe` from Linux |
| **osslsigncode** | Missing | Needed to inspect Authenticode digital signatures on Linux | Install via `sudo apt-get install -y osslsigncode` |
| **ClamAV (`clamscan`) / YARA** | Missing | Security scanning of downloaded installer | Install `clamav` / `yara` or use Python static heuristics & note limitation |
| **Visual Studio / MSBuild / Windows SDK** | Unavailable (Linux host) | Cannot compile native Win32/C++/WPF/WinUI locally | Use cross-platform **.NET 8/10** (e.g., Avalonia UI) for a real desktop UI that builds and tests on Linux AND publishes `win-x64` Windows executables |
| **Wine / Mono** | Missing | Optional Windows compatibility tools | Not required if using static analysis + cross-platform .NET; do not run untrusted installer under Wine without isolation |
| **Disposable Windows 10/11 VM** | Unavailable | Required for safe runtime observation and clean Windows install/uninstall verification | Document as unresolved environment limitation; perform full static RE on Linux and produce verification instructions for clean Windows 10/11 testing |

---

## 4. Antigravity MCP Configuration Status

- Checked `/home/antigravity/.gemini/` for MCP configuration files: **no user-editable Antigravity MCP config file exists inside the sandbox workspace.**
- Active MCP servers are provisioned by the Antigravity host at conversation start (`context7`, `figma` currently loaded).
- **Important Note for Stage 2:** Running `npx rea-agents setup` will be inspected carefully so we do not blindly assume Antigravity is supported or corrupt host settings. Even if Antigravity does not hot-reload local MCP servers mid-conversation, REA's official CLI (`rea`) provides direct, evidence-backed command execution against the local analysis environment and can be documented with exact manual MCP registration JSON for external Antigravity setup.

---

## 5. Registry & Network Checks

- **npm registry (`rea-agents`):** Reachable. Latest version detected: `7.2.0`.
- **GitHub API (unauthenticated `curl`):** Returned HTTP `403` (rate limit). Authenticated `gh` CLI is connected (`HayderFuad`) and will be used for official GitHub release queries in Stage 3.
- **NuGet (`api.nuget.org`):** Enabled and configured.

---

## 6. Stage 1 Completion Checklist

- [x] Inspected OS, kernel, CPU, RAM, disk space.
- [x] Verified Node.js, npm, npx, Python, .NET SDKs, Java/OpenJDK, C/C++ compilers, Docker, Git.
- [x] Checked Ghidra installation status (missing; OpenJDK 21 ready).
- [x] Checked Antigravity MCP configuration (no local writable MCP config detected in sandbox).
- [x] Created required `H-QCDMA/` workspace directory structure.
- [x] Initialized Git repository with `.gitignore` protecting binaries, build outputs, and logs.
- [x] Documented platform constraints (Linux host vs. Windows target).

---

## 7. Open Items / Next Steps

1. **Developer attribution:** Prompt contains placeholder `[اكتب اسمك الكامل هنا]` / `[MY FULL NAME]`. Will request the user's preferred developer name before finalizing branding/metadata.
2. **Proceed to Stage 2:** Install and verify official **REA (`rea-agents`)** from npm, inspect its CLI and MCP capabilities, and produce `REA_SETUP_REPORT.md`.
