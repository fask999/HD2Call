param([switch]$Test, [switch]$Package, [switch]$CoreOnly)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
[xml]$wix = Get-Content -Raw -Encoding UTF8 -LiteralPath 'packaging\HD2Call.wxs'
$version = $wix.DocumentElement.Product.Version
if ($version -notmatch '^\d+\.\d+\.\d+\z') { throw 'Invalid Product Version in packaging\HD2Call.wxs' }
$shortVersion = [regex]::Escape($version)
$fourPartVersion = [regex]::Escape("$version.0")
[xml]$manifest = Get-Content -Raw -Encoding UTF8 -LiteralPath 'src\App.manifest'
if ($manifest.DocumentElement.assemblyIdentity.version -ne "$version.0") {
    throw "Version mismatch in src\App.manifest. Expected $version.0"
}
$versionChecks = @{
    'src\Program.cs'       = @("AssemblyVersion\(""$fourPartVersion""\)", "AssemblyFileVersion\(""$fourPartVersion""\)")
    'src\Preferences.cs'   = ('\?\s*\([^\r\n]*\)\s*:\s*"v{0}"' -f $shortVersion)
    'packaging\make.ps1'   = "-out\s+dist\\HD2Call-$shortVersion\.msi\s"
    'packaging\verify.ps1' = ('(?m)^\$version = ''{0}''\s*$' -f $shortVersion)
    'README.md'           = "\[HD2Call-$shortVersion\.msi\]\(https://github\.com/fask999/HD2Call/releases/download/v$shortVersion/HD2Call-$shortVersion\.msi\)"
}
foreach ($file in $versionChecks.Keys) {
    $content = Get-Content -Raw -Encoding UTF8 -LiteralPath $file
    foreach ($pattern in $versionChecks[$file]) {
        if ($content -notmatch $pattern) { throw "Version mismatch in $file. Expected $version" }
    }
}
$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $fx 'csc.exe'
New-Item -ItemType Directory -Force -Path 'build', 'dist' | Out-Null
$common = @('/nologo', '/optimize+', '/codepage:65001', '/utf8output', '/platform:anycpu', '/target:winexe',
    '/reference:System.Core.dll', '/reference:System.Xml.dll', '/reference:System.Xaml.dll', '/reference:System.Drawing.dll',
    '/reference:System.Web.Extensions.dll', '/reference:System.Windows.Forms.dll', '/reference:Microsoft.CSharp.dll',
    "/reference:$fx\WPF\WindowsBase.dll", "/reference:$fx\WPF\PresentationCore.dll", "/reference:$fx\WPF\PresentationFramework.dll")
& $csc @common /out:build\IconForge.exe src\Mark.cs tools\Icon.cs
if ($LASTEXITCODE) { throw 'Icon compilation failed' }
$icon = Start-Process -FilePath "$PSScriptRoot\build\IconForge.exe" -ArgumentList 'build\HD2Call.ico' -Wait -PassThru -WindowStyle Hidden
if ($icon.ExitCode) { throw 'Icon generation failed' }
$base = @('/win32icon:build\HD2Call.ico','/win32manifest:src\App.manifest','/resource:src\Theme.xaml,Theme.xaml')
$sources = @(Get-ChildItem -Path 'src\*.cs' | Select-Object -ExpandProperty FullName)
if ($CoreOnly) {
    & $csc @common /target:library /out:build\HD2Call.dll @sources
    if ($LASTEXITCODE) { throw 'Compilation failed' }
    return
}
& $csc @common @base /out:dist\HD2Call.exe @sources
if ($LASTEXITCODE) { throw 'HD2Call compilation failed' }
if ($Test) {
    & $csc @common /out:build\Fixture.exe tests\Fixture.cs
    if ($LASTEXITCODE) { throw 'Fixture compilation failed' }
    & $csc @common @base /target:exe /main:HD2Call.Tests /out:build\Tests.exe @sources tests\Tests.cs
    if ($LASTEXITCODE) { throw 'Test compilation failed' }
    & .\build\Tests.exe
    if ($LASTEXITCODE) { throw 'Tests failed' }
    & .\build\Tests.exe --background
    if ($LASTEXITCODE) { throw 'Background startup test failed' }
}
if ($Package) {
    & .\packaging\make.ps1
    if ($Test) { & .\packaging\verify.ps1 }
}
