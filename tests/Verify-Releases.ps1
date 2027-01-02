param(
    [string]$Cache = 'out/previous-releases',
    [string]$Package = 'out/EasyVibrance-win-x64.zip',
    [string]$Notes = 'out/release-notes.md',
    [switch]$Live
)
$ErrorActionPreference='Stop'
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    if (!(Test-Path -LiteralPath 'out/tests/Checks.exe') -or !(Test-Path -LiteralPath $Package)) {
        throw 'Build the checks and the candidate ZIP first.'
    }
    if ((Get-Process -Name EasyVibrance -ErrorAction SilentlyContinue) -or
        (Test-Path (Join-Path $env:LOCALAPPDATA 'hongdol/EasyVibrance/recovery-v1.json'))) {
        throw 'Previous-version checks require an idle app and an empty recovery queue.'
    }
    New-Item -ItemType Directory -Path $Cache -Force | Out-Null
    $pins=Get-Content -LiteralPath tests/PublishedVersions.txt
    foreach ($line in $pins) {
        if ($line -cnotmatch '^(v\d+\.\d+\.\d+) ([0-9a-f]{64})$') { throw 'Invalid release pin' }
        $tag=$Matches[1]
        $hash=$Matches[2]
        $file=Join-Path $Cache "$tag.zip"
        if (!(Test-Path -LiteralPath $file)) {
            $uri="https://github.com/hongdol/EasyVibrance/releases/download/$tag/EasyVibrance-win-x64.zip"
            $temp=Join-Path $Cache ([Guid]::NewGuid().ToString('N')+'.part')
            try {
                Invoke-WebRequest -Uri $uri -OutFile $temp -UseBasicParsing -TimeoutSec 60 -MaximumRetryCount 2 -RetryIntervalSec 2
                if ((Get-FileHash -LiteralPath $temp).Hash -ne $hash) { throw "Release checksum mismatch for $tag" }
                Move-Item -LiteralPath $temp -Destination $file
            } finally {
                if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp }
            }
        }
        if ((Get-FileHash -LiteralPath $file).Hash -ne $hash) { throw "Unexpected cached archive for $tag" }
    }
    $source=if ($Live) { 'live' } else { (Resolve-Path -LiteralPath $Notes).Path }
    & ./out/tests/Checks.exe previous (Resolve-Path -LiteralPath $Cache).Path (Resolve-Path -LiteralPath $Package).Path $source
    if ($LASTEXITCODE) { throw 'A published updater did not complete the upgrade checks.' }
} finally { Pop-Location }
