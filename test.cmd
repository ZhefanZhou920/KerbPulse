@echo off
setlocal
pushd "%~dp0" || exit /b 1
if not exist build mkdir build
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /utf8output /optimize+ /platform:x64 /target:exe /main:KerbPulse.TestRunner /win32icon:src\KerbPulse.ico /out:build\KerbPulse.Tests.exe /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll src\*.cs tests\*.cs
if errorlevel 1 goto done
build\KerbPulse.Tests.exe %*
:done
set "result=%errorlevel%"
popd
exit /b %result%
