@echo off
rem Builds Builds\TinyFAST.apk (IL2CPP + ARM64). Close the Unity editor first.
"C:\Users\azama\Unity\Editors\6000.3.28f1\Editor\Unity.exe" -batchmode -buildTarget Android -projectPath "%~dp0.." -executeMethod BoneDash.EditorTools.BoneDashPipeline.Batch_Android -logFile "%~dp0build_android.log"
echo Exit code %ERRORLEVEL% - log: %~dp0build_android.log
pause
