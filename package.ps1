$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath (Join-Path $PSScriptRoot 'play')
try {
Add-Type -AssemblyName System.IO.Compression.FileSystem
$guest='Harran Six - Join.exe'
$owner='Harran Six - Host.exe'
$brief='Start here.txt'
$guestZip='Harran-Six-Guest-0.1.zip'
$bundle='Harran-Six-0.1.zip'
function Write-HarranBundle([string]$Archive,[string[]]$Items) {
    $target=Join-Path (Get-Location) $Archive
    $fresh=$target+'.'+[Guid]::NewGuid().ToString('N')
    $zip=[IO.Compression.ZipFile]::Open($fresh,[IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($entry in $Items) {
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,(Join-Path (Get-Location) $entry),$entry) | Out-Null
        }
    } finally { $zip.Dispose() }
    $check=[IO.Compression.ZipFile]::OpenRead($fresh)
    try {
        if ($check.Entries.Count -ne $Items.Length) {throw 'Unexpected archive entries'}
        foreach ($entry in $Items) {
            $s=$check.GetEntry($entry).Open()
            try {
                if ((Get-FileHash -InputStream $s -Algorithm SHA256).Hash -ne (Get-FileHash -LiteralPath $entry).Hash) {
                    throw "Verification failed for $entry"
                }
            } finally { $s.Dispose() }
        }
    } finally { $check.Dispose() }
    [IO.File]::Move($fresh,$target,$true)
    Write-Output ("Verified "+$Archive+"    "+($Items -join ', '))
}
Write-HarranBundle $guestZip @($guest)
Write-HarranBundle $bundle @($owner,$guest,$brief)
@($owner,$guest,$guestZip,$bundle) | ForEach-Object { (Get-FileHash -LiteralPath $_).Hash.ToLowerInvariant()+'  '+$_ } | Set-Content -LiteralPath 'Checksums.txt' -Encoding ascii
Get-ChildItem -File | Select-Object Name,Length
} finally { Pop-Location }
