param([switch]$Test,[switch]$Repack,[switch]$Stage)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $fx 'csc.exe'
$flags = @('/nologo','/optimize+','/platform:x64','/codepage:65001','/r:System.Xaml.dll','/r:System.Web.Extensions.dll')
foreach ($ref in @('WindowsBase','PresentationCore','PresentationFramework')) {
    $flags += "/r:$fx\WPF\$ref.dll"
}
New-Item -ItemType Directory -Path '.work','release' -Force | Out-Null
$resource = Get-Item -LiteralPath '.work/Art.resources' -ErrorAction SilentlyContinue
if ($Repack -or !$resource -or !(Test-Path -LiteralPath '.work/kitchen.ico') -or !(Test-Path -LiteralPath '.work/lens.inl') -or (Get-ChildItem -Path 'tools/Pack.cs','src/kitchen.png','data/recipes.json','data/fonts/bold.ttf','data/icons/*','data/cookware/*.webp' -File | Where-Object LastWriteTime -gt $resource.LastWriteTime)) {
    & $compiler @flags /out:.work\Pack.exe tools\Pack.cs
    if ($LASTEXITCODE) { throw 'Icon builder compile failed' }
    & .\.work\Pack.exe
    if ($LASTEXITCODE) { throw 'Icon packaging failed' }
}
$lens = Get-Item -LiteralPath '.work/KitchenLens.exe' -ErrorAction SilentlyContinue
if (!$lens -or (Get-ChildItem -Path 'tools/build-lens.cmd','native/*','.work/lens.inl' -File | Where-Object LastWriteTime -gt $lens.LastWriteTime)) {
    & .\tools\build-lens.cmd
    if ($LASTEXITCODE) { throw 'Window recognition build failed' }
}
$flags += @('/resource:.work\Art.resources,Art.resources','/resource:.work\KitchenLens.exe,KitchenLens.exe','/win32icon:.work\kitchen.ico','/win32manifest:src\app.manifest')
# Use the catalog review date even when shipping a later UI-only build.
$review = (Get-Content -LiteralPath 'data/asset-index.json' -Encoding UTF8 -Raw | ConvertFrom-Json).checked
if ($review -is [DateTime]) { $review = $review.ToString('yyyy-MM-dd') }
if ($review -notmatch '^\d{4}-\d{2}-\d{2}$') { throw 'Missing data review date' }
[IO.File]::WriteAllText((Join-Path $PWD '.work\review.txt'), $review)
$notice = (Get-Content -LiteralPath 'docs/NOTICE.txt' -Encoding UTF8 -Raw).TrimEnd() + "`r`n`r`n" +
    (Get-Content -LiteralPath 'data/fonts/OFL.txt' -Encoding UTF8 -Raw).TrimEnd() + "`r`n`r`n" +
    (Get-Content -LiteralPath 'LICENSE' -Encoding UTF8 -Raw)
[IO.File]::WriteAllText((Join-Path $PWD '.work\NOTICE.txt'), $notice)
foreach ($file in @('data/ingredients.json','data/groups.json','data/recipes.json','src/Theme.xaml','.work/review.txt','.work/NOTICE.txt')) {
    $flags += '/resource:' + $file.Replace('/','\') + ',' + (Split-Path -Leaf $file)
}
$exe = 'release\' + (-join [char[]](0x661F,0x5E03,0x5C0F,0x53A8)) + '.exe'
if ($Stage) { $exe = '.work\PetitKitchen.next.exe' }
# WPF looks up embedded fonts in a ResourceSet named after the entry assembly.
$fontFile = Join-Path $PWD '.work\Type.resources'
$fontWriter = New-Object System.Resources.ResourceWriter($fontFile)
try {
    foreach ($face in @('regular.ttf','bold.ttf')) {
        $fontWriter.AddResource("fonts/$($face.ToLowerInvariant())", [IO.File]::OpenRead((Join-Path $PWD "data\fonts\$face")), $true)
    }
} finally { $fontWriter.Close() }
$fontSet = [IO.Path]::GetFileNameWithoutExtension($exe) + '.g.resources'
& $compiler @flags "/resource:$fontFile,$fontSet" /target:winexe "/out:$exe" src\*.cs
if ($LASTEXITCODE) { throw 'Compile failed' }
Get-Item -LiteralPath $exe | Select-Object FullName,Length
if ($Test) {
    & $compiler @flags "/resource:$fontFile,Checks.g.resources" /target:exe /define:TEST /out:.work\Checks.exe /main:PetitKitchen.Checks src\*.cs tests\*.cs
    if ($LASTEXITCODE) { throw 'Check compile failed' }
    & .\.work\Checks.exe
    if ($LASTEXITCODE) { throw 'Checks failed' }
}
