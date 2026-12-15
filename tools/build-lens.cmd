@echo off
setlocal
cd /d "%~dp0.."
if not defined VCToolsInstallDir (
  for /f "usebackq tokens=*" %%i in (`"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do call "%%i\VC\Auxiliary\Build\vcvars64.bat" >nul
)
if not defined VCToolsInstallDir exit /b 1
rem Avoid embedding absolute paths to the developer's files in C++/WinRT diagnostics.
set flags=/nologo /std:c++20 /EHsc /utf-8 /O2 /MT /I.work /permissive- /W3 /DWINRT_NO_SOURCE_LOCATION
if "%1"=="replay" (
  cl.exe %flags% /Fo.work\LensReplay.obj /Fe:.work\LensReplay.exe tests\LensReplay.cpp
) else if "%1"=="layout" (
  cl.exe %flags% /Fo.work\LayoutChecks.obj /Fe:.work\LayoutChecks.exe tests\LayoutChecks.cpp
) else (
  cl.exe %flags% /Fo.work\KitchenLens.obj /Fe:.work\KitchenLens.exe native\Lens.cpp
)
exit /b %errorlevel%
