# Windows PowerShell 5.1. Build a new stage without overwriting a running widget.
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\build.ps1" -Stage -Test
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$binary = Get-Item -LiteralPath $exe
# The embedded C++/WinRT worker used to include the build machine's source directory.
$imageBytes = [IO.File]::ReadAllBytes($binary.FullName)
foreach ($codec in @([Text.Encoding]::UTF8,[Text.Encoding]::Unicode)) {
    $imageText = $codec.GetString($imageBytes)
    foreach ($path in @($PWD.Path,$env:USERPROFILE)) {
        if ($path -and $imageText.IndexOf($path, [StringComparison]::OrdinalIgnoreCase) -ge 0) {
            throw 'Local path embedded in release binary. Check compiler source location settings.'
        }
    }
}
$imageText = $null
$imageBytes = $null
$product = $binary.VersionInfo.ProductName
$version = [Reflection.AssemblyName]::GetAssemblyName($binary.FullName).Version.ToString(3)
if ($binary.VersionInfo.FileVersion -ne ([xml](Get-Content -LiteralPath 'src/app.manifest' -Raw)).assembly.assemblyIdentity.version) {
    throw 'Assembly and application manifest versions differ'
}
$exeName = "$product.exe"
$zipName = "$product-v$version-win-x64.zip"
$work = Join-Path $PWD ('.work\package-' + [guid]::NewGuid().ToString('N'))
$blank = Join-Path $work 'First run'
New-Item -ItemType Directory -Path $blank -Force | Out-Null
$archive = Join-Path $work $zipName
$readme = (Get-Content -LiteralPath 'docs/README.txt' -Encoding UTF8 -Raw).Replace('{{VERSION}}',$version).Replace('{{REVIEW}}',$review)
if ($readme.Contains('{{')) { throw 'Missing README value' }

# Explicit allowlist. Never zip a working tree, a release folder or the user's profile.
function Add-KitchenText([IO.Compression.ZipArchive]$Zip,[string]$Name,[string]$Content) {
    $writer = [IO.StreamWriter]::new($Zip.CreateEntry($Name).Open(),[Text.UTF8Encoding]::new($true))
    try { $writer.WriteLine(($Content.TrimEnd() -replace '\r?\n', [Environment]::NewLine)) }
    finally { $writer.Dispose() }
}
$zip = [IO.Compression.ZipFile]::Open($archive, [IO.Compression.ZipArchiveMode]::Create, [Text.Encoding]::UTF8)
try {
    [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$binary.FullName,$exeName,[IO.Compression.CompressionLevel]::Optimal) | Out-Null
    Add-KitchenText $zip 'README.txt' $readme
    Add-KitchenText $zip 'NOTICE.txt' $notice
} finally { $zip.Dispose() }

function Get-KitchenHash([string]$Path) {
    $sha = [Security.Cryptography.SHA256]::Create()
    $stream = [IO.File]::OpenRead($Path)
    try { return [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','').ToLowerInvariant() }
    finally { $stream.Dispose(); $sha.Dispose() }
}

$extract = Join-Path $work 'extract'
[IO.Compression.ZipFile]::ExtractToDirectory($archive,$extract)
$files = @(Get-ChildItem -LiteralPath $extract -Force)
if ($files.Count -ne 3 -or (Compare-Object @($exeName,'README.txt','NOTICE.txt') $files.Name)) { throw 'Unexpected ZIP contents' }
$extracted = Join-Path $extract $exeName
if ((Get-KitchenHash $extracted) -ne (Get-KitchenHash $binary.FullName)) { throw 'EXE hash mismatch' }
$alone = Join-Path $blank $exeName
Copy-Item -LiteralPath $extracted -Destination $alone
$references = $flags | Where-Object { $_ -like '/r:*' }
$check = Join-Path $work 'Packaged.exe'
& $compiler /nologo /platform:x64 /codepage:65001 @references "/out:$check" tests\Packaged.cs
if ($LASTEXITCODE) { throw 'Package test compile failed' }
& $check $alone (Join-Path $work 'profile\state.json')
if ($LASTEXITCODE) { throw 'Isolated package test failed' }

$final = Join-Path $PWD "release\$zipName"
Copy-Item -LiteralPath $archive -Destination $final -Force
$hash = Get-KitchenHash $final
[IO.File]::WriteAllText("$final.sha256", "$hash  $zipName" + [Environment]::NewLine,[Text.UTF8Encoding]::new($false))
Write-Output "$final  ($((Get-Item -LiteralPath $final).Length) bytes)"
Write-Output "SHA256 $hash"
