@echo off
setlocal
cd /d "%~dp0.."
for /f "usebackq tokens=*" %%i in (`"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set "vs=%%i"
call "%vs%\VC\Auxiliary\Build\vcvars64.bat" >nul || exit /b 1
"%vs%\VC\Tools\Llvm\x64\bin\clang-cl.exe" /nologo /O2 /MT /DNDEBUG /std:c11 /I.build\qjs /D_CRT_SECURE_NO_WARNINGS /LD .build\qjs\quickjs-amalgam.c native\bridge.c /Fo.build\ /link /OUT:.build\KslEngine.win64 /IMPLIB:.build\engine.lib advapi32.lib bcrypt.lib
