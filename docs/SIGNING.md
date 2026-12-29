# Code Signing & First-Launch ADB Policy — H-QCDMA

## 1. Authenticode Code Signing Status

All currently published `H-QCDMA` Windows x64 binaries (`H-QCDMA.exe`, `H-QCDMA-Setup.exe`) are **`NotSigned`** because no commercial OV/EV Authenticode certificate is provisioned in this repository. Windows SmartScreen may display an "Unknown Publisher" prompt until signed.

### Enabling Signing in CI (When Certificate Is Available)
Store the PFX certificate securely in GitHub Actions Secrets (never commit certificates or passwords to Git):
- `WIN_CERT_PFX_BASE64` — base64-encoded `.pfx`
- `WIN_CERT_PASSWORD` — certificate password
- Timestamp server: `http://timestamp.digicert.com` (RFC 3161 `/tr ... /td sha256`)

Sign in order:
1. `Build\Release\win-x64\H-QCDMA.exe` (before creating portable ZIP and running `ISCC.exe`).
2. `Installer\H-QCDMA-Setup.exe` (after `ISCC.exe` completes).

---

## 2. `adb.exe` Bundling Decision

H-QCDMA **does not bundle** Google's `adb.exe` (`platform-tools`) inside the installer or portable ZIP so users remain free to use the latest signed official Android Platform Tools and no third-party binary redistribution terms are violated.

At launch and on every scan, `AdbTransport.ResolveAdbExecutable()` searches:
1. Custom user override configured in **Settings**
2. Application folder (`H-QCDMA\adb.exe` and `H-QCDMA\platform-tools\adb.exe`)
3. System `PATH`
4. `ANDROID_HOME\platform-tools\adb.exe`
5. `ANDROID_SDK_ROOT\platform-tools\adb.exe` (always checked even if `ANDROID_HOME` is invalid/empty)
6. `%LOCALAPPDATA%\Android\Sdk\platform-tools\adb.exe` (Windows) or `~/Android/Sdk/platform-tools/adb` & `/opt/android-sdk/platform-tools/adb` (Linux)

If `adb.exe` is not detected, the **Info** tab and startup console clearly report the missing path and point the user to **Settings → Custom ADB Executable Path**.
