param([string]$VSDir = (Join-Path $env:APPDATA 'Vintagestory'))
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$info = Get-Content (Join-Path $root 'resources/modinfo.json') -Raw | ConvertFrom-Json
$zip = Join-Path $root ("releases/LostRelics_m{0}_VS{1}.zip" -f $info.version, $info.dependencies.game)
$env:DOTNET_CLI_HOME = $root
dotnet build (Join-Path $root 'LostRelics.csproj') -c Release "-p:VSDir=$VSDir"
if ($LASTEXITCODE -ne 0) { throw 'Lost Relics compilation failed.' }
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$temp = "$zip.tmp"
$stream = [IO.File]::Open($temp, [IO.FileMode]::Create)
try {
    $archive = New-Object IO.Compression.ZipArchive($stream, [IO.Compression.ZipArchiveMode]::Create, $true)
    try {
        $files = [ordered]@{
            'modinfo.json' = 'resources/modinfo.json'
            ("LostRelics.{0}.dll" -f $info.version) = ("bin/Release/LostRelics.{0}.dll" -f $info.version)
            'LICENSE.txt' = 'LICENSE'
        }
        $resources = Join-Path $root 'resources'
        foreach ($file in (Get-ChildItem (Join-Path $resources 'assets') -File -Recurse | Sort-Object FullName)) {
            $entry = $file.FullName.Substring($resources.Length + 1).Replace('\', '/')
            $files[$entry] = Join-Path 'resources' $entry
        }
        foreach ($name in $files.Keys) {
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
                $archive, (Join-Path $root $files[$name]), $name, [IO.Compression.CompressionLevel]::Optimal) | Out-Null
        }
    } finally { $archive.Dispose() }
} finally { $stream.Dispose() }
Move-Item -LiteralPath $temp -Destination $zip -Force
Write-Output $zip
