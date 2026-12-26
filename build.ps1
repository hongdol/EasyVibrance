param(
    [switch]$Test,
    [switch]$Preview,
    [switch]$Staging,
    [switch]$VerifyUpdate,
    [string]$Version = (Get-Content -LiteralPath (Join-Path $PSScriptRoot 'VERSION') -Raw -Encoding ASCII).Trim()
)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    if ($Version -notmatch '\A(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})\z') {
        throw 'Expected a stable MAJOR.MINOR.PATCH version'
    }
    if ($Version.Split('.') | Where-Object { [int]$_ -gt 65534 }) { throw 'Version component exceeds 65534' }
    $destination = if ($Test -or $Preview) { 'out/tests' } elseif ($Staging) { 'out/staging' } else { 'out/EasyVibrance' }
    New-Item -ItemType Directory -Force -Path $destination,packages | Out-Null
    $dependencies = @{
        'microsoft.net.compilers.toolset/4.8.0' = '37333F4F1E2CE55E621355D6DA651DC23D4CB5F94A8F76B9478816E87F110AD9'
        'nvapiwrapper.net/0.8.1.101' = '69AFE9073D22634B0FF40B7ADF80030D31B0B27BF8513D660BBA827097924B8E'
    }
    foreach ($package in $dependencies.Keys) {
        $name = $package.Replace('/', '.')
        $dir = "packages/$name"
        if (!(Test-Path "$dir/.restored")) {
            $url = "https://api.nuget.org/v3-flatcontainer/$package/$name.nupkg"
            Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile "$dir.zip"
            if ((Get-FileHash "$dir.zip").Hash -ne $dependencies[$package]) { throw "Package mismatch for $name" }
            Expand-Archive "$dir.zip" -DestinationPath $dir -Force
            New-Item -ItemType File -Path "$dir/.restored" | Out-Null
        }
    }
    $csc = 'packages/microsoft.net.compilers.toolset.4.8.0/tasks/net472/csc.exe'
    $nv = 'packages/nvapiwrapper.net.0.8.1.101/lib/net45/NvAPIWrapper.dll'
    Copy-Item $nv $destination
    # Reuse the exact PNG frame shipped in the executable icon. Avoid decoding
    # a 1254px master image on each 96px dashboard rebuild.
    $icon = [IO.File]::ReadAllBytes((Resolve-Path 'assets/EasyVibrance.ico').Path)
    $logo = $null
    for ($i = 0; $i -lt [BitConverter]::ToUInt16($icon,4); $i++) {
        $entry = 6 + $i * 16
        if ($icon[$entry] -ne 96 -or $icon[$entry+1] -ne 96) { continue }
        $size = [BitConverter]::ToUInt32($icon,$entry+8)
        $start = [BitConverter]::ToUInt32($icon,$entry+12)
        if ($size -lt 24 -or $start + $size -gt $icon.Length -or
            [BitConverter]::ToUInt32($icon,$start) -ne 0x474E5089) { throw 'Invalid PNG icon frame' }
        $logo = [byte[]]::new($size)
        [Array]::Copy($icon,[int]$start,$logo,0,[int]$size)
        break
    }
    if (!$logo) { throw 'Missing 96px PNG icon frame' }
    [IO.File]::WriteAllBytes((Join-Path $PSScriptRoot 'out/Logo.png'),$logo)
    $params = @('/nologo', '/optimize+', '/deterministic', '/platform:x64', '/codepage:65001',
        '/win32icon:assets/EasyVibrance.ico', '/win32manifest:src/EasyVibrance.manifest', '/r:System.Web.Extensions.dll', "/r:$nv")
    $wpf = "$env:WinDir/Microsoft.NET/Framework64/v4.0.30319/WPF"
    $params += @('/r:System.Net.Http.dll','/r:System.Xaml.dll','/r:System.Runtime.Serialization.dll','/r:System.IO.Compression.dll',
        "/r:$wpf/WindowsBase.dll","/r:$wpf/PresentationCore.dll","/r:$wpf/PresentationFramework.dll",
        '/resource:src/Studio.xaml,Studio.xaml','/resource:src/Dialogs.xaml,Dialogs.xaml','/resource:out/Logo.png,EasyVibrance.png')
    $params += Get-ChildItem assets/links/*.png | ForEach-Object { "/resource:$($_.FullName),$($_.Name)" }
    $params += Get-ChildItem assets/banners/*.png | ForEach-Object { "/resource:$($_.FullName),$($_.Name)" }
    $assemblyVersion = "$Version.0"
    @(
        "[assembly: System.Reflection.AssemblyVersion(`"$assemblyVersion`")]",
        "[assembly: System.Reflection.AssemblyFileVersion(`"$assemblyVersion`")]"
    ) | Set-Content out/Version.cs -Encoding ASCII
    $params += 'out/Version.cs'
    if ($Test -or $Preview) {
        & $csc @params /target:exe /main:EasyVibrance.Checks "/out:$destination/Checks.exe" src/*.cs tests/*.cs
        if ($LASTEXITCODE) { throw "Cannot compile tests" }
        if ($Preview) { & "$destination/Checks.exe" preview } else { & "$destination/Checks.exe" }
        if ($LASTEXITCODE) { throw "Check failed" }
        if ($Preview) {
            & "$destination/Checks.exe" tray-start
            if ($LASTEXITCODE) { throw "Tray lifecycle failed" }
            if ($env:GITHUB_ACTIONS -eq 'true') {
                Get-CimInstance Win32_VideoController -ErrorAction SilentlyContinue | ForEach-Object { "EV_BENCH adapter=$($_.Name)" }
                ./tools/Measure-Background.ps1 -SelfTest
                & "$destination/Checks.exe" commit-probe $PID
                if ($LASTEXITCODE) { throw "Commit probe failed" }
                & "$destination/Checks.exe" window-only $PID
                if ($LASTEXITCODE) { throw "Window memory checks failed" }
                & "$destination/Checks.exe" background $PID | ForEach-Object {
                    $_
                    if ($_ -eq 'EV_BENCH resource-window') {
                        $metrics=./tools/Measure-Background.ps1 -Seconds 5 -ProcessName Checks
                        "EV_BENCH resources=$($metrics | ConvertTo-Json -Compress)"
                    }
                }
                if ($LASTEXITCODE) { throw "Background checks failed" }
            }
        }
    } else {
        & $csc @params /target:winexe "/out:$destination/EasyVibrance.exe" src/*.cs
        if ($LASTEXITCODE) { throw "Cannot compile application" }

        Copy-Item notices $destination -Recurse -Force
        Copy-Item README.md $destination
        $files = @("$destination/EasyVibrance.exe", "$destination/NvAPIWrapper.dll", "$destination/README.md", "$destination/notices")
        Compress-Archive -Path $files -DestinationPath 'out/EasyVibrance-win-x64.zip' -Force
        if ($VerifyUpdate) {
            if ($Version -eq '0.0.0') { throw 'Upgrade test requires a nonzero candidate version' }
            $fixtureParams = $params | Where-Object { $_ -ne 'out/Version.cs' }
            & $csc @fixtureParams /target:winexe /main:EasyVibrance.UpgradeHost /out:out/UpgradeFixture.exe src/*.cs tests/UpgradeHost.cs
            if ($LASTEXITCODE) { throw 'Cannot compile updater fixture' }
            & ./tests/Verify-Upgrade.ps1 -Candidate "$destination/EasyVibrance.exe" -Version $assemblyVersion
        }
    }
} finally {
    Pop-Location
}
