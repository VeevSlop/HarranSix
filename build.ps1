param([string]$Zig = "$PSScriptRoot\work\py\ziglang\zig.exe")
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$env:ZIG_GLOBAL_CACHE_DIR=Join-Path $PSScriptRoot 'work\zig-global'
$env:ZIG_LOCAL_CACHE_DIR=Join-Path $PSScriptRoot 'work\zig-local'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
New-Item -ItemType Directory -Force -Path .\work,.\play | Out-Null
& $Zig cc -std=c11 -Os -s -Wall -Werror -shared -o .\work\HarranCrowds.dll .\src\Crowds.c
if ($LASTEXITCODE) { throw 'Could not build the population plugin.' }
Set-Content -LiteralPath .\work\plugin.sha256 -Value (Get-FileHash -LiteralPath .\work\HarranCrowds.dll).Hash -Encoding ascii
$flags = @('/resource:work\plugin.sha256,plugin.sha256','/nologo','/platform:x64','/optimize+','/warnaserror+','/target:winexe','/r:System.IO.Compression.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll')
& $compiler @flags '/out:play\Harran Six - Host.exe' /define:HOST '/resource:work\HarranCrowds.dll,HarranCrowds.dll' 'src\*.cs'
if ($LASTEXITCODE) { throw 'Host build failed' }
& $compiler @flags '/out:play\Harran Six - Join.exe' 'src\*.cs'
if ($LASTEXITCODE) { throw 'Guest build failed' }
Get-ChildItem -LiteralPath .\play -Filter '*.exe' | Select-Object Name,Length
