@echo off
powershell -NoProfile -Command "Start-Process -FilePath 'powershell.exe' -ArgumentList @('-NoProfile','-ExecutionPolicy','Bypass','-NoExit','-File','%~dp03_Check_Boot_Status.ps1') -Verb RunAs"
