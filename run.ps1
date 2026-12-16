$ErrorActionPreference='Stop'
$version=(Get-Content -LiteralPath "$PSScriptRoot/packaging/release.json" -Raw | ConvertFrom-Json).version
$launcher=Join-Path $PSScriptRoot "dist/BareCapture-$version/Product/담백캡처.exe"
if(!(Test-Path -LiteralPath $launcher)){$launcher=Join-Path $PSScriptRoot "dist/담백캡처/담백캡처.exe"}
if(!(Test-Path -LiteralPath $launcher)){throw 'Run publish.ps1 first. Direct legacy execution is not used.'}
Start-Process -FilePath $launcher -WindowStyle Hidden
