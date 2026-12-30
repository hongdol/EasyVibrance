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
    [string]$CsvPath,
    [string]$ReplayPath,
    [ValidateRange(0,300)][int]$WarmupSeconds=5,
    [ValidateRange(0,300)][int]$ReplaySeconds=0,
    [int]$GamePid,
    [long]$QpcFrequency=[Diagnostics.Stopwatch]::Frequency,
    [long[]]$SwitchTicks=@(),
    [switch]$Summary,
    [switch]$SelfTest
)
$ErrorActionPreference='Stop'

function Get-FrameResult([double[]]$Intervals) {
    if ($Intervals.Count -lt 100) { throw 'Insufficient frame times' }
    $Intervals=$Intervals.Clone()
    [Array]::Sort($Intervals)
    # Array.Sort orders NaN before all numbers. The extrema suffice to
    # reject non-positive and non-finite samples without a per-frame pipeline.
    if (!($Intervals[0] -gt 0) -or ![double]::IsFinite($Intervals[-1])) { throw 'Invalid frame times' }
    $n=$Intervals.Count
    $k=[int][Math]::Ceiling($n/100.0)
    $sum=[Linq.Enumerable]::Sum($Intervals)
    if (![double]::IsFinite($sum)) { throw 'Frame duration overflow' }
    $tail=[double[]]::new($k)
    [Array]::Copy($Intervals,$n-$k,$tail,0,$k)
    $slow=[Linq.Enumerable]::Sum($tail)
    # First interval strictly above 50 ms, including when many equal 50.
    $lo=0
    $hi=$n
    while ($lo -lt $hi) {
        $mid=($lo+$hi) -shr 1
        if ($Intervals[$mid] -le 50) { $lo=$mid+1 } else { $hi=$mid }
    }
    [pscustomobject]@{
        Frames=$n
        Seconds=$sum/1000
        MeanFPS=1000*$n/$sum
        Low1=1000*$k/$slow
        MeanMs=$sum/$n
        P95ms=$Intervals[[int][Math]::Ceiling(.95*$n)-1]
        P999ms=$Intervals[[int][Math]::Ceiling(.999*$n)-1]
        MaxMs=$Intervals[-1]
        P99ms=$Intervals[[int][Math]::Ceiling(.99*$n)-1]
        Over50ms=$n-$lo
    }
}
function Get-Median([double[]]$Values) {
    [Array]::Sort($Values)
    $i=[int][Math]::Floor($Values.Count/2)
    if ($Values.Count%2) { return $Values[$i] }
    return ($Values[$i-1]+$Values[$i])/2
}
# QPCTime in --v1_metrics --qpc_time is the end of msBetweenPresents.
# Include the frame straddling the switch in the AFTER window only.
function Get-SwitchWindows([long[]]$Ticks,[double[]]$Ms,[long[]]$Events,[long]$Frequency,[long[]]$Returned) {
    $half=[long]($Frequency/2)
    $last=$null
    foreach ($eventTick in $Events) {
        if ($eventTick -lt $Ticks[0] -or $eventTick -gt $Ticks[-1]) { continue }
        if ($eventTick-$half -lt $Ticks[0] -or $eventTick+$half -gt $Ticks[-1] -or
            ($null -ne $last -and $eventTick-$last -lt $Frequency)) {
            throw 'Incomplete or overlapping switch windows. Leave a second between changes and at each edge.'
        }
        $last=$eventTick
        $index=[Array]::BinarySearch($Ticks,$eventTick)
        if ($index -lt 0) { $index=-bnot $index }
        # Ms[i] spans Ticks[i]..Ticks[i+1]. Include the frame spanning
        # each outer edge, and count the switch frame only once.
        $start=[Array]::BinarySearch($Ticks, [long]($eventTick-$half))
        $end=[Array]::BinarySearch($Ticks, [long]($eventTick+$half))
        if ($start -lt 0) { $start=-bnot $start }
        if ($end -lt 0) { $end=-bnot $end }
        $start=[Math]::Max(1,$start)
        if ($index -le $start -or $end -lt $index) { throw 'Missing frames near switch' }
        $left=[double[]]::new($index-$start)
        $right=[double[]]::new($end-$index+1)
        [Array]::Copy($Ms,$start-1,$left,0,$left.Length)
        [Array]::Copy($Ms,$index-1,$right,0,$right.Length)
        $before=[Linq.Enumerable]::Max($left)
        $after=[Linq.Enumerable]::Max($right)
        $peakIndex=$index+[Array]::IndexOf($right,$after)
        $over50=0
        if ($after -gt 50) { foreach ($value in $right) { if ($value -gt 50) { $over50++ } } }
        [pscustomobject]@{
            AtSeconds=($eventTick-$Ticks[0])/[double]$Frequency
            PeakEndOffsetMs=1000.0*($Ticks[$peakIndex]-$eventTick)/$Frequency
            PeakPresentMs=if ($Returned) { 1000.0*($Returned[$peakIndex-1]-$Ticks[$peakIndex-1])/$Frequency }
            PeakUntilNextPresentMs=if ($Returned) { 1000.0*($Ticks[$peakIndex]-$Returned[$peakIndex-1])/$Frequency }
            BeforeMaxMs=$before; AfterMaxMs=$after; DeltaMs=$after-$before; Over50ms=$over50
        }
    }
}

