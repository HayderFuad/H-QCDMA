# Test-Serial.ps1 — Safe Read-Only COM Port Enumeration & Optional Probe
# Developer: Hayder Fuad | Project: H-QCDMA Field Validation Kit
param(
    [string]$Port = "",
    [int]$BaudRate = 115200,
    [switch]$OpenTest,
    [switch]$QueryReadOnlyAt,
    [int]$TimeoutMs = 1500,
    [string]$OutputDir = ".\Reports"
)

$ErrorActionPreference = "SilentlyContinue"
New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null

$allowedBaud = @(9600, 19200, 38400, 57600, 115200, 230400, 460800, 921600)
if ($allowedBaud -notcontains $BaudRate) {
    Write-Host "[ERROR] Unsupported baud rate: $BaudRate" -ForegroundColor Red
    exit 1
}

$ports = @([System.IO.Ports.SerialPort]::GetPortNames() | Sort-Object)
$probeResult = $null

function Clean-At([string]$raw, [string]$cmd) {
    if ([string]::IsNullOrWhiteSpace($raw)) { return $null }
    $lines = $raw -split "`r?`n" | ForEach-Object { $_.Trim() } | Where-Object {
        $_.Length -gt 0 -and $_ -ine $cmd -and $_ -ine "OK" -and $_ -ine "ERROR" -and -not $_.StartsWith("+CME ERROR")
    }
    if ($lines.Count -eq 0) { return $null }
    return ($lines -join " | ")
}

if ($OpenTest -and -not [string]::IsNullOrWhiteSpace($Port)) {
    if ($Port -notmatch "^COM\d{1,3}$") {
        $probeResult = [ordered]@{ port = $Port; opened = $false; error = "INVALID_PORT_NAME" }
    } else {
        $sp = $null
        try {
            $sp = New-Object System.IO.Ports.SerialPort $Port, $BaudRate, "None", 8, "One"
            $sp.ReadTimeout = [Math]::Max(500, [Math]::Min($TimeoutMs, 10000))
            $sp.WriteTimeout = [Math]::Max(500, [Math]::Min($TimeoutMs, 10000))
            $sp.DtrEnable = $true
            $sp.RtsEnable = $true
            $sp.Open()

            $atResponses = [ordered]@{}
            if ($QueryReadOnlyAt) {
                # Strictly read-only standard 3GPP TS 27.007 identification commands only
                foreach ($cmd in @("ATI", "AT+CGMI", "AT+CGMM", "AT+CGMR")) {
                    $sp.DiscardInBuffer()
                    $sp.Write("$cmd`r")
                    Start-Sleep -Milliseconds 300
                    $rawResp = $sp.ReadExisting()
                    $atResponses[$cmd] = Clean-At $rawResp $cmd
                }
            }

            $probeResult = [ordered]@{
                port = $Port
                baudRate = $BaudRate
                opened = $true
                cts = $sp.CtsHolding
                dsr = $sp.DsrHolding
                cd = $sp.CDHolding
                readOnlyAtResponses = $atResponses
                error = $null
            }
        } catch [System.UnauthorizedAccessException] {
            $probeResult = [ordered]@{ port = $Port; baudRate = $BaudRate; opened = $false; error = "SERIAL_ACCESS_DENIED" }
        } catch [System.IO.FileNotFoundException] {
            $probeResult = [ordered]@{ port = $Port; baudRate = $BaudRate; opened = $false; error = "SERIAL_NOT_FOUND" }
        } catch {
            $probeResult = [ordered]@{ port = $Port; baudRate = $BaudRate; opened = $false; error = $_.Exception.GetType().Name }
        } finally {
            if ($sp) {
                try { if ($sp.IsOpen) { $sp.Close() } } catch { }
                try { $sp.Dispose() } catch { }
            }
        }
    }
}

$report = [ordered]@{
    schemaVersion = "1.0"
    generatedAtUtc = (Get-Date).ToUniversalTime().ToString("o")
    category = if ($probeResult -and $probeResult.opened) { "PHYSICAL_HARDWARE_TEST" } else { "HOST_ENVIRONMENT_TEST" }
    readOnly = $true
    availablePorts = $ports
    portCount = $ports.Count
    probe = $probeResult
}

$outPath = Join-Path $OutputDir "serial_report.json"
$report | ConvertTo-Json -Depth 5 | Set-Content -Path $outPath -Encoding UTF8
Write-Host "[OK] Serial report (ports=$($ports.Count)) saved to $outPath" -ForegroundColor Green
