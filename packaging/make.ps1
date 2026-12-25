$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
$zip = 'build\wix314-binaries.zip'
if (-not (Test-Path -LiteralPath $zip)) {
    Invoke-WebRequest -UseBasicParsing -Uri 'https://github.com/wixtoolset/wix3/releases/download/wix3141rtm/wix314-binaries.zip' -OutFile $zip
}
if ((Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash -ne '6AC824E1642D6F7277D0ED7EA09411A508F6116BA6FAE0AA5F2C7DAA2FF43D31') {
    throw 'Unexpected WiX archive digest'
}
if (-not (Test-Path -LiteralPath 'build\wix\light.exe')) {
    Expand-Archive -Path $zip -DestinationPath 'build\wix' -Force
}
& .\build\wix\candle.exe -nologo -out build\HD2Call.wixobj packaging\HD2Call.wxs
if ($LASTEXITCODE) { throw 'candle failed' }
& .\build\wix\light.exe -nologo -cultures:zh-cn -ext WixUIExtension -ext WixUtilExtension -pdbout build\HD2Call.wixpdb -out dist\HD2Call-1.4.0.msi build\HD2Call.wixobj
if ($LASTEXITCODE) { throw 'light failed' }
