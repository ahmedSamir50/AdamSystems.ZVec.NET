# G2 script smoke tests (PowerShell).
# Run from repo root:
#   powershell -NoProfile -File build/ci/tests/test-fetch-prebuilt.ps1
$ErrorActionPreference = 'Stop'
$repo = Resolve-Path (Join-Path $PSScriptRoot '..\..\..')
$script = Join-Path $repo 'build\ci\fetch-prebuilt-natives.ps1'
$manifest = Join-Path $repo 'build\ci\zvec-prebuilt.json'
$cache = Join-Path $repo '_prebuilt_cache'
$runtimes = Join-Path $repo 'src\Core\ZVec.NET\runtimes'

function Invoke-Fetch {
    param([string[]]$Arguments)
    $output = & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $script @Arguments 2>&1
    $code = $LASTEXITCODE
    $text = ($output | ForEach-Object { $_.ToString() }) -join "`n"
    return [pscustomobject]@{ Code = $code; Text = $text }
}

function Assert-True([bool]$Condition, [string]$Message) {
    if (-not $Condition) { throw "ASSERT FAILED: $Message" }
}

Write-Host '== cache hit / subset =='
$r = Invoke-Fetch @('-Rids', 'win-x64')
Assert-True ($r.Code -eq 0) "cache-hit exit=$($r.Code): $($r.Text)"
Assert-True (Test-Path (Join-Path $runtimes 'win-x64\native\zvec_c_api.dll')) 'win-x64 native missing'
Assert-True ($r.Text -cnotmatch 'FAILED') 'cache-hit reported failure'
Assert-True ($r.Text -cmatch 'RESULT: PASS') 'cache-hit did not report PASS'

Write-Host '== stale runtimes tree is cleaned before extract =='
$tempClean = Join-Path $env:TEMP ("zvec-g2t-clean-" + [guid]::NewGuid().ToString('N'))
$staleDir = Join-Path $tempClean 'runtimes\win-x64\native'
New-Item -ItemType Directory -Force -Path $staleDir | Out-Null
Set-Content -LiteralPath (Join-Path $staleDir 'stale.txt') -Value 'stale'
Set-Content -LiteralPath (Join-Path $staleDir 'zvec_c_api.dll') -Value 'stale'
$cleanRoot = Join-Path $tempClean 'runtimes'
$r = Invoke-Fetch @('-Rids', 'win-x64', '-RuntimesRoot', $cleanRoot)
Assert-True ($r.Code -eq 0) "clean-run exit=$($r.Code): $($r.Text)"
Assert-True (-not (Test-Path (Join-Path $staleDir 'stale.txt'))) 'stale file survived clean-before-extract'
Assert-True ((Get-Item (Join-Path $staleDir 'zvec_c_api.dll')).Length -gt 1000000) 'native was not replaced'
Remove-Item -LiteralPath $tempClean -Recurse -Force

Write-Host '== unknown RID exits 2 =='
$r = Invoke-Fetch @('-Rids', 'does-not-exist')
Assert-True ($r.Code -eq 2) "unknown-rid exit=$($r.Code): $($r.Text)"

Write-Host '== corrupt archive hash exits 1 =='
$temp = Join-Path $env:TEMP ("zvec-g2t-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $temp | Out-Null
$asset = 'zvec-sdk-windows-amd64.zip'
Set-Content -LiteralPath (Join-Path $temp $asset) -Value 'not a zip' -NoNewline
$baseUrl = 'file:///' + ($temp -replace '\\', '/')
$data = Get-Content -LiteralPath $manifest -Raw | ConvertFrom-Json
$data.releaseBaseUrl = $baseUrl
$data.cacheVersion = 'g2t'
$data.archives.$asset.sha256 = '0' * 64
$rid = @($data.rids | Where-Object { $_.rid -eq 'win-x64' })
$rid[0].sha256 = '0' * 64
$data.rids = $rid
$data.prebuiltRidCount = 1
$tempManifest = Join-Path $temp 'manifest.json'
$data | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath $tempManifest -Encoding utf8
$tempCache = Join-Path $temp 'cache'
$tempRuntimes = Join-Path $temp 'runtimes'
$r = Invoke-Fetch @('-ManifestPath', $tempManifest, '-CacheDir', $tempCache, '-Rids', 'win-x64', '-RuntimesRoot', $tempRuntimes)
Assert-True ($r.Code -eq 1) "corrupt exit=$($r.Code): $($r.Text)"
Assert-True ($r.Text -match 'SHA-256 MISMATCH') 'corrupt hash message missing'

Write-Host '== soft RID skips, exits 0, and removes stale native =='
$staleDir = Join-Path $tempRuntimes 'win-x64\native'
New-Item -ItemType Directory -Force -Path $staleDir | Out-Null
Set-Content -LiteralPath (Join-Path $staleDir 'zvec_c_api.dll') -Value 'stale-0.7.0'
$r = Invoke-Fetch @('-ManifestPath', $tempManifest, '-CacheDir', $tempCache, '-Rids', 'win-x64', '-SoftRids', 'win-x64', '-RuntimesRoot', $tempRuntimes)
Assert-True ($r.Code -eq 0) "soft exit=$($r.Code): $($r.Text)"
Assert-True ($r.Text -match 'skipped \(soft\)') 'soft skip message missing'
Assert-True (-not (Test-Path (Join-Path $staleDir 'zvec_c_api.dll'))) 'stale native survived a SOFT skip'

Remove-Item -LiteralPath $temp -Recurse -Force
Write-Host 'G2T_PS_OK'
