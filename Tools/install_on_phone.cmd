@echo off
rem Installs the newest Tiny FAST APK on the phone connected by USB (USB debugging on) and starts it.
rem Usage: install_on_phone.cmd            -> Builds\TinyFAST.apk (final IL2CPP build)
rem        install_on_phone.cmd fast       -> Builds\TinyFAST_fast_mono.apk (quick test build)
set ADB=C:\Users\azama\Unity\Editors\6000.3.28f1\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe
set APK=%~dp0..\..\Builds\TinyFAST.apk
if /I "%1"=="fast" set APK=%~dp0..\..\Builds\TinyFAST_fast_mono.apk
"%ADB%" devices
"%ADB%" install -r "%APK%"
"%ADB%" shell monkey -p com.gamejampractice.bonedash -c android.intent.category.LAUNCHER 1
pause
