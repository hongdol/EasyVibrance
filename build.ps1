param([switch]$Test, [switch]$Preview)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $destination = if ($Test -or $Preview) { 'out/tests' } else { 'out/EasyVibrance' }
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
    $params = @('/nologo', '/optimize+', '/deterministic', '/platform:x64', '/codepage:65001',
        '/win32icon:assets/EasyVibrance.ico', '/r:System.Web.Extensions.dll', "/r:$nv")
    if ($Test -or $Preview) {
        & $csc @params /target:exe /main:EasyVibrance.Checks "/out:$destination/Checks.exe" src/*.cs tests/*.cs
        if ($LASTEXITCODE) { throw "Cannot compile tests" }
        if ($Preview) { & "$destination/Checks.exe" preview } else { & "$destination/Checks.exe" }
        if ($LASTEXITCODE) { throw "Check failed" }
    } else {
        & $csc @params /target:winexe "/out:$destination/EasyVibrance.exe" src/*.cs
        if ($LASTEXITCODE) { throw "Cannot compile application" }
        Copy-Item notices $destination -Recurse -Force
        Copy-Item README.md $destination
        $files = @("$destination/EasyVibrance.exe", "$destination/NvAPIWrapper.dll", "$destination/README.md", "$destination/notices")
        Compress-Archive -Path $files -DestinationPath 'out/EasyVibrance-win-x64.zip' -Force
    }
} finally {
    Pop-Location
}
