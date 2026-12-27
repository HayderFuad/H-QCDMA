# Test-USB.ps1 — Safe Read-Only Windows PnP USB & Ports Enumeration
# Developer: Hayder Fuad | Project: H-QCDMA Field Validation Kit
param(
    [string]$OutputDir = ".\Reports"
)

$ErrorActionPreference = "SilentlyContinue"
New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null

$items = @()
try {
    $raw = Get-PnpDevice -Class USB,Ports -PresentOnly -ErrorAction SilentlyContinue
    foreach ($d in $raw) {
        $vidPid = $null
        if ($d.InstanceId -match "VID_([0-9A-Fa-f]{4}).*PID_([0-9A-Fa-f]{4})") {
            $vidPid = "$($Matches[1].ToUpper()):$($Matches[2].ToUpper())"
        }

        $driverVersion = $null
        try {
            $drv = Get-PnpDeviceProperty -InstanceId $d.InstanceId -KeyName "DEVPKEY_Device_DriverVersion" -ErrorAction SilentlyContinue
            if ($drv -and $drv.Data) { $driverVersion = $drv.Data.ToString() }
        } catch { }

        $items += [ordered]@{
            class = $d.Class
            friendlyName = $d.FriendlyName
            manufacturer = $d.Manufacturer
            status = $d.Status
            vidPid = $vidPid
            driverVersion = $driverVersion
        }
    }
} catch { }

$report = [ordered]@{
    schemaVersion = "1.0"
    generatedAtUtc = (Get-Date).ToUniversalTime().ToString("o")
    category = if ($items.Count -gt 0) { "PHYSICAL_WINDOWS_USB_ENUM" } else { "HOST_ENVIRONMENT_TEST" }
    readOnly = $true
    deviceCount = $items.Count
    devices = $items
    note = "Instance IDs are omitted to avoid exposing device serial numbers; only VID:PID and driver versions are recorded."
}

$outPath = Join-Path $OutputDir "usb_report.json"
$report | ConvertTo-Json -Depth 5 | Set-Content -Path $outPath -Encoding UTF8
Write-Host "[OK] USB inventory ($($items.Count) item(s)) saved to $outPath" -ForegroundColor Green
