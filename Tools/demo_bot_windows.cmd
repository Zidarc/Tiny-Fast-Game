@echo off
rem Plays the Windows build automatically and saves screenshots.
"%~dp0..\..\Builds\Windows\TinyFAST.exe" -screen-width 1600 -screen-height 900 -screen-fullscreen 0 -bonedash-bot -bonedash-shots "%~dp0..\..\Builds\Screenshots\windows"
