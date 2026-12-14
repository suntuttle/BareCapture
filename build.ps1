$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_HOME = Join-Path $PSScriptRoot '.tools/cli'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:APPDATA = Join-Path $PSScriptRoot '.tools/appdata'
$env:NUGET_PACKAGES = Join-Path $PSScriptRoot '.tools/packages'
$sdk = Join-Path $PSScriptRoot '.tools/dotnet/dotnet.exe'
if (-not (Test-Path -LiteralPath $sdk)) { $sdk = 'dotnet' }
& $sdk restore "$PSScriptRoot/CaptureTool/CaptureTool.csproj" --configfile "$PSScriptRoot/NuGet.Config"
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
& $sdk build "$PSScriptRoot/CaptureTool/CaptureTool.csproj" -c Release --no-restore
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
& $sdk "$PSScriptRoot/CaptureTool/bin/Release/net8.0-windows/CaptureTool.dll" --self-test
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
& $sdk publish "$PSScriptRoot/CaptureTool/CaptureTool.csproj" -c Release --no-restore -o "$PSScriptRoot/release"
exit $LASTEXITCODE