function Get-FrameTiming([long[]]$Ticks,[double[]]$Ms,[long[]]$Events,[long]$Frequency,[int]$Index,[long[]]$Returned) {
    $end=$Ticks[$Index+1]
    $nearest=$null
    foreach ($eventTick in $Events) {
        if ($eventTick -lt $Ticks[0] -or $eventTick -gt $Ticks[-1]) { continue }
        $offset=$end-$eventTick
        if ($null -eq $nearest -or [Math]::Abs($offset) -lt [Math]::Abs($nearest)) { $nearest=$offset }
    }
    [pscustomobject]@{
        IntervalMs=$Ms[$Index]
        StartTicks=$Ticks[$Index]
        PresentReturnTicks=if ($Returned) { $Returned[$Index] }
        EndTicks=$end
        QpcFrequency=$Frequency
        EndSeconds=($end-$Ticks[0])/[double]$Frequency
        NearestSwitchMs=if ($null -ne $nearest) { 1000.0*$nearest/$Frequency }
        PresentMs=if ($Returned) { 1000.0*($Returned[$Index]-$Ticks[$Index])/$Frequency }
        UntilNextPresentMs=if ($Returned) { 1000.0*($end-$Returned[$Index])/$Frequency }
    }
}

function Add-FrameTimings($Metrics,[long[]]$Ticks,[double[]]$Ms,[long[]]$Events,[long]$Frequency,[long[]]$Returned) {
    $peak=[Array]::IndexOf($Ms,$Metrics.MaxMs)
    $slowest=Get-FrameTiming $Ticks $Ms $Events $Frequency $peak $Returned
    $stalls=@(if ($Metrics.Over50ms) {
        for ($i=0;$i -lt $Ms.Length;$i++) {
            if ($Ms[$i] -gt 50) { Get-FrameTiming $Ticks $Ms $Events $Frequency $i $Returned }
        }
    })
    $Metrics | Add-Member -NotePropertyMembers @{ SlowestFrame=$slowest; FramesOver50ms=$stalls }
}

