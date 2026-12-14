@echo off
"%~dp0Updater\universal-updater.exe" self-update --config "%~dp0Updater\updater.config.json"
echo Check Updater/.updater/state.json and journal.json for completion.
pause
