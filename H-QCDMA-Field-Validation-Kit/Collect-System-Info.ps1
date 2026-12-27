# Collect-System-Info.ps1 — Safe Read-Only Windows Environment Collector
# Developer: Hayder Fuad | Project: H-QCDMA Field Validation Kit
param(
    [string]$OutputDir = ".\Reports"
)

$ErrorActionPreference = "SilentlyContinue"
New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null

$os = Get-CimInstance Win32_OperatingSystem
$cs = Get-CimInstance Win32_ComputerSystem
$cpu = Get-CimInstance Win32_Processor | Select-Object -First 1

$dpiList = @()
try {
    $monitors = Get-CimInstance -Namespace root\wmi -ClassName WmiMonitorBasicDisplayParams -ErrorAction SilentlyContinue
    $appliedDpi = (Get-ItemProperty -Path "HKCU:\Control Panel\Desktop\WindowMetrics" -Name AppliedDPI -ErrorAction SilentlyContinue).AppliedDPI
    if ($appliedDpi) {
        $scalePct = [math]::Round(($appliedDpi / 96.0) * 100)
        $dpiList += [ordered]@{
            appliedDpi = $appliedDpi
            scalePercent = $scalePct
        }
    }
} catch { }

$dotnetInfo = "Not installed (not required for self-contained H-QCDMA.exe)"
if (Get-Command dotnet -ErrorAction SilentlyContinue) {
    $dotnetInfo = (dotnet --version 2>$null | Out-String).Trim()
}

$defenderStatus = "Unknown"
try {
    $mp = Get-MpComputerStatus -ErrorAction SilentlyContinue
    if ($mp) {
        $defenderStatus = if ($mp.RealTimeProtectionEnabled) { "Enabled (Real-Time Protection ON)" } else { "Disabled/Third-Party AV" }
    }
} catch { }

$report = [ordered]@{
    schemaVersion = "1.0"
    generatedAtUtc = (Get-Date).ToUniversalTime().ToString("o")
    category = "PHYSICAL_WINDOWS_HOST_INFO"
    hostSanitized = $true
    operatingSystem = [ordered]@{
        caption = $os.Caption
        version = $os.Version
        buildNumber = $os.BuildNumber
        architecture = $os.OSArchitecture
    }
    hardware = [ordered]@{
        logicalProcessors = $cs.NumberOfLogicalProcessors
        totalMemoryGB = if ($cs.TotalPhysicalMemory) { [math]::Round($cs.TotalPhysicalMemory / 1GB, 2) } else { $null }
        cpuArchitecture = $cpu.Architecture
    }
    displayScaling = $dpiList
    powershellVersion = $PSVersionTable.PSVersion.ToString()
    dotnetSdkVersion = $dotnetInfo
    windowsDefenderStatus = $defenderStatus
}

$outPath = Join-Path $OutputDir "system_info.json"
$report | ConvertTo-Json -Depth 5 | Set-Content -Path $outPath -Encoding UTF8
Write-Host "[OK] Saved sanitized system info to $outPath" -ForegroundColor Green
