# PowerShell 7, Windows. Observe a running game. This script never launches
# a game, changes its settings or stops another program / trace session.
[CmdletBinding()]
param(
    [ValidatePattern('^[\p{L}\p{N}_][\p{L}\p{N}_. +()-]*$')][string]$Game='EscapeFromTarkov',
    [string]$BuildPath,
    [switch]$OffVsCandidate,
    [ValidateSet('Off','Baseline','Candidate')][string]$Variant='Off',
    [ValidateSet('Steady','Switch')][string]$Phase='Steady',
    [string]$PresentMon="$env:ProgramFiles\NVIDIA Corporation\FrameViewSDK\bin\PresentMon_x64.exe",
    [string]$Folder=(Join-Path $PSScriptRoot '..\out\bench'),
    [switch]$Summary,
    [switch]$SelfTest
)
$ErrorActionPreference='Stop'

function Get-FrameResult([double[]]$Intervals) {
    if ($Intervals.Count -lt 100 -or ($Intervals | Where-Object { !($_ -gt 0) -or [double]::IsInfinity($_) })) {
        throw 'Insufficient or invalid frame times'
    }
    [Array]::Sort($Intervals)
    $n=$Intervals.Count
    $k=[int][Math]::Ceiling($n/100.0)
    $sum=($Intervals | Measure-Object -Sum).Sum
    $slow=($Intervals[($n-$k)..($n-1)] | Measure-Object -Sum).Sum
    [pscustomobject]@{
        Frames=$n
        Seconds=$sum/1000
        MeanFPS=1000*$n/$sum
        Low1=1000*$k/$slow
        P99ms=$Intervals[[int][Math]::Ceiling(.99*$n)-1]
        Over50ms=@($Intervals | Where-Object { $_ -gt 50 }).Count
    }
}
function Get-Median([double[]]$Values) {
    [Array]::Sort($Values)
    $i=[int][Math]::Floor($Values.Count/2)
    if ($Values.Count%2) { return $Values[$i] }
    return ($Values[$i-1]+$Values[$i])/2
}
function Get-Comparison($Runs,[bool]$Pair=$false) {
    $variants=if ($Pair) { 'Off','Candidate' } else { 'Off','Baseline','Candidate' }
    $Runs=@($Runs | Where-Object { $_.Variant -in $variants })
    $rows=foreach ($v in $variants) {
        $set=@($Runs | Where-Object Variant -eq $v)
        if ($set.Count -lt 3) { throw "Need at least three runs per variant. $v has $($set.Count)" }
        if (@($set.ExeHash | Sort-Object -Unique).Count -ne 1) { throw "Different binaries in $v" }
        [pscustomobject]@{
            Variant=$v; N=$set.Count; FPS=Get-Median $set.MeanFPS; Low=Get-Median $set.Low1
            P99=Get-Median $set.P99ms; Over50=Get-Median $set.Over50ms; CpuPct=Get-Median $set.CpuPct
        }
    }
    if (@($Runs | Where-Object Variant -ne 'Off' | Select-Object -ExpandProperty Colors -Unique).Count -ne 1) {
        throw 'Preset values differ between runs'
    }
    $off=$rows[0]
    $test=$rows[-1]
    $decision='PASS'
    if ($test.FPS -lt .99*$off.FPS -or $test.Low -lt .97*$off.Low -or $test.P99 -gt $off.P99+.5) {
        $decision='REVIEW'
    }
    foreach ($sample in ($Runs | Where-Object Variant -eq 'Off')) {
        if ([Math]::Abs($sample.MeanFPS-$off.FPS) -gt .01*$off.FPS -or
            [Math]::Abs($sample.Low1-$off.Low) -gt .03*$off.Low -or
            [Math]::Abs($sample.P99ms-$off.P99) -gt .5) { $decision='INCONCLUSIVE' }
    }
    [pscustomobject]@{ Metrics=$rows; Decision=$decision }
}

