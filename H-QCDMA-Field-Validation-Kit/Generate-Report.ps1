# Generate-Report.ps1 — Safe Aggregator for H-QCDMA Field Validation Kit
# Developer: Hayder Fuad | Project: H-QCDMA Field Validation Kit
param(
    [string]$OutputDir = ".\Reports",
    [string]$ExecutablePath = "",
    [string]$ChecksumsFile = ".\SHA256SUMS.txt",
    [string]$SerialPort = "",
    [switch]$OpenSerialTest,
    [switch]$QueryReadOnlyAt
)

$ErrorActionPreference = "SilentlyContinue"
New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null

$scriptRoot = Split-Path -Parent $MyInvocation.MyCommand.Path

& (Join-Path $scriptRoot "Collect-System-Info.ps1") -OutputDir $OutputDir
& (Join-Path $scriptRoot "Test-ADB.ps1") -OutputDir $OutputDir
& (Join-Path $scriptRoot "Test-USB.ps1") -OutputDir $OutputDir
if ($OpenSerialTest -and -not [string]::IsNullOrWhiteSpace($SerialPort)) {
    & (Join-Path $scriptRoot "Test-Serial.ps1") -Port $SerialPort -OpenTest -QueryReadOnlyAt:$QueryReadOnlyAt -OutputDir $OutputDir
} else {
    & (Join-Path $scriptRoot "Test-Serial.ps1") -OutputDir $OutputDir
}
& (Join-Path $scriptRoot "Test-HQCDMA-Installation.ps1") -ExecutablePath $ExecutablePath -OutputDir $OutputDir
& (Join-Path $scriptRoot "Validate-SHA256.ps1") -ChecksumsFile $ChecksumsFile -TargetDirectory (Get-Location).Path -OutputDir $OutputDir

function Read-JsonIfExists([string]$name) {
    $p = Join-Path $OutputDir $name
    if (Test-Path $p) { return (Get-Content $p -Raw | ConvertFrom-Json) }
    return $null
}

$summary = [ordered]@{
    schemaVersion = "1.0"
    generatedAtUtc = (Get-Date).ToUniversalTime().ToString("o")
    kit = "H-QCDMA Field Validation Kit"
    developer = "Hayder Fuad"
    sanitized = $true
    systemInfo = Read-JsonIfExists "system_info.json"
    adb = Read-JsonIfExists "adb_report.json"
    usb = Read-JsonIfExists "usb_report.json"
    serial = Read-JsonIfExists "serial_report.json"
    installation = Read-JsonIfExists "installation_report.json"
    sha256 = Read-JsonIfExists "sha256_report.json"
}

$jsonOut = Join-Path $OutputDir "field_validation_summary.json"
$summary | ConvertTo-Json -Depth 8 | Set-Content -Path $jsonOut -Encoding UTF8

$mdLines = @(
    "# H-QCDMA Field Validation Summary",
    "",
    "- **Generated (UTC):** $($summary.generatedAtUtc)",
    "- **OS:** $($summary.systemInfo.operatingSystem.caption) (Build $($summary.systemInfo.operatingSystem.buildNumber), $($summary.systemInfo.operatingSystem.architecture))",
    "- **Windows Defender:** $($summary.systemInfo.windowsDefenderStatus)",
    "- **ADB Status:** $($summary.adb.status) (devices: $($summary.adb.deviceCount))",
    "- **USB PnP Items:** $($summary.usb.deviceCount)",
    "- **COM Ports Found:** $($summary.serial.portCount)",
    "- **H-QCDMA Installed:** $($summary.installation.installed) (self-test: $($summary.installation.selfTestStatus))",
    "- **SHA-256 Status:** $($summary.sha256.overallStatus)",
    "",
    "Review and attach this file together with ``TEST_RESULTS_TEMPLATE.md`` and real Windows DPI screenshots."
)
$mdOut = Join-Path $OutputDir "field_validation_summary.md"
$mdLines | Set-Content -Path $mdOut -Encoding UTF8

Write-Host "[OK] Combined field report generated:" -ForegroundColor Green
Write-Host "     JSON: $jsonOut"
Write-Host "     MD  : $mdOut"
