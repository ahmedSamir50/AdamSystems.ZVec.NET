#Requires -Version 5.1
<#
.SYNOPSIS
    Fetch hash-pinned upstream ZVec prebuilt native libraries into the SDK runtimes tree.

.DESCRIPTION
    Reads build/ci/zvec-prebuilt.json, downloads (or reuses) the pinned upstream
    v0.9.0 archives in _prebuilt_cache/v0.9.0, verifies the ARCHIVE SHA-256 before
    extraction, extracts exactly one zvec_c_api.{dll,so,dylib} per RID into
    src/Core/ZVec.NET/runtimes/{rid}/native/, then validates the binary:
      * PE  : no imports of zvec.dll / zvec_core.dll / zvec_ailego.dll
      * ELF : no DT_NEEDED on libzvec.so / libzvec_core.so / libzvec_ailego.so
      * Mach-O: no LC_LOAD_DYLIB on libzvec[ _core|_ailego].dylib
      * android-arm64: every ELF PT_LOAD p_align >= 16384 (Android 15 16 KB pages)
    Also lists NOTICE/LICENSE files present in each archive.

    android-x64 is NOT a prebuilt RID: it is source-built by
    build/ci/build-android.sh (x86_64, NDK r26d, API 34) in G6.

.PARAMETER Rids
    'all' (default) or a comma/array subset of manifest RIDs.

.PARAMETER SoftRids
    Comma/array of RIDs allowed to fail (warn + skip, exit 0). Also accepts
    --soft-rids / SOFT_RIDS. android-x64 can never be soft.

.PARAMETER ForceDownload
    Ignore cached archives and re-download.

.EXAMPLE
    powershell -NoProfile -File build/ci/fetch-prebuilt-natives.ps1 -Rids all

.EXAMPLE
    powershell -NoProfile -File build/ci/fetch-prebuilt-natives.ps1 -Rids win-x64,linux-x64 -SoftRids win-arm64
