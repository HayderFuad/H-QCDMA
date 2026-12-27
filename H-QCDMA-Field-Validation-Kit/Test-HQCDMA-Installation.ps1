# Test-HQCDMA-Installation.ps1 — Safe Non-Destructive H-QCDMA Installation Check
# Developer: Hayder Fuad | Project: H-QCDMA Field Validation Kit
param(
    [string]$ExecutablePath = "",
    [string]$OutputDir = ".\Reports"
)

$ErrorActionPreference = "SilentlyContinue"
New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null

$candidates = @()
if (-not [string]::IsNullOrWhiteSpace($ExecutablePath)) {
    $candidates += $ExecutablePath
}
$candidates += @(
    ".\H-QCDMA.exe",
    (Join-Path $env:LOCALAPPDATA "Programs\H-QCDMA\H-QCDMA.exe"),
    (Join-Path $env:ProgramFiles "H-QCDMA\H-QCDMA.exe"),
    (Join-Path ${env:ProgramFiles(x86)} "H-QCDMA\H-QCDMA.exe")
)

$foundExe = $null
foreach ($c in $candidates) {
    if (-not [string]::IsNullOrWhiteSpace($c) -and (Test-Path $c)) {
        $foundExe = (Resolve-Path $c).Path
        break
    }
}

$sha256 = $null
$fileVersion = $null
$selfTestExit = $null
$selfTestOutput = $null

if ($foundExe) {
    $sha256 = (Get-FileHash $foundExe -Algorithm SHA256).Hash.ToLower()
    $vi = (Get-Item $foundExe).VersionInfo
    $fileVersion = $vi.FileVersion
    $proc = Start-Process -FilePath $foundExe -ArgumentList "--self-test" -Wait -PassThru -NoNewWindow
    $selfTestExit = $proc.ExitCode
    $selfTestOutput = if ($selfTestExit -eq 0) { "PASS (exit code 0)" } else { "FAIL (exit code $selfTestExit)" }
}

# Collect up to 20 sanitized recent log lines without exposing username or tokens
$sanitizedLogs = @()
$logDir = Join-Path $env:LOCALAPPDATA "H-QCDMA\Logs"
if (Test-Path $logDir) {
    $latestLog = Get-ChildItem -Path $logDir -Filter "hqcdma-*.jsonl" | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if ($latestLog) {
        $lines = Get-Content -Path $latestLog.FullName -Tail 20
        foreach ($line in $lines) {
            $clean = $line -replace "(?i)(password|passwd|pwd|secret|token|api[_-]?key|spc)\s*[:=]\s*[^\s,;""']+", '$1=[REDACTED]'
            $clean = $clean -replace "(?i)bearer\s+[A-Za-z0-9\-._~+/]+=*", "Bearer [REDACTED]"
            if ($env:USERNAME) {
                $clean = $clean -replace [regex]::Escape($env:USERNAME), "<USER>"
            }
            $sanitizedLogs += $clean
        }
    }
}

$report = [ordered]@{
    schemaVersion = "1.0"
    generatedAtUtc = (Get-Date).ToUniversalTime().ToString("o")
    category = "PHYSICAL_WINDOWS_INSTALL_CHECK"
    readOnly = $true
    installed = [bool]$foundExe
    fileVersion = $fileVersion
    sha256 = $sha256
    selfTestExitCode = $selfTestExit
    selfTestStatus = $selfTestOutput
    sanitizedRecentLogLines = $sanitizedLogs
}

$outPath = Join-Path $OutputDir "installation_report.json"
$report | ConvertTo-Json -Depth 5 | Set-Content -Path $outPath -Encoding UTF8
Write-Host "[OK] Installation report (installed=$([bool]$foundExe)) saved to $outPath" -ForegroundColor Green