if ($SelfTest) {
    $result=Get-FrameResult ((@(10.0)*99)+@(60.0))
    if ($result.P99ms -ne 10 -or $result.Over50ms -ne 1 -or [Math]::Abs($result.Low1-1000/60) -gt .001 -or
        [Math]::Abs($result.MeanFPS-100000/1050) -gt .001) { throw 'Frame metrics error' }
    $runs=foreach($v in 'Off','Baseline','Candidate') {
        foreach($i in 1..3) { [pscustomobject]@{Variant=$v; MeanFPS=100; Low1=80; P99ms=12; Over50ms=0; CpuPct=0; ExeHash=$v; Colors='same'} }
    }
    if ((Get-Comparison $runs).Decision -ne 'PASS') { throw 'Median comparison failed' }
    $pair=Get-Comparison @($runs | Where-Object Variant -ne 'Baseline') $true
    if ($pair.Decision -ne 'PASS' -or $pair.Metrics.Count -ne 2) { throw 'Off/candidate comparison failed' }
    $runs[6].Low1=$runs[7].Low1=70
    if ((Get-Comparison $runs).Decision -ne 'REVIEW') { throw 'Regression missed' }
    $runs[0].P99ms=15
    if ((Get-Comparison $runs).Decision -ne 'INCONCLUSIVE') { throw 'Baseline noise missed' }
    Write-Output 'PASS synthetic frame metrics and three verdicts'
    return
}

