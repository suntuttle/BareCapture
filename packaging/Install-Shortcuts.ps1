$ErrorActionPreference='Stop'
$target=Join-Path $PSScriptRoot 'Launcher/BareCaptureLauncher.exe'
if(!(Test-Path -LiteralPath $target)){throw 'Extract the entire product package first.'}
$shell=New-Object -ComObject WScript.Shell
foreach($folder in @([Environment]::GetFolderPath('Desktop'),[Environment]::GetFolderPath('Programs'))){
    $shortcut=$shell.CreateShortcut((Join-Path $folder '담백캡처.lnk'))
    $shortcut.TargetPath=$target
    $shortcut.WorkingDirectory=$PSScriptRoot
    $shortcut.IconLocation=(Join-Path $PSScriptRoot 'App/CaptureTool.exe')+',0'
    $shortcut.Save()
}
Write-Output 'Desktop and Start menu shortcuts now use the supervised launcher.'