function Read-FrameCapture([string]$Path,[int]$GameId,[long]$Frequency,[long[]]$Events,[bool]$Switches) {
    if ($GameId -le 0 -or $Frequency -le 0) { throw 'Invalid PID or QPC frequency' }
    $chains=@(Import-Csv -LiteralPath $Path | Where-Object { $_.ProcessID -eq "$GameId" -and $_.SwapChainAddress } |
        Group-Object SwapChainAddress | Sort-Object Count -Descending)
    if (!$chains.Count -or $chains[0].Count -lt 101) { throw 'Missing frame data' }
    if ($chains.Count -gt 1 -and $chains[1].Count -ge .9*$chains[0].Count) {
        throw 'Ambiguous primary swap chain'
    }
    $frames=$chains[0].Group
    $ticks=[long[]]::new($frames.Count)
    $ms=[double[]]::new($frames.Count-1)
    $inv=[Globalization.CultureInfo]::InvariantCulture
    $dropped=0
    for ($i=0;$i -lt $frames.Count;$i++) {
        $row=$frames[$i]
        $ticks[$i]=[long]::Parse($row.QPCTime,$inv)
        if ($ticks[$i] -le 0) { throw 'Expected PresentMon v1 QPCTime ticks' }
        if (!$i) { continue }
        if ($row.Dropped -eq '1') { $dropped++ }
        if ($row.Dropped -notin '0','1') { throw 'Missing dropped-frame flag' }
        $value=[double]::Parse($row.MsBetweenPresents,[Globalization.NumberStyles]::Float,$inv)
        $delta=($ticks[$i]-$ticks[$i-1])*1000.0/$Frequency
        if ($delta -le 0 -or [Math]::Abs($value-$delta) -gt .05) {
            throw 'Inconsistent timestamps, missing frame or wrong QPC frequency'
        }
        $ms[$i-1]=$value
    }
    $windows=@(Get-SwitchWindows $ticks $ms $Events $Frequency)
    if ($Switches -and $windows.Count -lt 5) { throw 'Need at least five confirmed switches during capture' }
    if (!$Switches -and $windows.Count) { throw 'Preset switched during steady capture' }
    $metrics=Get-FrameResult $ms
    $metrics | Add-Member -NotePropertyMembers @{
        Dropped=$dropped; SwitchCount=$windows.Count; Windows=$windows
        SwitchPeakMs=($windows.AfterMaxMs | Measure-Object -Maximum).Maximum
        SwitchDeltaMs=($windows.DeltaMs | Measure-Object -Maximum).Maximum
    }
    Add-FrameTimings $metrics $ticks $ms $Events $Frequency
    return $metrics
}

# The standalone D3D11 scene timestamps its own Present calls. Keep this
# diagnostic separate from the PresentMon comparison and its displayed flags.
function Read-ReplayCapture([string]$Path,[int]$Warmup,[long[]]$Events,[int]$Duration=0) {
    # OrbitDash writes unquoted numeric columns. Stream its native format
    # without materializing a PowerShell object for every frame.
    if (!('EVOrbitCapture' -as [type])) {
        Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
public sealed class EVOrbitCapture {
    public readonly long[] Ticks;
    public readonly long[] Returned;
    public readonly double[] Ms;
    public readonly long Frequency;

    static long Positive(ReadOnlySpan<char> field) {
        if (!long.TryParse(field, NumberStyles.None, CultureInfo.InvariantCulture, out var n) || n <= 0)
            throw new InvalidDataException("Invalid replay clock");
        return n;
    }
    public EVOrbitCapture(string path, int warmup, int duration) {
        using var file = File.OpenText(path);
        const string legacy = "Ticks,Foreground,Frequency";
        string header=file.ReadLine();
        bool timed=header==legacy+",PresentReturnTicks";
        if (!timed && header!=legacy)
            throw new InvalidDataException("Expected a native OrbitDash capture");
        var ticks = new List<long>();
        var returns = timed ? new List<long>() : null;
        long start=0, previous=0, lastReturn=0;
        bool complete=false;
        string line;
        while ((line=file.ReadLine()) != null) {
            var row=line.AsSpan();
            int comma=row.IndexOf(',');
            if (comma<1 || comma+3>=row.Length || row[comma+2]!=',' ||
                (row[comma+1]!='0' && row[comma+1]!='1'))
                throw new InvalidDataException("Malformed replay row");
            long q=Positive(row.Slice(0,comma));
            var tail=row.Slice(comma+3);
            int split=timed ? tail.IndexOf(',') : tail.Length;
            if (split<=0) throw new InvalidDataException("Missing replay timing");
            long hz=Positive(tail.Slice(0,split));
            if (start==0) { start=q; Frequency=hz; }
            if (q<=previous || q<lastReturn || Frequency!=hz) throw new InvalidDataException("Inconsistent replay clock");
            if (timed) {
                lastReturn=Positive(tail.Slice(split+1));
                if (lastReturn<q) throw new InvalidDataException("Present returned before entry");
            }
            previous=q;
            if (complete || (q-start)/(double)hz<warmup) continue;
            if (row[comma+1]!='1') throw new InvalidDataException("Replay lost focus. Discarding run.");
            ticks.Add(q);
            returns?.Add(lastReturn);
            // Keep the whole interval crossing the requested end, even if it stalls.
            complete=duration>0 && (q-ticks[0])/(double)hz>=duration;
        }
        if (duration>0 && !complete)
            throw new InvalidDataException("Replay ended before the requested window");
        if (ticks.Count<101) throw new InvalidDataException("Not enough frames after warm-up");
        Ticks=ticks.ToArray();
        Returned=returns?.ToArray();
        Ms=new double[Ticks.Length-1];
        for (int i=0;i<Ms.Length;i++) Ms[i]=1000.0*(Ticks[i+1]-Ticks[i])/Frequency;
    }
}
'@
    }
    $capture=[EVOrbitCapture]::new((Get-Item -LiteralPath $Path).FullName,$Warmup,$Duration)
    $ticks=$capture.Ticks
    $ms=$capture.Ms
    $hz=$capture.Frequency
    $windows=@(Get-SwitchWindows $ticks $ms $Events $hz $capture.Returned)
    if ($windows.Count -ne $Events.Count) { throw 'Switch outside measured replay' }
    $result=Get-FrameResult $ms
    $result | Add-Member -NotePropertyMembers @{
        Source='OrbitDash'; WarmupSeconds=$Warmup; ReplaySeconds=$Duration; SwitchCount=$windows.Count; Windows=$windows
    }
    Add-FrameTimings $result $ticks $ms $Events $hz $capture.Returned
    $result
}

