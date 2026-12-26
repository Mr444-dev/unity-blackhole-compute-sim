@echo off
setlocal
for /f "usebackq tokens=*" %%i in (`"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set "VSROOT=%%i"
if not defined VSROOT exit /b 1
call "%VSROOT%\Common7\Tools\VsDevCmd.bat" -no_logo -arch=x64 -host_arch=x64 || exit /b 1
set "OUT=%~dp0..\Assets\Plugins\x86_64"
if not exist "%OUT%" mkdir "%OUT%" || exit /b 1
cl /std:c++17 /EHsc /O2 /MT /LD "%~dp0KerrClock.cpp" /Fo"%TEMP%\KerrClock.obj" /link /IMPLIB:"%TEMP%\KerrClock.lib" /OUT:"%OUT%\KerrClock.dll"
if errorlevel 1 exit /b 1
if "%~1"=="" exit /b 0
if not exist "%~1\IUnityGraphicsD3D12.h" exit /b 2
cl /std:c++17 /EHsc /O2 /MT /LD /I"%~1" "%~dp0KerrClock12.cpp" /Fo"%TEMP%\KerrClock12.obj" /link /IMPLIB:"%TEMP%\KerrClock12.lib" /OUT:"%OUT%\KerrClock12.dll"
exit /b %errorlevel%
