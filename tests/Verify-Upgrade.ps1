param([string]$Candidate,[string]$Version)
$ErrorActionPreference='Stop'
$base=Join-Path (Resolve-Path out) ('upgrade-'+[Guid]::NewGuid().ToString('N'))
foreach ($mode in 'success','rollback') {
    $root=Join-Path $base $mode
    $work=Join-Path $root '.easyvibrance-update'
    New-Item -ItemType Directory -Path $work -Force | Out-Null
    $exe=Join-Path $root 'EasyVibrance.exe'
    Copy-Item out/UpgradeFixture.exe $exe
    Copy-Item (Join-Path (Split-Path $Candidate) 'NvAPIWrapper.dll') $root
    Copy-Item out/EasyVibrance-win-x64.zip $work
    $settings=Join-Path $root 'profiles.json'
    $data=if($mode -eq 'rollback') { 'invalid test profile' } else { '{"games":[{"process":"Example","presets":[{"name":"one","saturation":22,"effects":8}]}]}' }
    Set-Content -LiteralPath $settings -Value $data -Encoding ASCII
    Set-Content -LiteralPath (Join-Path $root 'README.md') -Value 'old readme' -Encoding ASCII
    $original=(Get-FileHash $settings).Hash
    $process=Start-Process $exe -ArgumentList '--fixture',$Version -WindowStyle Hidden -PassThru
    if (!$process.WaitForExit(15000) -or $process.ExitCode -ne 0) { throw "Fixture failed $mode" }
    $until=[DateTime]::UtcNow.AddSeconds(50)
    do {
        Start-Sleep -Milliseconds 150
        $failed=Test-Path (Join-Path $work 'failed')
        $pending=Test-Path (Join-Path $work 'EasyVibrance-win-x64.zip')
    } while (!$failed -and $pending -and [DateTime]::UtcNow -lt $until)
    if ($failed -ne ($mode -eq 'rollback') -or ($pending -and !$failed)) { throw "Unexpected installation outcome $mode" }
    $expected=if($failed) { 'out/UpgradeFixture.exe' } else { $Candidate }
    if ((Get-FileHash $exe).Hash -ne (Get-FileHash $expected).Hash -or (Get-FileHash $settings).Hash -ne $original -or
        (Test-Path (Join-Path $work 'installing'))) { throw "Unexpected executable, profile or journal $mode" }
    if ($failed -and (Get-Content (Join-Path $root 'README.md')) -ne 'old readme') { throw 'Rollback incomplete' }
    if ($failed -and (Test-Path (Join-Path $root 'notices/Components.md'))) { throw 'Rollback left new files behind' }
    Write-Output "PASS update $mode with original profile intact"
}
