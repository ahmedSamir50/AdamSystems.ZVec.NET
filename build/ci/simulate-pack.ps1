#!/usr/bin/env pwsh
# Local Pack-parity simulator for the 11 hash-pinned prebuilts + optional local
# android-x64 (NDK-built). Steps: verify/fetch natives -> Windows managed tests ->
# Linux managed tests (Docker) -> pack + nupkg assertions -> clean consumers on
# win-x64, linux-x64 (glibc) and linux-musl-x64 (Alpine).
#
# Usage (from repo root):
#   powershell -NoProfile -ExecutionPolicy Bypass -File build/ci/simulate-pack.ps1
#   powershell ... -SkipLinuxManaged -SkipConsumers   # pack-only local check
#
# Exit 0 + SIMULATE_PACK_GREEN only when every non-skipped step passed.
# Exit 2 + SIMULATE_PACK_PARTIAL when a step was explicitly skipped.
# android-x64 is optional locally (no NDK): the package is then 11/12 RIDs.
# Remote Pack asserts all 12.

[CmdletBinding()]
param(
    [switch]$SkipFetch,
    [switch]$SkipWinManaged,
    [switch]$SkipLinuxManaged,
    [switch]$SkipPack,
    [switch]$SkipConsumers
)

$ErrorActionPreference = "Stop"
$Root = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
Set-Location $Root

$ManifestPath = Join-Path $Root "build/ci/zvec-prebuilt.json"
$RuntimesRoot = Join-Path $Root "src/Core/ZVec.NET/runtimes"
$ArtifactsNuget = Join-Path $Root "artifacts/nuget"
$SimFeed = Join-Path $Root "_sim_feed"
$CheckNupkg = Join-Path $Root "build/ci/check-nupkg.py"
$FetchScript = Join-Path $Root "build/ci/fetch-prebuilt-natives.ps1"