#>
[CmdletBinding()]
param(
    [string[]]$Rids = @('all'),

    [string[]]$SoftRids = @(),

    [string]$ManifestPath,

    [string]$CacheDir,

    [string]$RuntimesRoot,

    [string]$Python,

    [switch]$ForceDownload,

    [Parameter(ValueFromRemainingArguments = $true)]
    [string[]]$RemainingArguments
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$ProgressPreference = 'SilentlyContinue'

$script:RepoRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$script:ToolPath = Join-Path $PSScriptRoot 'zvec-prebuilt-tool.py'

function Show-Usage {
    Write-Host @'
Usage:
  fetch-prebuilt-natives.ps1 [-Rids all|rid1,rid2] [-SoftRids rid1,rid2] [-ForceDownload]
  fetch-prebuilt-natives.ps1 --rids all --soft-rids win-arm64

Environment:
  SOFT_RIDS   Soft RIDs when -SoftRids/--soft-rids is not supplied.
  PYTHON      Python executable override (default: python, python3, py -3).
'@
}

function ConvertTo-FlatList {
    param([string[]]$Values)
    $flat = New-Object System.Collections.Generic.List[string]
    foreach ($value in $Values) {
        if ([string]::IsNullOrWhiteSpace($value)) { continue }
        foreach ($part in ($value -split ',')) {
            $trimmed = $part.Trim()
            if ($trimmed.Length -gt 0) { $flat.Add($trimmed) }
        }
    }
    return @($flat)
}

function Get-NextArgument {
    param([string[]]$Arguments, [ref]$Index, [string]$Name)
    $next = $Index.Value + 1
    if ($next -ge $Arguments.Count) { throw "missing value for $Name" }
    $Index.Value = $next
    return $Arguments[$next]
}

# --soft-rids / --rids / --force / --help parity for non-PowerShell call sites.
if ($RemainingArguments) {
    for ($index = 0; $index -lt $RemainingArguments.Count; $index++) {
        $argument = $RemainingArguments[$index]
        if ($argument -eq '--help' -or $argument -eq '-h') { Show-Usage; exit 0 }
        elseif ($argument -eq '--rids') { $Rids = @((Get-NextArgument $RemainingArguments ([ref]$index) '--rids')) }
        elseif ($argument -like '--rids=*') { $Rids = @($argument.Substring(7)) }
        elseif ($argument -eq '--soft-rids') { $SoftRids = @((Get-NextArgument $RemainingArguments ([ref]$index) '--soft-rids')) }
        elseif ($argument -like '--soft-rids=*') { $SoftRids = @($argument.Substring(12)) }
        elseif ($argument -eq '--cache-dir') { $CacheDir = (Get-NextArgument $RemainingArguments ([ref]$index) '--cache-dir') }
        elseif ($argument -eq '--runtimes-root') { $RuntimesRoot = (Get-NextArgument $RemainingArguments ([ref]$index) '--runtimes-root') }
        elseif ($argument -eq '--manifest') { $ManifestPath = (Get-NextArgument $RemainingArguments ([ref]$index) '--manifest') }
        elseif ($argument -eq '--force') { $ForceDownload = $true }
        elseif ($argument.StartsWith('-')) { throw "unknown argument: $argument" }
        else { $Rids += $argument }
    }
}

if (-not $ManifestPath) { $ManifestPath = Join-Path $PSScriptRoot 'zvec-prebuilt.json' }
if (-not $CacheDir) { $CacheDir = Join-Path $script:RepoRoot '_prebuilt_cache' }
if (-not $RuntimesRoot) { $RuntimesRoot = Join-Path $script:RepoRoot 'src/Core/ZVec.NET/runtimes' }
if (-not $Python) { $Python = $env:PYTHON }

$Rids = @(ConvertTo-FlatList $Rids)
$SoftRids = @(ConvertTo-FlatList $SoftRids)
if (($SoftRids.Count -eq 0) -and $env:SOFT_RIDS) { $SoftRids = @(ConvertTo-FlatList @($env:SOFT_RIDS)) }

function Find-Python {
    param([string]$Explicit)
    $candidates = New-Object System.Collections.Generic.List[object]
    if ($Explicit) { $candidates.Add(@($Explicit)) | Out-Null }
    if ($env:PYTHON -and $env:PYTHON -ne $Explicit) { $candidates.Add(@($env:PYTHON)) | Out-Null }
    $candidates.Add(@('python')) | Out-Null
    $candidates.Add(@('python3')) | Out-Null
    $candidates.Add(@('py', '-3')) | Out-Null
    foreach ($candidate in $candidates) {
        $executable = $candidate[0]
        if (-not (Get-Command $executable -ErrorAction SilentlyContinue)) { continue }
        $prefix = @()
        if ($candidate.Count -gt 1) { $prefix = @($candidate[1..($candidate.Count - 1)]) }
        try {
            $null = & $executable @prefix '--version' 2>&1
            if ($LASTEXITCODE -eq 0) {
                return [pscustomobject]@{ Executable = $executable; Prefix = $prefix }
            }
        } catch {
            continue
        }
    }
    throw "Python 3 not found. Install Python or set PYTHON / -Python. Needed for archive extraction and binary validation."
}

function Invoke-PrebuiltTool {
    param(
        [string[]]$Arguments,
        [switch]$Capture
    )
    $invokeArguments = @($script:PythonCommand.Prefix) + @($script:ToolPath) + $Arguments
    if ($Capture) {
        $output = & $script:PythonCommand.Executable @invokeArguments 2>&1
        if ($LASTEXITCODE -ne 0) {
            throw ("zvec-prebuilt-tool.py " + ($Arguments -join ' ') + " failed:`n" + ($output -join "`n"))
        }
        return @($output | ForEach-Object { $_.ToString() })
    }
    & $script:PythonCommand.Executable @invokeArguments
    if ($LASTEXITCODE -ne 0) {
        throw ("zvec-prebuilt-tool.py " + ($Arguments -join ' ') + " failed with exit code $LASTEXITCODE")
    }
}

function Get-Sha256 {
    param([string]$Path)
    return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
}

function Get-Archive {
    param(
        [string]$Asset,
        [string]$ExpectedSha256,
        [string]$Url,
        [string]$Destination
    )
    $shaValid = $false
    if ((Test-Path -LiteralPath $Destination) -and -not $ForceDownload) {
        $cachedSha = Get-Sha256 $Destination
        if ($cachedSha -eq $ExpectedSha256) {
            Write-Host "    cache hit: $Destination"
            $shaValid = $true
        } else {
            Write-Warning "cached archive hash mismatch (expected $ExpectedSha256, got $cachedSha); re-downloading"
            Remove-Item -LiteralPath $Destination -Force
        }
    }
    if (-not $shaValid) {
        Write-Host "    downloading $Url"
        if (Get-Command curl.exe -ErrorAction SilentlyContinue) {
            & curl.exe -fsSL --retry 4 --retry-delay 2 --connect-timeout 30 -o $Destination $Url
            if ($LASTEXITCODE -ne 0) {
                if (Test-Path -LiteralPath $Destination) { Remove-Item -LiteralPath $Destination -Force }
                throw "download failed (curl exit $LASTEXITCODE): $Url"
            }
        } else {
            try {
                Invoke-WebRequest -Uri $Url -OutFile $Destination -UseBasicParsing
            } catch {
                if (Test-Path -LiteralPath $Destination) { Remove-Item -LiteralPath $Destination -Force }
                throw "download failed: $Url ($($_.Exception.Message))"
            }
        }
        $downloadedSha = Get-Sha256 $Destination
        if ($downloadedSha -ne $ExpectedSha256) {
            Remove-Item -LiteralPath $Destination -Force
            throw "ARCHIVE SHA-256 MISMATCH for $Asset (expected $ExpectedSha256, got $downloadedSha); extraction refused"
        }
        Write-Host "    archive sha256 verified: $ExpectedSha256"
    }
}

function Get-ExtractedName {
    param([string]$ExtractPath)
    return (($ExtractPath -replace '\\', '/') -split '/')[-1]
}

if ($Rids.Count -eq 0) { Show-Usage; exit 2 }

try {
    $script:PythonCommand = Find-Python $Python
    Write-Host "Python: $($script:PythonCommand.Executable) $($script:PythonCommand.Prefix -join ' ')"

    $planArguments = @('plan', '--manifest', $ManifestPath, '--rids', ($Rids -join ','))
    if ($SoftRids.Count -gt 0) {
        $planArguments += @('--soft-rids', ($SoftRids -join ','))
    }
    $planLines = Invoke-PrebuiltTool -Capture -Arguments $planArguments

    $manifest = Get-Content -LiteralPath $ManifestPath -Raw | ConvertFrom-Json
    $cacheVersionDir = Join-Path $CacheDir $manifest.cacheVersion
    New-Item -ItemType Directory -Force -Path $cacheVersionDir | Out-Null

    $plan = @()
    foreach ($line in $planLines) {
        if ($null -eq $line) { continue }
        $line = $line.ToString().TrimEnd("`r")
        if ([string]::IsNullOrWhiteSpace($line)) { continue }
        $fields = $line -split "`t"
        if ($fields.Count -ne 7) { throw "unexpected plan output: $line" }
        $plan += [pscustomobject]@{
            Rid         = $fields[0]
            Asset       = $fields[1]
            Sha256      = $fields[2]
            ExtractPath = $fields[3]
            Soft        = ($fields[4] -eq '1')
            Format      = $fields[5]
            Machine     = $fields[6]
        }
    }
    if ($plan.Count -eq 0) { throw "manifest plan returned no RIDs" }

    Write-Host ""
    Write-Host "ZVec v$($manifest.zvecVersion) prebuilt fetch: $($plan.Count) RID(s)"
    Write-Host "  manifest   : $ManifestPath"
    Write-Host "  cache      : $cacheVersionDir"
    Write-Host "  runtimes   : $RuntimesRoot"
    Write-Host ""

    $results = New-Object System.Collections.Generic.List[object]
    $failures = New-Object System.Collections.Generic.List[string]
    $licenseAssets = @{}

    foreach ($entry in $plan) {
        $rid = $entry.Rid
        Write-Host "==> $rid ($($entry.Asset))"
        $nativeDir = Join-Path (Join-Path $RuntimesRoot $rid) 'native'
        try {
            # Clean before download: a SOFT skip must leave no stale/0.7.0 native
            # behind for the Pack upload step to pick up.
            if (Test-Path -LiteralPath $nativeDir) {
                Get-ChildItem -LiteralPath $nativeDir -Force | Remove-Item -Recurse -Force
            }
            New-Item -ItemType Directory -Force -Path $nativeDir | Out-Null

            $archivePath = Join-Path $cacheVersionDir $entry.Asset
            $url = $manifest.releaseBaseUrl.TrimEnd('/') + '/' + $entry.Asset
            Get-Archive -Asset $entry.Asset -ExpectedSha256 $entry.Sha256 -Url $url -Destination $archivePath

            if (-not $licenseAssets.ContainsKey($entry.Asset)) {
                $licenseAssets[$entry.Asset] = $true
                $licenseDir = Join-Path (Join-Path $cacheVersionDir 'licenses') $entry.Asset
                $licenseLines = Invoke-PrebuiltTool -Capture -Arguments @(
                    'licenses', '--archive', $archivePath, '--extract-to', $licenseDir
                )
                foreach ($licenseLine in $licenseLines) { Write-Host "    $licenseLine" }
                if (($licenseLines | Select-Object -First 1) -like 'licenses: none*') {
                    Write-Warning "no NOTICE/LICENSE file in $($entry.Asset) (archive may ship include/ + lib/ only)"
                }
            }

            Invoke-PrebuiltTool -Arguments @(
                'extract', '--archive', $archivePath, '--extract-path', $entry.ExtractPath, '--dest-dir', $nativeDir
            )

            $expectedName = Get-ExtractedName $entry.ExtractPath
            $nativeFile = Join-Path $nativeDir $expectedName
            $validateArguments = @(
                'validate', '--rid', $rid, '--file', $nativeFile,
                '--expect-format', $entry.Format, '--expect-machine', $entry.Machine
            )
            if ($rid -eq 'android-arm64') {
                $validateArguments += @('--min-load-align', '16384')
            }
            Invoke-PrebuiltTool -Arguments $validateArguments

            $staged = @(Get-ChildItem -LiteralPath $nativeDir -Force)
            if ($staged.Count -ne 1 -or $staged[0].Name -ne $expectedName) {
                throw "unexpected staging contents in $nativeDir`: $($staged.Name -join ', ')"
            }
            $results.Add([pscustomobject]@{ Rid = $rid; Bytes = $staged[0].Length; Status = 'staged' }) | Out-Null
            Write-Host "    staged $expectedName ($($staged[0].Length) bytes)"
        } catch {
            if ($entry.Soft) {
                Write-Warning "$rid is SOFT: $($_.Exception.Message)"
                $results.Add([pscustomobject]@{ Rid = $rid; Bytes = 0; Status = 'skipped (soft)' }) | Out-Null
            } else {
                Write-Host "    ERROR: $($_.Exception.Message)" -ForegroundColor Red
                $failures.Add("$rid`: $($_.Exception.Message)") | Out-Null
                $results.Add([pscustomobject]@{ Rid = $rid; Bytes = 0; Status = 'FAILED' }) | Out-Null
            }
        }
        Write-Host ""
    }

    Write-Host "=== Summary ==="
    $results | Format-Table -AutoSize | Out-String | Write-Host

    $stagedCount = @($results | Where-Object { $_.Status -eq 'staged' }).Count
    $skippedCount = @($results | Where-Object { $_.Status -eq 'skipped (soft)' }).Count
    Write-Host "Staged: $stagedCount  Skipped (soft): $skippedCount  Failed: $($failures.Count)"

    if ($Rids.Count -eq 1 -and $Rids[0] -eq 'all' -and $skippedCount -eq 0 -and $stagedCount -ne 11) {
        Write-Host "ERROR: expected 11 prebuilt RIDs, staged $stagedCount" -ForegroundColor Red
        exit 1
    }
    if ($failures.Count -gt 0) {
        Write-Host "Non-SOFT failures:" -ForegroundColor Red
        foreach ($failure in $failures) { Write-Host "  - $failure" -ForegroundColor Red }
        exit 1
    }
    if ($skippedCount -gt 0) {
        Write-Host "SOFT RIDs skipped (allowed): $(@($results | Where-Object { $_.Status -eq 'skipped (soft)' }).Rid -join ', ')"
    }
    exit 0
} catch {
    Write-Host "ERROR: $($_.Exception.Message)" -ForegroundColor Red
    if ($_.ScriptStackTrace) { Write-Host $_.ScriptStackTrace -ForegroundColor Red }
    exit 2
}
