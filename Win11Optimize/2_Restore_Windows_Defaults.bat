@echo off
powershell -NoProfile -Command "Start-Process -FilePath 'powershell.exe' -ArgumentList @('-NoProfile','-ExecutionPolicy','Bypass','-NoExit','-File','%~dp02_Restore_Windows_Defaults.ps1') -Verb RunAs"