function Get-SwitchTicks($Processes,[bool]$Required=$true) {
    foreach ($app in $Processes) {
        try {
            $map=[IO.MemoryMappedFiles.MemoryMappedFile]::OpenExisting("Local\EasyVibrance-Switch-$($app.Id)",
                [IO.MemoryMappedFiles.MemoryMappedFileRights]::Read)
        } catch [IO.FileNotFoundException] { continue }
        try {
            $view=$map.CreateViewAccessor(0,0,[IO.MemoryMappedFiles.MemoryMappedFileAccess]::Read)
            try {
                if ($view.ReadInt64(8) -ne [Diagnostics.Stopwatch]::Frequency) { throw 'Wrong switch clock' }
                $count=$view.ReadInt32(0)
                if ($count -lt 0 -or $count -gt 1024) { throw 'Trace full. Restart with --measure-switch.' }
                $ticks=[long[]]::new($count)
                for ($j=0;$j -lt $count;$j++) { $ticks[$j]=$view.ReadInt64(16+8*$j) }
                if ($view.ReadInt32(0) -ne $count) {
                    throw 'Unstable switch data'
                }
                return $ticks
            } finally { $view.Dispose() }
        } finally { $map.Dispose() }
    }
    if ($Required) { throw 'Start the measured app with --measure-switch for this test' }
}

function Get-Fingerprint($Value) {
    $json=ConvertTo-Json -InputObject $Value -Compress -Depth 12
    [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($json)))
}

