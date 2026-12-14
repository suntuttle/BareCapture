param([switch]$Sign)
$ErrorActionPreference='Stop'
$projectRoot=Split-Path $PSScriptRoot -Parent
Set-Location -LiteralPath $projectRoot
$env:DOTNET_CLI_HOME=Join-Path $projectRoot '.tools/cli'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:NUGET_PACKAGES=Join-Path $projectRoot '.tools/packages'
$env:DOTNET_BUNDLE_EXTRACT_BASE_DIR=Join-Path $projectRoot '.tools/bundle-test'
$sdk=Join-Path $projectRoot '.tools/dotnet/dotnet.exe'
if(!(Test-Path -LiteralPath $sdk)){$sdk='dotnet'}
$metadata=Get-Content -LiteralPath packaging/release.json -Raw | ConvertFrom-Json
[xml]$project=Get-Content -LiteralPath CaptureTool/CaptureTool.csproj
if($project.Project.PropertyGroup.Version -ne $metadata.version){throw 'Version mismatch'}
python tools/fetch_updater.py
if($LASTEXITCODE -ne 0){throw 'Official updater verification failed'}
$package=Join-Path $projectRoot "dist/BareCapture-$($metadata.version)/Product"
if(Test-Path -LiteralPath "$package/App/.updater"){throw 'This output folder has been used as an installation. Do not package live runtime state; use a new release version or a clean build checkout.'}
New-Item -ItemType Directory -Force "$package/App","$package/Updater","$package/Launcher",staging/app,staging/docs/docs,release-assets | Out-Null
foreach($target in @(@('CaptureTool/CaptureTool.csproj',"$package/App"),@('Launcher/Launcher.csproj',"$package/Launcher"))){
    & $sdk publish $target[0] -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=None --configfile NuGet.Release.Config -o $target[1]
    if($LASTEXITCODE -ne 0){throw 'Publish failed'}
}
$test=Start-Process -FilePath "$package/App/CaptureTool.exe" -ArgumentList '--self-test' -WindowStyle Hidden -PassThru
if(!$test.WaitForExit(90000)){$test.Kill();throw 'Self-tests timed out'}
if($test.ExitCode -ne 0){throw 'Self-tests failed'}
Copy-Item -LiteralPath vendor/UniversalUpdater/universal-updater.exe -Destination "$package/Updater/universal-updater.exe"
Copy-Item -LiteralPath packaging/updater.config.json -Destination "$package/Updater/updater.config.json"
Copy-Item -LiteralPath vendor/UniversalUpdater/LICENSE -Destination "$package/Updater/LICENSE.txt"
Copy-Item -LiteralPath vendor/updater-version.json -Destination "$package/Updater/updater-version.json"
Copy-Item -LiteralPath packaging/실행.cmd,packaging/업데이트.cmd,packaging/업데이트-복구.cmd,packaging/업데이터-업데이트.cmd,packaging/Install-Shortcuts.ps1 -Destination $package
Copy-Item -LiteralPath "$package/App/CaptureTool.exe" -Destination staging/app/CaptureTool.exe
Copy-Item -LiteralPath docs/USER_GUIDE.md -Destination staging/docs/docs/USER_GUIDE.md
Copy-Item -LiteralPath docs/UPDATES.md -Destination staging/docs/docs/UPDATES.md
Copy-Item -Path staging/docs/docs -Destination "$package/App" -Recurse -Force
& "$package/Updater/universal-updater.exe" validate --config "$package/Updater/updater.config.json"
if($LASTEXITCODE -ne 0){throw 'Config validation failed'}
Compress-Archive -Path "$package/*" -DestinationPath "release-assets/BareCapture-$($metadata.version)-win-x64.zip" -Force
if($Sign){python tools/sign_release.py;if($LASTEXITCODE -ne 0){throw 'Signing failed'}}
$assets=Get-ChildItem -LiteralPath release-assets -File | Where-Object Name -ne SHA256SUMS
$checks=foreach($asset in $assets){"$((Get-FileHash -LiteralPath $asset.FullName -Algorithm SHA256).Hash.ToLower())  $($asset.Name)"}
[IO.File]::WriteAllLines((Join-Path $projectRoot 'release-assets/SHA256SUMS'),$checks,[Text.UTF8Encoding]::new($false))
Write-Output "Prepared $package"
