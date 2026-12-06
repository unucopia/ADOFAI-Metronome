[CmdletBinding()]
param(
    [string]$GamePath = $env:ADOFAI_GAME_PATH,
    [string]$OutputDirectory = (Join-Path $PSScriptRoot 'dist')
)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($GamePath)) {
    throw 'Set ADOFAI_GAME_PATH or pass -GamePath to the game installation folder.'
}

$resolvedGame = (Resolve-Path -LiteralPath $GamePath).Path
dotnet build (Join-Path $PSScriptRoot 'Metronome.csproj') -c Release "-p:AdofaiGamePath=$resolvedGame"
if ($LASTEXITCODE -ne 0) {
    throw 'Metronome build failed.'
}

$infoPath = Join-Path $PSScriptRoot 'Info.json'
$info = Get-Content -LiteralPath $infoPath -Raw | ConvertFrom-Json
$assembly = Join-Path $PSScriptRoot 'bin\Release\netstandard2.1\Metronome.dll'
$assemblyVersion = [System.Reflection.AssemblyName]::GetAssemblyName($assembly).Version.ToString(3)
if ($info.Version -ne $assemblyVersion) {
    throw 'The assembly version and Info.json version must match.'
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
$destination = New-Item -ItemType Directory -Force -Path $OutputDirectory
$zipPath = Join-Path $destination.FullName "Metronome-v$($info.Version).zip"
$entries = [ordered]@{
    'Metronome/Info.json' = $infoPath
    'Metronome/LICENSE' = Join-Path $PSScriptRoot 'LICENSE'
    'Metronome/Metronome.dll' = $assembly
    'Metronome/Assets/metronome.wav' = Join-Path $PSScriptRoot 'Assets\metronome.wav'
    'Metronome/Assets/metronome-icon.png' = Join-Path $PSScriptRoot 'Assets\metronome-icon.png'
    'Metronome/Assets/CREDITS.txt' = Join-Path $PSScriptRoot 'Assets\CREDITS.txt'
}
$stream = [System.IO.File]::Create($zipPath)
try {
    $zip = [System.IO.Compression.ZipArchive]::new($stream, [System.IO.Compression.ZipArchiveMode]::Create, $true)
    try {
        foreach ($entry in $entries.GetEnumerator()) {
            [void][System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
                $zip, $entry.Value, $entry.Key, [System.IO.Compression.CompressionLevel]::Optimal)
        }
    }
    finally {
        $zip.Dispose()
    }
}
finally {
    $stream.Dispose()
}
Write-Output $zipPath