function Get-Comparison($Runs,[bool]$Pair=$false) {
    $variants=if ($Pair) { 'Off','Candidate' } else { 'Off','Baseline','Candidate' }
    $Runs=@($Runs | Where-Object { $_.Variant -in $variants })
    if (@($Runs | Where-Object { $_.Schema -ne 2 -or !$_.Environment -or !$_.Game -or
        $_.Phase -notin 'Steady','Switch' -or ($_.Phase -eq 'Switch' -and $_.Variant -ne 'Off' -and
        ($_.SwitchCount -lt 5 -or $_.Windows.Count -ne $_.SwitchCount)) }).Count -or
        @($Runs.Environment | Sort-Object -Unique).Count -ne 1 -or
        @($Runs.Game | Sort-Object -Unique).Count -ne 1 -or @($Runs.Phase | Sort-Object -Unique).Count -ne 1) {
        throw 'Incomplete, legacy or mixed hardware/scene measurements. Start a fresh folder.'
    }
    $rows=foreach ($v in $variants) {
        $set=@($Runs | Where-Object Variant -eq $v)
        if ($set.Count -lt 3) { throw "Need at least three runs per variant. $v has $($set.Count)" }
        if (@($set.ExeHash | Sort-Object -Unique).Count -ne 1) { throw "Different binaries in $v" }
        [pscustomobject]@{
            Variant=$v; N=$set.Count; FPS=Get-Median $set.MeanFPS; Low=Get-Median $set.Low1
            MeanMs=Get-Median $set.MeanMs; P95=Get-Median $set.P95ms
            P999=Get-Median $set.P999ms; WorstMs=($set.MaxMs | Measure-Object -Maximum).Maximum
            SwitchPeakMs=($set.SwitchPeakMs | Measure-Object -Maximum).Maximum
            SwitchDeltaMs=($set.SwitchDeltaMs | Measure-Object -Maximum).Maximum
            P99=Get-Median $set.P99ms; Over50=Get-Median $set.Over50ms; CpuPct=Get-Median $set.CpuPct
        }
    }
    if (@($Runs | Where-Object Variant -ne 'Off' | Select-Object -ExpandProperty Colors -Unique).Count -ne 1) {
        throw 'Preset values differ between runs'
    }
    if ($Runs[0].Phase -eq 'Switch' -and
        @($Runs | Where-Object Variant -ne 'Off' | Select-Object -ExpandProperty SwitchCount -Unique).Count -ne 1) {
        throw 'Repeat the same number of preset changes in each run'
    }
    $off=$rows[0]
    $test=$rows[-1]
    $decision='PASS'
    if ($test.FPS -lt .99*$off.FPS -or $test.Low -lt .97*$off.Low -or $test.P99 -gt $off.P99+.5) {
        $decision='REVIEW'
    }
    if ($test.Over50 -gt $off.Over50 -or $test.P999 -gt $off.P999+2 -or
        $test.SwitchDeltaMs -gt 5 -or $test.SwitchPeakMs -gt 50) { $decision='REVIEW' }
    foreach ($sample in ($Runs | Where-Object Variant -eq 'Off')) {
        if ([Math]::Abs($sample.MeanFPS-$off.FPS) -gt .01*$off.FPS -or
            [Math]::Abs($sample.Low1-$off.Low) -gt .03*$off.Low -or
            [Math]::Abs($sample.P99ms-$off.P99) -gt .5) { $decision='INCONCLUSIVE' }
    }
    [pscustomobject]@{ Metrics=$rows; Decision=$decision }
}

