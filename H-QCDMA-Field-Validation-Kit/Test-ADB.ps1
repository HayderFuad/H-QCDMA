# Test-ADB.ps1 — Safe Read-Only ADB Detection & Device Inventory
# Developer: Hayder Fuad | Project: H-QCDMA Field Validation Kit
param(
    [string]$AdbPath = "",
    [string]$OutputDir = ".\Reports"
)

$ErrorActionPreference = "SilentlyContinue"
New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null

function Get-MaskedId([string]$raw) {
    if ([string]::IsNullOrWhiteSpace($raw)) { return "UNKNOWN" }
    $sha = [System.Security.Cryptography.SHA256]::Create()
    try {
        $bytes = [System.Text.Encoding]::UTF8.GetBytes($raw)
        $hash = ($sha.ComputeHash($bytes) | ForEach-Object { $_.ToString("x2") }) -join ""
        $prefix = if ($raw.Length -ge 3) { $raw.Substring(0, 3) } else { $raw }
        return "$prefix***#$($hash.Substring(0, 8))"
    } finally {
        $sha.Dispose()
    }
}

$resolvedAdb = $null
if (-not [string]::IsNullOrWhiteSpace($AdbPath) -and (Test-Path $AdbPath)) {
    $resolvedAdb = (Resolve-Path $AdbPath).Path
} else {
    $cmd = Get-Command adb.exe -ErrorAction SilentlyContinue
    if ($cmd) { $resolvedAdb = $cmd.Source }
    elseif ($env:ANDROID_HOME -and (Test-Path (Join-Path $env:ANDROID_HOME "platform-tools\adb.exe"))) {
        $resolvedAdb = Join-Path $env:ANDROID_HOME "platform-tools\adb.exe"
    } elseif ($env:LOCALAPPDATA -and (Test-Path (Join-Path $env:LOCALAPPDATA "Android\Sdk\platform-tools\adb.exe"))) {
        $resolvedAdb = Join-Path $env:LOCALAPPDATA "Android\Sdk\platform-tools\adb.exe"
    }
}

$devices = @()
$adbVersion = $null
$status = "ADB_NOT_FOUND"

if ($resolvedAdb) {
    $verOut = (& $resolvedAdb version 2>&1 | Out-String).Trim()
    $adbVersion = ($verOut -split "`r?`n" | Select-Object -First 1)
    $devOut = (& $resolvedAdb devices -l 2>&1 | Out-String)
    $status = "OK_NO_DEVICES"

    foreach ($line in ($devOut -split "`r?`n")) {
        $trim = $line.Trim()
        if ([string]::IsNullOrWhiteSpace($trim) -or $trim.StartsWith("List of devices") -or $trim.StartsWith("*")) {
            continue
        }
        $parts = $trim -split "\s+"
        if ($parts.Length -ge 2) {
            $serial = $parts[0]
            $state = $parts[1]
            $model = $null
            $product = $null
            foreach ($p in $parts[2..($parts.Length - 1)]) {
                if ($p.StartsWith("model:")) { $model = $p.Substring(6).Replace("_", " ") }
                if ($p.StartsWith("product:")) { $product = $p.Substring(8) }
            }
            $devices += [ordered]@{
                maskedId = Get-MaskedId $serial
                state = $state
                model = $model
                product = $product
            }
        }
    }
    if ($devices.Count -gt 0) {
        $status = "OK_DEVICES_DETECTED"
    }
}

$report = [ordered]@{
    schemaVersion = "1.0"
    generatedAtUtc = (Get-Date).ToUniversalTime().ToString("o")
    category = if ($devices.Count -gt 0) { "PHYSICAL_HARDWARE_TEST" } else { "HOST_ENVIRONMENT_TEST" }
    readOnly = $true
    adbDetected = [bool]$resolvedAdb
    adbVersion = $adbVersion
    status = $status
    deviceCount = $devices.Count
    devices = $devices
    note = "Device serial numbers are masked/hashed to protect personal identifiers."
}

$outPath = Join-Path $OutputDir "adb_report.json"
$report | ConvertTo-Json -Depth 5 | Set-Content -Path $outPath -Encoding UTF8
Write-Host "[OK] ADB check ($status, devices=$($devices.Count)) saved to $outPath" -ForegroundColor Green
