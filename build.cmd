@echo off
rem Sestavi Duplicity.exe kompilatorem, ktery je soucasti Windows (.NET Framework 4.8)
setlocal
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
pushd "%~dp0"
"%CSC%" /nologo /target:winexe /optimize+ /platform:anycpu /codepage:65001 ^
  /out:Duplicity.exe /win32icon:src\app.ico /win32manifest:src\app.manifest ^
  /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:Microsoft.VisualBasic.dll ^
  src\Core.cs src\MainForm.cs src\Dialogs.cs
if errorlevel 1 (echo. & echo Sestaveni selhalo. & pause & exit /b 1)
echo Hotovo: %~dp0Duplicity.exe
