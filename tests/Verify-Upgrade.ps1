param([string]$Candidate,[string]$Version)
$ErrorActionPreference='Stop'
$base=Join-Path (Resolve-Path out) ('upgrade-'+[Guid]::NewGuid().ToString('N'))
if ((Get-Process -Name EasyVibrance -ErrorAction SilentlyContinue) -or
    (Test-Path (Join-Path $env:LOCALAPPDATA 'hongdol/EasyVibrance/recovery-v1.json'))) {
    throw 'Update integration test needs an idle application and an empty recovery queue'
}
foreach ($mode in 'success','rollback','tampered','interrupted','restart','legacy','legacy-invalid','both') {
    $root=Join-Path $base $mode
    $work=Join-Path $root '.easyvibrance-update'
    New-Item -ItemType Directory -Path $work -Force | Out-Null
    $exe=Join-Path $root 'EasyVibrance.exe'
    Copy-Item out/UpgradeFixture.exe $exe
    Copy-Item (Join-Path (Split-Path $Candidate) 'NvAPIWrapper.dll') $root
    Copy-Item out/EasyVibrance-win-x64.zip (Join-Path $root 'release.zip')
    $legacy=$mode -in 'legacy','legacy-invalid'
    $settings=Join-Path $root $(if ($legacy) { 'settings.json' } else { 'profiles.json' })
    if ($mode -eq 'both') { Set-Content -LiteralPath (Join-Path $root 'settings.json') -Value 'invalid, superseded' -Encoding ASCII }
    $data=if($mode -in 'rollback','legacy-invalid') { 'invalid test profile' } else { '{"autoUpdates":false,"autoApply":false,"minimizeOnStart":true,"games":[{"process":"EVFixtureNoMatch","presets":[{"name":"one","saturation":22,"effects":8}]}]}' }
    Set-Content -LiteralPath $settings -Value $data -Encoding ASCII
    Set-Content -LiteralPath (Join-Path $root 'README.md') -Value 'old readme' -Encoding ASCII
    $original=(Get-FileHash $settings).Hash
    $backup=Join-Path $root 'profiles.json.bak'
    Set-Content -LiteralPath $backup -Value 'pre-existing backup' -Encoding ASCII
    $backupHash=(Get-FileHash $backup).Hash
    $launch=$exe
    if ($mode -eq 'interrupted') {
        $launch=Join-Path $root 'InterruptHost.exe'
        Copy-Item out/UpgradeFixture.exe $launch
    }
    $process=Start-Process $launch -ArgumentList '--fixture',$Version,$mode -WindowStyle Hidden -PassThru
    if (!$process.WaitForExit(15000)) { throw "Timed out in $mode" }
    if ($mode -eq 'interrupted') {
        if ($process.ExitCode -ne 53 -or !(Test-Path (Join-Path $work 'installing')) -or
            (Get-FileHash $exe).Hash -ne (Get-FileHash $Candidate).Hash) { throw 'Did not interrupt a real install' }
        $recover=Start-Process $exe -WindowStyle Hidden -PassThru
        if (!$recover.WaitForExit(15000) -or $recover.ExitCode -ne 0) { throw 'Startup recovery failed' }
    } elseif ($process.ExitCode -ne 0) { throw "Fixture failed $mode ($($process.ExitCode))" }
    $until=[DateTime]::UtcNow.AddSeconds(50)
    do {
        Start-Sleep -Milliseconds 150
        $failed=Test-Path (Join-Path $work 'failed')
        $pending=Test-Path (Join-Path $work 'EasyVibrance-win-x64.zip')
    } while (!$failed -and $pending -and [DateTime]::UtcNow -lt $until)
    if ($failed -ne ($mode -in 'rollback','tampered','interrupted','legacy-invalid') -or ($pending -and !$failed)) { throw "Unexpected installation outcome $mode" }
    $expected=if($failed) { 'out/UpgradeFixture.exe' } else { $Candidate }
    if ((Get-FileHash $exe).Hash -ne (Get-FileHash $expected).Hash -or (Get-FileHash $settings).Hash -ne $original -or
        (Test-Path (Join-Path $work 'installing'))) { throw "Unexpected executable, profile or journal $mode" }
    if ((Get-FileHash $backup).Hash -ne $backupHash -or ($legacy -and (Test-Path (Join-Path $root 'profiles.json')))) {
        throw "Startup probe wrote profile data in $mode"
    }
    if ($mode -eq 'both' -and (Get-Content -LiteralPath (Join-Path $root 'settings.json')) -ne 'invalid, superseded') {
        throw 'Superseded import was changed'
    }
    if ($failed -and (Get-Content (Join-Path $root 'README.md')) -ne 'old readme') { throw 'Rollback incomplete' }
    if ($failed -and (Test-Path (Join-Path $root 'notices/Components.md'))) { throw 'Rollback left new files behind' }
    if ($mode -eq 'interrupted') {
        $receipt=Join-Path $root 'restarted'
        while (!(Test-Path $receipt) -and [DateTime]::UtcNow -lt $until) { Start-Sleep -Milliseconds 100 }
        if ((Get-Content -LiteralPath $receipt) -ne 'previous' -or
            (Get-Content (Join-Path $work 'failed')) -ne 'Interrupted') { throw 'Previous version did not restart after recovery' }
    }
    if ($mode -in 'tampered','rollback','legacy-invalid') {
        $failure=Get-Content (Join-Path $work 'failed')
        if ($failure[1] -ne "v$(([version]$Version).ToString(3))") { throw 'Missing failed version' }
    }
    if ($mode -eq 'tampered' -and $failure[0] -ne 'InvalidDataException') {
        throw 'Tampered archive was not rejected by the installer'
    }
    if ($mode -eq 'restart') {
        $child=$null
        try {
            while (!$child -and [DateTime]::UtcNow -lt $until) {
                Start-Sleep -Milliseconds 100
                $child=Get-Process -Name EasyVibrance -ErrorAction SilentlyContinue |
                    Where-Object { $_.Path -eq $exe } | Select-Object -First 1
            }
            if (!$child -or !$child.WaitForInputIdle(10000) -or $child.WaitForExit(2000)) { throw 'Candidate restart failed' }
            if ((Get-FileHash $settings).Hash -ne $original) { throw 'Profile changed during restart' }
        } finally {
            if ($child -and !$child.HasExited -and $child.Path -eq $exe) {
                $child.Kill()
                if (!$child.WaitForExit(5000)) { throw 'Test instance did not exit' }
            }
        }
    }
    Write-Output "PASS update $mode with original profile intact"
}
