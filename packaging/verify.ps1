$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
$version = '1.4.0'
$package = (Get-Item -LiteralPath "dist\HD2Call-$version.msi").FullName
[xml]$manifest = Get-Content -Raw -Encoding UTF8 -LiteralPath 'src\App.manifest'
[xml]$wix = Get-Content -Raw -Encoding UTF8 -LiteralPath 'packaging\HD2Call.wxs'
$program = Get-Content -Raw -Encoding UTF8 -LiteralPath 'src\Program.cs'
$fourPartVersion = [regex]::Escape("$version.0")
if ($manifest.DocumentElement.assemblyIdentity.version -ne "$version.0" -or
    $program -notmatch "AssemblyVersion\(""$fourPartVersion""\)" -or
    $program -notmatch "AssemblyFileVersion\(""$fourPartVersion""\)") {
    throw "MSI version $version does not match the application sources"
}
$installer = New-Object -ComObject WindowsInstaller.Installer
$database = $installer.OpenDatabase($package, 0)
$properties = @{}
foreach ($name in @('ProductVersion', 'UpgradeCode', 'ProductCode')) {
    $view = $database.OpenView(('SELECT `Value` FROM `Property` WHERE `Property` = ''{0}''' -f $name))
    $view.Execute()
    $record = $view.Fetch()
    if ($null -eq $record) { throw "Missing MSI property $name" }
    $properties[$name] = $record.StringData(1)
    $view.Close()
    $null = [System.Runtime.InteropServices.Marshal]::ReleaseComObject($record)
    $null = [System.Runtime.InteropServices.Marshal]::ReleaseComObject($view)
}
$null = [System.Runtime.InteropServices.Marshal]::ReleaseComObject($database)
if ($properties.ProductVersion -ne $version) { throw "Unexpected MSI ProductVersion $($properties.ProductVersion)" }
if ([guid]$properties.UpgradeCode -ne [guid]'2583E3D4-BA3A-41F3-851E-6911B3C7F80D') {
    throw "Unexpected MSI UpgradeCode $($properties.UpgradeCode)"
}
if ([guid]$properties.ProductCode -eq [guid]'6B86DB20-A3A9-4576-AFBF-62D60143F2F1' -or
    [guid]$properties.ProductCode -eq [guid]'28AE18EE-3AE8-4EAF-B0C1-A00114C8BD13' -or
    [guid]$properties.ProductCode -ne [guid]$wix.DocumentElement.Product.Id) {
    throw "Unexpected MSI ProductCode $($properties.ProductCode)"
}
Write-Host "MSI version and product codes verified for $version."
$installer.UILevel = 2
$session = $installer.OpenPackage($package, 1)
foreach ($action in @('FindRelatedProducts', 'AppSearch', 'LaunchConditions', 'CostInitialize', 'FileCost', 'CostFinalize')) {
    if ($session.DoAction($action) -ne 1) { throw "Windows Installer check failed at $action" }
}
if ($session.Property('ALLUSERS') -ne '' -or $session.Property('APPDIR') -notlike '*\Programs\HD2Call\') {
    throw 'Unexpected MSI installation scope or target'
}
Write-Host "MSI checks passed for $($session.Property('APPDIR'))"
$null = [System.Runtime.InteropServices.Marshal]::ReleaseComObject($session)
$null = [System.Runtime.InteropServices.Marshal]::ReleaseComObject($installer)
# Windows Installer administrative extraction only. This never registers the product.
$output = Join-Path $PWD ('build\check-' + [guid]::NewGuid().ToString('N'))
$log = Join-Path $PWD 'build\msi-test.log'
$arguments = @('/a', ('"{0}"' -f $package), '/qn', ('TARGETDIR="{0}"' -f $output), '/L*v', ('"{0}"' -f $log))
$run = Start-Process -FilePath 'msiexec.exe' -ArgumentList $arguments -WindowStyle Hidden -Wait -PassThru
if ($run.ExitCode) { throw "Could not extract $package. See $log." }
$files = @(Get-ChildItem -LiteralPath $output -Filter 'HD2Call.exe' -File -Recurse)
if ($files.Count -ne 1) { throw 'Missing or duplicate payload' }
$payload = Get-FileHash -Algorithm SHA256 -LiteralPath $files[0].FullName
$source = Get-FileHash -Algorithm SHA256 -LiteralPath 'dist\HD2Call.exe'
if ($payload.Hash -ne $source.Hash) { throw 'Extracted file does not match HD2Call.exe' }
Write-Host 'MSI payload verified.'
