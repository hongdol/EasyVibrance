# PowerShell 7 on Windows. Keep resource sampling separate from PresentMon so
# queries against the Windows GPU counters cannot perturb a frame comparison.
[CmdletBinding()]
param(
    [ValidateRange(3,3600)][int]$Seconds=30,
    [ValidateSet('EasyVibrance','Checks')][string]$ProcessName='EasyVibrance',
    [switch]$SelfTest
)
$ErrorActionPreference='Stop'

function Get-GpuUsage($Counters,[int[]]$Ids) {
    # Different processes may share an engine. Sum by engine first, then use
    # the busiest engine, never the sum of independent 3D/copy/video engines.
    $engines=@{}
    foreach ($c in $Counters) {
        if ($c.Name -notmatch '^pid_(\d+)_(luid_.+)$' -or $Ids -notcontains [int]$Matches[1] -or
            $null -eq $c.UtilizationPercentage) { continue }
        $engines[$Matches[2]]+=[double]$c.UtilizationPercentage
    }
    if ($engines.Count) { return ($engines.Values | Measure-Object -Maximum).Maximum }
}
function Get-Group {
    $apps=@(Get-Process -Name $ProcessName)
    if (!$apps.Count -or @($apps.Path | Sort-Object -Unique).Count -ne 1) {
        throw 'Start a single installation before sampling.'
    }
    return $apps
}
function Get-Identity($Group) {
    return (($Group | ForEach-Object { "$($_.Id)/$($_.StartTime.Ticks)" } | Sort-Object) -join ',')
}

if ($SelfTest) {
    $mock=@(
        [pscustomobject]@{Name='pid_3_luid_A'; UtilizationPercentage=5},
        [pscustomobject]@{Name='pid_4_luid_A'; UtilizationPercentage=2},
        [pscustomobject]@{Name='pid_3_luid_B'; UtilizationPercentage=6},
        [pscustomobject]@{Name='pid_33_luid_A'; UtilizationPercentage=93}
    )
    if ((Get-GpuUsage $mock @(3,4)) -ne 7 -or $null -ne (Get-GpuUsage $mock @(8))) {
        throw 'GPU attribution or missing counters error'
    }
    $mock[0].UtilizationPercentage=0
    if ($null -eq (Get-GpuUsage $mock[0] @(3))) { throw 'Measured zero must remain available' }
    'PASS GPU engine aggregation, PID filtering and unavailable counters'
    return
}
$initial=@(Get-Group)
$identity=Get-Identity $initial
$cpu=($initial | Measure-Object CPU -Sum).Sum
$clock=[Diagnostics.Stopwatch]::StartNew()
$gpuAvailable=$true
$memoryAvailable=$true
$samples=do {
    Start-Sleep -Milliseconds 1000
    $gpu=$dedicated=$shared=$null
    if ($gpuAvailable) {
        try {
            $counters=Get-CimInstance -ClassName Win32_PerfFormattedData_GPUPerformanceCounters_GPUEngine -OperationTimeoutSec 3
            $gpu=Get-GpuUsage $counters $initial.Id
        } catch { $gpuAvailable=$false }
    }
    if ($memoryAvailable) {
        try {
            $mem=@(Get-CimInstance -ClassName Win32_PerfFormattedData_GPUPerformanceCounters_GPUProcessMemory -OperationTimeoutSec 3 |
                Where-Object { $_.Name -match '^pid_(\d+)_luid_' -and $initial.Id -contains [int]$Matches[1] })
            if ($mem.Count) {
                $dedicated=($mem | Measure-Object DedicatedUsage -Sum).Sum/1MB
                $shared=($mem | Measure-Object SharedUsage -Sum).Sum/1MB
            }
        } catch { $memoryAvailable=$false }
    }
    $apps=@(Get-Group)
    if ((Get-Identity $apps) -ne $identity) { throw 'App or watcher changed during sampling. Retry once stable.' }
    [pscustomobject]@{
        WSsumMiB=($apps | Measure-Object WorkingSet64 -Sum).Sum/1MB
        PrivateMiB=($apps | Measure-Object PrivateMemorySize64 -Sum).Sum/1MB
        GPU=$gpu; Dedicated=$dedicated; Shared=$shared
    }
} while ($clock.Elapsed.TotalSeconds -lt $Seconds)
$duration=$clock.Elapsed.TotalSeconds
$cpu=($apps | Measure-Object CPU -Sum).Sum-$cpu
function Get-Stat($Name,$Metric) {
    $values=@($samples | Where-Object { $null -ne $_.$Name } | ForEach-Object { $_.$Name })
    if ($values.Count) { return [math]::Round(($values | Measure-Object -Average -Maximum).$Metric,3) }
    return 'N/A'
}
[pscustomobject]@{
    Seconds=[math]::Round($duration,2); Processes=$apps.Count; Samples=$samples.Count
    CPUpercent=[math]::Round(100*$cpu/($duration*[Environment]::ProcessorCount),4)
    WSsumMeanMiB=Get-Stat WSsumMiB Average
    WSsumMaxMiB=Get-Stat WSsumMiB Maximum
    PrivateMeanMiB=Get-Stat PrivateMiB Average
    PrivateMaxMiB=Get-Stat PrivateMiB Maximum
    GpuSamples=@($samples | Where-Object { $null -ne $_.GPU }).Count
    GpuBusiestMeanPercent=Get-Stat GPU Average
    GpuBusiestMaxPercent=Get-Stat GPU Maximum
    GpuDedicatedMaxMiB=Get-Stat Dedicated Maximum
    GpuSharedMaxMiB=Get-Stat Shared Maximum
}
