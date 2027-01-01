@echo off
powershell -NoProfile -Command "Start-Process -FilePath 'powershell.exe' -ArgumentList @('-NoProfile','-ExecutionPolicy','Bypass','-NoExit','-File','%~dp04_Uninstall_Restore_Original.ps1') -Verb RunAs"