$Game=$Game.Trim() -replace '\.exe$',''
$dir=Join-Path $Folder "$Game\$Phase"
if ($Summary) {
    $runs=Get-ChildItem -LiteralPath $dir -Filter '*.json' | ForEach-Object { Get-Content $_.FullName -Raw | ConvertFrom-Json }
    $result=Get-Comparison $runs $OffVsCandidate.IsPresent
    $result.Metrics | Format-Table
    "Frame thresholds $($result.Decision). Inspect transition spikes and check scene consistency separately."
    return
}
if ($OffVsCandidate) { throw '-OffVsCandidate is a summary option only' }
if (!(Test-Path -LiteralPath $PresentMon)) { throw 'PresentMon not found' }
if (Get-Process -Name tarkov-settings,vibranceGUI -ErrorAction SilentlyContinue) { throw 'Close other color utilities first' }
$target=@(Get-Process -Name $Game)
if ($target.Count -ne 1) { throw "Expected exactly one running $Game process" }
$gameId=$target[0].Id
$apps=@(Get-Process -Name EasyVibrance -ErrorAction SilentlyContinue)
if (($Variant -eq 'Off') -ne ($apps.Count -eq 0)) { throw 'Incorrect app state' }
$hash='none'
$colors='none'
if ($apps.Count) {
    $paths=@($apps.Path | Sort-Object -Unique)
    if ($paths.Count -ne 1) { throw 'Multiple EasyVibrance installations running' }
    $hash=(Get-FileHash -LiteralPath $paths[0]).Hash
    $config=Get-Content -LiteralPath (Join-Path (Split-Path $paths[0]) 'profiles.json') -Raw | ConvertFrom-Json
    $profile=$config.games | Where-Object process -eq $Game
    if (!$profile -or $config.autoApply -eq $false) { throw 'Profile missing or automatic application disabled' }
    $look=$profile.presets[[int]$profile.selected]
    $colors=@($look.brightness,$look.contrast,$look.gamma,$look.saturation) -join ','
    if ($look.monitors -and $look.monitors.mode -ne 'primary') {
        $colors+='|'+($look.monitors | ConvertTo-Json -Depth 6 -Compress)
    }
    if ($null -ne $look.effects -and $look.effects -ne 15) {
        throw 'Use the same four enabled adjustments for a comparable baseline'
    }
    $expected=if ($BuildPath) { (Get-FileHash -LiteralPath $BuildPath).Hash }
              elseif ($Variant -eq 'Baseline') { 'F51A90A7B725DC96AB24BD81CF0A73E16133037B469B2A27A8E44531AF7CEA00' }
              else { (Get-FileHash (Join-Path $PSScriptRoot '..\out\staging\EasyVibrance.exe')).Hash }
    if ($hash -ne $expected) { throw 'Unexpected application build' }
}
if (!('EVFrameWindow' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class EVFrameWindow {
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
    public static int Active() { int pid; GetWindowThreadProcessId(GetForegroundWindow(),out pid); return pid; }
}
'@
}
New-Item -ItemType Directory -Force -Path $dir | Out-Null
$prefix=Join-Path (Resolve-Path $dir) ("{0}-{1:yyyyMMdd-HHmmss}" -f $Variant,(Get-Date))
Write-Output "Focus $Game within 20 seconds and keep the same scene active. The capture takes 122 seconds."
$until=[DateTime]::UtcNow.AddSeconds(20)
while ([EVFrameWindow]::Active() -ne $gameId) {
    if ([DateTime]::UtcNow -gt $until) { throw 'Game did not gain focus' }
    Start-Sleep -Milliseconds 250
}
Start-Sleep -Seconds 5
$journal=Join-Path $env:LOCALAPPDATA 'hongdol\EasyVibrance\recovery-v1.json'
if ((Test-Path $journal) -ne ($Variant -ne 'Off')) { throw 'Display activation does not match requested variant' }
$token=[Guid]::NewGuid().ToString('N')
$arguments="--session_name EV$token --process_id $gameId --timed 122 --terminate_after_timed --v1_metrics --no_track_input --no_track_gpu --no_console_stats --output_file "+[char]34+"$prefix.csv"+[char]34
$apps=@(Get-Process -Name EasyVibrance -ErrorAction SilentlyContinue)
if (($Variant -eq 'Off') -ne ($apps.Count -eq 0)) { throw 'App state changed before capture' }
$cpu0=($apps | Measure-Object CPU -Sum).Sum
$clock=[Diagnostics.Stopwatch]::StartNew()
$capture=Start-Process -FilePath $PresentMon -ArgumentList $arguments -PassThru -WindowStyle Hidden -RedirectStandardError "$prefix.err"
$valid=$true
while (!$capture.WaitForExit(500)) {
    if ([EVFrameWindow]::Active() -ne $gameId) { $valid=$false }
    if ($clock.Elapsed.TotalSeconds -gt 150) { throw "Capture timeout. Inspect PresentMon PID $($capture.Id)." }
}
$elapsed=$clock.Elapsed.TotalSeconds
if ($capture.ExitCode -ne 0) { throw "PresentMon failed ($($capture.ExitCode)). Check ETW permissions and $prefix.err" }
$end=@(Get-Process -Name EasyVibrance -ErrorAction SilentlyContinue)
if (!$valid -or (($apps.Id | Sort-Object) -join ',') -ne (($end.Id | Sort-Object) -join ',') -or
    (Test-Path $journal) -ne ($Variant -ne 'Off')) { throw 'Lost focus or app state changed. Discarding run.' }
$cpu=(($end | Measure-Object CPU -Sum).Sum-$cpu0)*100/($elapsed*[Environment]::ProcessorCount)
$chain=Import-Csv "$prefix.csv" | Where-Object ProcessID -eq $gameId |
    Group-Object SwapChainAddress | Sort-Object Count -Descending | Select-Object -First 1
$frames=@($chain.Group | ForEach-Object { [double]::Parse($_.MsBetweenPresents,[Globalization.CultureInfo]::InvariantCulture) })
if ($frames.Count -lt 101) { throw 'Missing frame data' }
$result=Get-FrameResult $frames[1..($frames.Count-1)]
if ($result.Seconds -lt 120 -or $result.Seconds -gt 125) { throw 'Not a complete 120 second capture' }
$result | Add-Member -NotePropertyMembers @{ Variant=$Variant; Game=$Game; Phase=$Phase; CpuPct=$cpu; ExeHash=$hash; Colors=$colors }
$result | ConvertTo-Json | Set-Content "$prefix.json"
$result
