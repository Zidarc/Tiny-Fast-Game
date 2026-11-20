@echo off
rem Runs EditMode then PlayMode tests; results XML next to this file.
"C:\Users\azama\Unity\Editors\6000.3.28f1\Editor\Unity.exe" -batchmode -projectPath "%~dp0.." -runTests -testPlatform EditMode -testResults "%~dp0editmode_results.xml" -logFile "%~dp0editmode.log"
echo EditMode exit %ERRORLEVEL%
"C:\Users\azama\Unity\Editors\6000.3.28f1\Editor\Unity.exe" -batchmode -projectPath "%~dp0.." -runTests -testPlatform PlayMode -testResults "%~dp0playmode_results.xml" -logFile "%~dp0playmode.log"
echo PlayMode exit %ERRORLEVEL%
pause
