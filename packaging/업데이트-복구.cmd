@echo off
"%~dp0Updater\universal-updater.exe" rollback --config "%~dp0Updater\updater.config.json" --restart
if errorlevel 1 pause