if ($SelfTest) {
    if ($IsWindows) {
        $map=[IO.MemoryMappedFiles.MemoryMappedFile]::CreateNew("Local\EasyVibrance-Switch-$PID",8208)
        try {
            $view=$map.CreateViewAccessor()
            try {
                $view.Write(8,[Diagnostics.Stopwatch]::Frequency)
                $view.Write(16,[long]50400000000)
                $view.Write(0,[int]1)
                $mock=@([pscustomobject]@{Id=0},[pscustomobject]@{Id=$PID})
                if ((Get-SwitchTicks $mock) -ne 50400000000) { throw 'Switch reader failed' }
            } finally { $view.Dispose() }
        } finally { $map.Dispose() }
    }
    $result=Get-FrameResult ((@(10.0)*99)+@(60.0))
    if ($result.P99ms -ne 10 -or $result.Over50ms -ne 1 -or [Math]::Abs($result.Low1-1000/60) -gt .001 -or
        [Math]::Abs($result.MeanFPS-100000/1050) -gt .001) { throw 'Frame metrics error' }
    $boundary=[double[]](@(51.0)+(@(50.0)*100)+@(49.0,50.0001))
    if ((Get-FrameResult $boundary).Over50ms -ne 2 -or $boundary[0] -ne 51 -or
        (Get-FrameResult (@(51.0)*100)).Over50ms -ne 100 -or
        (Get-FrameResult (@(50.0)*100)).Over50ms -ne 0) { throw 'Frame threshold or order error' }
    foreach ($bad in 0,-1,([double]::NaN),([double]::PositiveInfinity),([double]::NegativeInfinity)) {
        $threw=$false
        try { $null=Get-FrameResult ($boundary+@($bad)) } catch { $threw=$true }
        if (!$threw) { throw 'Invalid frame time accepted' }
    }
    $runs=foreach($v in 'Off','Baseline','Candidate') {
        foreach($i in 1..3) { [pscustomobject]@{Schema=2; Environment='gpu'; Game='test'; Phase='Steady'; MeanMs=10; P95ms=11; P999ms=13; MaxMs=14; Variant=$v; MeanFPS=100; Low1=80; P99ms=12; Over50ms=0; CpuPct=0; ExeHash=$v; Colors='same'} }
    }
    if ((Get-Comparison $runs).Decision -ne 'PASS') { throw 'Median comparison failed' }
    $pair=Get-Comparison @($runs | Where-Object Variant -ne 'Baseline') $true
    if ($pair.Decision -ne 'PASS' -or $pair.Metrics.Count -ne 2) { throw 'Off/candidate comparison failed' }
    $runs[6].Low1=$runs[7].Low1=70
    if ((Get-Comparison $runs).Decision -ne 'REVIEW') { throw 'Regression missed' }
    $runs[0].P99ms=15
    if ((Get-Comparison $runs).Decision -ne 'INCONCLUSIVE') { throw 'Baseline noise missed' }
    $runs[0].P99ms=12
    $runs[6].Low1=$runs[7].Low1=80
    foreach ($run in $runs) {
        $run.Phase='Switch'
        if ($run.Variant -ne 'Off') {
            $run | Add-Member SwitchCount 5
            $run | Add-Member Windows @(1..5)
        }
    }
    $runs[6] | Add-Member SwitchDeltaMs 12
    if ((Get-Comparison $runs).Decision -ne 'REVIEW') { throw 'Switch spike missed' }
    $runs[6].Environment='another driver'
    $threw=$false
    try { $null=Get-Comparison $runs } catch { $threw=$true }
    if (!$threw) { throw 'Mixed environments accepted' }
    $file=[IO.Path]::GetTempFileName()
    try {
        $events=[Collections.Generic.List[long]]::new()
        $q=[long]50000000000
        $lines=foreach ($i in 0..700) {
            $length=10
            if ($i -in 100,220,340,460,580) {
                $events.Add($q+50000)
                if ($i -eq 340) { $length=80 }
            }
            $q+=$length*10000
            "42,0x0100,$length,$q,0"
        }
        @('ProcessID,SwapChainAddress,msBetweenPresents,QPCTime,Dropped','23,0x0100,1,0,0',
          '42,0x0002,1,0,0')+$lines | Set-Content -LiteralPath $file
        $sample=Read-FrameCapture $file 42 10000000 $events $true
        if ($sample.Frames -ne 700 -or $sample.P99ms -ne 10 -or $sample.P999ms -ne 80 -or
            $sample.MeanMs -ne 10.1 -or $sample.SwitchCount -ne 5 -or $sample.SwitchPeakMs -ne 80 -or
            $sample.Windows[2].DeltaMs -ne 70 -or $sample.Windows[2].Over50ms -ne 1 -or
            $sample.Windows[2].PeakEndOffsetMs -ne 75 -or $sample.SlowestFrame.NearestSwitchMs -ne 75 -or
            $sample.FramesOver50ms.Count -ne 1 -or $sample.FramesOver50ms[0].IntervalMs -ne 80 -or
            $null -ne $sample.SlowestFrame.PresentMs -or $null -ne $sample.SlowestFrame.PresentReturnTicks -or
            $sample.SlowestFrame.EndTicks-$sample.SlowestFrame.StartTicks -ne 800000) {
            throw 'Bad switch metrics'
        }
        foreach ($case in 'missing','overlap','clock','ambiguous','steady') {
            $threw=$false
            try {
                switch ($case) {
                    missing { $null=Read-FrameCapture $file 42 10000000 @() $true }
                    overlap { $null=Read-FrameCapture $file 42 10000000 (@($events[0])+$events.ToArray()) $true }
                    clock { $null=Read-FrameCapture $file 42 1000 $events $true }
                    steady { $null=Read-FrameCapture $file 42 10000000 $events $false }
                    ambiguous {
                        $lines -replace '0x0100','0x0200' | Add-Content -LiteralPath $file
                        $null=Read-FrameCapture $file 42 10000000 $events $true
                    }
                }
            } catch { $threw=$true }
            if (!$threw) { throw "Invalid $case capture accepted" }
        }
        $replay=@('Ticks,Foreground,Frequency')+@(0..400 | ForEach-Object { "$(100000+$_*10),1,1000" })
        $replay | Set-Content -LiteralPath $file
        $test=Read-ReplayCapture $file 1 @(102000)
        if ($test.Frames -ne 300 -or $test.Low1 -ne 100 -or $test.Windows[0].AfterMaxMs -ne 10 -or
            $test.Windows[0].PeakEndOffsetMs -ne 0 -or $test.SlowestFrame.NearestSwitchMs -ne -990 -or
            $test.FramesOver50ms.Count -ne 0 -or $null -ne $test.SlowestFrame.PresentMs -or
            $test.SlowestFrame.StartTicks -ne 101000 -or $null -ne $test.SlowestFrame.PresentReturnTicks -or
            $null -ne (Read-ReplayCapture $file 1 @()).SlowestFrame.NearestSwitchMs) {
            throw 'Invalid D3D11 replay metrics'
        }
        foreach ($bad in '104010,0,1000','104000,1,1000','104010,1,2500','104010,1,1000,0','104010,2,1000','0,1,1000') {
            ($replay + $bad) | Set-Content -LiteralPath $file
            $threw=$false
            try { $null=Read-ReplayCapture $file 1 @() } catch { $threw=$true }
            if (!$threw) { throw 'Invalid D3D11 replay accepted' }
        }
        $timed=@('Ticks,Foreground,Frequency,PresentReturnTicks')+@(0..400 | ForEach-Object {
            $tick=100000+$_*10
            "$tick,1,1000,$($tick+4)"
        })
        $timed | Set-Content -LiteralPath $file
        $split=Read-ReplayCapture $file 1 @(102000) 3
        if ($split.Frames -ne $test.Frames -or $split.Low1 -ne $test.Low1 -or
            $split.SlowestFrame.PresentMs -ne 4 -or $split.SlowestFrame.UntilNextPresentMs -ne 6) {
            throw 'Unexpected Present duration or replay window'
        }
        # Three stalls with different timings, a 50 ms boundary, and an end
        # inside the final stall. The next frame is outside the window.
        ($timed[0..251] + '102550,1,1000,102610','102620,1,1000,102622',
            '102990,1,1000,102991','103060,1,1000,103061','103070,0,1000,103071') |
            Set-Content -LiteralPath $file
        $split=Read-ReplayCapture $file 1 @(102500) 2
        if ($split.FramesOver50ms.Count -ne 3 -or $split.FramesOver50ms[0].PresentMs -ne 60 -or
            $split.FramesOver50ms[0].StartTicks -ne 102550 -or $split.FramesOver50ms[0].PresentReturnTicks -ne 102610 -or
            $split.SlowestFrame.StartTicks -ne 102620 -or $split.SlowestFrame.EndTicks -ne 102990 -or
            $split.SlowestFrame.PresentReturnTicks -ne 102622 -or $split.SlowestFrame.QpcFrequency -ne 1000 -or
            $split.FramesOver50ms[2].UntilNextPresentMs -ne 69 -or $split.SlowestFrame.NearestSwitchMs -ne 490 -or
            $split.Windows[0].PeakPresentMs -ne 2 -or $split.Windows[0].PeakUntilNextPresentMs -ne 368 -or
            $split.SlowestFrame.PresentMs -ne 2 -or $split.Seconds -ne 2.06) {
            throw 'Incomplete or misaligned frame timing details'
        }
        foreach ($bad in '104010,1,1000','104010,1,1000,104009','104010,1,1000,104011,0',
                         '104002,1,1000,104003','104010,1,1000,','104010,0,1000,104010') {
            ($timed + $bad) | Set-Content -LiteralPath $file
            $threw=$false
            try { $null=Read-ReplayCapture $file 1 @() } catch { $threw=$true }
            if (!$threw) { throw 'Invalid Present timestamp or focus accepted' }
        }
        $timed | Set-Content -LiteralPath $file
        $threw=$false
        try { $null=Read-ReplayCapture $file 1 @() 4 } catch { $threw=$true }
        if (!$threw) { throw 'Truncated replay accepted' }
    } finally { Remove-Item -LiteralPath $file }
    Write-Output 'PASS frame metrics, switch timing, invalid capture rejection and verdicts'

    return
}

