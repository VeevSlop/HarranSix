param([string]$Zig = "$PSScriptRoot\work\py\ziglang\zig.exe",
      [Parameter(Mandatory)][string]$Game)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$env:ZIG_GLOBAL_CACHE_DIR=Join-Path $PSScriptRoot 'work\zig-global'
$env:ZIG_LOCAL_CACHE_DIR=Join-Path $PSScriptRoot 'work\zig-local'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$flags=@('/nologo','/optimize+','/platform:x64','/warnaserror+','/r:System.IO.Compression.dll')
$resources=@('/resource:work\HarranCrowds.dll,HarranCrowds.dll','/resource:work\plugin.sha256,plugin.sha256')
$shared=@('src\Release.cs','src\Zones.cs','src\TemporaryInstall.cs','src\Session.cs')
function Test-HarranResult([string]$Stage) {if ($LASTEXITCODE) {throw "$Stage exited with $LASTEXITCODE"}}
& $csc @flags /out:work\ReleaseTests.exe src\Release.cs tests\ReleaseTests.cs
Test-HarranResult 'Compile release tests'
& .\work\ReleaseTests.exe work\DLCoop_1.3.10.zip
Test-HarranResult 'Release tests'
& $csc @flags /out:work\RelayTests.exe src\Release.cs tests\RelayTests.cs
Test-HarranResult 'Compile relay simulation'
& .\work\RelayTests.exe
Test-HarranResult 'Simulated six-slot relay routing'
& $csc @flags /out:work\ZoneTests.exe src\Zones.cs tests\ZoneTests.cs
Test-HarranResult 'Compile map tests'
& .\work\ZoneTests.exe $Game
Test-HarranResult 'Map selection'
& $csc @flags @resources /out:work\SessionTests.exe @shared tests\SessionTests.cs
Test-HarranResult 'Compile session tests'
& .\work\SessionTests.exe
Test-HarranResult 'Session tests'
& $csc @flags /out:work\LauncherTests.exe /r:System.Drawing.dll /r:System.Windows.Forms.dll tests\LauncherTests.cs
Test-HarranResult 'Compile launcher tests'
& .\work\LauncherTests.exe
Test-HarranResult 'Launcher tests'
& $Zig cc -O1 -std=c11 -Wall -Werror -o .\work\CrowdTests.exe .\tests\CrowdTests.c
Test-HarranResult 'Build native tests'
& .\work\CrowdTests.exe (Join-Path $PSScriptRoot 'work\test-zones.txt')
Test-HarranResult 'Crowd controller test'
