@echo off
rem Build single x64 exe using Windows built-in C# compiler (no Visual Studio needed)
rem Version = build timestamp YYYYMMDD_HHMMSS (AssemblyInformationalVersion); file version = YYYY.MMDD.HHMM.SS (AssemblyFileVersion)
set CSC=%windir%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
for /f %%i in ('powershell -NoProfile -Command "Get-Date -Format yyyyMMdd_HHmmss"') do set VER=%%i
set FVER=%VER:~0,4%.%VER:~4,4%.%VER:~9,4%.%VER:~13,2%
set VERFILE=%TEMP%\TrayMonitor.Version.cs
> "%VERFILE%" echo [assembly: System.Reflection.AssemblyInformationalVersion("%VER%")]
>> "%VERFILE%" echo [assembly: System.Reflection.AssemblyFileVersion("%FVER%")]
"%CSC%" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /win32icon:app.ico /resource:app.ico,TrayMonitor.app.ico /out:TrayMonitor_x64.exe ^
  /reference:System.dll /reference:System.Core.dll /reference:System.Xml.dll /reference:System.Drawing.dll ^
  /reference:System.Windows.Forms.dll /reference:System.Runtime.Serialization.dll ^
  Program.cs Controls.cs EnvCheck.cs TrayApp.cs OverlayForm.cs SettingsForm.cs ItemDialog.cs AppConfig.cs NetInfo.cs Ui.cs NativeMethods.cs SysInfo.cs "%VERFILE%"
set RC=%errorlevel%
del "%VERFILE%" 2>nul
if not "%RC%"=="0" (echo BUILD FAILED & exit /b 1)
set "PSModulePath="
"%windir%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -File "%~dp0sign.ps1" TrayMonitor_x64.exe
if errorlevel 1 (echo SIGN FAILED & exit /b 1)
echo BUILD OK: TrayMonitor_x64.exe  version %VER%
