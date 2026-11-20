@echo off
rem Quick test APK (Mono + ARMv7): Builds\TinyFAST_fast_mono.apk
"C:\Users\azama\Unity\Editors\6000.3.28f1\Editor\Unity.exe" -batchmode -buildTarget Android -projectPath "%~dp0.." -executeMethod BoneDash.EditorTools.BoneDashPipeline.Batch_AndroidFast -logFile "%~dp0build_android_fast.log"
echo Exit code %ERRORLEVEL%
pause
