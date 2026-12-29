param([string]$ExpectedTag)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
& (Join-Path $PSScriptRoot 'build.ps1') -Mode release
$exe = Join-Path $PSScriptRoot 'StudyDrop.exe'
$version = [System.Reflection.AssemblyName]::GetAssemblyName($exe).Version
$tag = 'v' + $version.ToString(3)
if ($ExpectedTag -and $ExpectedTag -cne $tag) {
    throw "Assembly tag $tag does not match $ExpectedTag."
}
$outDir = Join-Path $PSScriptRoot "dist\$tag"
[void][IO.Directory]::CreateDirectory($outDir)
Copy-Item -LiteralPath $exe -Destination (Join-Path $outDir 'StudyDrop.exe') -Force
$files = @('StudyDrop.exe','distribution\Setup.cmd','distribution\使用说明.txt','LICENSE')
$target = Join-Path $outDir 'StudyDrop-Windows-x64.zip'
$temp = Join-Path $outDir ([Guid]::NewGuid().ToString('N')+'.zip')
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [IO.Compression.ZipFile]::Open($temp,[IO.Compression.ZipArchiveMode]::Create)
try {
    foreach($name in $files){
        $item = Get-Item -LiteralPath (Join-Path $PSScriptRoot $name)
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$item.FullName,$item.Name)
    }
} finally {
    $zip.Dispose()
}
Copy-Item -LiteralPath $temp -Destination $target -Force
[IO.File]::Delete($temp)
$sums = foreach($name in 'StudyDrop.exe','StudyDrop-Windows-x64.zip') {
    $hash=(Get-FileHash -LiteralPath (Join-Path $outDir $name) -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $name"
}
[IO.File]::WriteAllLines((Join-Path $outDir 'SHA256SUMS.txt'),[string[]]$sums,[Text.Encoding]::ASCII)
Write-Output $outDir
Write-Output $sums
