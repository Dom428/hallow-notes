# Hallow Notes uninstaller (run from Windows Settings > Apps, or directly).
# Your settings, open-tab session and the backups of unsaved tabs are kept only if you say so.
$dest = Join-Path $env:LOCALAPPDATA 'Programs\Hallow Notes'
Add-Type -AssemblyName System.Windows.Forms
$keep = [System.Windows.Forms.MessageBox]::Show("Uninstall Hallow Notes?`n`nKeep your settings, open tabs and the backups of unsaved tabs in case you reinstall?`n`n(No = they are deleted too, unsaved text included.)", 'Uninstall Hallow Notes', 'YesNoCancel', 'Question')
if ($keep -eq 'Cancel') { return }
$exe = Join-Path $dest 'HallowNotes.exe'
if ((Get-Process HallowNotes -ErrorAction SilentlyContinue) -and (Test-Path $exe)) { & $exe --cmd quit | Out-Null; Start-Sleep -Seconds 2 }
Get-Process HallowNotes -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 600
foreach ($dir in [Environment]::GetFolderPath('Programs'), [Environment]::GetFolderPath('Desktop')) { Remove-Item (Join-Path $dir 'Hallow Notes.lnk') -ErrorAction SilentlyContinue }
Remove-Item 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\HallowNotes' -Recurse -ErrorAction SilentlyContinue
if ($keep -eq 'No') {
    Remove-Item (Join-Path $env:APPDATA 'HallowNotes') -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item (Join-Path $env:LOCALAPPDATA 'HallowNotes') -Recurse -Force -ErrorAction SilentlyContinue
}
# "Open with" choices you made in Windows stay Windows' - Settings > Apps > Default apps changes them.
# the folder holds this script, so remove it a moment after we exit
Start-Process cmd.exe -ArgumentList "/c timeout /t 2 /nobreak >nul & rmdir /s /q `"$dest`"" -WindowStyle Hidden
[System.Windows.Forms.MessageBox]::Show('Hallow Notes is uninstalled.', 'Hallow Notes') | Out-Null
