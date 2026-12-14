@echo off
setlocal
pushd "%~dp0" || exit /b 1
if not exist build mkdir build
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /utf8output /optimize+ /platform:x64 /target:winexe /win32icon:src\KerbPulse.ico /out:build\KerbPulse.exe /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll src\*.cs
set "result=%errorlevel%"
popd
exit /b %result%
