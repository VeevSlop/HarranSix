# Building Harran Six 0.1

For players, use the [playtest downloads](https://github.com/VeevSlop/HarranSix/releases/tag/v0.1.0). These instructions are for building and testing the source on Windows x64.

Use PowerShell 7, Zig 0.14.1 and the 64-bit .NET Framework C# compiler in `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319`. From a clean checkout, adjust the example paths below to match your computer.

```powershell
$zig = 'C:\tools\zig\zig.exe'
.\build.ps1 -Zig $zig
.\package.ps1
```

The build compiles the native crowd controller and embeds it in the host launcher. The packager checks every ZIP entry against the original file. It writes the launchers, two ZIP files and SHA-256 checksums to `play`. Build timestamps can change the checksums.

## Offline tests

Build first. Tests read a local copy of the supported game and use a local loopback adapter. They do not start a campaign. Only test with files from a trusted source.

1. Get [DLCoop 1.3.10 from Gyom03](https://github.com/Gyom03/DLCoop/releases/tag/v1.3.10) and save the unmodified archive as `work\DLCoop_1.3.10.zip`.
2. Verify the archive before extracting. The expected SHA-256 is `FEDC9411EA252A9EF6173A38575125756DBA05BFD5E54EF4530172DBF9459FA1`.
3. Copy the five files from the archive directly into `work\upstream` without an extra parent folder. These are `DLCoop.exe`, `README.txt`, `winmm.dll`, `coop6.dll` and `dlcoop_reseau.dll`.
4. Run the tests from the repository root.

```powershell
.\test.ps1 -Zig $zig -Game 'C:\SteamLibrary\steamapps\common\Dying Light\DyingLightGame.exe'
```

The suite checks archive validation, simulated relay peers, local map data, temporary file handling, launcher behavior and crowd scaling. It cannot establish whether six people can play together. See [test coverage and group checklist](TESTING.md). Keep generated files, logs and upstream binaries out of source control.