$GitBash = @(
    "C:\Program Files\Git\bin\bash.exe",
    "C:\Program Files\Git\usr\bin\bash.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1

function Write-Step([string]$Message) {
    Write-Host ""
    Write-Host "==== $Message ====" -ForegroundColor Cyan
}

function Assert-Exit0([string]$Label) {
    if ($LASTEXITCODE -ne 0) {
        throw "$Label failed with exit $LASTEXITCODE"
    }
}

function Get-NativeName([string]$Rid, $Manifest) {
    $entry = @($Manifest.rids | Where-Object { $_.rid -eq $Rid })
    if ($entry.Count -eq 0) {
        $entry = @($Manifest.sourceBuilt | Where-Object { $_.rid -eq $Rid })
    }
    if ($entry.Count -ne 1) { throw "RID $Rid is not in zvec-prebuilt.json" }
    return ($entry[0].extractPath -replace '\\', '/').Split('/')[-1]
}

$manifest = Get-Content -LiteralPath $ManifestPath -Raw | ConvertFrom-Json
$prebuiltRids = @($manifest.rids | ForEach-Object { $_.rid })
$androidRid = @($manifest.sourceBuilt)[0].rid
if ($prebuiltRids.Count -ne 11) { throw "Expected 11 prebuilt RIDs, manifest has $($prebuiltRids.Count)" }

# --- 1. Prebuilt natives ---------------------------------------------------
Write-Step "1/6 Verify/fetch 11 prebuilt natives"
if (-not $SkipFetch) {
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $FetchScript -Rids all
    Assert-Exit0 "fetch-prebuilt-natives.ps1"
} else {
    Write-Host "SkipFetch: verifying staged natives only"
}

$missing = New-Object System.Collections.Generic.List[string]
foreach ($rid in $prebuiltRids) {
    $name = Get-NativeName $rid $manifest
    $path = Join-Path $RuntimesRoot "$rid\native\$name"
    if (-not (Test-Path -LiteralPath $path)) {
        $missing.Add($rid) | Out-Null
        continue
    }
    $size = (Get-Item -LiteralPath $path).Length
    if ($size -lt 1000000) { $missing.Add("$rid (only $size bytes)") | Out-Null }
}
if ($missing.Count -gt 0) {
    throw "Missing/short prebuilt natives: $($missing -join ', ')"
}
Write-Host "Prebuilt natives OK: 11/11"

# --- 2. Optional source-built android-x64 ---------------------------------
Write-Step "2/6 android-x64 (optional locally; remote Pack requires it)"
$androidName = Get-NativeName $androidRid $manifest
$androidPath = Join-Path $RuntimesRoot "$androidRid\native\$androidName"
$androidPresent = Test-Path -LiteralPath $androidPath
if ($androidPresent) {
    $androidSize = (Get-Item -LiteralPath $androidPath).Length
    if ($androidSize -lt 1000000) { throw "android-x64 native is only $androidSize bytes" }
    & python (Join-Path $Root "build/ci/zvec-prebuilt-tool.py") validate `
        --rid $androidRid --file $androidPath --expect-format elf --expect-machine x64
    Assert-Exit0 "android-x64 ELF validation"
    Write-Host "android-x64: present ($androidSize bytes)"
} else {
    Write-Host "android-x64: absent (no local NDK build) - local package will be 11/12"
}
$localRidCount = $prebuiltRids.Count + [int]$androidPresent
Write-Host "PACK_RIDS=$localRidCount/12"

# --- 3. Windows managed ----------------------------------------------------
Write-Step "3/6 Windows managed (ZVEC_REQUIRE_NATIVE=1, net8.0)"
$winManagedOk = $false
if ($SkipWinManaged) {
    Write-Host "Skipped (-SkipWinManaged)"
} else {
    $env:ZVEC_REQUIRE_NATIVE = "1"
    try {
        & dotnet restore src/Core/ZVec.NET/ZVec.NET.csproj
        Assert-Exit0 "dotnet restore core"
        & dotnet restore testing/ZVec.NET.Tests/ZVec.NET.Tests.csproj
        Assert-Exit0 "dotnet restore tests"
        & dotnet build src/Core/ZVec.NET/ZVec.NET.csproj -c Release --no-restore
        Assert-Exit0 "dotnet build core"
        & dotnet build testing/ZVec.NET.Tests/ZVec.NET.Tests.csproj -c Release -f net8.0 --no-restore
        Assert-Exit0 "dotnet build tests net8.0"
        $native = Join-Path $Root "testing/ZVec.NET.Tests/bin/Release/net8.0/runtimes/win-x64/native/zvec_c_api.dll"
        if (-not (Test-Path -LiteralPath $native)) { throw "Missing native in test output: $native" }
        & dotnet test testing/ZVec.NET.Tests/ZVec.NET.Tests.csproj -c Release -f net8.0 --no-build --verbosity minimal
        Assert-Exit0 "dotnet test net8.0"
        $winManagedOk = $true
        Write-Host "WIN_MANAGED_OK"
    } finally {
        Remove-Item Env:ZVEC_REQUIRE_NATIVE -ErrorAction SilentlyContinue
    }
}

# --- 4. Linux managed (Docker noble) --------------------------------------
Write-Step "4/6 Linux managed Docker (sdk:10.0-noble + SDK 8/9)"
$linuxManagedOk = $false
if ($SkipLinuxManaged) {
    Write-Host "Skipped (-SkipLinuxManaged)"
} else {
    $managedSh = Join-Path $Root "build/ci/docker-linux-managed.sh"
    $raw = [System.IO.File]::ReadAllText($managedSh) -replace "`r`n", "`n" -replace "`r", "`n"
    [System.IO.File]::WriteAllText($managedSh, $raw, [System.Text.UTF8Encoding]::new($false))
    & docker run --rm --name zvec-sim-linux-managed `
        -v "${Root}:/src:ro" -w /src `
        -e ZVEC_REQUIRE_NATIVE=1 `
        mcr.microsoft.com/dotnet/sdk:10.0-noble `
        bash /src/build/ci/docker-linux-managed.sh
    Assert-Exit0 "Docker linux managed"
    $linuxManagedOk = $true
    Write-Host "LINUX_MANAGED_OK"
}

# --- 5. Pack + nupkg assertions -------------------------------------------
Write-Step "5/6 Pack + nupkg assertions"
$packOk = $false
if ($SkipPack) {
    Write-Host "Skipped (-SkipPack)"
} else {
    New-Item -ItemType Directory -Force -Path $ArtifactsNuget | Out-Null
    Get-ChildItem $ArtifactsNuget -Filter "ZVec.NET.*" -ErrorAction SilentlyContinue |
        Remove-Item -Force

    $versionJson = ((& dotnet msbuild src/Core/ZVec.NET/ZVec.NET.csproj -getProperty:Version) -join "`n").Trim()
    Assert-Exit0 "dotnet msbuild -getProperty:Version"
    if ($versionJson.StartsWith("{")) {
        $fullVersion = ($versionJson | ConvertFrom-Json).Properties.Version
    } else {
        $fullVersion = $versionJson
    }
    if (-not $fullVersion) { throw "Could not evaluate MSBuild Version" }
    $packageVersion = $fullVersion.Split('+')[0]
    Write-Host "MSBuild Version=$fullVersion package=$packageVersion"

    $commit = (& git rev-parse HEAD).Trim()
    & dotnet pack src/Core/ZVec.NET/ZVec.NET.csproj -c Release -o $ArtifactsNuget `
        "-p:RepositoryCommit=$commit" "-p:SourceRevisionId=$commit"
    Assert-Exit0 "dotnet pack"

    & python $CheckNupkg --dir $ArtifactsNuget `
        --expect-version $packageVersion --expect-commit $commit `
        --max-mib 250 --optional-rids $androidRid --min-rids $localRidCount
    Assert-Exit0 "check-nupkg.py"

    $nupkg = Get-ChildItem $ArtifactsNuget -Filter "ZVec.NET.*.nupkg" |
        Where-Object { $_.Name -notlike "*.symbols.*" } |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (-not $nupkg) { throw "No nupkg in $ArtifactsNuget" }
    $snupkg = Get-ChildItem $ArtifactsNuget -Filter "ZVec.NET.*.snupkg" | Select-Object -First 1
    if (-not $snupkg) { throw "No snupkg next to nupkg" }
    Write-Host ("Packed: " + $nupkg.Name + " size=" + $nupkg.Length + " version=" + $packageVersion)

    if (Test-Path -LiteralPath $SimFeed) { Remove-Item -Recurse -Force $SimFeed }
    New-Item -ItemType Directory -Force -Path $SimFeed | Out-Null
    Copy-Item $nupkg.FullName $SimFeed
    Copy-Item $snupkg.FullName $SimFeed
    $packOk = $true
    Write-Host "PACK_OK feed=$SimFeed"
}

# --- 6. Clean consumers ----------------------------------------------------
Write-Step "6/6 Consumers: win-x64, linux-x64 (glibc), linux-musl-x64 (Alpine)"
$consumersOk = $false
if ($SkipConsumers) {
    Write-Host "Skipped (-SkipConsumers)"
} else {
    if (-not $GitBash) { throw "Git bash not found (needed for validate-consumer.sh on Windows)" }
    $rootUnix = $Root -replace '\\', '/'
    $consumerScript = "$rootUnix/build/ci/validate-consumer.sh"
    $feedArg = "$rootUnix/_sim_feed"

    Write-Host "--- win-x64 consumer ---"
    $winNative = "$rootUnix/src/Core/ZVec.NET/runtimes/win-x64/native"
    & $GitBash -lc "set -euo pipefail; bash '$consumerScript' win-x64 '$feedArg' '$winNative'"
    Assert-Exit0 "win-x64 consumer"
    Write-Host "WIN_CONSUMER_OK"

    Write-Host "--- linux-x64 consumer (sdk:8.0-noble) ---"
    & docker run --rm --name zvec-sim-linux-consumer `
        -v "${Root}:/src" -w /src `
        mcr.microsoft.com/dotnet/sdk:8.0-noble `
        bash -lc "set -euo pipefail; bash build/ci/validate-consumer.sh linux-x64 _sim_feed src/Core/ZVec.NET/runtimes/linux-x64/native"
    Assert-Exit0 "linux-x64 consumer"
    Write-Host "LINUX_CONSUMER_OK"

    Write-Host "--- linux-musl-x64 consumer (sdk:8.0-alpine) ---"
    & docker run --rm --name zvec-sim-musl-consumer `
        -v "${Root}:/src" -w /src `
        mcr.microsoft.com/dotnet/sdk:8.0-alpine `
        sh -c "set -e; apk add --no-cache bash python3 >/dev/null; bash build/ci/validate-consumer.sh linux-musl-x64 _sim_feed src/Core/ZVec.NET/runtimes/linux-musl-x64/native"
    Assert-Exit0 "linux-musl-x64 consumer"
    Write-Host "MUSL_CONSUMER_OK"
    $consumersOk = $true
}

# --- Summary ---------------------------------------------------------------
Write-Step "Summary"
Write-Host "prebuilt=11 android_x64=$([int]$androidPresent) pack_rids=$localRidCount/12"
Write-Host "win_managed=$winManagedOk linux_managed=$linuxManagedOk pack=$packOk consumers=$consumersOk"

$skipped = $SkipWinManaged -or $SkipLinuxManaged -or $SkipPack -or $SkipConsumers
if ((-not $skipped) -and $winManagedOk -and $linuxManagedOk -and $packOk -and $consumersOk) {
    Write-Host "SIMULATE_PACK_GREEN package=$packageVersion pack_rids=$localRidCount/12" -ForegroundColor Green
    exit 0
}
if ($skipped) {
    Write-Host "SIMULATE_PACK_PARTIAL (a step was skipped; remote Pack/G7-02 must run the full matrix)" -ForegroundColor Yellow
    exit 2
}
Write-Host "SIMULATE_PACK_FAILED" -ForegroundColor Red
exit 1