if ($ReplaySeconds -and !$ReplayPath) { throw 'ReplaySeconds requires ReplayPath' }
if ($ReplayPath) {
    if ($CsvPath -or $Summary -or $OffVsCandidate) { throw 'Replay metrics are standalone diagnostics' }
    Read-ReplayCapture $ReplayPath $WarmupSeconds $SwitchTicks $ReplaySeconds
    return
}
if ($CsvPath) {
    Read-FrameCapture $CsvPath $GamePid $QpcFrequency $SwitchTicks ($Phase -eq 'Switch')
    return
}
$Game=$Game.Trim() -replace '\.exe$',''
$dir=Join-Path $Folder "$Game\$Phase"
if ($Summary) {
    $runs=Get-ChildItem -LiteralPath $dir -Filter '*.json' | ForEach-Object { Get-Content -LiteralPath $_.FullName -Raw | ConvertFrom-Json }
    $result=Get-Comparison $runs $OffVsCandidate.IsPresent
    $result.Metrics | Format-List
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
    if (@($profile).Count -ne 1) { throw 'Ambiguous profile' }
    $colors=Get-Fingerprint ([ordered]@{ Presets=$profile.presets; Start=$profile.selected })
    if (!$BuildPath) { throw 'Specify -BuildPath for the exact executable under test' }
    $expected=(Get-FileHash -LiteralPath $BuildPath).Hash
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
$hardware=@(Get-CimInstance Win32_VideoController | Sort-Object Name |
    Select-Object Name,DriverVersion,CurrentHorizontalResolution,CurrentVerticalResolution,CurrentRefreshRate)
if (!$hardware.Count) { throw 'Cannot identify graphics configuration' }
$environment=Get-Fingerprint @($hardware,$target[0].FileVersion,(Get-FileHash -LiteralPath $PresentMon).Hash)
$measureSwitch=$Phase -eq 'Switch' -and $Variant -ne 'Off'
if ($measureSwitch) { $null=Get-SwitchTicks $apps }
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
$arguments="--session_name EV$token --process_id $gameId --timed 122 --terminate_after_timed --v1_metrics --qpc_time --no_track_input --no_track_gpu --no_console_stats --output_file "+[char]34+"$prefix.csv"+[char]34
$initial=$apps
$apps=@(Get-Process -Name EasyVibrance -ErrorAction SilentlyContinue)
if (($Variant -eq 'Off') -ne ($apps.Count -eq 0) -or
    ($initial.Count -and !@($initial | Where-Object { !$_.HasExited }).Count) -or
    @($apps | Where-Object { $_.Path -ne $paths[0] }).Count) { throw 'App state changed before capture' }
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
if (!$valid -or $target[0].HasExited -or [EVFrameWindow]::Active() -ne $gameId -or (($apps.Id | Sort-Object) -join ',') -ne (($end.Id | Sort-Object) -join ',') -or
    (Test-Path $journal) -ne ($Variant -ne 'Off')) { throw 'Lost focus or app state changed. Discarding run.' }
$cpu=(($end | Measure-Object CPU -Sum).Sum-$cpu0)*100/($elapsed*[Environment]::ProcessorCount)
$events=@(Get-SwitchTicks $end $measureSwitch)
$frequency=[Diagnostics.Stopwatch]::Frequency
$result=Read-FrameCapture "$prefix.csv" $gameId $frequency $events $measureSwitch
if ($result.Seconds -lt 120 -or $result.Seconds -gt 125) { throw 'Not a complete 120 second capture' }
$result | Add-Member -NotePropertyMembers @{
    Schema=2; Environment=$environment; Adapters=$hardware; Variant=$Variant; Game=$Game; Phase=$Phase
    CpuPct=$cpu; ExeHash=$hash; Colors=$colors; GamePid=$gameId; QpcFrequency=$frequency
}
$result | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath "$prefix.json"
$result
