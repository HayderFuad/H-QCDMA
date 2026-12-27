# Validate-SHA256.ps1 — Safe Integrity Check Against SHA256SUMS.txt
# Developer: Hayder Fuad | Project: H-QCDMA Field Validation Kit
param(
    [string]$ChecksumsFile = ".\SHA256SUMS.txt",
    [string]$TargetDirectory = ".",
    [string]$OutputDir = ".\Reports"
)

$ErrorActionPreference = "SilentlyContinue"
New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null

$results = @()
$status = "CHECKSUMS_FILE_NOT_FOUND"

if (Test-Path $ChecksumsFile) {
    $status = "VERIFIED"
    $baseDir = (Resolve-Path $TargetDirectory).Path
    foreach ($line in (Get-Content $ChecksumsFile)) {
        $trim = $line.Trim()
        if ([string]::IsNullOrWhiteSpace($trim)) { continue }
        if ($trim -match "^([0-9A-Fa-f]{64})\s+(.+)$") {
            $expected = $Matches[1].ToLower()
            $label = $Matches[2].Trim()
            # Reject traversal or rooted paths in checksum file labels
            $fileName = $label -replace "\s*\(.*\)$", ""
            if ($fileName -match "\.\." -or [System.IO.Path]::IsPathRooted($fileName)) {
                $results += [ordered]@{ file = $fileName; expected = $expected; actual = $null; match = $false; status = "REJECTED_UNSAFE_PATH" }
                $status = "FAILED"
                continue
            }

            $candidate = Join-Path $baseDir $fileName
            if (-not (Test-Path $candidate)) {
                $results += [ordered]@{ file = $fileName; expected = $expected; actual = $null; match = $false; status = "MISSING" }
                if ($status -ne "FAILED") { $status = "PARTIAL" }
                continue
            }

            $actual = (Get-FileHash $candidate -Algorithm SHA256).Hash.ToLower()
            $matched = ($actual -eq $expected)
            if (-not $matched) { $status = "FAILED" }
            $results += [ordered]@{
                file = $fileName
                expected = $expected
                actual = $actual
                match = $matched
                status = if ($matched) { "MATCH" } else { "MISMATCH" }
            }
        }
    }
}

$report = [ordered]@{
    schemaVersion = "1.0"
    generatedAtUtc = (Get-Date).ToUniversalTime().ToString("o")
    category = "INTEGRITY_VERIFICATION"
    overallStatus = $status
    files = $results
}

$outPath = Join-Path $OutputDir "sha256_report.json"
$report | ConvertTo-Json -Depth 5 | Set-Content -Path $outPath -Encoding UTF8
Write-Host "[OK] SHA-256 verification ($status) saved to $outPath" -ForegroundColor Green
