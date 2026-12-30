# Compile the replay and offline ETW analyzer. Running the replay needs an interactive desktop.
$ErrorActionPreference='Stop'
$vswhere="${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
if (!(Test-Path -LiteralPath $vswhere)) { throw 'Install Visual Studio Build Tools with Desktop development with C++.' }
$vs=& $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (!$vs) { throw 'Visual Studio x64 C++ tools not found.' }

Push-Location (Join-Path $PSScriptRoot '..')
try {
    New-Item -ItemType Directory -Path out/replay -Force | Out-Null
    $compile='cl /nologo /O2 /W4 /WX /EHsc tools\OrbitDash.cpp /Fo:out\replay\OrbitDash.obj /Fe:out\replay\OrbitDash.exe /link d3d11.lib user32.lib d3dcompiler.lib'
    $analyze='cl /nologo /O2 /W4 /WX /EHsc /std:c++17 tools\PresentWait.cpp /Fo:out\replay\PresentWait.obj /Fe:out\replay\PresentWait.exe /link advapi32.lib'
    cmd.exe /d /c "call `"$vs\Common7\Tools\VsDevCmd.bat`" -arch=x64 -no_logo && $compile && $analyze"
    if ($LASTEXITCODE) { throw "Replay tool compilation failed ($LASTEXITCODE)" }
} finally { Pop-Location }
